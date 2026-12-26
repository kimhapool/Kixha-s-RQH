use anyhow::{Result, bail};
use sar::{Archive, create, locked};
use std::fs;
fn ok(_: &str, _: u64, _: u64) -> Result<()> {
    Ok(())
}
#[test]
fn tree_roundtrip_and_selection() -> Result<()> {
    let tmp = tempfile::tempdir()?;
    let base = tmp.path();
    let source = base.join("한글 자료");
    fs::create_dir_all(source.join("빈 폴더"))?;
    fs::write(source.join("zero"), [])?;
    let data = (0..2_500_001).map(|i| (i % 251) as u8).collect::<Vec<_>>();
    fs::write(source.join("data.bin"), &data)?;
    for level in 0..=3 {
        let file = base.join(format!("test{level}.sar"));
        create(&file, std::slice::from_ref(&source), level, "", &mut ok)?;
        if level > 0 {
            assert!(file.metadata()?.len() < data.len() as u64 / 10);
        }
        let mut arc = Archive::open(&file, "")?;
        arc.run(None, &[], &mut ok)?;
        let dest = base.join(format!("out{level}"));
        arc.run(Some(&dest), &[], &mut ok)?;
        assert!(dest.join("한글 자료/빈 폴더").is_dir());
        assert_eq!(fs::read(dest.join("한글 자료/data.bin"))?, data);
        assert_eq!(dest.join("한글 자료/zero").metadata()?.len(), 0);
        assert!(arc.run(Some(&dest), &[], &mut ok).is_err());
        let sel = base.join(format!("pick{level}"));
        arc.run(Some(&sel), &["한글 자료/zero".into()], &mut ok)?;
        assert!(!sel.join("한글 자료/data.bin").exists());
        assert!(sel.join("한글 자료/zero").exists());
    }
    Ok(())
}
#[test]
fn encrypted_and_corrupt() -> Result<()> {
    let dir = tempfile::tempdir()?;
    let base = dir.path();
    let source = base.join("sensitive.txt");
    fs::write(&source, b"sample data".repeat(300000))?;
    let file = base.join("protected.sar");
    let pw = "테스트🔑";
    create(&file, &[source], 2, pw, &mut ok)?;
    assert!(locked(&file)?);
    assert!(Archive::open(&file, "wrong").is_err());
    let mut arc = Archive::open(&file, pw)?;
    arc.run(None, &[], &mut ok)?;
    let restored = base.join("restored");
    arc.run(Some(&restored), &[], &mut ok)?;
    assert_eq!(
        fs::read(restored.join("sensitive.txt"))?,
        b"sample data".repeat(300000)
    );
    drop(arc);
    let mut d = fs::read(&file)?;
    assert!(!d.windows(13).any(|s| s == b"sensitive.txt"));
    d[39] ^= 1;
    fs::write(&file, &d)?;
    let out = base.join("broken");
    assert!(
        Archive::open(&file, pw)?
            .run(Some(&out), &[], &mut ok)
            .is_err()
    );
    assert!(!out.exists());
    *d.last_mut().unwrap() ^= 1;
    fs::write(&file, d)?;
    assert!(Archive::open(&file, pw).is_err());
    Ok(())
}
#[test]
fn cancel_and_no_clobber() -> Result<()> {
    let tmp = tempfile::tempdir()?;
    let base = tmp.path();
    let src = base.join("test");
    fs::write(&src, vec![0; 2_000_000])?;
    let path = base.join("new.sar");
    let mut stop = |_: &str, n: u64, _: u64| -> Result<()> {
        if n > 0 {
            bail!("stop")
        }
        Ok(())
    };
    assert!(create(&path, std::slice::from_ref(&src), 2, "", &mut stop).is_err());
    assert!(!path.exists());
    create(&path, std::slice::from_ref(&src), 2, "", &mut ok)?;
    assert!(create(&path, &[src], 2, "", &mut ok).is_err());
    let out = base.join("out");
    assert!(
        Archive::open(&path, "")?
            .run(Some(&out), &[], &mut stop)
            .is_err()
    );
    assert!(!out.exists());
    assert_eq!(fs::read_dir(base)?.count(), 2);
    Ok(())
}
#[test]
fn only_sar() -> Result<()> {
    let tmp = tempfile::tempdir()?;
    let dir = tmp.path();
    let path = dir.join("false.sar");
    for header in [
        b"PK\x03\x04".as_slice(),
        b"7z\xbc\xaf\x27\x1c",
        b"Rar!\x1a\x07",
    ] {
        fs::write(&path, [header, &[0; 100]].concat())?;
        assert!(Archive::open(&path, "").is_err());
    }
    assert!(create(&dir.join("archive.zip"), &[path], 2, "", &mut ok).is_err());
    Ok(())
}
