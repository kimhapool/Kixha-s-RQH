use anyhow::{Context, Result, bail, ensure};
use sha2::{Digest, Sha256};
use std::{
    fs,
    io::{BufWriter, Write},
    os::windows::fs::MetadataExt,
    path::{Path, PathBuf},
    sync::{Arc, Mutex},
};
use tempfile::NamedTempFile;

pub type Storage = Arc<Mutex<Option<Transfer>>>;
pub struct Transfer {
    key: String,
    pub session: String,
    size: u64,
    pos: u64,
    hash: Sha256,
    out: BufWriter<NamedTempFile>,
    target: PathBuf,
}

fn clean(raw: &str) -> String {
    let s: String = raw
        .chars()
        .map(|c| {
            if c.is_control()
                || "<>:\"/\\|?*".contains(c)
                || matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}'|'\u{200b}'..='\u{200f}'|'\u{feff}')
            {
                '_'
            } else {
                c
            }
        })
        .collect();
    let mut name = s.trim().trim_end_matches([' ', '.']).to_string();
    if name.is_empty() {
        name.push_str("file")
    }
    let base = name.split('.').next().unwrap().trim().to_uppercase();
    if matches!(
        base.as_str(),
        "CON" | "PRN" | "NUL" | "AUX" | "CONIN$" | "CONOUT$"
    ) || (["COM", "LPT"].iter().any(|x| base.starts_with(x))
        && base.chars().count() == 4
        && "0123456789¹²³".contains(base.chars().last().unwrap()))
    {
        name.insert(0, '_')
    }
    if name.encode_utf16().count() > 155 {
        let ext = Path::new(&name)
            .extension()
            .and_then(|v| v.to_str())
            .filter(|v| v.len() <= 24)
            .map(|v| format!(".{v}"))
            .unwrap_or_default();
        name = name.chars().take(65).collect::<String>() + &ext;
    }
    name
}
pub fn ensure_folder(path: &Path) -> Result<()> {
    fs::create_dir_all(path)?;
    ensure!(
        fs::symlink_metadata(path)?.file_attributes() & 0x400 == 0,
        "reparse point"
    );
    Ok(())
}
// Windows scanners can temporarily hold the file without delete sharing.
fn retry_lock(error: &std::io::Error, attempt: &mut usize) -> bool {
    let waits = [50, 100, 200, 400, 800, 1200, 1600];
    if !matches!(error.raw_os_error(), Some(5 | 32 | 33)) || *attempt >= waits.len() {
        return false;
    }
    std::thread::sleep(std::time::Duration::from_millis(waits[*attempt]));
    *attempt += 1;
    true
}
impl Transfer {
    pub fn complete(&self) -> bool {
        self.pos == self.size
    }
    pub fn append(&mut self, bytes: &[u8]) -> Result<u64> {
        ensure!(self.pos + bytes.len() as u64 <= self.size, "size");
        self.out.write_all(bytes)?;
        self.hash.update(bytes);
        self.pos += bytes.len() as u64;
        Ok(self.pos)
    }
    fn commit(mut self, expected: &str) -> Result<String> {
        ensure!(
            self.size == self.pos && hex::encode(self.hash.finalize()) == expected,
            "SHA-256"
        );
        self.out.flush()?;
        self.out.get_ref().as_file().sync_all()?;
        let tmp = self.out.into_inner()?;
        let mut ads = tmp.path().as_os_str().to_os_string();
        ads.push(":Zone.Identifier");
        let mut attempt = 0;
        while let Err(e) = fs::write(&ads, b"[ZoneTransfer]\r\nZoneId=3\r\n") {
            if !retry_lock(&e, &mut attempt) {
                return Err(e.into());
            }
        }
        let stem = self.target.file_stem().unwrap().to_string_lossy();
        let ext = self
            .target
            .extension()
            .map(|s| format!(".{}", s.to_string_lossy()))
            .unwrap_or_default();
        let mut staged = tmp;
        for n in 0..10000 {
            let dest = if n == 0 {
                self.target.clone()
            } else {
                self.target.with_file_name(format!("{stem} ({n}){ext}"))
            };
            loop {
                match staged.persist_noclobber(&dest) {
                    Ok(_) => return Ok(dest.file_name().unwrap().to_string_lossy().into_owned()),
                    Err(e) if dest.exists() => {
                        staged = e.file;
                        break;
                    }
                    Err(e) if retry_lock(&e.error, &mut attempt) => staged = e.file,
                    Err(e) => return Err(e.into()),
                }
            }
        }
        bail!("name collision")
    }
}
pub fn operate(
    store: &Storage,
    folder: &Path,
    cmd: &str,
    key: &str,
    body: &[u8],
) -> Result<String> {
    ensure!(
        key.len() == 32 && key.bytes().all(|c| c.is_ascii_hexdigit()),
        "key"
    );
    if matches!(cmd, "begin" | "pick") {
        let (size, name) = std::str::from_utf8(body)?
            .split_once('|')
            .context("metadata")?;
        let size = size.parse::<u64>()?;
        let name = clean(name);
        let target = if cmd == "pick" {
            rfd::FileDialog::new()
                .set_title("받은 파일 저장")
                .set_file_name(&name)
                .save_file()
                .context("cancel")?
        } else {
            ensure_folder(folder)?;
            folder.join(&name)
        };
        let dir = target.parent().context("folder")?;
        ensure!(
            fs2::available_space(dir)?.saturating_sub(64 * 1024 * 1024) >= size,
            "space"
        );
        let tmp = tempfile::Builder::new()
            .prefix(".sidewire-")
            .suffix(".part")
            .tempfile_in(dir)?;
        let mut state = store.lock().unwrap();
        ensure!(state.is_none(), "busy");
        *state = Some(Transfer {
            key: key.into(),
            session: String::new(),
            size,
            pos: 0,
            hash: Sha256::new(),
            out: BufWriter::with_capacity(512 * 1024, tmp),
            target,
        });
    } else {
        let mut state = store.lock().unwrap();
        let f = state.as_mut().context("no file")?;
        ensure!(f.key == key, "key");
        match cmd {
            #[cfg(test)]
            "chunk" => {
                ensure!(body.len() <= 1024 * 1024, "chunk");
                f.append(body)?;
            }
            "bind" => {
                f.session = std::str::from_utf8(body)?.to_owned();
                return Ok(f.pos.to_string());
            }
            "abort" => {
                state.take();
            }
            "commit" => {
                let transfer = state.take().unwrap();
                drop(state);
                return transfer.commit(std::str::from_utf8(body)?);
            }
            _ => bail!("operation"),
        }
    }
    Ok(String::new())
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn transient_lock() -> Result<()> {
        use std::os::windows::fs::OpenOptionsExt;
        let dir = tempfile::tempdir()?;
        let store = Storage::default();
        let op = |cmd: &str, body: &[u8]| {
            operate(
                &store,
                dir.path(),
                cmd,
                "00000000000000000000000000000000",
                body,
            )
        };
        op("begin", b"3|file.bin")?;
        op("chunk", b"abc")?;
        let guard = fs::OpenOptions::new()
            .read(true)
            .share_mode(3)
            .open(dir.path().read_dir()?.next().unwrap()?.path())?;
        let thread = std::thread::spawn(move || {
            std::thread::sleep(std::time::Duration::from_millis(220));
            drop(guard)
        });
        assert_eq!(
            op("commit", hex::encode(Sha256::digest(b"abc")).as_bytes())?,
            "file.bin"
        );
        thread.join().unwrap();
        assert_eq!(fs::read(dir.path().join("file.bin"))?, b"abc");
        Ok(())
    }
    #[test]
    fn integrity() -> Result<()> {
        let dir = tempfile::tempdir()?;
        let store = Storage::default();
        let op = |cmd: &str, body: &[u8]| {
            operate(
                &store,
                dir.path(),
                cmd,
                "00000000000000000000000000000000",
                body,
            )
        };
        assert_eq!(clean("CON.txt"), "_CON.txt");
        assert_eq!(clean("a/b\\c"), "a_b_c");
        for expected in ["", "한글.bin", "한글 (1).bin"] {
            op("begin", "3|한글.bin".as_bytes())?;
            op("chunk", b"abc")?;
            if expected.is_empty() {
                assert!(op("commit", b"bad").is_err());
                assert_eq!(dir.path().read_dir()?.count(), 0)
            } else {
                assert_eq!(
                    op("commit", hex::encode(Sha256::digest(b"abc")).as_bytes())?,
                    expected
                );
                assert_eq!(fs::read(dir.path().join(expected))?, b"abc")
            }
        }
        Ok(())
    }
}
