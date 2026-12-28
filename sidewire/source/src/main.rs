#![windows_subsystem = "windows"]
mod channel;
mod codec;
mod desktop;
mod disk;
mod lanes;
mod roster;
mod source;
mod update;
mod vpn;
use anyhow::{Context, Result, ensure};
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
use windows::Win32::{Foundation::HWND, System::Ole::OleInitialize, UI::WindowsAndMessaging::*};
use wry::{WebContext, WebViewBuilder, WebViewBuilderExtWindows, http::Response};
type Proxy = tao::event_loop::EventLoopProxy<Event>;
type Port = Arc<Mutex<Option<mpsc::Sender<Command>>>>;
#[derive(Debug)]
enum Event {
    Menu(i32),
    Ipc(String),
    DropFiles(Vec<PathBuf>),
    Message(String),
    Check(bool),
    Update(Result<Option<update::Package>>),
    Installer(Result<()>),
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
    if std::env::args_os()
        .nth(1)
        .is_some_and(|s| s == "--apply-update")
    {
        if let Err(e) = update::worker() {
            if let Some(root) = directories::BaseDirs::new() {
                let _ = std::fs::write(
                    root.data_local_dir()
                        .join("Sidewire/Updates/last-error.txt"),
                    format!("{e:#}"),
                );
            }
        }
        return;
    }
    if let Err(e) = app() {
        #[cfg(feature = "qa")]
        if let Some(p) = qa_dir() {
            let _ = std::fs::write(p.join("fatal.log"), format!("{e:?}"));
            return;
        }
        unsafe {
            let _ = MessageBoxW(
                None,
                &windows::core::HSTRING::from(format!("Sunken NAS를 시작할 수 없습니다.\n{e}")),
                windows::core::w!("Sunken NAS"),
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
    dropped: Arc<Mutex<Option<(String, PathBuf)>>>,
) -> Result<String> {
    let (op, key) = path
        .trim_start_matches('/')
        .split_once('/')
        .ok_or_else(|| anyhow::anyhow!("operation"))?;
    ensure!(body.len() <= 1024 * 1024, "size");
    if op == "dropped" {
        let id = key.to_owned();
        let (_, file) = dropped
            .lock()
            .unwrap()
            .take_if(|(token, _)| token == key)
            .context("expired drop")?;
        return tokio::task::spawn_blocking(move || source::open(source, id, file)).await?;
    }
    if op == "choose" {
        let id = key.to_owned();
        return tokio::task::spawn_blocking(move || source::choose(source, id)).await?;
    }
    if op == "release" {
        source::close(&source, key);
        return Ok(String::new());
    }
    if op == "resume" {
        let offset = std::str::from_utf8(&body)?.parse::<u64>()?;
        let key = key.to_owned();
        return tokio::task::spawn_blocking(move || source::resume(&source, &key, offset)).await?;
    }
    if op == "stream" {
        let meta: serde_json::Value = serde_json::from_slice(&body)?;
        let sid = meta["session"]
            .as_str()
            .ok_or_else(|| anyhow::anyhow!("session"))?;
        let pos = meta["pos"]
            .as_u64()
            .ok_or_else(|| anyhow::anyhow!("position"))?;
        let transfer = meta["id"].as_str().context("transfer")?.to_owned();
        ensure!(
            transfer.len() == 32 && transfer.bytes().all(|c| c.is_ascii_hexdigit()),
            "id"
        );
        let piece = meta["piece"].as_u64().unwrap_or(32768);
        ensure!(
            (16384..=lanes::PIECE as u64).contains(&piece) && piece.is_power_of_two(),
            "piece"
        );
        let skip = meta["skip"].as_u64().unwrap_or(0);
        let id = key.to_owned();
        let end = meta["end"].as_u64().context("end")?;
        ensure!(
            end >= pos && end - pos <= 8 * 1024 * 1024 && (pos >= skip || end <= skip),
            "range"
        );
        let tx = port.lock().unwrap().clone().context("offline")?;
        let sid = sid.to_owned();
        return tokio::task::spawn_blocking(move || {
            let mut cursor = pos;
            loop {
                let (bytes, digest) = source::block(&source, &id, cursor, end)?;
                ensure!(!bytes.is_empty() || end == cursor, "short file");
                let send = cursor >= skip && !bytes.is_empty();
                cursor += bytes.len() as u64;
                if !digest.is_empty() {
                    // The receiver can finalize even if the control path closes
                    // immediately after the last byte. 1.5 ignores this hint.
                    let seal = serde_json::json!({"cmd":"seal","id":transfer,"hash":digest});
                    tx.blocking_send(Command::Text("text".into(), sid.clone(), seal.to_string()))
                        .map_err(|_| anyhow::anyhow!("offline"))?;
                }
                if send {
                    tx.blocking_send(Command::Data(sid.clone(), bytes, piece as usize))
                        .map_err(|_| anyhow::anyhow!("offline"))?;
                }
                if cursor == end {
                    if !digest.is_empty() {
                        // Enqueue the terminal record on the same FIFO as the final bytes.
                        let end = serde_json::json!({"cmd":"end","id":transfer,"hash":digest});
                        tx.blocking_send(Command::Text("text".into(), sid, end.to_string()))
                            .map_err(|_| anyhow::anyhow!("offline"))?;
                    }
                    return Ok(digest);
                }
            }
        })
        .await?;
    }
    {
        let (op, key) = (op.to_owned(), key.to_owned());
        tokio::task::spawn_blocking(move || disk::operate(&store, &folder, &op, &key, &body))
            .await?
    }
}
fn app() -> Result<()> {
    unsafe {
        OleInitialize(None)?;
        let _ = windows::Win32::UI::Shell::SetCurrentProcessExplicitAppUserModelID(
            windows::core::w!("Kixha.Sidewire"),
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
        .with_title("Sunken NAS")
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
    let dropped = Arc::new(Mutex::new(None));
    let pending_drop = dropped.clone();
    let drag = proxy.clone();
    let store = disk::Storage::default();
    let disk = store.clone();
    let folder = prefs.folder.clone();
    let port = Port::default();
    let handle = port.clone();
    let builder =
        WebViewBuilder::new_with_web_context(&mut context)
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
            .with_drag_drop_handler(move |e| {
                use wry::DragDropEvent::*;
                let event = match e {
                    Enter { .. } => Event::Message("drag\tenter".into()),
                    Drop { paths, .. } => Event::DropFiles(paths),
                    Leave => Event::Message("drag\tleave".into()),
                    _ => return true,
                };
                let _ = drag.send_event(event);
                true
            })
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
                            .body(&include_bytes!("../../outputs/embedded-ui.html")[..])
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
                let drop_slot = pending_drop.clone();
                let storage = disk.clone();
                let dest = folder.clone();
                let tx = handle.clone();
                rt.spawn(async move {
                    let (code, text) =
                        match request(path, req.into_body(), storage, dest, tx, source, drop_slot)
                            .await
                        {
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
            "window.testDelay={};window.testRate={};window.testShort={};window.testBytes={};window.role='{}';\n{}",
            std::env::var_os("SIDEWIRE_QA_DELAY").is_some(),
            std::env::var_os("SIDEWIRE_QA_RATE").is_some(),
            std::env::var_os("SIDEWIRE_QA_SHORT").is_some(),
            serde_json::json!(
                std::env::var("SIDEWIRE_QA_BYTES")
                    .unwrap_or_default()
                    .split(',')
                    .filter_map(|n| n.parse::<u64>().ok())
                    .collect::<Vec<_>>()
            ),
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
    let mut hint = false;
    let mut running = None::<tokio::task::JoinHandle<()>>;
    let mut control = None::<mpsc::UnboundedSender<Command>>;
    let mut updating = false;
    let mut pending: Option<update::Package> = None;
    let failed = std::env::args_os().any(|s| s == "--update-failed");
    let mut next = Instant::now() + Duration::from_secs(if failed { 900 } else { 12 });
    if !qa {
        update::cleanup();
    }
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
                Event::DropFiles(mut paths) => {
                    // Only Windows supplies the file path. JS gets a single-use handle.
                    if paths.len() == 1 {
                        let key = nonce();
                        *dropped.lock().unwrap() = Some((key.clone(), paths.pop().unwrap()));
                        reply(&web, &format!("drag\t{key}"));
                    } else {
                        reply(&web, "drag\tinvalid")
                    }
                }
                Event::Message(s) => reply(&web, &s),
                Event::Ipc(s) => {
                    let mut parts = s.splitn(3, '\t');
                    let cmd = parts.next().unwrap_or("");
                    let id = parts.next().unwrap_or("");
                    let v = parts.next().unwrap_or("");
                    match cmd {
                        "ready" => {
                            loaded = true;
                            reply(&web, &prefs.info(true));
                            if failed {
                                let msg = "설치 실패 · 15분 후 재시도합니다. Updates 폴더의 로그를 확인하세요.";
                                inform(msg);
                                if tray {
                                    desktop::notice(hwnd, "info", msg)
                                }
                            } else if tray && std::env::args().any(|s| s == "--updated") {
                                desktop::notice(hwnd, "info", "Sunken NAS 1.7.0 업데이트 완료")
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
                                    updating = true;
                                    let p = proxy.clone();
                                    reply(&web, "update\t업데이트 설치 중…");
                                    runtime.spawn_blocking(move || {
                                        let _ = p.send_event(Event::Installer(update::install(
                                            &pkg, hidden,
                                        )));
                                    });
                                } else {
                                    let _ = web.evaluate_script("window.sidewireReleaseUpdate()");
                                }
                            } else {
                                reply(&web, "update\t연결과 전송이 끝나면 업데이트합니다.");
                                next = Instant::now() + Duration::from_secs(15)
                            }
                        }
                        "start" | "stop" => {
                            if let Some(task) = running.take() {
                                task.abort()
                            }
                            control = None;
                            *port.lock().unwrap() = None;
                            if cmd == "start" {
                                if let Some(card) = card() {
                                    let (tx, rx) = mpsc::channel(16);
                                    // Never discard a completion/acceptance just because data is queued.
                                    let (ui, mut messages) = mpsc::unbounded_channel();
                                    control = Some(ui);
                                    *port.lock().unwrap() = Some(tx.clone());
                                    runtime.spawn(async move {
                                        while let Some(cmd) = messages.recv().await {
                                            if tx.send(cmd).await.is_err() {
                                                break;
                                            }
                                        }
                                    });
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
                        "test-drop" if qa => {
                            dispatch(Event::DropFiles(vec![prefs.root.join("b.bin")]))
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
                            if let Some(ui) = &control {
                                if ui
                                    .send(Command::Text(cmd.into(), id.into(), v.into()))
                                    .is_err()
                                {
                                    reply(
                                        &web,
                                        "fault\toffline\t라드민 연결이 종료됐습니다. 다시 연결하세요.",
                                    );
                                }
                            }
                        }
                        _ => {}
                    }
                }
                Event::Check(now) => {
                    manual = manual || now;
                    if !updating {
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
                Event::Installer(result) => {
                    if let Err(e) = result {
                        updating = false;
                        let _ = std::fs::write(
                            prefs.root.join("Updates/last-error.txt"),
                            format!("{e:#}"),
                        );
                        let _ = web.evaluate_script("window.sidewireReleaseUpdate()");
                        inform("설치 실패 · 파일과 폴더 쓰기 권한을 확인하세요.");
                        manual = false;
                        next = Instant::now() + Duration::from_secs(900)
                    } else {
                        quit = true
                    }
                }
                Event::Update(result) => {
                    updating = false;
                    next = Instant::now() + Duration::from_secs(14400);
                    match result {
                        Ok(Some(pkg)) if manual || !prefs.has("updates.disabled") => {
                            inform(&format!("{} 설치 준비 완료", pkg.ver));
                            pending = Some(pkg);
                            dispatch(Event::Check(false))
                        }
                        Ok(Some(_)) => inform("자동 업데이트가 꺼져 있습니다."),
                        Ok(None) => inform("최신 버전입니다."),
                        Err(e) => {
                            next = Instant::now() + Duration::from_secs(900);
                            let dir = prefs.root.join("Updates");
                            if disk::ensure_folder(&dir).is_ok() {
                                let _ =
                                    std::fs::write(dir.join("last-error.txt"), format!("{e:#}"));
                            }
                            inform("업데이트 확인 실패 · 15분 뒤 다시 시도합니다.")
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
