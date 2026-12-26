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
type Stream = TlsStream<TcpStream>;
pub async fn accept(tcp: TcpStream, tls: TlsAcceptor) -> Result<Stream> {
    tcp.set_nodelay(true)?;
    let mut ssl = tls.accept(tcp).await?;
    let mut hello = [0; 6];
    ssl.read_exact(&mut hello).await?;
    ensure!(&hello == b"SW-RV1", "protocol");
    Ok(ssl.into())
}
async fn connect(card: Card, ip: Ip, pin: String) -> Result<Stream> {
    let tcp = TcpSocket::new_v4()?;
    card.restrict(&tcp, false)?;
    tcp.bind((card.ip, 0).into())?;
    let stream = tcp.connect((ip, PORT).into()).await?;
    stream.set_nodelay(true)?;
    let config = rustls::ClientConfig::builder_with_provider(provider())
        .with_safe_default_protocol_versions()?
        .dangerous()
        .with_custom_certificate_verifier(Arc::new(Pinned(pin)))
        .with_no_client_auth();
    let mut ssl = TlsConnector::from(Arc::new(config))
        .connect(ServerName::try_from("Sidewire")?, stream)
        .await?;
    ssl.write_all(b"SW-RV1").await?;
    ssl.flush().await?;
    Ok(ssl.into())
}
pub async fn run(
    card: Card,
    ip: Ip,
    pin: String,
    incoming: Option<Stream>,
    mut input: mpsc::Receiver<Command>,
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
    let token = pin + &hex::encode_upper(first) + &hex::encode_upper(second);
    let short = hex::encode_upper(Sha256::digest(token.as_bytes()));
    ev.post("connected", format!("{ip}|{}", &short[..8]));
    let (mut reader, mut writer) = tokio::io::split(s);
    let read = async {
        let mut buf = [0u8; 32768];
        let mut last = 0;
        let mut posted = std::time::Instant::now();
        loop {
            let mut head = [0; 3];
            timeout(Duration::from_secs(65), reader.read_exact(&mut head)).await??;
            let n = u16::from_be_bytes([head[1], head[2]]) as usize;
            if head == [0; 3] {
                continue;
            }
            ensure!(
                n > 0 && ((head[0] == 1 && n <= 32768) || (head[0] == 2 && n <= 8192)),
                "frame"
            );
            let data = &mut buf[..n];
            timeout(Duration::from_secs(60), reader.read_exact(data)).await??;
            if head[0] == 2 {
                ev.post("text", std::str::from_utf8(data)?.to_string());
            } else {
                let mut state = disk.lock().unwrap();
                if let Some(f) = state.as_mut().filter(|f| f.session == ev.id) {
                    let pos = f
                        .append(data)
                        .context("저장 공간과 파일 크기를 확인하세요.")?;
                    if pos.saturating_sub(last) >= 2 * 1024 * 1024
                        || posted.elapsed() >= Duration::from_millis(65)
                        || pos < last
                        || f.complete()
                    {
                        posted = std::time::Instant::now();
                        last = pos;
                        ev.post("progress", pos.to_string())
                    }
                }
            }
        }
        #[allow(unreachable_code)]
        Ok::<(), anyhow::Error>(())
    };
    let write = async {
        let mut frames = Vec::with_capacity(1050000);
        loop {
            frames.clear();
            match timeout(Duration::from_secs(10), input.recv()).await {
                Err(_) => frames.extend_from_slice(&[0, 0, 0]),
                Ok(Some(Command::Text(op, _, msg))) if op == "text" => {
                    ensure!(!msg.is_empty() && msg.len() <= 8192, "metadata");
                    frames.push(2);
                    frames.extend_from_slice(&(msg.len() as u16).to_be_bytes());
                    frames.extend_from_slice(msg.as_bytes())
                }
                Ok(Some(Command::Data(_, data))) => {
                    for part in data.chunks(32768) {
                        frames.push(1);
                        frames.extend_from_slice(&(part.len() as u16).to_be_bytes());
                        frames.extend_from_slice(part)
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
    tokio::select! {res=read=>res,res=write=>res}
}
