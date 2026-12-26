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
fn parse(bytes: &[u8]) -> Result<(String, String)> {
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
        format!("Sidewire-MSI-v1\n{ver}\n{hash}").as_bytes(),
        &STANDARD.decode(get("signature")?)?,
    )
    .map_err(|_| anyhow::anyhow!("signature"))?;
    Ok((ver.into(), hash.into()))
}
#[derive(Debug)]
pub struct Package {
    pub ver: String,
    hash: String,
    msi: Vec<u8>,
}
pub fn check() -> Result<Option<Package>> {
    let (ver, hash) = parse(&fetch("update.json", 8192)?)?;
    if version(&ver)? <= version(VERSION)? {
        return Ok(None);
    }
    let msi = fetch("Sidewire.msi", 32 * 1024 * 1024)?;
    ensure!(hex::encode_upper(Sha256::digest(&msi)) == hash, "package");
    Ok(Some(Package { ver, hash, msi }))
}
pub fn installed() -> bool {
    let Some(d) = directories::BaseDirs::new() else {
        return false;
    };
    let path = d.data_local_dir().join("Programs/Sidewire/Sidewire.exe");
    std::env::current_exe().is_ok_and(|p| {
        p.to_string_lossy()
            .eq_ignore_ascii_case(&path.to_string_lossy())
    })
}
pub fn install(pkg: &Package, dir: &Path, hidden: bool) -> Result<()> {
    ensure!(installed(), "MSI only");
    let cache = dir.join("Updates");
    crate::disk::ensure_folder(&cache)?;
    let path = cache.join(format!("Sidewire-{}-{}.msi", pkg.ver, crate::nonce()));
    fs::File::create_new(&path)?.write_all(&pkg.msi)?;
    let mut lock = fs::OpenOptions::new()
        .read(true)
        .share_mode(1)
        .open(&path)?;
    let mut bytes = Vec::new();
    lock.read_to_end(&mut bytes)?;
    ensure!(
        hex::encode_upper(Sha256::digest(bytes)) == pkg.hash,
        "changed"
    );
    let exe = PathBuf::from(std::env::var_os("SystemRoot").context("system")?)
        .join("System32/msiexec.exe");
    Command::new(exe)
        .arg("/i")
        .arg(path)
        .args([
            "/passive",
            "/norestart",
            if hidden {
                "SIDEWIRERESTART=2"
            } else {
                "SIDEWIRERESTART=1"
            },
            "/L*v",
        ])
        .arg(cache.join("install.log"))
        .spawn()?;
    Ok(())
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn signed_feed() -> Result<()> {
        let mut feed = include_bytes!("../tests/feed.json").to_vec();
        assert_eq!(parse(&feed)?.0, "1.4.0");
        let idx = feed.windows(5).position(|s| s == b"1.4.0").unwrap();
        feed[idx] = b'9';
        assert!(parse(&feed).is_err());
        Ok(())
    }
    #[test]
    #[ignore]
    fn live() {
        assert!(check().is_ok())
    }
}
