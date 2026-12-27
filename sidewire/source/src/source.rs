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
    // Retain a bounded hash history while the read-only handle excludes writes.
    history: std::collections::VecDeque<(u64, Sha256)>,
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
        history: Default::default(),
    });
    Ok(serde_json::json!({"name":name,"size":size}).to_string())
}
pub fn close(reader: &Reader, key: &str) {
    let mut slot = reader.lock().unwrap();
    if slot.as_ref().is_some_and(|s| s.key == key) {
        slot.take();
    }
}
pub fn resume(reader: &Reader, key: &str, offset: u64) -> Result<String> {
    let mut slot = reader.lock().unwrap();
    let s = slot.as_mut().context("file")?;
    ensure!(key == s.key && offset <= s.size, "resume");
    while s.history.back().is_some_and(|(pos, _)| *pos > offset) {
        s.history.pop_back();
    }
    let (pos, hash) = s.history.back().cloned().unwrap_or_default();
    s.file.seek(SeekFrom::Start(pos))?;
    s.pos = pos;
    s.hash = hash;
    Ok(pos.to_string())
}
pub fn block(reader: &Reader, key: &str, pos: u64, end: u64) -> Result<(Vec<u8>, String)> {
    let mut slot = reader.lock().unwrap();
    let s = slot.as_mut().context("file")?;
    ensure!(key == s.key && pos <= s.size, "key or size");
    if pos == 0 {
        s.file.seek(SeekFrom::Start(0))?;
        s.hash = Sha256::new();
        s.pos = 0;
        s.history.clear();
    }
    ensure!(pos == s.pos, "position");
    let mut data =
        vec![0; (s.size.min(end).checked_sub(pos).context("range")?).min(1048576) as usize];
    s.file.read_exact(&mut data)?;
    s.hash.update(&data);
    s.pos += data.len() as u64;
    if !data.is_empty()
        && (s.pos == s.size || s.pos - s.history.back().map_or(0, |v| v.0) >= 1048576)
    {
        if s.history.len() == 64 {
            s.history.pop_front();
        }
        s.history.push_back((s.pos, s.hash.clone()));
    }
    let digest = if s.pos == s.size {
        hex::encode(s.hash.clone().finalize())
    } else {
        String::new()
    };
    Ok((data, digest))
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn resumes_at_latest_confirmed_prefix() -> Result<()> {
        let dir = tempfile::tempdir()?;
        let path = dir.path().join("source");
        let bytes = (0..3 * 1048576 + 73)
            .map(|i| (i % 251) as u8)
            .collect::<Vec<_>>();
        std::fs::write(&path, &bytes)?;
        let reader = Reader::default();
        open(reader.clone(), "key".into(), path)?;
        let size = bytes.len() as u64;
        let mut pos = 0;
        for _ in 0..3 {
            pos += block(&reader, "key", pos, size)?.0.len() as u64;
        }
        assert_eq!(resume(&reader, "key", 1048576 + 51)?, "1048576");
        block(&reader, "key", 1048576, 1048576 + 51)?;
        pos = 1048576 + 51;
        let expected = hex::encode(Sha256::digest(&bytes));
        while pos < size {
            let (data, digest) = block(&reader, "key", pos, size)?;
            pos += data.len() as u64;
            if pos == size {
                assert_eq!(digest, expected);
            }
        }
        assert_eq!(resume(&reader, "key", size)?, size.to_string());
        assert_eq!(block(&reader, "key", size, size)?.1, expected);
        Ok(())
    }
}
