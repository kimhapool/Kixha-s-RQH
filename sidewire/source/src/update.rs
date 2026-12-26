use anyhow::{Context, Result, ensure};
use base64::{Engine, engine::general_purpose::STANDARD};
use ring::signature;
use sha2::{Digest, Sha256};
use std::{
    fs,
    io::{Read, Write},
    os::windows::fs::OpenOptionsExt,
    path::{Path, PathBuf},
    process::Command,
    time::Duration,
};
pub const VERSION: &str = env!("CARGO_PKG_VERSION");
const BASE: &str = "https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/sidewire/";
fn fetch(file: &str, limit: u64) -> Result<Vec<u8>> {
    let cfg = ureq::Agent::config_builder()
        .max_redirects(0)
        .timeout_global(Some(Duration::from_secs(180)))
        .build();
    let mut reply = ureq::Agent::new_with_config(cfg)
        .get(format!("{BASE}{file}"))
        .header("Cache-Control", "no-cache")
        .call()?;
    ensure!(reply.status() == 200, "update request");
    Ok(reply.body_mut().with_config().limit(limit).read_to_vec()?)
}
fn version(v: &str) -> Result<[u16; 3]> {
    let parts = v
        .split('.')
        .map(str::parse)
        .collect::<Result<Vec<u16>, _>>()?;
    parts.try_into().ok().context("version")
}
fn parse(bytes: &[u8], msi: bool) -> Result<(String, String)> {
    let v: serde_json::Value = serde_json::from_slice(bytes)?;
    let get = |k: &str| v[k].as_str().context("feed");
    let ver = get("version")?;
    version(ver)?;
    let hash = get("sha256")?;
    ensure!(
        hash.len() == 64 && hash.bytes().all(|c| c.is_ascii_hexdigit()),
        "hash"
    );
    let xml = include_str!("../UpdatePublic.xml");
    let field = |tag: &str| {
        STANDARD.decode(
            xml.split_once(&format!("<{tag}>"))
                .unwrap()
                .1
                .split('<')
                .next()
                .unwrap(),
        )
    };
    let key = signature::RsaPublicKeyComponents {
        n: field("Modulus")?,
        e: field("Exponent")?,
    };
    key.verify(
        &signature::RSA_PKCS1_2048_8192_SHA256,
        format!(
            "Sidewire-{}-v1\n{ver}\n{hash}",
            if msi { "MSI" } else { "Portable" }
        )
        .as_bytes(),
        &STANDARD.decode(get("signature")?)?,
    )
    .map_err(|_| anyhow::anyhow!("signature"))?;
    Ok((ver.into(), hash.into()))
}
#[derive(Debug)]
pub struct Package {
    pub ver: String,
    feed: Vec<u8>,
    bytes: Vec<u8>,
    msi: bool,
}
fn verify(bytes: &[u8], hash: &str) -> Result<()> {
    ensure!(
        hex::encode_upper(Sha256::digest(bytes)) == hash,
        "package hash mismatch"
    );
    Ok(())
}
pub fn check() -> Result<Option<Package>> {
    let msi = installed();
    let feed = fetch(if msi { "update.json" } else { "portable.json" }, 8192)?;
    let (ver, hash) = parse(&feed, msi)?;
    if version(&ver)? <= version(VERSION)? {
        return Ok(None);
    }
    let bytes = fetch(
        if msi { "Sidewire.msi" } else { "Sidewire.exe" },
        32 * 1024 * 1024,
    )?;
    verify(&bytes, &hash)?;
    Ok(Some(Package {
        ver,
        feed,
        bytes,
        msi,
    }))
}
fn is_msi(path: &Path) -> bool {
    let Some(d) = directories::BaseDirs::new() else {
        return false;
    };
    let expected = d
        .data_local_dir()
        .join("Programs")
        .join("Sidewire")
        .join("Sidewire.exe");
    path == expected
        || path
            .to_string_lossy()
            .eq_ignore_ascii_case(&expected.to_string_lossy())
        || matches!((path.canonicalize(),expected.canonicalize()),(Ok(a),Ok(b)) if a==b)
}
pub fn installed() -> bool {
    std::env::current_exe().is_ok_and(|p| is_msi(&p))
}

