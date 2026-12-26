use crate::{Event, Proxy, disk, update};
use anyhow::{Context, Result, ensure};
use serde_json::json;
use std::{
    fs,
    path::{Path, PathBuf},
    sync::OnceLock,
};
use windows::{
    Win32::{
        Foundation::*,
        System::{Com::*, LibraryLoader::GetModuleHandleW, Threading::*},
        UI::{Shell::*, WindowsAndMessaging::*},
    },
    core::{HSTRING, Interface, PCWSTR, w},
};
static EVENTS: OnceLock<Proxy> = OnceLock::new();
static RESTART: OnceLock<u32> = OnceLock::new();
const MSG: u32 = WM_APP + 154;
pub fn single(proxy: Proxy) -> Result<bool> {
    unsafe {
        let h = CreateEventW(None, false, false, w!("Local\\Kixha.Sidewire.Show"))?;
        if GetLastError() == ERROR_ALREADY_EXISTS {
            SetEvent(h)?;
            CloseHandle(h)?;
            return Ok(false);
        }
        let raw = h.0 as usize;
        std::thread::spawn(move || {
            let h = HANDLE(raw as _);
            while WaitForSingleObject(h, INFINITE) == WAIT_OBJECT_0 {
                if proxy.send_event(Event::Menu(1)).is_err() {
                    break;
                }
            }
        });
        Ok(true)
    }
}
fn put(out: &mut [u16], s: &str) {
    for (i, c) in s
        .chars()
        .filter(|c| !c.is_control() && !matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}'))
        .collect::<String>()
        .encode_utf16()
        .take(out.len() - 1)
        .enumerate()
    {
        out[i] = c
    }
}
fn tray(hwnd: HWND) -> NOTIFYICONDATAW {
    NOTIFYICONDATAW {
        cbSize: std::mem::size_of::<NOTIFYICONDATAW>() as u32,
        hWnd: hwnd,
        uID: 1,
        ..Default::default()
    }
}
fn add(hwnd: HWND) -> Result<()> {
    unsafe {
        let mut info = tray(hwnd);
        info.uFlags = NIF_MESSAGE | NIF_TIP | NIF_ICON;
        info.uCallbackMessage = MSG;
        let module = GetModuleHandleW(None)?;
        let size = GetSystemMetrics(SM_CXSMICON);
        info.hIcon = HICON(
            LoadImageW(
                Some(HINSTANCE(module.0)),
                PCWSTR(1usize as _),
                IMAGE_ICON,
                size,
                size,
                LR_SHARED,
            )?
            .0,
        );
        put(&mut info.szTip, "Sidewire · P2P 파일 전송");
        ensure!(Shell_NotifyIconW(NIM_ADD, &info).as_bool(), "알림 영역");
        Ok(())
    }
}
pub fn attach(hwnd: HWND, events: Proxy) -> Result<()> {
    unsafe {
        let _ = EVENTS.set(events);
        let _ = RESTART.set(RegisterWindowMessageW(w!("TaskbarCreated")));
        SetWindowSubclass(hwnd, Some(handler), 1, 0).ok()?;
        add(hwnd)
    }
}
pub fn remove(hwnd: HWND) {
    unsafe {
        let _ = Shell_NotifyIconW(NIM_DELETE, &tray(hwnd));
        let _ = RemoveWindowSubclass(hwnd, Some(handler), 1);
    }
}
unsafe extern "system" fn handler(
    hwnd: HWND,
    m: u32,
    w: WPARAM,
    l: LPARAM,
    _: usize,
    _: usize,
) -> LRESULT {
    unsafe {
        if m != 0 && Some(&m) == RESTART.get() {
            let _ = add(hwnd);
        }
        if m == MSG {
            let id = match l.0 as u32 {
                WM_LBUTTONUP | NIN_BALLOONUSERCLICK => 1,
                WM_RBUTTONUP => popup(hwnd).unwrap_or_default(),
                _ => 0,
            };
            if id != 0 {
                if let Some(proxy) = EVENTS.get() {
                    let _ = proxy.send_event(Event::Menu(id));
                }
            }
            return LRESULT(0);
        }
        DefSubclassProc(hwnd, m, w, l)
    }
}
fn popup(hwnd: HWND) -> Result<i32> {
    unsafe {
        let menu = CreatePopupMenu()?;
        let mut cursor = POINT::default();
        GetCursorPos(&mut cursor)?;
        for (id, text) in [
            (1, "Sidewire 열기"),
            (2, "받은 파일 열기"),
            (3, "설정"),
            (4, "업데이트 확인 · 1.4.1"),
            (5, "종료"),
        ] {
            if id == 5 {
                AppendMenuW(menu, MF_SEPARATOR, 0, None)?
            }
            AppendMenuW(menu, MF_STRING, id, &HSTRING::from(text))?;
        }
        let _ = SetForegroundWindow(hwnd);
        let code = TrackPopupMenu(
            menu,
            TPM_RETURNCMD | TPM_RIGHTBUTTON,
            cursor.x,
            cursor.y,
            None,
            hwnd,
            None,
        )
        .0;
        DestroyMenu(menu)?;
        Ok(code)
    }
}
pub fn notice(hwnd: HWND, kind: &str, text: &str) {
    let title = match kind {
        "request" => "라드민 연결 요청",
        "connected" => "라드민 연결 자동 수락",
        "file" => "파일 수신 요청",
        "saved" => "파일 저장 완료",
        "failed" => "저장 실패",
        _ => "Sidewire",
    };
    let mut info = tray(hwnd);
    info.uFlags = NIF_INFO;
    put(&mut info.szInfoTitle, title);
    put(&mut info.szInfo, text);
    unsafe {
        let _ = Shell_NotifyIconW(NIM_MODIFY, &info);
    }
}
fn startup_path() -> Result<PathBuf> {
    unsafe {
        let ptr = SHGetKnownFolderPath(&FOLDERID_Startup, KF_FLAG_DEFAULT, None)?;
        let s = ptr.to_string();
        CoTaskMemFree(Some(ptr.0.cast()));
        Ok(PathBuf::from(s?).join("Sidewire.lnk"))
    }
}
fn flag(path: &Path, on: bool) -> Result<()> {
    if on {
        fs::write(path, b"1")?
    } else if path.exists() {
        fs::remove_file(path)?
    }
    Ok(())
}
pub struct Prefs {
    pub root: PathBuf,
    pub folder: PathBuf,
    shortcut: PathBuf,
    pub error: String,
}
impl Prefs {
    pub fn new(qa: Option<PathBuf>) -> Result<Self> {
        let root = match &qa {
            Some(q) => q.clone(),
            None => directories::BaseDirs::new()
                .context("LocalAppData")?
                .data_local_dir()
                .join("Sidewire"),
        };
        fs::create_dir_all(&root)?;
        let folder = if qa.is_some() {
            root.join("received")
        } else {
            directories::UserDirs::new()
                .and_then(|d| d.download_dir().map(|p| p.join("Sidewire")))
                .context("Downloads")?
        };
        let shortcut = if qa.is_some() {
            root.join("Sidewire.lnk")
        } else {
            startup_path()?
        };
        let mut p = Self {
            root,
            folder,
            shortcut,
            error: String::new(),
        };
        if qa.is_none() && (p.shortcut.exists() || p.has("startup.enabled") || !p.has("configured"))
        {
            if p.set("startup", true).is_err() {
                p.error = "시작 프로그램 등록 실패".into()
            }
        }
        Ok(p)
    }
    pub fn has(&self, f: &str) -> bool {
        self.root.join(f).is_file()
    }
    pub fn set(&self, k: &str, v: bool) -> Result<()> {
        match k {
            "auto" => {
                if v {
                    disk::ensure_folder(&self.folder)?
                }
                flag(&self.root.join("auto.enabled"), v)?
            }
            "vpn" => flag(&self.root.join("radmin.enabled"), v)?,
            "updates" => flag(&self.root.join("updates.disabled"), !v)?,
            "startup" => {
                if v {
                    unsafe {
                        let exe = std::env::current_exe()?;
                        let shortcut: IShellLinkW =
                            CoCreateInstance(&ShellLink, None, CLSCTX_INPROC_SERVER)?;
                        let path = HSTRING::from(exe.as_os_str());
                        shortcut.SetPath(&path)?;
                        shortcut.SetIconLocation(&path, 0)?;
                        shortcut.SetArguments(w!("--background"))?;
                        shortcut.SetWorkingDirectory(&HSTRING::from(
                            exe.parent().unwrap().as_os_str(),
                        ))?;
                        let persist: IPersistFile = shortcut.cast()?;
                        persist.Save(&HSTRING::from(self.shortcut.as_os_str()), true)?;
                    }
                } else {
                    flag(&self.shortcut, false)?
                }
                flag(&self.root.join("startup.enabled"), v)?;
                flag(&self.root.join("configured"), true)?
            }
            "folder" => {
                disk::ensure_folder(&self.folder)?;
                std::process::Command::new("explorer.exe")
                    .arg(&self.folder)
                    .spawn()?;
            }
            _ => {}
        }
        Ok(())
    }
    pub fn info(&self, initial: bool) -> String {
        format!(
            "prefs\t\t{}",
            json!({"initial":initial,"lastVpn":self.has("radmin.enabled"),"automatic":self.has("auto.enabled"),"updates":!self.has("updates.disabled"),"installed":update::installed(),"autostart":self.shortcut.exists(),"folder":self.folder,"error":self.error})
        )
    }
}
