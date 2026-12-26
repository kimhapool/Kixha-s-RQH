mod codec;
use anyhow::{Context, Result, ensure};
use argon2::Argon2;
use chacha20poly1305::{KeyInit, XChaCha20Poly1305 as Cipher, XNonce, aead::AeadInPlace};
use codec::BLOCK;
use serde::{Deserialize, Serialize};
use std::{
    collections::HashSet,
    fs::{self, File, OpenOptions},
    io::{BufReader, BufWriter, Read, Seek, SeekFrom, Write},
    os::windows::fs::{MetadataExt, OpenOptionsExt},
    path::{Path, PathBuf},
};
use zeroize::Zeroizing;
pub type Progress<'a> = dyn FnMut(&str, u64, u64) -> Result<()> + 'a;
pub type Password = Zeroizing<String>;
const MAGIC: &[u8; 8] = b"SAR\x1a\r\n\x01\0";
const HEADER: u64 = 33;
const LIMIT: u64 = 64 * 1024 * 1024;

#[derive(Clone, Debug, Serialize, Deserialize)]
pub struct Entry {
    pub name: String,
    pub dir: bool,
    pub size: u64,
    pub stored: u64,
    pub modified: i64,
    hash: String,
}
#[derive(Serialize, Deserialize)]
pub struct Catalog {
    pub entries: Vec<Entry>,
    pub level: u8,
}
pub struct Archive {
    file: File,
    key: Option<Cipher>,
    salt: [u8; 16],
    pub catalog: Catalog,
    pub total: u64,
}