fn cache() -> Result<PathBuf> {
    Ok(directories::BaseDirs::new()
        .context("profile")?
        .data_local_dir()
        .join("Sidewire")
        .join("Updates"))
}
fn stage(dir: &Path, bytes: &[u8], suffix: &str) -> Result<tempfile::TempPath> {
    let mut file = tempfile::Builder::new()
        .prefix("sw-update-")
        .suffix(suffix)
        .tempfile_in(dir)?;
    file.write_all(bytes)?;
    file.as_file().sync_all()?;
    Ok(file.into_temp_path())
}
pub fn install(pkg: &Package, hidden: bool) -> Result<()> {
    let target = std::env::current_exe()?;
    ensure!(pkg.msi == is_msi(&target), "install mode changed");
    let dir = cache()?;
    crate::disk::ensure_folder(&dir)?;
    if !pkg.msi {
        ensure!(
            !target.metadata()?.permissions().readonly(),
            "read-only EXE"
        );
        tempfile::NamedTempFile::new_in(target.parent().context("parent")?)?;
    }
    let artifact = stage(&dir, &pkg.bytes, if pkg.msi { ".msi" } else { ".bin" })?;
    let image = fs::read(&target)?;
    let worker = stage(&dir, &image, ".exe")?;
    let (_lock, copy) = locked(&worker)?;
    ensure!(copy == image, "helper changed");
    let mut command = Command::new(&worker);
    command
        .current_dir(&dir)
        .arg("--apply-update")
        .arg(&target)
        .arg(&artifact)
        .arg(STANDARD.encode(&pkg.feed))
        .arg(std::process::id().to_string());
    if hidden {
        command.arg("--background");
    }
    command.spawn()?;
    // The helper owns both files once it has started.
    let _ = artifact.keep();
    let _ = worker.keep();
    Ok(())
}
fn locked(path: &Path) -> Result<(fs::File, Vec<u8>)> {
    let mut handle = fs::OpenOptions::new().read(true).share_mode(1).open(path)?;
    ensure!(
        handle.metadata()?.len() <= 32 * 1024 * 1024,
        "package too large"
    );
    let mut bytes = Vec::new();
    handle.read_to_end(&mut bytes)?;
    Ok((handle, bytes))
}
fn wait_parent(pid: u32) -> Result<()> {
    use windows::Win32::{Foundation::*, System::Threading::*};
    unsafe {
        match OpenProcess(PROCESS_SYNCHRONIZE, false, pid) {
            Ok(h) => {
                let wait = WaitForSingleObject(h, 60000);
                let _ = CloseHandle(h);
                ensure!(wait == WAIT_OBJECT_0, "exit timeout");
            }
            Err(e) if e.code() == ERROR_INVALID_PARAMETER.to_hresult() => {}
            Err(e) => return Err(e.into()),
        }
    }
    Ok(())
}
fn replace(target: &Path, bytes: &[u8]) -> Result<()> {
    let mut temp = stage(target.parent().context("directory")?, bytes, ".tmp")?;
    for _ in 0..40 {
        match temp.persist(target) {
            Ok(()) => return Ok(()),
            Err(e) if e.error.kind() == std::io::ErrorKind::PermissionDenied => {
                temp = e.path;
                std::thread::sleep(Duration::from_millis(125))
            }
            Err(e) => return Err(e.error.into()),
        }
    }
    anyhow::bail!("file in use")
}
fn apply(target: &Path, artifact: &Path, feed: &[u8], dir: &Path) -> Result<()> {
    let msi = is_msi(target);
    let (ver, hash) = parse(feed, msi)?;
    ensure!(version(&ver)? > version(VERSION)?, "old package");
    // Keep the verified file read-locked until Windows Installer has exited.
    let (_lock, bytes) = locked(artifact)?;
    verify(&bytes, &hash)?;
    if msi {
        let exe = PathBuf::from(std::env::var_os("SystemRoot").context("system")?)
            .join("System32")
            .join("msiexec.exe");
        let result = Command::new(exe)
            .arg("/i")
            .arg(artifact)
            .args(["/qn", "/norestart", "/L*v"])
            .arg(dir.join("install.log"))
            .status()?;
        ensure!(result.success(), "Windows Installer {result}");
    } else {
        replace(target, &bytes)?;
    }
    Ok(())
}
fn reopen(target: &Path, success: bool, hidden: bool) -> Result<()> {
    let mut cmd = Command::new(target);
    cmd.current_dir(target.parent().context("directory")?);
    cmd.arg(if success {
        "--updated"
    } else {
        "--update-failed"
    });
    if hidden {
        cmd.arg("--background");
    }
    cmd.spawn()?;
    Ok(())
}
fn staged(path: &Path, dir: &Path) -> bool {
    path.parent() == Some(dir)
        && path
            .file_name()
            .is_some_and(|s| s.to_string_lossy().starts_with("sw-update-"))
}
pub fn worker() -> Result<()> {
    let mut args = std::env::args_os().skip(2);
    let target = PathBuf::from(args.next().context("target")?);
    let artifact = PathBuf::from(args.next().context("artifact")?);
    let feed = STANDARD.decode(args.next().context("feed")?.to_string_lossy().as_bytes())?;
    let pid = args.next().context("parent")?.to_string_lossy().parse()?;
    let hidden = args.next().is_some_and(|s| s == "--background");
    let dir = cache()?;
    let worker = std::env::current_exe()?;
    ensure!(
        staged(&worker, &dir)
            && staged(&artifact, &dir)
            && worker != artifact
            && target.is_absolute()
            && target != worker
            && target != artifact,
        "path"
    );
    let image = fs::read(&worker)?;
    wait_parent(pid)?;
    ensure!(locked(&target)?.1 == image, "original changed");
    let result = apply(&target, &artifact, &feed, &dir);
    let _ = fs::remove_file(&artifact);
    if let Err(err) = &result {
        let _ = fs::write(dir.join("last-error.txt"), format!("{err:#}"));
    }
    if let Err(err) = reopen(&target, result.is_ok(), hidden) {
        if result.is_ok() && !is_msi(&target) {
            replace(&target, &image)?;
            reopen(&target, false, hidden)?;
        } else {
            return Err(err);
        }
    }
    Ok(())
}
pub fn cleanup() {
    std::thread::spawn(|| {
        std::thread::sleep(Duration::from_secs(5));
        let Ok(dir) = cache() else { return };
        let Ok(entries) = fs::read_dir(&dir) else {
            return;
        };
        for entry in entries.flatten() {
            let p = entry.path();
            if staged(&p, &dir) && p.extension().is_some_and(|ext| ext == "exe") {
                let _ = fs::remove_file(p);
            }
        }
    });
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn signed_feed() -> Result<()> {
        let mut feed = include_bytes!("../tests/feed.json").to_vec();
        assert_eq!(parse(&feed, true)?.0, "1.4.0");
        assert!(parse(&feed, false).is_err());
        let idx = feed.windows(5).position(|s| s == b"1.4.0").unwrap();
        feed[idx] = b'9';
        assert!(parse(&feed, true).is_err());
        Ok(())
    }
    #[test]
    fn modes_and_replace() -> Result<()> {
        let d = directories::BaseDirs::new().unwrap();
        assert!(is_msi(
            &d.data_local_dir().join("Programs/Sidewire/Sidewire.exe")
        ));
        let tmp = tempfile::tempdir()?;
        let exe = tmp.path().join("한글 경로.exe");
        assert!(!is_msi(&exe));
        fs::write(&exe, b"old")?;
        replace(&exe, b"new")?;
        assert_eq!(fs::read(&exe)?, b"new");
        assert!(verify(b"bad", &hex::encode_upper(Sha256::digest(b"new"))).is_err());
        Ok(())
    }
    #[test]
    #[ignore]
    fn live() -> Result<()> {
        for msi in [true, false] {
            let feed = fetch(if msi { "update.json" } else { "portable.json" }, 8192)?;
            let (v, h) = parse(&feed, msi)?;
            ensure!(v == VERSION, "expected {VERSION}, found {v}");
            let bytes = fetch(
                if msi { "Sidewire.msi" } else { "Sidewire.exe" },
                32 * 1024 * 1024,
            )?;
            verify(&bytes, &h)?;
        }
        Ok(())
    }
}
