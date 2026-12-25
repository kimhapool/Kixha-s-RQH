use crate::{
    disk,
    roster::Card,
    vpn::{self, Command},
};
use std::{sync::Arc, time::Duration};
#[test]
#[ignore]
fn adapter() {
    let Some(c) = Card::detect() else {
        println!("No adapter");
        return;
    };
    let s = std::net::UdpSocket::bind(("0.0.0.0", 0)).unwrap();
    c.restrict(&s, true).unwrap();
    c.restrict(&s, false).unwrap();
    println!("Radmin interface selected, no packets sent");
}
#[tokio::test]
#[ignore]
async fn previous() {
    let client = std::env::var("CLIENT").is_ok();
    let c = Card {
        ip: [127, 0, 0, 1].into(),
        broadcast: [127, 0, 0, 3].into(),
        index: 0,
    };
    let (tx, rx) = tokio::sync::mpsc::channel(10);
    let (out, mut input) = tokio::sync::mpsc::unbounded_channel();
    let job = tokio::spawn(vpn::serve(
        c,
        rx,
        Arc::new(move |s| out.send(s).unwrap()),
        disk::Storage::default(),
    ));
    let mut dialed = false;
    tokio::time::timeout(Duration::from_secs(14), async {
        while let Some(msg) = input.recv().await {
            let sid = msg
                .split('\t')
                .nth(2)
                .unwrap()
                .split('|')
                .next()
                .unwrap()
                .to_owned();
            if client && !dialed && msg.contains("ready") {
                tx.send(Command::Text(
                    "dial".into(),
                    "".into(),
                    c.broadcast.to_string(),
                ))
                .await
                .unwrap();
                dialed = true
            }
            if msg.starts_with("request") {
                tx.send(Command::Text("yes".into(), sid.clone(), "".into()))
                    .await
                    .unwrap()
            }
            if msg.starts_with("connected") {
                tx.send(Command::Text("text".into(), sid, "hello".into()))
                    .await
                    .unwrap()
            }
            if msg.starts_with("ended") {
                panic!("{msg}")
            }
            if msg.starts_with("text") && msg.ends_with("|hello") {
                return;
            }
        }
        panic!("closed")
    })
    .await
    .unwrap();
    job.abort()
}
