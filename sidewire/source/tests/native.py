import sys,os,subprocess,time,pathlib,hashlib,tempfile,random
base=pathlib.Path(__file__).resolve().parents[2]
if 'rate' in sys.argv:os.environ['SIDEWIRE_QA_RATE']='1'
profile=next((p for p in ['shared','text','mixed','thin','stall'] if p in sys.argv),None)
if profile:
    os.environ['SIDEWIRE_QA_SHARED']='120000' if profile=='thin' else '1000000'
    os.environ['SIDEWIRE_QA_DELAY']='1'
short=bool(profile) or any(m in sys.argv for m in ['loss','limit','noextra','sealonly','empty','big'])
if short:os.environ['SIDEWIRE_QA_SHORT']='1'
sizes=[100768154,8388609] if short else [256*1048576,64*1048576]
if 'empty' in sys.argv:sizes=[0,1]
if 'big' in sys.argv:sizes=[2_500_000_000,8388609]
if profile: sizes=[1024*1024+717,524288+1] if profile=='thin' else [6*1048576+717,4*1048576+1]
def blocks(n):
    rng=random.Random(n)
    if 'big' in sys.argv or 'rate' in sys.argv or 'limit' in sys.argv or not short:
        for k in range(0,n,1048576):yield rng.randbytes(min(1048576,n-k))
        return
    if profile:
        for k in range(0,n,65536):
            length=min(65536,n-k)
            if profile=='text' or (profile=='mixed' and (k//1048576)%2==0):
                row=(str(k)+',frame,1920,1080,asset,group,track,object,0.75,0.50,0.25\n').encode()
                yield (row*(1+length//len(row)))[:length]
            else:
                yield rng.randbytes(length)
        return
    # Distinct blocks also detect an accidental lane reordering.
    for i in range((n+262143)//262144):
        yield bytes([i%251])*min(262144,n-i*262144)
for option in ('single','limit','stall','delay','loss','noextra','sealonly'):
    if option in sys.argv:os.environ['SIDEWIRE_QA_'+option.upper()]='1'
exe=base/'target/release/sidewire.exe'
if 'reference' in sys.argv:exe=base/'outputs/control.exe'
with tempfile.TemporaryDirectory(dir=base) as tmp:
 paths=[pathlib.Path(tmp)/x for x in 'ab']
 procs=[]
 for role,p in zip('ab',paths):
    p.mkdir()
    if role=='b':(p/'auto.enabled').touch()
    with (p/('sample.bin' if role=='a' else 'b.bin')).open('wb') as f:
        for block in blocks(sizes[role=='b']):f.write(block)
    program=base/'outputs/legacy.exe' if 'legacy-'+role in sys.argv else exe
    procs.append(subprocess.Popen([program],env={**os.environ,'SIDEWIRE_QA_BYTES':','.join(map(str,sizes)),'SIDEWIRE_QA_ROLE':role,'SIDEWIRE_QA_ROOT':str(p)},creationflags=subprocess.CREATE_NO_WINDOW))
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
    for block in blocks(sizes[1-i]):h.update(block)
    log=(p/'run.log').read_text('utf8')
    if profile and 'reference' not in sys.argv and 'noextra' not in sys.argv:
        assert 'first batch ' in log
        if profile=='mixed' and 'rate' not in sys.argv:assert '전송 압축 절감' in log,log
        if profile in ('shared','thin','stall'):assert '전송 압축 절감' not in log,log
    if 'sealonly' in sys.argv:
        assert 'omit end' in log and '완료 확인 재시도' not in log,log
    if 'loss' in sys.argv:
        assert 'omit seal' in log and 'omit end' in log and 'omit done' in log and '완료 확인 재시도' in log,log
    if not any(arg.startswith('legacy') for arg in sys.argv):
        if 'single' in sys.argv or 'noextra' in sys.argv:assert 'TLS ×' not in log
        else:assert 'TLS ×' in log
    assert not list((p/'received').glob('*.part'))
    with received.open('rb') as f:assert hashlib.file_digest(f,'sha256').digest()==h.digest()
    if 'rate' in sys.argv:
        duplicate=received.with_name(received.stem+' (1)'+received.suffix)
        with duplicate.open('rb') as f:assert hashlib.file_digest(f,'sha256').digest()==h.digest()
        assert 'duplex PASS' in (p/'run.log').read_text('utf8')
    assert not (p/'Sidewire.lnk').exists()
    assert 'PASS' in (p/'run.log').read_text('utf8')
 print('Both SHA-256 OK')
