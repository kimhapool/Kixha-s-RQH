#![windows_subsystem = "windows"]
use anyhow::Result;
use eframe::egui::{self as eg, *};
use egui_phosphor::regular as ic;
use sar::{Archive, Password};
use std::{
    collections::BTreeSet,
    fs,
    path::{Path, PathBuf},
    sync::{
        Arc, Mutex,
        atomic::{AtomicBool, Ordering},
        mpsc,
    },
    time::Duration,
};
mod view;
use view::*;

fn main() -> eframe::Result {
    let icon = eframe::icon_data::from_png_bytes(include_bytes!("../sar.png")).unwrap();
    eframe::run_native(
        "Sunken ARchive",
        eframe::NativeOptions {
            viewport: ViewportBuilder::default()
                .with_title("Sunken ARchive  •  SAR")
                .with_icon(icon)
                .with_inner_size([1020., 648.])
                .with_min_inner_size([750., 465.])
                .with_drag_and_drop(true),
            ..Default::default()
        },
        Box::new(|cc| Ok(Box::new(App::new(&cc.egui_ctx)))),
    )
}

struct Row {
    name: String,
    dir: bool,
    size: u64,
    packed: u64,
    date: i64,
    kind: String,
    lower: String,
}
impl Row {
    fn new(name: String, dir: bool, size: u64, packed: u64, date: i64) -> Self {
        let lower = name.to_lowercase();
        let kind = if dir {
            "파일 폴더".into()
        } else if lower.ends_with(".sar") {
            "SAR 압축 파일".into()
        } else {
            Path::new(&name)
                .extension()
                .map(|s| format!("{} 파일", s.to_string_lossy().to_uppercase()))
                .unwrap_or("파일".into())
        };
        Self {
            name,
            lower,
            dir,
            size,
            packed,
            date,
            kind,
        }
    }
}
#[derive(Clone, Copy, PartialEq)]
enum Action {
    Create,
    Extract,
    Test,
    Open,
}
impl Action {
    fn title(self) -> &'static str {
        match self {
            Self::Create => "새로 압축",
            Self::Extract => "압축 풀기",
            Self::Test => "무결성 검사",
            Self::Open => "압축 파일 열기",
        }
    }
}
struct Form {
    mode: Action,
    items: Vec<PathBuf>,
    chosen: Vec<String>,
    target: String,
    folder: PathBuf,
    level: u8,
    encrypted: bool,
    pw: Password,
    confirm: Password,
    warning: String,
    focus: bool,
}
impl Form {
    fn new(mode: Action, items: Vec<PathBuf>, target: PathBuf) -> Self {
        Self {
            mode,
            items,
            chosen: vec![],
            target: filename(&target),
            folder: target.parent().unwrap_or(Path::new(".")).to_owned(),
            level: 2,
            encrypted: false,
            pw: Password::default(),
            confirm: Password::default(),
            warning: String::new(),
            focus: true,
        }
    }
}
struct Opened {
    path: PathBuf,
    entries: Vec<sar::Entry>,
    prefix: String,
    pw: Password,
    total: u64,
}
enum Done {
    Opened(Opened),
    Created(PathBuf, u64),
    Extracted(PathBuf),
    Tested(usize),
}
#[derive(Default)]
struct Meter {
    name: String,
    done: u64,
    total: u64,
}
struct Job {
    mode: Action,
    rx: mpsc::Receiver<Result<Done>>,
    meter: Arc<Mutex<Meter>>,
    cancel: Arc<AtomicBool>,
}
enum Dialog {
    Form(Form),
    Msg(String, String, bool),
    Help,
}
struct App {
    cwd: PathBuf,
    back: Vec<PathBuf>,
    forward: Vec<PathBuf>,
    places: Vec<(&'static str, &'static str, PathBuf)>,
    drives: Vec<PathBuf>,
    rows: Vec<Row>,
    selection: BTreeSet<usize>,
    anchor: Option<usize>,
    archive: Option<Opened>,
    address: String,
    search: String,
    order: usize,
    reverse: bool,
    dark: bool,
    dialog: Option<Dialog>,
    job: Option<Job>,
    logo: TextureHandle,
    scroll: Option<usize>,
    generation: usize,
    notice: Option<(String, std::time::Instant)>,
    free: Option<(u64, u64)>,
    pending: Option<Vec<PathBuf>>,
}
fn filename(p: &Path) -> String {
    p.file_name().unwrap_or_default().to_string_lossy().into()
}
fn config() -> Option<PathBuf> {
    dirs::config_local_dir().map(|p| p.join("SunkenArchive").join("theme"))
}
fn home() -> PathBuf {
    dirs::home_dir().unwrap_or_else(|| PathBuf::from("C:\\"))
}
impl App {
    fn new(ctx: &eg::Context) -> Self {
        setup(ctx);
        let icon = eframe::icon_data::from_png_bytes(include_bytes!("../sar.png")).unwrap();
        let logo = ctx.load_texture(
            "SAR",
            ColorImage::from_rgba_unmultiplied([256, 256], &icon.rgba),
            TextureOptions::LINEAR,
        );
        let places = [
            ("홈", ic::HOUSE, Some(home())),
            ("바탕 화면", ic::DESKTOP, dirs::desktop_dir()),
            ("다운로드", ic::DOWNLOAD_SIMPLE, dirs::download_dir()),
            ("문서", ic::FILE_TEXT, dirs::document_dir()),
            ("사진", ic::IMAGE, dirs::picture_dir()),
            ("음악", ic::MUSIC_NOTE, dirs::audio_dir()),
            ("동영상", ic::FILM_STRIP, dirs::video_dir()),
        ]
        .into_iter()
        .filter_map(|(a, b, p)| {
            Some((
                a,
                b,
                p?.canonicalize()
                    .ok()?
                    .into_os_string()
                    .to_string_lossy()
                    .trim_start_matches(r"\\?\")
                    .to_string()
                    .into(),
            ))
        })
        .collect();
        #[link(name = "kernel32")]
        unsafe extern "system" {
            fn GetLogicalDrives() -> u32;
        }
        let mask = unsafe { GetLogicalDrives() };
        let drives = ('A'..='Z')
            .enumerate()
            .filter(|(i, _)| mask & (1 << i) != 0)
            .map(|(_, c)| PathBuf::from(format!("{c}:\\")))
            .collect();
        let dark = config()
            .and_then(|p| fs::read_to_string(p).ok())
            .is_some_and(|v| v == "dark");
        let pack = std::env::args_os()
            .nth(1)
            .is_some_and(|s| s == "--compress");
        let args: Vec<_> = std::env::args_os()
            .skip(if pack { 2 } else { 1 })
            .map(|p| std::path::absolute(&p).unwrap_or_else(|_| PathBuf::from(p)))
            .collect();
        let cwd = if !pack && args.len() == 1 && args[0].is_dir() {
            args[0].clone()
        } else if !args.is_empty() {
            args[0].parent().map(Path::to_owned).unwrap_or_else(home)
        } else {
            dirs::download_dir()
                .filter(|p| p.is_dir())
                .unwrap_or_else(home)
        };
        let mut app = Self {
            cwd,
            places,
            drives,
            back: vec![],
            forward: vec![],
            rows: vec![],
            selection: BTreeSet::new(),
            anchor: None,
            archive: None,
            address: String::new(),
            search: String::new(),
            order: 0,
            reverse: false,
            dark,
            dialog: None,
            job: None,
            logo,
            scroll: None,
            generation: 0,
            notice: None,
            free: None,
            pending: None,
        };
        app.refresh();
        if pack && !args.is_empty() {
            app.compress(args)
        } else if !args.is_empty() && (args.len() > 1 || !args[0].is_dir()) {
            app.pending = Some(args)
        }
        app
    }
    fn error(&mut self, s: impl ToString) {
        self.dialog = Some(Dialog::Msg(
            "작업을 완료할 수 없습니다".into(),
            s.to_string(),
            true,
        ))
    }
    fn message(&mut self, s: impl ToString) {
        self.notice = Some((s.to_string(), std::time::Instant::now()))
    }
    fn sort(&mut self) {
        let key = self.order;
        let rev = self.reverse;
        self.rows.sort_unstable_by(|a, b| {
            let cmp = match key {
                1 => a.date.cmp(&b.date),
                2 => a.kind.cmp(&b.kind),
                3 => a.size.cmp(&b.size),
                4 => a.packed.cmp(&b.packed),
                _ => a.lower.cmp(&b.lower),
            }
            .then(a.lower.cmp(&b.lower));
            b.dir
                .cmp(&a.dir)
                .then(if rev { cmp.reverse() } else { cmp })
        });
        self.clear();
        self.generation += 1;
    }
    fn clear(&mut self) {
        self.selection.clear();
        self.anchor = None;
        self.scroll = None;
    }
    fn refresh(&mut self) {
        self.rows.clear();
        self.search.clear();
        if let Some(a) = &self.archive {
            self.address = format!("{}\\{}", a.path.display(), a.prefix.replace('/', "\\"));
            for e in &a.entries {
                if let Some(n) = e.name.strip_prefix(&a.prefix).filter(|s| !s.contains('/')) {
                    self.rows
                        .push(Row::new(n.into(), e.dir, e.size, e.stored, e.modified));
                }
            }
        } else {
            self.address = self.cwd.display().to_string();
            self.free = fs2::available_space(&self.cwd)
                .ok()
                .zip(fs2::total_space(&self.cwd).ok());
            match fs::read_dir(&self.cwd) {
                Ok(rd) => {
                    for d in rd.flatten() {
                        use std::os::windows::fs::MetadataExt;
                        if let Ok(m) = d.metadata() {
                            if m.file_attributes() & 6 != 0 {
                                continue;
                            }
                            self.rows.push(Row::new(
                                d.file_name().to_string_lossy().into(),
                                m.is_dir(),
                                if m.is_dir() { 0 } else { m.len() },
                                0,
                                m.modified()
                                    .map(|t| chrono::DateTime::<chrono::Utc>::from(t).timestamp())
                                    .unwrap_or(0),
                            ))
                        }
                    }
                }
                Err(e) => self.error(e),
            }
        }
        self.sort();
    }
    fn go(&mut self, path: PathBuf) {
        if let Err(e) = fs::read_dir(&path) {
            self.error(e);
            return;
        }
        if self.cwd != path {
            self.back.push(self.cwd.clone());
            self.forward.clear()
        }
        self.cwd = path;
        self.archive = None;
        self.refresh();
    }
    fn up(&mut self) {
        if let Some(a) = &mut self.archive {
            if !a.prefix.is_empty() {
                a.prefix = a
                    .prefix
                    .trim_end_matches('/')
                    .rsplit_once('/')
                    .map(|(s, _)| format!("{s}/"))
                    .unwrap_or_default();
                self.refresh()
            } else {
                self.archive = None;
                self.refresh()
            }
        } else if let Some(p) = self.cwd.parent() {
            self.go(p.to_owned())
        }
    }
    fn history(&mut self, back: bool) {
        if self.archive.is_some() {
            self.up();
            return;
        }
        let dest = if back {
            self.back.pop()
        } else {
            self.forward.pop()
        };
        if let Some(dest) = dest {
            if back {
                self.forward.push(self.cwd.clone())
            } else {
                self.back.push(self.cwd.clone())
            }
            self.cwd = dest;
            self.refresh()
        }
    }
    fn activate(&mut self, i: usize) {
        let row = &self.rows[i];
        if let Some(a) = &mut self.archive {
            if row.dir {
                a.prefix.push_str(&row.name);
                a.prefix.push('/');
                self.refresh()
            } else {
                self.selection = BTreeSet::from([i]);
                self.action(Action::Extract)
            }
        } else {
            let p = self.cwd.join(&row.name);
            if row.dir {
                self.go(p)
            } else if sar::is_sar(&p) {
                self.request(p, Action::Open)
            } else {
                self.selection = BTreeSet::from([i]);
                self.action(Action::Create)
            }
        }
    }
    fn selected(&self) -> Vec<PathBuf> {
        self.selection
            .iter()
            .map(|&i| self.cwd.join(&self.rows[i].name))
            .collect()
    }
    fn input(&mut self, items: Vec<PathBuf>) {
        if items.len() == 1 && items[0].is_file() && sar::is_sar(&items[0]) {
            self.request(items[0].clone(), Action::Open)
        } else if !items.is_empty() {
            self.compress(items)
        }
    }
    fn compress(&mut self, items: Vec<PathBuf>) {
        let base = items[0].parent().unwrap_or(&self.cwd);
        let stem = if items.len() == 1 {
            if items[0].is_dir() {
                filename(&items[0])
            } else {
                items[0]
                    .file_stem()
                    .unwrap_or_default()
                    .to_string_lossy()
                    .to_string()
            }
        } else {
            "새 압축 파일".to_string()
        };
        let out = sar::unique(base.join(format!("{stem}.sar")));
        self.dialog = Some(Dialog::Form(Form::new(Action::Create, items, out)));
    }
    fn action(&mut self, mode: Action) {
        if mode == Action::Create {
            let mut items = if self.archive.is_none() {
                self.selected()
            } else {
                vec![]
            };
            if items.is_empty() {
                items = rfd::FileDialog::new()
                    .set_directory(&self.cwd)
                    .pick_files()
                    .unwrap_or_default()
            }
            if !items.is_empty() {
                self.compress(items)
            }
            return;
        }
        if mode != Action::Open {
            if let Some(a) = &self.archive {
                self.request(a.path.clone(), mode);
                return;
            }
            let items = self.selected();
            if items.len() == 1 && sar::is_sar(&items[0]) && items[0].is_file() {
                self.request(items[0].clone(), mode);
                return;
            }
        }
        if let Some(p) = rfd::FileDialog::new()
            .set_directory(&self.cwd)
            .add_filter("Sunken ARchive", &["sar"])
            .pick_file()
        {
            self.request(p, mode)
        }
    }
    fn request(&mut self, path: PathBuf, mode: Action) {
        let locked = match sar::locked(&path) {
            Ok(v) => v,
            Err(e) => {
                self.error(format!("{e:#}"));
                return;
            }
        };
        let out = sar::unique(path.with_extension(""));
        let mut f = Form::new(mode, vec![path.clone()], out);
        if let Some(a) = &self.archive
            && a.path == path
        {
            f.pw = a.pw.clone();
            if mode == Action::Extract {
                f.chosen = self
                    .selection
                    .iter()
                    .map(|&i| format!("{}{}", a.prefix, self.rows[i].name))
                    .collect()
            }
        }
        f.encrypted = locked && f.pw.is_empty();
        if mode == Action::Extract || f.encrypted {
            self.dialog = Some(Dialog::Form(f))
        } else {
            self.launch(f)
        }
    }
    fn launch(&mut self, f: Form) {
        let mode = f.mode;
        let (tx, rx) = mpsc::channel();
        let m = Arc::new(Mutex::new(Meter::default()));
        let flag = Arc::new(AtomicBool::new(false));
        self.job = Some(Job {
            mode,
            rx,
            meter: m.clone(),
            cancel: flag.clone(),
        });
        std::thread::spawn(move || {
            let mut progress = |name: &str, done: u64, total: u64| -> Result<()> {
                anyhow::ensure!(!flag.load(Ordering::Relaxed), "작업을 취소했습니다");
                let mut meter = m.lock().unwrap();
                if !name.is_empty() {
                    meter.name.clear();
                    meter.name.push_str(name)
                }
                meter.done = done;
                meter.total = total;
                Ok(())
            };
            let result = (|| -> Result<Done> {
                let target = f.folder.join(f.target.trim());
                if mode == Action::Create {
                    sar::create(&target, &f.items, f.level, &f.pw, &mut progress)?;
                    let size = target.metadata()?.len();
                    return Ok(Done::Created(target, size));
                }
                let path = f.items[0].clone();
                let mut arc = Archive::open(&path, &f.pw)?;
                match mode {
                    Action::Open => Ok(Done::Opened(Opened {
                        path,
                        entries: arc.catalog.entries,
                        prefix: String::new(),
                        pw: f.pw,
                        total: arc.total,
                    })),
                    Action::Test => {
                        arc.run(None, &[], &mut progress)?;
                        Ok(Done::Tested(arc.catalog.entries.len()))
                    }
                    _ => {
                        arc.run(Some(&target), &f.chosen, &mut progress)?;
                        Ok(Done::Extracted(target))
                    }
                }
            })();
            let _ = tx.send(result);
        });
    }
    fn poll(&mut self) {
        let Some(j) = &self.job else { return };
        let r = match j.rx.try_recv() {
            Ok(v) => v,
            Err(mpsc::TryRecvError::Empty) => return,
            Err(_) => Err(anyhow::anyhow!("작업이 중단되었습니다")),
        };
        let cancelled = j.cancel.load(Ordering::Relaxed);
        self.job = None;
        match r {
            Err(_) if cancelled => self.message("작업이 취소되었습니다"),
            Err(e) => self.error(format!("{e:#}")),
            Ok(Done::Opened(a)) => {
                if let Some(p) = a.path.parent()
                    && self.cwd != p
                {
                    self.back.push(self.cwd.clone());
                    self.cwd = p.to_owned();
                    self.forward.clear()
                }
                self.free = fs2::available_space(&self.cwd)
                    .ok()
                    .zip(fs2::total_space(&self.cwd).ok());
                self.archive = Some(a);
                self.refresh();
            }
            Ok(Done::Tested(n)) => self.message(format!("검사 완료    {n}개 항목 정상")),
            Ok(Done::Created(p, size)) => {
                self.go(p.parent().unwrap_or(Path::new(".")).to_owned());
                if let Some(i) = self.rows.iter().position(|r| r.name == filename(&p)) {
                    self.selection.insert(i);
                    self.scroll = Some(i);
                    self.anchor = Some(i)
                }
                self.message(format!("압축 완료    {}", bytes(size)))
            }
            Ok(Done::Extracted(p)) => {
                self.go(p);
                self.message("압축 풀기 완료")
            }
        }
    }
}
