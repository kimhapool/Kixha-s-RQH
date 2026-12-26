import sys,os,subprocess,time,pathlib,hashlib,tempfile
base=pathlib.Path(__file__).resolve().parents[2]
if 'rate' in sys.argv:os.environ['SIDEWIRE_QA_RATE']='1'
exe=base/'target/release/sidewire.exe'
with tempfile.TemporaryDirectory(dir=base) as tmp:
 paths=[pathlib.Path(tmp)/x for x in 'ab']
 procs=[]
 for role,p in zip('ab',paths):
    p.mkdir()
    if role=='b':(p/'auto.enabled').touch()
    with (p/('sample.bin' if role=='a' else 'b.bin')).open('wb') as f:
        data=bytes(i%251 for i in range(1048576))
        for _ in range(256 if role=='a' else 64):f.write(data)
    procs.append(subprocess.Popen([exe],env={**os.environ,'SIDEWIRE_QA_ROLE':role,'SIDEWIRE_QA_ROOT':str(p)},creationflags=subprocess.CREATE_NO_WINDOW))
 try:
    for _ in range(145):
        if all(t.poll()!=None for t in procs):break
        if any(any((p/f).exists() and 'Timeout' in (p/f).read_text('utf8') for f in ['fatal.log','run.log']) for p in paths):break
        time.sleep(1)
 finally:
    for t in procs:
        if t.poll()==None:t.kill()
        t.wait()
    for p in paths:
        for f in p.glob('*.log'):print(p.name,f.name,f.read_text('utf8'),flush=True)
    time.sleep(1)
 for i,p in enumerate(paths):
    received=p/'received'/(['b.bin','sample.bin'][i])
    h=hashlib.sha256()
    block=bytes(n%251 for n in range(1048576))
    for _ in range([64,256][i]):h.update(block)
    with received.open('rb') as f:assert hashlib.file_digest(f,'sha256').digest()==h.digest()
    if 'rate' in sys.argv:
        duplicate=received.with_name(received.stem+' (1)'+received.suffix)
        with duplicate.open('rb') as f:assert hashlib.file_digest(f,'sha256').digest()==h.digest()
        assert 'duplex PASS' in (p/'run.log').read_text('utf8')
    assert not (p/'Sidewire.lnk').exists()
    assert 'PASS' in (p/'run.log').read_text('utf8')
 print('Both SHA-256 OK')
