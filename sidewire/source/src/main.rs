#![windows_subsystem = "windows"]
mod channel;
mod desktop;
mod disk;
mod roster;
mod shared;
mod source;
mod update;
mod vpn;
use anyhow::{Result, ensure};
use std::{
    path::PathBuf,
    sync::{Arc, Mutex},
    time::{Duration, Instant},
};
use tao::{
    dpi::LogicalSize,
    event::{Event as AppEvent, WindowEvent},
    event_loop::{ControlFlow, EventLoopBuilder},
    platform::windows::{IconExtWindows, WindowExtWindows},
    window::{Icon, WindowBuilder},
};
use tokio::sync::mpsc;
use vpn::Command;
use windows::Win32::{Foundation::HWND, System::Com::*, UI::WindowsAndMessaging::*};
use wry::{WebContext, WebViewBuilder, WebViewBuilderExtWindows, http::Response};
type Proxy = tao::event_loop::EventLoopProxy<Event>;
type Port = Arc<Mutex<Option<mpsc::Sender<Command>>>>;
#[derive(Debug)]
enum Event {
    Menu(i32),
    Ipc(String),
    Message(String),
    Check(bool),
    Update(Result<Option<update::Package>>),
}
fn random() -> [u8; 16] {
    use ring::rand::{SecureRandom, SystemRandom};
    let mut a = [0; 16];
    SystemRandom::new().fill(&mut a).expect("random");
    a
}
fn nonce() -> String {
    hex::encode(random())
}
const BROWSER_ARGS: &str = "--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows --disable-features=msEdgeSidebarV2";
const EXIT_CONFIRMATION: &str = "if(!window.sidewirePending?.()||confirm('진행 중인 전송을 취소하고 종료할까요?'))window.ipc.postMessage('quit')";
fn main() {
    if let Err(e) = app() {
        #[cfg(feature = "qa")]
        if let Some(p) = qa_dir() {
            let _ = std::fs::write(p.join("fatal.log"), format!("{e:?}"));
            return;
        }
        unsafe {
            let _ = MessageBoxW(
                None,
                &windows::core::HSTRING::from(format!("Sidewire를 시작할 수 없습니다.\n{e}")),
                windows::core::w!("Sidewire"),
                MB_ICONERROR,
            );
        }
    }
}
fn qa_dir() -> Option<PathBuf> {
    #[cfg(feature = "qa")]
    return std::env::var_os("SIDEWIRE_QA_ROOT").map(PathBuf::from);
    #[cfg(not(feature = "qa"))]
    None
}
fn card() -> Option<roster::Card> {
    #[cfg(feature = "qa")]
    if qa_dir().is_some() {
        let (ip, dest) = if std::env::var("SIDEWIRE_QA_ROLE").unwrap_or_default() == "a" {
            (1, 3)
        } else {
            (3, 1)
        };
        return Some(roster::Card {
            ip: [127, 0, 0, ip].into(),
            broadcast: [127, 0, 0, dest].into(),
            index: 0,
        });
    }
    roster::Card::detect()
}
fn reply(w: &wry::WebView, s: &str) {
    let _ = w.evaluate_script(&format!(
        "window.sidewireMessage?.({})",
        serde_json::to_string(s).unwrap()
    ));
}
async fn request(
    path: String,
    body: Vec<u8>,
    store: disk::Storage,
    folder: PathBuf,
    port: Port,
    source: source::Reader,
) -> Result<String> {
    let (op, key) = path
        .trim_start_matches('/')
        .split_once('/')
        .ok_or_else(|| anyhow::anyhow!("operation"))?;
    ensure!(body.len() <= 1024 * 1024, "size");
    if op == "choose" {
        let id = key.to_owned();
        return tokio::task::spawn_blocking(move || source::choose(source, id)).await?;
    }
    if op == "release" {
        source::close(&source, key);
        return Ok(String::new());
    }
    if op == "stream" {
        let meta: serde_json::Value = serde_json::from_slice(&body)?;
        let sid = meta["session"]
            .as_str()
            .ok_or_else(|| anyhow::anyhow!("session"))?;
        let pos = meta["pos"]
            .as_u64()
            .ok_or_else(|| anyhow::anyhow!("position"))?;
        let skip = meta["skip"].as_u64().unwrap_or(0);
        let id = key.to_owned();
        let (bytes, digest) = tokio::task::spawn_blocking(move || {
            source::block(&source, &id, pos, if pos < skip { skip } else { u64::MAX })
        })
        .await??;
        if pos >= skip && !bytes.is_empty() {
            let tx = port
                .lock()
                .unwrap()
                .clone()
                .ok_or_else(|| anyhow::anyhow!("offline"))?;
            tx.send(Command::Data(sid.into(), bytes))
                .await
                .map_err(|_| anyhow::anyhow!("offline"))?;
        }
        return Ok(digest);
    }
    if op == "send" {
        let tx = port
            .lock()
            .unwrap()
            .clone()
            .ok_or_else(|| anyhow::anyhow!("offline"))?;
        tx.send(Command::Data(key.into(), body))
            .await
            .map_err(|_| anyhow::anyhow!("offline"))?;
        Ok(String::new())
    } else {
        let (op, key) = (op.to_owned(), key.to_owned());
        tokio::task::spawn_blocking(move || disk::operate(&store, &folder, &op, &key, &body))
            .await?
    }
}
fn app() -> Result<()> {
    unsafe {
        let _ = CoInitializeEx(None, COINIT_APARTMENTTHREADED);
        let _ = windows::Win32::UI::Shell::SetCurrentProcessExplicitAppUserModelID(
            windows::core::w!("Kixha.Sidewire.P2P"),
        );
    }
    let event_loop = EventLoopBuilder::<Event>::with_user_event().build();
    let proxy = event_loop.create_proxy();
    let qa = qa_dir().is_some();
    let background = qa || std::env::args().any(|s| s == "--background");
    if !qa && !desktop::single(proxy.clone())? {
        return Ok(());
    }
    let mut prefs = desktop::Prefs::new(qa_dir())?;
    let runtime = tokio::runtime::Builder::new_multi_thread()
        .worker_threads(4)
        .enable_all()
        .build()?;
    let window = WindowBuilder::new()
        .with_title("Sidewire")
        .with_inner_size(LogicalSize::new(1040., 706.))
        .with_min_inner_size(LogicalSize::new(380., 480.))
        .with_visible(false)
        .with_window_icon(Icon::from_resource(1, None).ok())
        .build(&event_loop)?;
    let hwnd = HWND(window.hwnd() as _);
    let tray = !qa && desktop::attach(hwnd, proxy.clone()).is_ok();
    let mut context = WebContext::new(Some(prefs.root.join("PulseWebView")));
    let ipc = proxy.clone();
    let rt = runtime.handle().clone();
    let reader = source::Reader::default();
    let store = disk::Storage::default();
    let disk = store.clone();
    let folder = prefs.folder.clone();
    let port = Port::default();
    let handle = port.clone();
    let builder = WebViewBuilder::new_with_web_context(&mut context)
        .with_https_scheme(true)
        .with_devtools(false)
        .with_browser_accelerator_keys(false)
        .with_additional_browser_args(BROWSER_ARGS)
        .with_navigation_handler(|url| {
            matches!(
                url.as_str(),
                "https://sw.localhost/" | "sw://localhost/" | "about:blank"
            )
        })
        .with_new_window_req_handler(|_, _| wry::NewWindowResponse::Deny)
        .with_download_started_handler(|_, _| false)
        .with_ipc_handler(move |r| {
            if r.body().len() < 16384 {
                let _ = ipc.send_event(Event::Ipc(r.into_body()));
            }
        })
        .with_asynchronous_custom_protocol("sw".into(), move |_, req, res| {
            let path = req.uri().path().to_owned();
            let response = Response::builder()
                .header("Cache-Control", "no-store")
                .header("X-Content-Type-Options", "nosniff");
            if req.method() == "GET" && path == "/" {
                res.respond(
                    response
                        .header("Content-Type", "text/html; charset=utf-8")
                        .body(&include_bytes!("../../outputs/Sidewire.html")[..])
                        .unwrap(),
                );
                return;
            }
            if req.method() != "POST"
                || req
                    .headers()
                    .get("X-Sidewire")
                    .and_then(|s| s.to_str().ok())
                    != Some("1")
            {
                res.respond(response.status(403).body(Vec::<u8>::new()).unwrap());
                return;
            }
            let source = reader.clone();
            let storage = disk.clone();
            let dest = folder.clone();
            let tx = handle.clone();
            rt.spawn(async move {
                let (code, text) =
                    match request(path, req.into_body(), storage, dest, tx, source).await {
                        Ok(v) => (200, v),
                        Err(e) => (400, e.to_string()),
                    };
                res.respond(
                    response
                        .status(code)
                        .header("Content-Type", "text/plain; charset=utf-8")
                        .body(text.into_bytes())
                        .unwrap(),
                );
            });
        });
    #[cfg(feature = "qa")]
    let builder = if qa {
        builder.with_initialization_script(&format!(
            "window.testRTC={};window.role='{}';\n{}",
            std::env::var_os("SIDEWIRE_QA_RTC").is_some(),
            if std::env::var("SIDEWIRE_QA_ROLE").unwrap_or_default() == "a" {
                "a"
            } else {
                "b"
            },
            include_str!("../tests/native.js")
        ))
    } else {
        builder
    };
    let web = builder.with_url("sw://localhost/").build(&window)?;
    if !background || (!tray && !qa) {
        window.set_visible(true)
    }
    let mut hidden = background && (tray || qa);
    let mut shared = None;
    let mut hint = false;
    let mut running = None::<tokio::task::JoinHandle<()>>;
    let mut updating = false;
    let mut pending: Option<update::Package> = None;
    let mut next = Instant::now() + Duration::from_secs(12);
    let mut manual = false;
    let mut quit = false;
    let mut loaded = false;
    let on_event = move |event: AppEvent<'_, Event>,
                         _: &tao::event_loop::EventLoopWindowTarget<Event>,
                         flow: &mut ControlFlow| {
        *flow = ControlFlow::Wait;
        let dispatch = |event| {
            let _ = proxy.send_event(event);
        };
        let open = || {
            window.set_visible(true);
            window.set_minimized(false);
            window.set_focus();
        };
        let inform = |body: &str| {
            reply(&web, &format!("update\t{body}"));
            if manual && tray {
                desktop::notice(hwnd, "info", body)
            }
        };
        match event {
            AppEvent::WindowEvent {
                event: WindowEvent::CloseRequested,
                ..
            } => {
                if tray {
                    window.set_visible(false);
                    hidden = true;
                    if !hint {
                        desktop::notice(
                            hwnd,
                            "info",
                            "트레이에서 계속 실행합니다. 아이콘을 우클릭하면 종료할 수 있습니다.",
                        );
                        hint = true
                    }
                } else {
                    dispatch(Event::Menu(5))
                }
            }
            AppEvent::WindowEvent {
                event: WindowEvent::Resized(_),
                ..
            } if tray && window.is_minimized() => {
                hidden = true;
                window.set_visible(false)
            }
            AppEvent::UserEvent(e) => match e {
                Event::Menu(id) => match id {
                    1 | 3 => {
                        open();
                        hidden = false;
                        if id == 3 {
                            let _ = web.evaluate_script("window.openPrefs?.()");
                        }
                    }
                    2 => {
                        let _ = prefs.set("folder", true);
                    }
                    4 => dispatch(Event::Check(true)),
                    5 => {
                        open();
                        hidden = false;
                        let _ = web.evaluate_script(EXIT_CONFIRMATION);
                    }
                    _ => {}
                },
                Event::Message(s) => reply(&web, &s),
                Event::Ipc(s) => {
                    let mut parts = s.splitn(3, '\t');
                    let cmd = parts.next().unwrap_or("");
                    let id = parts.next().unwrap_or("");
                    let v = parts.next().unwrap_or("");
                    match cmd {
                        "ready" => {
                            shared = shared::setup(&web).ok();
                            loaded = true;
                            reply(&web, &prefs.info(true));
                            if tray && std::env::args().any(|s| s == "--updated") {
                                desktop::notice(hwnd, "info", "Sidewire 1.4.0 업데이트 완료")
                            }
                        }
                        "chunks" => {
                            let n = v.parse().unwrap_or(0);
                            if let Some(data) =
                                shared.as_ref().and_then(|b| shared::read(b, n).ok())
                            {
                                let output = proxy.clone();
                                let dst = store.clone();
                                let dest = prefs.folder.clone();
                                let key = id.to_owned();
                                runtime.spawn_blocking(move || {
                                    let ok =
                                        disk::operate(&dst, &dest, "chunk", &key, &data).is_ok();
                                    let _ = output
                                        .send_event(Event::Message(format!("write\t{key}\t{ok}")));
                                });
                            } else {
                                reply(&web, &format!("write\t{id}\tfalse"))
                            }
                        }
                        "pref" => {
                            prefs.error = if prefs.set(id, v == "1").is_err() {
                                "설정을 저장하지 못했습니다.".into()
                            } else {
                                String::new()
                            };
                            reply(&web, &prefs.info(false));
                            if id == "updates" {
                                if v == "1" {
                                    next = Instant::now()
                                } else if !manual {
                                    pending = None;
                                }
                            }
                        }
                        "notice" if tray => desktop::notice(hwnd, id, v),
                        "notice" => {}
                        "quit" => quit = true,
                        "check" => dispatch(Event::Check(true)),
                        "install" => {
                            if id == "yes" {
                                if let Some(pkg) = pending
                                    .take()
                                    .filter(|_| manual || !prefs.has("updates.disabled"))
                                {
                                    if update::install(&pkg, &prefs.root, hidden).is_ok() {
                                        quit = true
                                    } else {
                                        inform("설치 실패 · 잠시 후 다시 확인합니다.");
                                        next = Instant::now() + Duration::from_secs(900)
                                    }
                                }
                                if !quit {
                                    let _ = web.evaluate_script("window.sidewireReleaseUpdate()");
                                }
                            } else {
                                inform("연결과 전송이 끝나면 업데이트합니다.");
                                manual = false;
                                next = Instant::now() + Duration::from_secs(15)
                            }
                        }
                        "start" | "stop" => {
                            if let Some(task) = running.take() {
                                task.abort()
                            }
                            *port.lock().unwrap() = None;
                            if cmd == "start" {
                                if let Some(card) = card() {
                                    let (tx, rx) = mpsc::channel(36);
                                    *port.lock().unwrap() = Some(tx);
                                    let cb = proxy.clone();
                                    let storage = store.clone();
                                    let out: vpn::Output = Arc::new(move |s| {
                                        let _ = cb.send_event(Event::Message(s));
                                    });
                                    running = Some(runtime.spawn(async move {
                                        if let Err(e) =
                                            vpn::serve(card, rx, out.clone(), storage).await
                                        {
                                            out(format!(
                                                "fault\t{}\t라드민 연결 실패 · {e}",
                                                nonce()
                                            ))
                                        }
                                    }));
                                } else {
                                    reply(
                                        &web,
                                        &format!(
                                            "fault\t{}\tRadmin VPN을 켜고 네트워크에 연결하세요.",
                                            nonce()
                                        ),
                                    )
                                }
                            }
                        }
                        #[cfg(feature = "qa")]
                        "exchange" if qa => {
                            let parent = prefs.root.parent().unwrap();
                            let host = prefs.root.ends_with("a");
                            let own = parent.join(if host { "offer" } else { "answer" });
                            let remote = parent.join(if host { "answer" } else { "offer" });
                            if !v.is_empty() {
                                let _ = std::fs::write(own, v);
                            }
                            if let Ok(code) = std::fs::read_to_string(remote) {
                                let _ = web.evaluate_script(&format!(
                                    "window.remote={}",
                                    serde_json::to_string(&code).unwrap()
                                ));
                            }
                        }
                        #[cfg(feature = "qa")]
                        "qa" if qa => {
                            use std::io::Write;
                            if let Ok(mut f) = std::fs::OpenOptions::new()
                                .create(true)
                                .append(true)
                                .open(prefs.root.join("run.log"))
                            {
                                let _ = writeln!(f, "{id} {v}");
                            }
                        }
                        "text" | "yes" | "no" | "hang" | "dial" | "refresh" | "add" => {
                            if let Some(tx) = port.lock().unwrap().as_ref() {
                                if tx
                                    .try_send(Command::Text(cmd.into(), id.into(), v.into()))
                                    .is_err()
                                {
                                    reply(&web, "error\t\t전송 대기열이 가득 찼습니다.")
                                }
                            }
                        }
                        _ => {}
                    }
                }
                Event::Check(now) => {
                    if !updating {
                        manual = manual || now;
                        if pending.is_some() {
                            next = Instant::now() + Duration::from_secs(60);
                            let _=web.evaluate_script("window.ipc.postMessage('install\\t'+(window.sidewirePrepareUpdate()?'yes':'wait'))");
                        } else {
                            updating = true;
                            reply(&web, "update\t업데이트 확인 중…");
                            let p = proxy.clone();
                            runtime.spawn_blocking(move || {
                                let _ = p.send_event(Event::Update(update::check()));
                            });
                        }
                    }
                }
                Event::Update(result) => {
                    updating = false;
                    next = Instant::now() + Duration::from_secs(14400);
                    match result {
                        Ok(Some(pkg))
                            if update::installed()
                                && (manual || !prefs.has("updates.disabled")) =>
                        {
                            inform(&format!("{} 설치 준비 완료", pkg.ver));
                            pending = Some(pkg);
                            dispatch(Event::Check(false))
                        }
                        Ok(Some(_)) => {
                            inform("새 버전이 있습니다. 설치형 앱에서 자동 업데이트됩니다.")
                        }
                        Ok(None) => inform("최신 버전입니다."),
                        Err(_) => {
                            next = Instant::now() + Duration::from_secs(900);
                            inform("확인 실패 · 인터넷 연결을 확인하세요.")
                        }
                    }
                    if pending.is_none() {
                        manual = false
                    }
                }
            },
            AppEvent::LoopDestroyed => {
                if tray {
                    desktop::remove(hwnd)
                }
            }
            _ => {}
        }
        if quit {
            if let Some(t) = running.take() {
                t.abort()
            }
            store.lock().unwrap().take();
            *flow = ControlFlow::Exit;
        } else if loaded
            && !qa
            && !updating
            && update::installed()
            && (!prefs.has("updates.disabled") || pending.is_some())
        {
            if Instant::now() >= next {
                next = Instant::now() + Duration::from_secs(30);
                dispatch(Event::Check(false))
            }
            *flow = ControlFlow::WaitUntil(next)
        }
    };
    event_loop.run(on_event);
}

#[cfg(all(test, feature = "qa"))]
mod compatibility;
