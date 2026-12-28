use crate::lanes::{self, Extra, Incoming};
use crate::{
    disk::Storage,
    roster::Card,
    vpn::{Command, Events, PORT},
};
use anyhow::{Context, Result, bail, ensure};
use sha2::{Digest, Sha256};
use std::{net::Ipv4Addr as Ip, sync::Arc, time::Duration};
use tokio::{
    io::{AsyncReadExt, AsyncWriteExt},
    net::{TcpSocket, TcpStream},
    sync::mpsc,
    time::timeout,
};
use tokio_rustls::{
    TlsAcceptor, TlsConnector, TlsStream,
    rustls::{self, client::danger::*, crypto, pki_types::*},
};

fn provider() -> Arc<crypto::CryptoProvider> {
    Arc::new(crypto::aws_lc_rs::default_provider())
}
#[derive(Debug)]
struct Pinned(String);
impl ServerCertVerifier for Pinned {
    fn verify_server_cert(
        &self,
        end: &CertificateDer<'_>,
        _: &[CertificateDer<'_>],
        _: &ServerName<'_>,
        _: &[u8],
        _: UnixTime,
    ) -> Result<ServerCertVerified, rustls::Error> {
        if hex::encode_upper(Sha256::digest(end.as_ref())) != self.0 {
            return Err(rustls::Error::General("Radmin certificate changed".into()));
        }
        Ok(ServerCertVerified::assertion())
    }
    fn verify_tls12_signature(
        &self,
        message: &[u8],
        cert: &CertificateDer<'_>,
        dss: &rustls::DigitallySignedStruct,
    ) -> Result<HandshakeSignatureValid, rustls::Error> {
        crypto::verify_tls12_signature(
            message,
            cert,
            dss,
            &provider().signature_verification_algorithms,
        )
    }
    fn verify_tls13_signature(
        &self,
        message: &[u8],
        cert: &CertificateDer<'_>,
        dss: &rustls::DigitallySignedStruct,
    ) -> Result<HandshakeSignatureValid, rustls::Error> {
        crypto::verify_tls13_signature(
            message,
            cert,
            dss,
            &provider().signature_verification_algorithms,
        )
    }
    fn supported_verify_schemes(&self) -> Vec<rustls::SignatureScheme> {
        provider()
            .signature_verification_algorithms
            .supported_schemes()
    }
}
pub fn server() -> Result<(String, TlsAcceptor)> {
    let pair = rcgen::generate_simple_self_signed(vec!["Sidewire".into()])?;
    let cert = pair.cert.der().clone();
    let pin = hex::encode_upper(Sha256::digest(cert.as_ref()));
    let key = PrivatePkcs8KeyDer::from(pair.signing_key.serialize_der());
    let config = rustls::ServerConfig::builder_with_provider(provider())
        .with_safe_default_protocol_versions()?
        .with_no_client_auth()
        .with_single_cert(vec![cert], key.into())?;
    Ok((pin, TlsAcceptor::from(Arc::new(config))))
}
pub type Stream = TlsStream<TcpStream>;
fn tune(tcp: &TcpStream) -> Result<()> {
    tcp.set_nodelay(true)?;
    // Keep receive-window autotuning, give each outgoing socket room for a high RTT.
    use std::os::windows::io::AsRawSocket;
    use windows::Win32::Networking::WinSock::{SO_SNDBUF, SOCKET, SOL_SOCKET, setsockopt};
    unsafe {
        let _ = setsockopt(
            SOCKET(tcp.as_raw_socket() as usize),
            SOL_SOCKET,
            SO_SNDBUF,
            Some(&(2i32 * 1024 * 1024).to_ne_bytes()),
        );
    }
    Ok(())
}
pub async fn accept(tcp: TcpStream, tls: TlsAcceptor) -> Result<Incoming> {
    tune(&tcp)?;
    let mut ssl = tls.accept(tcp).await?;
    let mut hello = [0; 6];
    ssl.read_exact(&mut hello).await?;
    if &hello == b"SW-RV1" {
        return Ok(Incoming::Main(ssl.into()));
    }
    ensure!(&hello == b"SW-RV2", "protocol");
    let slot = ssl.read_u8().await? as usize;
    ensure!(slot < lanes::COUNT, "slot");
    let mut token = [0u8; 32];
    ssl.read_exact(&mut token).await?;
    Ok(Incoming::Side(Extra {
        slot,
        token,
        stream: ssl.into(),
    }))
}
async fn secure(card: Card, ip: Ip, pin: String) -> Result<Stream> {
    let tcp = TcpSocket::new_v4()?;
    card.restrict(&tcp, false)?;
    tcp.bind((card.ip, 0).into())?;
    let stream = tcp.connect((ip, PORT).into()).await?;
    tune(&stream)?;
    let config = rustls::ClientConfig::builder_with_provider(provider())
        .with_safe_default_protocol_versions()?
        .dangerous()
        .with_custom_certificate_verifier(Arc::new(Pinned(pin)))
        .with_no_client_auth();
    let ssl = TlsConnector::from(Arc::new(config))
        .connect(ServerName::try_from("Sidewire")?, stream)
        .await?;
    Ok(ssl.into())
}
pub async fn join_lane(
    card: Card,
    ip: Ip,
    pin: String,
    slot: usize,
    token: [u8; 32],
) -> Result<Extra> {
    #[cfg(feature = "qa")]
    if std::env::var_os("SIDEWIRE_QA_NOEXTRA").is_some() {
        bail!("QA blocked extra socket")
    }
    let mut stream = secure(card, ip, pin).await?;
    stream.write_all(b"SW-RV2").await?;
    stream.write_u8(slot as u8).await?;
    stream.write_all(&token).await?;
    stream.flush().await?;
    let mut ok = [0u8; 2];
    stream.read_exact(&mut ok).await?;
    ensure!(&ok == b"OK", "lane handshake");
    Ok(Extra {
        slot,
        token,
        stream,
    })
}
async fn connect(card: Card, ip: Ip, pin: String) -> Result<Stream> {
    let mut ssl = secure(card, ip, pin).await?;
    ssl.write_all(b"SW-RV1").await?;
    ssl.flush().await?;
    Ok(ssl)
}
pub async fn run(
    card: Card,
    ip: Ip,
    pin: String,
    incoming: Option<Stream>,
    mut input: mpsc::Receiver<Command>,
    mailbox: lanes::Mailbox,
    ev: Events,
    disk: Storage,
) -> Result<()> {
    let inbound = incoming.is_some();
    let mut s = if let Some(mut ssl) = incoming {
        ev.post("request", ip.to_string());
        let mut check = [0; 1];
        let allow = tokio::select! {
        cmd=timeout(Duration::from_secs(45),input.recv())=>matches!(cmd,Ok(Some(Command::Text(ref op,_,_)))if op=="yes"),
        _=ssl.read(&mut check)=>bail!("상대방이 요청을 취소했습니다.")
        };
        ssl.write_u8(allow as u8).await?;
        ssl.flush().await?;
        ensure!(allow, "연결 요청을 거절했습니다.");
        ssl
    } else {
        ev.post("calling", ip.to_string());
        let mut ssl = timeout(Duration::from_secs(12), connect(card, ip, pin.clone())).await??;
        let accepted = timeout(Duration::from_secs(55), ssl.read_u8()).await??;
        ensure!(accepted == 1, "상대방이 거절했거나 사용 중입니다.");
        ssl
    };
    let mine = crate::random();
    let mut other = [0; 16];
    timeout(Duration::from_secs(10), async {
        s.write_all(&mine).await?;
        s.flush().await?;
        s.read_exact(&mut other).await
    })
    .await??;
    let (first, second) = if inbound {
        (mine, other)
    } else {
        (other, mine)
    };
    let token = pin.clone() + &hex::encode_upper(first) + &hex::encode_upper(second);
    let short = hex::encode_upper(Sha256::digest(token.as_bytes()));
    // Both nonces were exchanged only inside the accepted primary TLS session.
    let mut secret = [0u8; 32];
    secret[..16].copy_from_slice(&first);
    secret[16..].copy_from_slice(&second);
    let caps = serde_json::json!({"cmd":"lanes","id":hex::encode(first)}).to_string();
    let parallel = true;
    #[cfg(feature = "qa")]
    let parallel = parallel && std::env::var_os("SIDEWIRE_QA_SINGLE").is_none();
    if inbound && parallel {
        s.write_u8(2).await?;
        s.write_u16(caps.len() as u16).await?;
        s.write_all(caps.as_bytes()).await?;
        s.flush().await?;
    }
    // Each endpoint advertises decoding support before any data. Legacy
    // peers ignore unknown JSON messages and continue to receive raw frames.
    let codec_msg = serde_json::json!({"cmd":"lz4-1","id":hex::encode(second)}).to_string();
    timeout(Duration::from_secs(10), async {
        s.write_u8(2).await?;
        s.write_u16(codec_msg.len() as u16).await?;
        s.write_all(codec_msg.as_bytes()).await?;
        s.flush().await
    })
    .await??;
    use std::sync::atomic::{AtomicBool, Ordering};
    let packed = AtomicBool::new(false);
    let (pool, mut outgoing, mut incoming) = lanes::new();
    let (enable, enabled) = tokio::sync::oneshot::channel();
    let mut enable = Some(enable);
    let route = lanes::Route {
        card,
        ip,
        pin,
        server: inbound,
        token: secret,
        ev: ev.clone(),
    };
    ev.post("connected", format!("{ip}|{}", &short[..8]));
    let (mut reader, mut writer) = tokio::io::split(s);
    let read = async {
        let mut buf = [0u8; 32768];
        let mut scratch = Vec::new();
        let mut pending = None::<u64>;
        let mut last = 0;
        let mut posted = std::time::Instant::now();
        loop {
            let mut head = [0; 3];
            {
                // Do not cancel a partial header read when its progress timer fires.
                // A tiny or highly compressed send window may stop before the byte
                // threshold. Flush pending progress even without another frame.
                let header = timeout(Duration::from_secs(65), reader.read_exact(&mut head));
                tokio::pin!(header);
                if let Some(pos) = pending {
                    let wait = Duration::from_millis(35).saturating_sub(posted.elapsed());
                    tokio::select! {
                        biased;
                        result=&mut header=>{result??;},
                        _=tokio::time::sleep(wait)=>{
                            pending=None;
                            posted=std::time::Instant::now();
                            last=pos;
                            ev.post("progress",pos.to_string());
                            header.await??;
                        }
                    }
                } else {
                    header.await??;
                }
            }
            let n = u16::from_be_bytes([head[1], head[2]]) as usize;
            if head == [0; 3] {
                continue;
            }
            let stripe;
            let data: &[u8] = if matches!(head[0], 3 | 5) {
                stripe = incoming.block(n).await?;
                &stripe
            } else {
                ensure!(
                    n > 0
                        && ((matches!(head[0], 1 | 4) && n <= 32768)
                            || (head[0] == 2 && n <= 8192)),
                    "frame"
                );
                timeout(Duration::from_secs(60), reader.read_exact(&mut buf[..n])).await??;
                if head[0] == 2 {
                    let msg = std::str::from_utf8(&buf[..n])?;
                    if msg == codec_msg {
                        packed.store(true, Ordering::Relaxed);
                        ev.post("adaptive", "1".into());
                        continue;
                    }
                    if !inbound && msg == caps {
                        if parallel && let Some(start) = enable.take() {
                            let _ = start.send(());
                        }
                    } else {
                        ev.post("text", msg.to_owned())
                    }
                    continue;
                }
                &buf[..n]
            };
            {
                let data = if matches!(head[0], 4 | 5) {
                    ensure!(packed.load(Ordering::Relaxed), "codec not negotiated");
                    crate::codec::unpack(data, &mut scratch)?
                } else {
                    data
                };
                let mut state = disk.lock().unwrap();
                if let Some(f) = state.as_mut().filter(|f| f.session == ev.id) {
                    let pos = f
                        .append(data)
                        .context("저장 공간과 파일 크기를 확인하세요.")?;
                    if pos.saturating_sub(last) >= 2 * 1024 * 1024
                        || posted.elapsed() >= Duration::from_millis(35)
                        || pos < last
                        || f.complete()
                    {
                        posted = std::time::Instant::now();
                        last = pos;
                        pending = None;
                        ev.post("progress", pos.to_string())
                    } else {
                        pending = Some(pos);
                    }
                }
            }
        }
        #[allow(unreachable_code)]
        Ok::<(), anyhow::Error>(())
    };
    let write = async {
        #[cfg(feature = "qa")]
        let (mut omit_end, mut omit_done) = (
            std::env::var_os("SIDEWIRE_QA_LOSS").is_some(),
            std::env::var_os("SIDEWIRE_QA_LOSS").is_some(),
        );
        #[cfg(feature = "qa")]
        let mut omit_seal = omit_end;
        #[cfg(feature = "qa")]
        if std::env::var_os("SIDEWIRE_QA_SEALONLY").is_some() {
            omit_end = true
        }
        let mut encoder = crate::codec::Encoder::default();
        let mut raw = 0u64;
        let mut wire = 0u64;
        let mut frames = Vec::with_capacity(1050000);
        loop {
            frames.clear();
            match timeout(Duration::from_secs(10), input.recv()).await {
                Err(_) => frames.extend_from_slice(&[0, 0, 0]),
                Ok(Some(Command::Text(op, _, msg))) if op == "text" => {
                    #[cfg(feature = "qa")]
                    {
                        if omit_seal && msg.contains(r#""cmd":"seal""#) {
                            omit_seal = false;
                            ev.post("test", "omit seal".into());
                            continue;
                        }
                        if omit_end && msg.contains(r#""cmd":"end""#) {
                            omit_end = false;
                            ev.post("test", "omit end".into());
                            continue;
                        }
                        if omit_done && msg.contains(r#""cmd":"done""#) {
                            omit_done = false;
                            ev.post("test", "omit done".into());
                            continue;
                        }
                    }
                    if msg.contains(r#""cmd":"offer""#) {
                        encoder = crate::codec::Encoder::default();
                        raw = 0;
                        wire = 0;
                    }
                    if raw > 0 && msg.contains(r#""cmd":"end""#) {
                        ev.post("packed", format!("{raw},{wire}"));
                        raw = 0;
                        wire = 0;
                    }
                    ensure!(!msg.is_empty() && msg.len() <= 8192, "metadata");
                    frames.push(2);
                    frames.extend_from_slice(&(msg.len() as u16).to_be_bytes());
                    frames.extend_from_slice(msg.as_bytes())
                }
                Ok(Some(Command::Data(_, data, piece))) => {
                    let parallel = outgoing.active();
                    let step = if parallel { piece } else { 32768 };
                    let can_pack = packed.load(Ordering::Relaxed);
                    for part in data.chunks(step) {
                        let zipped = if can_pack { encoder.pack(part) } else { None };
                        let body = zipped.unwrap_or(part);
                        raw += part.len() as u64;
                        wire += body.len() as u64;
                        if parallel {
                            let mut descriptor = outgoing.queue(body).await?;
                            if zipped.is_some() {
                                descriptor[0] = 5;
                            }
                            // Flush in small batches. Never wait for more lane credits
                            // while holding the descriptors needed by the receiver.
                            frames.extend_from_slice(&descriptor);
                            if frames.len() >= 12 || body.len() >= 131072 || piece <= 32768 {
                                timeout(Duration::from_secs(30), async {
                                    writer.write_all(&frames).await?;
                                    writer.flush().await
                                })
                                .await??;
                                frames.clear();
                            }
                        } else {
                            frames.push(if zipped.is_some() { 4 } else { 1 });
                            frames.extend_from_slice(&(body.len() as u16).to_be_bytes());
                            frames.extend_from_slice(body)
                        }
                    }
                    if frames.is_empty() {
                        continue;
                    }
                    #[cfg(feature = "qa")]
                    if !parallel {
                        lanes::model_link(frames.len()).await;
                    }
                }
                Ok(None) => bail!("연결 종료"),
                _ => continue,
            }
            timeout(Duration::from_secs(30), async {
                writer.write_all(&frames).await?;
                writer.flush().await
            })
            .await??;
        }
        #[allow(unreachable_code)]
        Ok::<(), anyhow::Error>(())
    };
    tokio::select! {res=read=>res,res=write=>res,res=pool.run(route,mailbox,enabled)=>res}
}
