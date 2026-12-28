"""Exercise the shipped updater against a throwaway signed feed and a separate MSI product.
Run after build.ps1 -Msi. Requires Python cryptography, PowerShell 7 and WiX.
"""
import sys, base64, hashlib, json, os, shutil, subprocess as sp, tempfile, time
from pathlib import Path
from cryptography.hazmat.primitives.asymmetric import rsa,padding
from cryptography.hazmat.primitives import hashes

# Use a fresh profile, update cache, test key and package for each edition.
edition=os.getenv("SIDEWIRE_TEST_EDITION")
if not edition:
    for kind in ("msi","portable"):
        sp.run([sys.executable,"-X","utf8",__file__],check=True,
               env={**os.environ,"SIDEWIRE_TEST_EDITION":kind})
    raise SystemExit(0)
assert edition in ("msi","portable")
src=Path(__file__).resolve().parents[1]
base=src.parent
wix=src/'installer.ps1'
system=Path(os.environ['SystemRoot'])
installed=Path(os.environ['LOCALAPPDATA'])/'Programs'/'SidewireInstallerQA'/'Sidewire.exe'
marker=Path(tempfile.gettempdir())/('SidewireInstallerQA-'+sp.check_output(['pwsh','-NoProfile','-Command','[Diagnostics.Process]::GetCurrentProcess().SessionId'],text=True).strip()+'.txt')
assert not installed.parent.exists() and not marker.exists()
for name in ('Startup','Programs'):
    folder=Path(sp.check_output(['pwsh','-NoProfile','-Command',"[Environment]::GetFolderPath('"+name+"')"],text=True).strip())
    assert not (folder/'SidewireInstallerQA.lnk').exists()
