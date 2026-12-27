//! Additional TLS streams on the existing VPN adapter. The primary stream is the
//! ordering log: one short descriptor per block, so pause, EOF and cancellation
//! cannot overtake bytes sent on a slower connection.
use crate::{
    channel::{self, Stream},
    roster::Card,
    vpn::Events,
};
use anyhow::{Context, Result, bail, ensure};
use std::{net::Ipv4Addr as Ip, time::Duration};
use tokio::{
    io::{AsyncReadExt, AsyncWriteExt},
    sync::{mpsc, oneshot},
    task::JoinSet,
    time::timeout,
};

pub const COUNT: usize = 6;
pub const PIECE: usize = 256 * 1024;
const DEPTH: usize = 3;
const IDLE: Duration = Duration::from_secs(65);

pub struct Extra {
    pub slot: usize,
    pub token: [u8; 32],
    pub stream: Stream,
}
pub enum Incoming {
    Main(Stream),
    Side(Extra),
}
pub type Mailbox = mpsc::Receiver<Extra>;

struct Endpoint {
    from_app: mpsc::Receiver<Vec<u8>>,
    to_app: mpsc::Sender<Vec<u8>>,
}
pub struct Pool {
    local: Vec<Option<Endpoint>>,
    credit: mpsc::Sender<usize>,
}
pub struct Send {
    available: mpsc::Receiver<usize>,
    slots: Vec<mpsc::Sender<Vec<u8>>>,
    started: bool,
    ready: [usize; COUNT],
    cursor: usize,
}
pub struct Recv(Vec<mpsc::Receiver<Vec<u8>>>);
pub fn new() -> (Pool, Send, Recv) {
    let (credit, available) = mpsc::channel(COUNT * DEPTH);
    let mut pool = Pool {
        local: Vec::new(),
        credit,
    };
    let mut send = Send {
        available,
        slots: Vec::new(),
        started: false,
        ready: [0; COUNT],
        cursor: 0,
    };
    let mut recv = Recv(Vec::new());
    for _ in 0..COUNT {
        let (tx, from_app) = mpsc::channel(DEPTH);
        let (to_app, rx) = mpsc::channel(DEPTH);
        pool.local.push(Some(Endpoint { from_app, to_app }));
        send.slots.push(tx);
        recv.0.push(rx);
    }
    (pool, send, recv)
}
impl Send {
    pub fn active(&self) -> bool {
        self.started || !self.available.is_empty()
    }
    pub async fn queue(&mut self, data: &[u8]) -> Result<[u8; 3]> {
        self.started = true;
        // Stripe across ready workers. A blocked socket cannot monopolize
        // the first part of each window or stall writers with spare capacity.
        if self.ready.iter().all(|n| *n == 0) {
            let slot = timeout(IDLE, self.available.recv())
                .await?
                .context("전송 회선 종료")?;
            self.ready[slot] += 1;
        }
        while let Ok(slot) = self.available.try_recv() {
            self.ready[slot] += 1;
        }
        let mut i = self.cursor;
        while self.ready[i] == 0 {
            i = (i + 1) % COUNT;
        }
        self.ready[i] -= 1;
        self.cursor = (i + 1) % COUNT;
        self.slots[i]
            .send(data.to_vec())
            .await
            .map_err(|_| anyhow::anyhow!("전송 회선 종료"))?;
        Ok([3, 0, i as u8])
    }
}
impl Recv {
    pub async fn block(&mut self, slot: usize) -> Result<Vec<u8>> {
        let rx = self.0.get_mut(slot).context("lane number")?;
        timeout(IDLE, rx.recv()).await?.context("수신 회선 종료")
    }
}
#[cfg(feature = "qa")]
pub async fn model_link(n: usize) {
    // A per-flow bottleneck for reproducible tests. Never compiled into releases.
    if std::env::var_os("SIDEWIRE_QA_LIMIT").is_some() && n > 0 {
        tokio::time::sleep(Duration::from_secs_f64(n as f64 / 5_000_000.)).await;
    }
}
async fn drive(
    mut conn: Extra,
    mut io: Endpoint,
    credit: mpsc::Sender<usize>,
    server: bool,
) -> Result<()> {
    let slot = conn.slot;
    if server {
        timeout(Duration::from_secs(5), async {
            conn.stream.write_all(b"OK").await?;
            conn.stream.flush().await
        })
        .await??;
    }
    let (mut reader, mut writer) = tokio::io::split(conn.stream);
    let read = async {
        loop {
            let n = timeout(IDLE, reader.read_u32()).await?? as usize;
            if n == 0 {
                continue;
            }
            ensure!(n <= PIECE, "lane size");
            let mut block = vec![0; n];
            timeout(IDLE, reader.read_exact(&mut block)).await??;
            if io.to_app.send(block).await.is_err() {
                bail!("receiver closed")
            }
        }
        #[allow(unreachable_code)]
        Ok::<(), anyhow::Error>(())
    };
    let write = async {
        for _ in 0..DEPTH {
            credit.send(slot).await?;
        }
        loop {
            let block = match timeout(Duration::from_secs(10), io.from_app.recv()).await {
                Ok(Some(b)) => b,
                Ok(None) => bail!("sender closed"),
                Err(_) => Vec::new(),
            };
            #[cfg(feature = "qa")]
            model_link(block.len()).await;
            timeout(IDLE, async {
                writer.write_u32(block.len() as u32).await?;
                writer.write_all(&block).await?;
                writer.flush().await
            })
            .await??;
            if !block.is_empty() {
                credit.send(slot).await?;
            }
        }
        #[allow(unreachable_code)]
        Ok::<(), anyhow::Error>(())
    };
    tokio::select! {r=read=>r,r=write=>r}
}

pub struct Route {
    pub card: Card,
    pub ip: Ip,
    pub pin: String,
    pub server: bool,
    pub token: [u8; 32],
    pub ev: Events,
}
impl Pool {
    pub async fn run(
        mut self,
        route: Route,
        mut mailbox: Mailbox,
        mut enabled: oneshot::Receiver<()>,
    ) -> Result<()> {
        let mut connecting = JoinSet::new();
        let mut workers = JoinSet::new();
        let mut requested = false;
        loop {
            let extra = tokio::select! {
                _=&mut enabled, if !route.server && !requested=>{
                    requested=true;
                    for i in 0..COUNT{
                        let pin=route.pin.clone();
                        connecting.spawn(async move {
                            timeout(Duration::from_secs(8),channel::join_lane(route.card,route.ip,pin,i,route.token)).await
                        });
                    }
                    continue;
                },
                item=mailbox.recv(),if route.server=>{
                    let item=item.context("session ended")?;
                    if item.token!=route.token{continue}
                    item
                },
                Some(result)=connecting.join_next()=>{
                    match result{Ok(Ok(Ok(c)))=>c,_=>continue}
                },
                Some(result)=workers.join_next()=>{
                    result??;
                    bail!("보조 연결이 종료됐습니다. 다시 연결해 이어받으세요.");
                },
                else => return std::future::pending().await,
            };
            if let Some(endpoint) = self.local.get_mut(extra.slot).and_then(Option::take) {
                workers.spawn(drive(extra, endpoint, self.credit.clone(), route.server));
                route.ev.post("lanes", workers.len().to_string());
            }
        }
    }
}