pub fn is_sar(p: &Path) -> bool {
    p.extension().is_some_and(|s| s.eq_ignore_ascii_case("sar"))
}
fn valid(name: &str) -> Result<()> {
    ensure!(name.len() <= 32760, "경로가 너무 깁니다");
    for part in name.split('/') {
        let base = part
            .split('.')
            .next()
            .unwrap_or("")
            .trim_end()
            .to_uppercase();
        let reserved = matches!(
            base.as_str(),
            "AUX" | "PRN" | "CON" | "NUL" | "CONIN$" | "CONOUT$" | "CLOCK$"
        ) || (base.starts_with("LPT") || base.starts_with("COM"))
            && base.chars().count() == 4
            && base.ends_with([
                '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '¹', '²', '³',
            ]);
        ensure!(
            !reserved
                && !part.is_empty()
                && !part.ends_with([' ', '.'])
                && part.encode_utf16().count() <= 255
                && !part.chars().any(|c| c.is_control()
                    || r#"<>:"\|?*"#.contains(c)
                    || matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}')),
            "허용되지 않는 경로입니다. {name:?}"
        );
    }
    Ok(())
}
fn open_read(path: &Path) -> Result<File> {
    OpenOptions::new()
        .read(true)
        .share_mode(1)
        .open(path)
        .with_context(|| format!("파일을 열 수 없습니다. {}", path.display()))
}
fn parent(p: &Path) -> &Path {
    p.parent()
        .filter(|v| !v.as_os_str().is_empty())
        .unwrap_or(Path::new("."))
}
fn key(password: &str, salt: &[u8; 16]) -> Result<Option<Cipher>> {
    if password.is_empty() {
        return Ok(None);
    }
    let mut bytes = Zeroizing::new([0u8; 32]);
    Argon2::default()
        .hash_password_into(password.as_bytes(), salt, &mut *bytes)
        .map_err(|_| anyhow::anyhow!("암호 처리 오류"))?;
    Ok(Some(Cipher::new((&*bytes).into())))
}
fn nonce(salt: &[u8; 16], pos: u64) -> XNonce {
    let mut id = [0; 24];
    id[..16].copy_from_slice(salt);
    id[16..].copy_from_slice(&pos.to_le_bytes());
    id.into()
}
fn header(file: &mut File) -> Result<[u8; 33]> {
    let mut h = [0; 33];
    file.read_exact(&mut h)
        .context("SAR 헤더를 읽을 수 없습니다")?;
    ensure!(
        &h[..8] == MAGIC && h[8] <= 1,
        "지원하는 SAR 파일이 아닙니다"
    );
    Ok(h)
}
pub fn locked(path: &Path) -> Result<bool> {
    ensure!(is_sar(path), ".sar 파일만 열 수 있습니다");
    Ok(header(&mut open_read(path)?)?[8] == 1)
}
pub fn create(
    dest: &Path,
    paths: &[PathBuf],
    level: u8,
    password: &str,
    progress: &mut Progress,
) -> Result<()> {
    ensure!(is_sar(dest), "출력 확장자는 .sar만 가능합니다");
    ensure!(!paths.is_empty() && level <= 3, "입력 또는 압축 단계 오류");
    ensure!(
        !dest.try_exists()?,
        "같은 이름의 파일이 있습니다. {}",
        dest.display()
    );
    let mut entries = Vec::new();
    let mut sources = Vec::new();
    let mut seen = HashSet::new();
    let mut total = 0u64;
    let mut estimated = 0;
    for path in paths {
        let path = std::path::absolute(path)?;
        ensure!(
            !path.symlink_metadata()?.file_type().is_symlink(),
            "바로가기 링크는 지원하지 않습니다"
        );
        let path = path.canonicalize()?;
        let root = path
            .parent()
            .context("드라이브 전체를 추가할 수 없습니다")?;
        for file in walkdir::WalkDir::new(&path)
            .follow_root_links(false)
            .follow_links(false)
            .sort_by_file_name()
        {
            let file = file?;
            let p = file.path();
            let meta = p.symlink_metadata()?;
            ensure!(
                meta.file_attributes() & 0x400 == 0 && (meta.is_file() || meta.is_dir()),
                "링크 또는 특수 파일입니다. {}",
                p.display()
            );
            let name = p
                .strip_prefix(root)?
                .to_str()
                .context("유니코드 경로 오류")?
                .replace('\\', "/");
            valid(&name)?;
            ensure!(
                seen.insert(name.to_uppercase()),
                "중복 경로가 있습니다. {name}"
            );
            progress(&name, 0, 0)?;
            let size = if meta.is_dir() { 0 } else { meta.len() };
            total = total.checked_add(size).context("크기 초과")?;
            estimated += name.len() + 170;
            ensure!(
                estimated <= LIMIT as usize && entries.len() < 300_000,
                "파일 목록 한도를 초과했습니다"
            );
            entries.push(Entry {
                name,
                dir: meta.is_dir(),
                size,
                stored: 0,
                modified: chrono::DateTime::<chrono::Utc>::from(meta.modified()?).timestamp(),
                hash: String::new(),
            });
            sources.push(p.to_owned());
        }
    }
    drop(seen);
    let mut tmp = tempfile::NamedTempFile::new_in(parent(dest))?;
    let mut h = [0u8; 33];
    h[..8].copy_from_slice(MAGIC);
    h[8] = (!password.is_empty()) as u8;
    let mut salt = [0u8; 16];
    getrandom::fill(&mut salt).map_err(|_| anyhow::anyhow!("난수 생성 오류"))?;
    h[9..25].copy_from_slice(&salt);
    let cipher = key(password, &salt)?;
    let mut done = 0;
    let mut pos = HEADER;
    let mut buffer = vec![0u8; BLOCK];
    let mut w = BufWriter::new(tmp.as_file_mut());
    w.write_all(&h)?;
    for (entry, path) in entries.iter_mut().zip(sources) {
        progress(&entry.name, done, total)?;
        if entry.dir {
            continue;
        }
        let mut f = open_read(&path)?;
        ensure!(
            f.metadata()?.len() == entry.size,
            "파일 크기가 변경되었습니다. {}",
            entry.name
        );
        let mut hash = blake3::Hasher::new();
        let mut left = entry.size;
        let start = pos;
        while left > 0 {
            let n = left.min(BLOCK as u64) as usize;
            f.read_exact(&mut buffer[..n])?;
            hash.update(&buffer[..n]);
            let mut payload = codec::pack(&buffer[..n], level);
            if let Some(c) = &cipher {
                c.encrypt_in_place(&nonce(&salt, pos), MAGIC, &mut payload)
                    .map_err(|_| anyhow::anyhow!("암호화 오류"))?;
            }
            w.write_all(&(payload.len() as u32).to_le_bytes())?;
            w.write_all(&payload)?;
            pos += 4 + payload.len() as u64;
            left -= n as u64;
            done += n as u64;
            progress(&entry.name, done, total)?;
        }
        entry.hash = hash.finalize().to_hex().to_string();
        entry.stored = pos - start;
    }
    h[25..].copy_from_slice(&pos.to_le_bytes());
    let mut idx = serde_json::to_vec(&Catalog { entries, level })?;
    if let Some(c) = &cipher {
        c.encrypt_in_place(&nonce(&salt, 0), &h, &mut idx)
            .map_err(|_| anyhow::anyhow!("목록 암호화 오류"))?;
    }
    ensure!(idx.len() <= LIMIT as usize, "목록이 너무 큽니다");
    w.write_all(&idx)?;
    w.write_all(
        blake3::Hasher::new()
            .update(&h)
            .update(&idx)
            .finalize()
            .as_bytes(),
    )?;
    w.rewind()?;
    w.write_all(&h)?;
    w.flush()?;
    drop(w);
    tmp.as_file().sync_all()?;
    progress("", total, total)?;
    tmp.persist_noclobber(dest)?;
    Ok(())
}
impl Archive {
    pub fn open(path: &Path, password: &str) -> Result<Self> {
        ensure!(is_sar(path), "확장자가 .sar인 파일만 열 수 있습니다");
        let mut file = open_read(path)?;
        let h = header(&mut file)?;
        let salt = h[9..25].try_into().unwrap();
        let pos = u64::from_le_bytes(h[25..].try_into().unwrap());
        let len = file.metadata()?.len();
        ensure!(
            pos >= HEADER && pos <= len.saturating_sub(32) && len - pos - 32 <= LIMIT,
            "목록 위치 오류"
        );
        file.seek(SeekFrom::Start(pos))?;
        let mut idx = vec![0; (len - pos - 32) as usize];
        file.read_exact(&mut idx)?;
        let mut checksum = [0; 32];
        file.read_exact(&mut checksum)?;
        ensure!(
            blake3::Hasher::new()
                .update(&h)
                .update(&idx)
                .finalize()
                .as_bytes()
                == &checksum,
            "SAR 헤더 또는 목록이 손상되었습니다"
        );
        let cipher = if h[8] == 1 {
            ensure!(!password.is_empty(), "암호를 입력하세요");
            let k = key(password, &salt)?.unwrap();
            k.decrypt_in_place(&nonce(&salt, 0), &h, &mut idx)
                .map_err(|_| anyhow::anyhow!("암호가 맞지 않거나 파일이 손상되었습니다"))?;
            Some(k)
        } else {
            None
        };
        let catalog: Catalog = serde_json::from_slice(&idx).context("목록 형식 오류")?;
        ensure!(
            catalog.level <= 3 && !catalog.entries.is_empty() && catalog.entries.len() <= 300000,
            "목록 한도 초과"
        );
        let mut end = HEADER;
        let mut total = 0u64;
        let mut seen = HashSet::new();
        let mut dirs = HashSet::new();
        for e in &catalog.entries {
            valid(&e.name)?;
            ensure!(seen.insert(e.name.to_uppercase()), "목록 경로 중복");
            if let Some((parent, _)) = e.name.rsplit_once('/') {
                ensure!(dirs.contains(parent), "상위 폴더 오류")
            }
            if e.dir {
                ensure!(
                    e.size == 0 && e.stored == 0 && e.hash.is_empty(),
                    "폴더 오류"
                );
                dirs.insert(e.name.as_str());
            } else {
                ensure!(
                    e.hash.len() == 64 && e.stored >= e.size.div_ceil(BLOCK as u64) * 5,
                    "파일 정보 오류"
                )
            }
            total = total.checked_add(e.size).context("용량 오류")?;
            end = end.checked_add(e.stored).context("위치 오류")?;
        }
        ensure!(end == pos, "데이터 길이 오류");
        Ok(Self {
            file,
            key: cipher,
            salt,
            catalog,
            total,
        })
    }
    pub fn run(
        &mut self,
        dest: Option<&Path>,
        chosen: &[String],
        progress: &mut Progress,
    ) -> Result<()> {
        let selection: HashSet<&str> = chosen.iter().map(String::as_str).collect();
        let wanted = |s: &str| {
            selection.is_empty()
                || selection.contains(s)
                || s.match_indices('/')
                    .any(|(i, _)| selection.contains(&s[..i]))
        };
        ensure!(
            selection.is_empty()
                || self
                    .catalog
                    .entries
                    .iter()
                    .filter(|e| selection.contains(e.name.as_str()))
                    .count()
                    == selection.len(),
            "선택한 경로를 찾지 못했습니다"
        );
        let total = self
            .catalog
            .entries
            .iter()
            .filter(|e| wanted(&e.name))
            .map(|e| e.size)
            .sum();
        let stage = if let Some(d) = dest {
            ensure!(
                !d.try_exists()?,
                "대상 폴더가 이미 있습니다. 다른 이름을 선택하세요"
            );
            ensure!(
                fs2::available_space(parent(d))? >= total,
                "디스크 여유 공간이 부족합니다"
            );
            Some(tempfile::tempdir_in(parent(d))?)
        } else {
            None
        };
        let mut done = 0;
        let mut pos = HEADER;
        let mut r = BufReader::new(&mut self.file);
        r.seek(SeekFrom::Start(pos))?;
        for e in &self.catalog.entries {
            let end = pos + e.stored;
            if !wanted(&e.name) {
                pos = end;
                r.seek(SeekFrom::Start(pos))?;
                continue;
            }
            progress(&e.name, done, total)?;
            let mut output = if let Some(s) = &stage {
                let p = s.path().join(&e.name);
                if e.dir {
                    fs::create_dir_all(&p)?;
                    continue;
                }
                fs::create_dir_all(parent(&p))?;
                Some(File::create_new(&p)?)
            } else {
                None
            };
            if e.dir {
                continue;
            }
            let mut hash = blake3::Hasher::new();
            let mut left = e.size;
            while left > 0 {
                let n = left.min(BLOCK as u64) as usize;
                let mut bytes = [0; 4];
                r.read_exact(&mut bytes)?;
                let size = u32::from_le_bytes(bytes) as usize;
                ensure!(
                    size > 0 && size <= n + 16 && end - pos >= 4 + size as u64,
                    "블록 길이 오류. {}",
                    e.name
                );
                let mut payload = vec![0; size];
                r.read_exact(&mut payload)?;
                if let Some(c) = &self.key {
                    c.decrypt_in_place(&nonce(&self.salt, pos), MAGIC, &mut payload)
                        .map_err(|_| anyhow::anyhow!("암호 블록 손상. {}", e.name))?;
                }
                let data = codec::unpack(&payload, n)
                    .with_context(|| format!("데이터 오류. {}", e.name))?;
                hash.update(&data);
                if let Some(w) = &mut output {
                    w.write_all(&data)?
                }
                done += n as u64;
                left -= n as u64;
                pos += 4 + size as u64;
                progress(&e.name, done, total)?;
            }
            ensure!(
                pos == end && hash.finalize().to_hex().as_str() == e.hash,
                "무결성 검사 실패. {}",
                e.name
            );
            if let Some(w) = output {
                w.sync_all()?;
                w.set_modified(std::time::SystemTime::from(
                    chrono::DateTime::from_timestamp(e.modified, 0).context("날짜 오류")?,
                ))?;
            }
        }
        progress("", total, total)?;
        if let (Some(s), Some(d)) = (stage, dest) {
            for e in self
                .catalog
                .entries
                .iter()
                .rev()
                .filter(|e| e.dir && wanted(&e.name))
            {
                fs::set_times(
                    s.path().join(&e.name),
                    fs::FileTimes::new().set_modified(
                        chrono::DateTime::from_timestamp(e.modified, 0)
                            .context("날짜 오류")?
                            .into(),
                    ),
                )?;
            }
            ensure!(!d.try_exists()?, "대상 경로가 이미 있습니다");
            fs::rename(s.path(), d)?;
            let _ = s.keep();
        }
        Ok(())
    }
}
pub fn unique(path: PathBuf) -> PathBuf {
    if !path.exists() {
        return path;
    }
    let stem = path.file_stem().unwrap_or_default().to_string_lossy();
    let ext = path
        .extension()
        .map(|s| format!(".{}", s.to_string_lossy()))
        .unwrap_or_default();
    for i in 2.. {
        let p = path.with_file_name(format!("{stem} ({i}){ext}"));
        if !p.exists() {
            return p;
        }
    }
    unreachable!()
}

#[test]
fn portable_names() {
    for n in [
        "/root",
        "..",
        "..\\file",
        "a/../x",
        "C:/data",
        "file:stream",
        "aux.log",
        "LPT1",
        "com¹",
        "a./file",
        "x//y",
        "a/./b",
        "a\0b",
    ] {
        assert!(valid(n).is_err(), "{n}")
    }
    assert!(valid("자료/A file.txt").is_ok());
}