key=rsa.generate_private_key(public_exponent=65537,key_size=2048)
pub=key.public_key().public_numbers()
b64=lambda x:base64.b64encode(x).decode()
def num(i):return b64(i.to_bytes((i.bit_length()+7)//8,'big'))
def transform(path,*pairs):
    s=path.read_text('utf8')
    for old,new in pairs:
        assert old in s,old
        s=s.replace(old,new,1)
    path.write_text(s,'utf8')
def feed(path,kind,file):
    sha=hashlib.sha256(file.read_bytes()).hexdigest().upper()
    msg=f'Sidewire-{kind}-v1\n1.7.0\n{sha}'.encode()
    sig=key.sign(msg,padding.PKCS1v15(),hashes.SHA256())
    path.write_text(json.dumps(dict(version='1.7.0',sha256=sha,signature=b64(sig))))
def msi(op,path):
    sp.run([system/'System32/msiexec.exe',op,path,'/qn','/norestart'],check=True)
def test(target):
    process=sp.Popen([target,'--background'],creationflags=sp.CREATE_NO_WINDOW)
    try:
        for _ in range(900):
            if process.poll() is not None:break
            if (cache/'last-error.txt').exists():raise Exception((cache/'last-error.txt').read_text())
            time.sleep(.1)
        assert process.wait(2)==0
        for _ in range(900):
            if marker.exists() and marker.stat().st_size:break
            if (cache/'last-error.txt').exists():raise Exception((cache/'last-error.txt').read_text())
            time.sleep(.1)
        assert marker.read_text()=='--updated --background'
        assert target.read_bytes()==probe.read_bytes()
        print('PASS detection, verified install and tray restart',target.name,flush=True)
    finally:
        for path in [cache/'trace',cache/'last-error.txt',tmp/'Updates/last-error.txt']:
            if path.exists():
                print(path.name,path.read_text(),flush=True)
                path.unlink()
        if process.poll() is None:
            process.kill()
            process.wait()
        marker.unlink(missing_ok=True)
        time.sleep(1)
with tempfile.TemporaryDirectory(dir=base) as d:
    tmp=Path(d)
    cache=tmp/'cache'
    exe=tmp/'이름 바꾼 앱.exe'
    probe=tmp/'Sidewire.exe'
    copy=tmp/'source'
    copy.mkdir()
    shutil.copytree(src/'src',copy/'src')
    for f in ['build.rs','Cargo.lock','Cargo.toml','Sidewire.manifest','sidewire.ico']:
        shutil.copyfile(src/f,copy/f)
    (tmp/'outputs').mkdir()
    shutil.copyfile(base/'outputs/embedded-ui.html',tmp/'outputs/embedded-ui.html')
    (copy/'UpdatePublic.xml').write_text(f'<RSAKeyValue><Modulus>{num(pub.n)}</Modulus><Exponent>{num(pub.e)}</Exponent></RSAKeyValue>')
    for f in ['Cargo.toml','Cargo.lock']:
        transform(copy/f,('name = "sidewire"\nversion = "1.7.0"','name = "sidewire"\nversion = "1.6.0"'))
    up=copy/'src/update.rs'
    s=up.read_text()
    transform(up,(s[s.index('    let cfg ='):s.index('fn version(')],'    Ok(fs::read(Path::new(r"'+d+'").join(file))?)\n}\n'),
        ('.join("Sidewire")','.join("SidewireInstallerQA")'),
        (s[s.index('    Ok(directories::BaseDirs'):s.index('fn stage(')],'    Ok(PathBuf::from(r"'+str(cache)+'"))\n}\n'))
    trace=lambda msg:'{use std::io::Write;let _=writeln!(fs::OpenOptions::new().create(true).append(true).open(cache()?.join("trace"))?,"'+msg+'");}\n'
    transform(up,('command.spawn()?;',trace('launch')+'command.spawn().inspect_err(|err| {let _=fs::write(cache().unwrap().join("last-error.txt"),err.to_string());})?;'+trace('spawned')),('wait_parent(pid)?;',trace('waiting')+'wait_parent(pid)?;'+trace('ready')),('let result = apply(',trace('apply')+'let result = apply('),('let _ = fs::remove_file(&artifact);',trace('done')+'let _ = fs::remove_file(&artifact);'))
    # Redirect the UI profile, keeping the real update timer and IPC handlers.
    transform(copy/'src/main.rs',('let qa = qa_dir().is_some();','let qa = true;'),('roster::Card::detect()', 'None'),
        ('desktop::Prefs::new(qa_dir())','desktop::Prefs::new(Some(PathBuf::from(r"'+d+'")))'),
        ('&& !qa\n            && !updating','&& !updating'),('else { 12 }','else { 2 }'),
        ('loaded = true;', '''loaded = true;
                            let _ = web.evaluate_script("document.getElementById('settingsBtn').click()");'''))
    build=Path(os.environ.get('SIDEWIRE_TEST_TARGET',tmp/'build'))
    sp.run(['cargo','build','--locked','--release','--target-dir',build,'--jobs','6'],cwd=copy,check=True,env={**os.environ,'CARGO_TARGET_DIR':str(build)})
    shutil.copyfile(build/'release/sidewire.exe',exe)
    sp.run([system/'Microsoft.NET/Framework64/v4.0.30319/csc.exe','/nologo','/target:winexe','/define:NEXT','/out:'+str(probe),src/'InstallerProbe.cs'],check=True)
    feed(tmp/'portable.json','Portable',probe)
    for v,f in [('1.6.0',exe),('1.7.0',probe)]:
        sp.run(['pwsh','-NoProfile','-File',wix,'-Fixture','-FixtureExe',f,'-FixtureVersion',v],check=True)
    old=src/'Fixture-1.6.0.msi'
    new=src/'Fixture-1.7.0.msi'
    shutil.copyfile(new,tmp/'Sidewire.msi')
    feed(tmp/'update.json','MSI',new)
    if edition=="portable":
        test(exe)
        raise SystemExit(0)
    msi('/i',old)
    try:
        test(installed)
    finally:
        msi('/x',new if installed.exists() and installed.read_bytes()==probe.read_bytes() else old)
    assert not installed.exists()
