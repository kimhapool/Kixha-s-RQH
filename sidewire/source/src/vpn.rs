use crate::{
    channel,
    disk::Storage,
    roster::{self, Card, Roster},
};
use anyhow::{Result, ensure};
use serde_json::json;
use std::{
    collections::{HashMap, HashSet},
    net::Ipv4Addr as Ip,
    sync::Arc,
    time::{Duration, Instant},
};
use tokio::{
    net::{TcpListener, UdpSocket},
    sync::mpsc,
    task::JoinSet,
    time::{interval, timeout},
};
#[cfg(not(feature = "qa"))]
pub const PORT: u16 = 43867;
#[cfg(feature = "qa")]
pub const PORT: u16 = 44871;
pub type Output = Arc<dyn Fn(String) + Send + Sync>;
pub enum Command {
    Text(String, String, String),
    Data(String, Vec<u8>, usize),
}
#[derive(Clone)]
pub struct Events {
    pub id: String,
    tag: String,
    callback: Output,
}
impl Events {
    pub fn post(&self, kind: &str, body: String) {
        let prefix = if self.id.is_empty() {
            String::new()
        } else {
            format!("{}|", self.id)
        };
        (self.callback)(format!("{}\t{}\t{}{}", kind, self.tag, prefix, body))
    }
}
struct Peer {
    pin: String,
    busy: bool,
    seen: Instant,
}
pub async fn serve(
    card: Card,
    mut input: mpsc::Receiver<Command>,
    callback: Output,
    disk: Storage,
) -> Result<()> {
    let ev = Events {
        id: String::new(),
        tag: crate::nonce(),
        callback,
    };
    let (pin, tls) = channel::server()?;
    let tcp = TcpListener::bind((card.ip, PORT)).await?;
    let test = card.ip.is_loopback();
    let rx = UdpSocket::bind((if test { card.ip } else { Ip::UNSPECIFIED }, PORT)).await?;
    card.restrict(&rx, true)?;
    let tx = UdpSocket::bind((card.ip, 0)).await?;
    tx.set_broadcast(true)?;
    card.restrict(&tx, false)?;
    let mut sessions = JoinSet::new();
    let mut handshakes = JoinSet::new();
    let mut roster = Roster::default();
    let mut peers = HashMap::<Ip, Peer>::new();
    let mut online = HashMap::<Ip, Instant>::new();
    let mut manual = HashSet::new();
    let mut reads = JoinSet::new();
    let mut checks = JoinSet::new();
    let mut active = None::<(
        String,
        mpsc::Sender<Command>,
        Ip,
        mpsc::Sender<crate::lanes::Extra>,
    )>;
    let mut recent = HashMap::<Ip, Instant>::new();
    let mut clock = interval(Duration::from_millis(4500));
    let mut buf = [0; 256];
    let mut challenge = crate::nonce();
    let mut previous = String::new();
    let mut old = String::new();
    loop {
        let mut connection = None;
        tokio::select! {
        _=clock.tick()=>{
        if !test{
        ensure!(Card::detect()==Some(card),"라드민 네트워크가 변경됐습니다.");
        if reads.is_empty(){reads.spawn_blocking(move||roster::read(card));}
        }
        previous=challenge;challenge=crate::nonce();
        let msg=format!("SW-RV1?{challenge}");
        let addresses=roster.entries.keys().chain(peers.keys()).chain(manual.iter()).copied().chain([card.broadcast]).collect::<HashSet<_>>();
        for ip in addresses{let _=tx.send_to(msg.as_bytes(),(ip,PORT)).await;}
        },
        Some(Ok(r))=reads.join_next()=>{
        roster=r;
        if checks.is_empty(){
        let permit=Arc::new(tokio::sync::Semaphore::new(4));
        for ip in roster.entries.keys().copied().filter(|i|!peers.contains_key(i)){
        let limit=permit.clone();checks.spawn(async move{
        let _guard=limit.acquire().await.unwrap();
        (ip,tokio::task::spawn_blocking(move||card.online(ip)).await.unwrap_or(false))
        });
        }
        }
        },
        Some(Ok((ip,true)))=checks.join_next()=>{online.insert(ip,Instant::now());},
        Ok((n,addr))=rx.recv_from(&mut buf)=>{
        let std::net::IpAddr::V4(ip)=addr.ip() else{continue};
        if !card.allows(ip){continue}
        let Ok(msg)=std::str::from_utf8(&buf[..n])else{continue};
        if let Some(token)=msg.strip_prefix("SW-RV1?"){
        if token.len()!=32||!token.bytes().all(|c|c.is_ascii_hexdigit())||recent.get(&ip).is_some_and(|t|t.elapsed().as_millis()<600){continue}
        if recent.len()>=1024{recent.clear()}
        recent.insert(ip,Instant::now());
        let reply=format!("SW-RV1!{token}|{pin}|{}",active.is_some() as u8);
        let _=tx.send_to(reply.as_bytes(),(ip,PORT)).await;
        if !peers.contains_key(&ip){let _=tx.send_to(format!("SW-RV1?{challenge}").as_bytes(),(ip,PORT)).await;}
        }else if let Some(payload)=msg.strip_prefix("SW-RV1!"){
        let mut parts=payload.split('|');
        if let (Some(token),Some(fp),Some(busy),None)=(parts.next(),parts.next(),parts.next(),parts.next()){
        if token.len()==32&&(challenge==token||previous==token)&&fp.len()==64&&fp.bytes().all(|c|c.is_ascii_hexdigit())&&(peers.len()<256||peers.contains_key(&ip)){
        peers.insert(ip,Peer{pin:fp.to_owned(),busy:busy=="1",seen:Instant::now()});
        }
        }
        }
        },
        Ok((socket,addr))=tcp.accept()=>{
        let std::net::IpAddr::V4(ip)=addr.ip() else{continue};
        if !card.allows(ip)||handshakes.len()>=8{continue}
        let cfg=tls.clone();handshakes.spawn(async move{(ip,timeout(Duration::from_secs(10),channel::accept(socket,cfg)).await)});
        },
        Some(Ok((ip,Ok(Ok(accepted)))))=handshakes.join_next()=>{
        let mut stream=match accepted{
            crate::lanes::Incoming::Main(s)=>s,
            crate::lanes::Incoming::Side(extra)=>{
                if let Some((_,_,peer,box_tx))=&active{
                    if *peer==ip{let _=box_tx.try_send(extra);}
                }
                continue
            }
        };
        if active.is_some(){use tokio::io::AsyncWriteExt;let _=timeout(Duration::from_secs(1),stream.write_u8(2)).await;continue}
        connection=Some((ip,pin.clone(),Some(stream)));
        },
        Some(result)=sessions.join_next()=>{
        if let Some((id,..))=active.take(){
        let reason=match result{Ok(Err(e))=>format!("연결 종료 · {e}"),_=>"연결 종료".into()};
        ev.post("ended",format!("{id}|{reason}"));clock.reset_immediately()
        }
        },
        msg=input.recv()=>{
        let Some(cmd)=msg else{return Ok(())};
        let id=match &cmd{
        Command::Text(op,_,_) if op=="refresh"=>{clock.reset_immediately();continue},
        Command::Text(op,_,v) if op=="dial"||op=="add"=>{
        let Some(ip)=v.parse::<Ip>().ok().filter(|ip|card.allows(*ip))else{ev.post("error","같은 라드민 망의 다른 기기 주소를 입력하세요.".into());continue};
        if op=="add"{
        if manual.len()<32{manual.insert(ip);clock.reset_immediately()}else{ev.post("error","등록 가능한 주소는 32개입니다.".into())}
        }else if let Some(peer)=peers.get(&ip).filter(|p|!p.busy&&p.seen.elapsed().as_secs()<14&&active.is_none()){
        connection=Some((ip,peer.pin.clone(),None));
        }else{ev.post("error","현재 연결할 수 없습니다. 목록을 새로고침하세요.".into())}
        None
        },
        Command::Text(op,sid,_) if op=="hang"=>{if active.as_ref().is_some_and(|(id,..)|id==sid){sessions.abort_all()}continue},
        Command::Text(_,sid,_)|Command::Data(sid,..)=>Some(sid)
        };
        if let Some(sid)=id{
        if let Some((_,sink,..))=active.as_ref().filter(|(id,..)|id==sid){let _=sink.send(cmd).await;}
        continue
        }
        }
        }
        if let Some((ip, fp, stream)) = connection {
            let mut session = ev.clone();
            session.id = crate::nonce();
            let (out, commands) = mpsc::channel(12);
            let (box_tx, box_rx) = mpsc::channel(crate::lanes::COUNT);
            active = Some((session.id.clone(), out, ip, box_tx));
            sessions.spawn(channel::run(
                card,
                ip,
                fp,
                stream,
                commands,
                box_rx,
                session,
                disk.clone(),
            ));
        }
        peers.retain(|_, p| p.seen.elapsed().as_secs() < 14);
        online.retain(|ip, t| t.elapsed().as_secs() < 14 && roster.entries.contains_key(ip));
        let keys = peers
            .keys()
            .chain(online.keys())
            .collect::<std::collections::BTreeSet<_>>();
        let rows = keys
            .into_iter()
            .map(|ip| {
                let (name, groups) = roster
                    .entries
                    .get(ip)
                    .cloned()
                    .unwrap_or_else(|| (format!("Sunken NAS {}", ip.octets()[3]), vec![]));
                let state = match peers.get(ip) {
                    None => "online",
                    Some(p) if p.busy => "busy",
                    _ => "ready",
                };
                json!({"ip":ip,"name":name,"groups":groups,"state":state})
            })
            .collect::<Vec<_>>();
        let next =
            json!({"ip":card.ip,"self":roster.name,"tree":roster.visible,"rows":rows}).to_string();
        if old != next {
            ev.post("list", next.clone());
            old = next
        }
    }
}
