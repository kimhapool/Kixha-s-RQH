//! File handles only enter through a local picker or an OS drop. The web UI receives an opaque id.
use anyhow::{Context, Result, ensure};
use sha2::{Digest, Sha256};
use std::{
    fs::{File, OpenOptions},
    io::{Read, Seek, SeekFrom},
    os::windows::fs::OpenOptionsExt,
    sync::{Arc, Mutex},
};
pub type Reader = Arc<Mutex<Option<Source>>>;
pub struct Source {
    key: String,
    file: File,
    size: u64,
    pos: u64,
    hash: Sha256,
}
pub fn choose(reader: Reader, key: String) -> Result<String> {
    #[cfg(feature = "qa")]
    let path = crate::qa_dir().unwrap().join("sample.bin");
    #[cfg(not(feature = "qa"))]
    let path = rfd::FileDialog::new()
        .set_title("보낼 파일 선택")
        .pick_file()
        .context("cancel")?;
    open(reader, key, path)
}
pub fn open(reader: Reader, key: String, path: std::path::PathBuf) -> Result<String> {
    ensure!(path.is_file(), "file");
    let name = path.file_name().context("name")?.to_string_lossy();
    let file = OpenOptions::new().read(true).share_mode(1).open(&path)?;
    ensure!(file.metadata()?.is_file(), "file");
    let size = file.metadata()?.len();
    let mut slot = reader.lock().unwrap();
    ensure!(slot.is_none(), "busy");
    *slot = Some(Source {
        key,
        file,
        size,
        pos: 0,
        hash: Sha256::new(),
    });
    Ok(serde_json::json!({"name":name,"size":size}).to_string())
}
pub fn close(reader: &Reader, key: &str) {
    let mut slot = reader.lock().unwrap();
    if slot.as_ref().is_some_and(|s| s.key == key) {
        slot.take();
    }
}
pub fn block(reader: &Reader, key: &str, pos: u64, end: u64) -> Result<(Vec<u8>, String)> {
    let mut slot = reader.lock().unwrap();
    let s = slot.as_mut().context("file")?;
    ensure!(key == s.key && pos <= s.size, "key or size");
    if pos == 0 {
        s.file.seek(SeekFrom::Start(0))?;
        s.hash = Sha256::new();
        s.pos = 0;
    }
    ensure!(pos == s.pos, "position");
    let mut data =
        vec![0; (s.size.min(end).checked_sub(pos).context("range")?).min(1048576) as usize];
    s.file.read_exact(&mut data)?;
    s.hash.update(&data);
    s.pos += data.len() as u64;
    let digest = if s.pos == s.size {
        hex::encode(s.hash.clone().finalize())
    } else {
        String::new()
    };
    Ok((data, digest))
}
