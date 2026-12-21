from pathlib import Path
from playwright.sync_api import sync_playwright,expect
import os,hashlib,sys,json,time,threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
root=Path(__file__).resolve().parent
os.chdir(root)
url=(root.parent/'outputs/Sidewire.html').as_uri()
errors=[]
def shot(p,name):p.screenshot(path=name+'.png',full_page=True)
def fail(p):
    print(p.locator("body").inner_text(),p.locator('#log').text_content(),flush=True)
def openapp(p,brand):
    br=p.chromium.launch(channel=brand,headless=True)
    ctx=br.new_context(viewport={'width':874,'height':792},accept_downloads=True,color_scheme='light')
    page=ctx.new_page()
    page.on("pageerror",lambda e:(errors.append(str(e)),print(brand,e,flush=True)))
    page.on("console",lambda e:print(brand,e.type,e.text[:130],flush=True) if e.type in ('warning','error') else None)
    if 'full' in sys.argv and brand=='chrome':
        class Handler(BaseHTTPRequestHandler):
            def do_GET(self):
                data=(root.parent/'outputs/Sidewire.html').read_bytes()
                self.send_response(200);self.send_header('Content-Type','text/html; charset=utf-8')
                self.end_headers();self.wfile.write(data)
        s=ThreadingHTTPServer(('127.0.0.1',0),Handler)
        threading.Thread(target=s.serve_forever,daemon=True).start()
        page.goto('http://127.0.0.1:%s/'%s.server_port)
    else:page.goto(url)
    page.set_default_timeout(20000)
    print(brand,br.version,page.title(),page.evaluate('!!window.showSaveFilePicker'),flush=True)
    return page
def connect(a,b):
    a.click('#invite');b.click('#join')
    a.locator('#copy').wait_for()
    offer=a.input_value('#localCode')
    print('Offer length',len(offer),flush=True)
    b.fill('#remoteCode',offer);b.click('#apply')
    b.locator('#copy').wait_for()
    ans=b.input_value('#localCode')
    print('Answer length',len(ans),flush=True)
    a.fill('#remoteCode',ans);shot(a,'pair')
    a.click('#apply')
    for page in (a,b):page.locator('#transfer').wait_for()
    assert a.inner_text('#verify')==b.inner_text('#verify')
    a.wait_for_timeout(450)
    print(a.inner_text('#route'),a.locator('#log').text_content(),flush=True)
def send(a,b,name,data):
    a.set_input_files('#picker',{'name':name,'mimeType':'application/octet-stream','buffer':data})
    b.click('#acceptRam')
    sel='#entries .entry:first-child a'
    b.locator(sel).wait_for()
    with b.expect_download() as dl:b.click(sel)
    f=dl.value
    assert f.path().read_bytes()==data and f.suggested_filename==name
    expect(a.locator('#tx')).to_be_hidden(timeout=5000)
    assert hashlib.sha256(data).hexdigest() in a.locator('.entry').first.get_attribute('title')
    print('OK',len(data),'bytes SHA256',hashlib.sha256(data).hexdigest()[:12],flush=True)
def full(a,b):
    a.set_input_files('#picker',{'name':'거절.dat','mimeType':'application/octet-stream','buffer':b'blocked'})
    b.click('#cancelrx')
    a.locator('#tx').wait_for(state="hidden")
    print('Reject OK',flush=True)
    b.evaluate("""async()=>{const dir=await navigator.storage.getDirectory();
    window.fh=await dir.getFileHandle('transfer.dat',{create:true});window.showSaveFilePicker=async()=>window.fh}""")
    f=root/'large-test.bin'
    d=hashlib.sha256()
    with f.open('wb') as out:
        for i in range(144):
            data=os.urandom(1024**2);d.update(data);out.write(data)
    a.set_input_files('#picker',str(f))
    b.click('#acceptDisk');a.click('#pause')
    expect(a.locator('#pause')).to_have_text('계속 보내기')
    a.wait_for_timeout(700)
    a.click('#pause')
    b.wait_for_function("document.querySelector('#rx .count')?.textContent.includes('MiB /')",timeout=40000)
    a.click('#pause');a.wait_for_timeout(500)
    print('PAUSE',b.inner_text('#rx'),flush=True)
    shot(b,'paused')
    a.once('dialog',lambda dialog:dialog.accept());a.click('#leave')
    b.locator('#start').wait_for()
    connect(a,b)
    a.click('#resumeTx');b.click('#resumeRx')
    a.locator('#tx').wait_for(state='hidden',timeout=120000)
    digest=b.evaluate("""async()=>{const f=await window.fh.getFile();const h=await crypto.subtle.digest("SHA-256",await f.arrayBuffer());return [...new Uint8Array(h)].map(v=>v.toString(16).padStart(2,'0')).join('')}""")
    print('OPFS DISK',digest,d.hexdigest(),flush=True)
    assert digest==d.hexdigest()
    print(a.locator('#log').text_content(),flush=True)
    b.set_input_files('#picker',{'name':'키'*165+'.txt','mimeType':'text/plain','buffer':b'a'*1001})
    a.locator('#acceptRam').wait_for()
    for x in a,b:
        assert x.evaluate('document.documentElement.scrollWidth<=innerWidth')
    b.click('#canceltx')
    a.locator('#rx').wait_for(state='hidden')
    print('CANCEL OK',flush=True)
    send(b,a,'재연결 후 전송.txt',b'hi')
    lost=b'preserve-me'
    a.set_input_files('#picker',{'name':'보관.txt','mimeType':'text/plain','buffer':lost})
    b.click('#acceptRam')
    b.locator('#entries .entry:first-child a').wait_for()
    a.locator('#tx').wait_for(state='hidden')
    a.click('#leave');b.locator('#start').wait_for()
    with b.expect_download() as dl:b.click('#entries .entry:first-child a')
    assert dl.value.path().read_bytes()==lost
    print('DOWNLOAD AFTER DISCONNECT OK',flush=True)
    connect(b,a)
    a.evaluate("""()=>{let orig=RTCDataChannel.prototype.send;RTCDataChannel.prototype.send=function(d){if(typeof d==='string'&&d.includes('"cmd":"end"')){let m=JSON.parse(d);m.hash='x';d=JSON.stringify(m)}return orig.call(this,d)}}""")
    a.set_input_files('#picker',{'name':'wrong.bin','mimeType':'application/octet-stream','buffer':b'x'*20000})
    b.click('#acceptRam')
    expect(b.locator('#problem')).to_contain_text('검증에 실패')
    print('WRONG HASH REJECTED',flush=True)
def run(p):
    a=openapp(p,'msedge')
    b=openapp(p,'chrome')
    try:
        shot(a,'start')
        b.set_viewport_size({'width':363,'height':730});b.emulate_media(color_scheme='dark');shot(b,'mobile')
        b.click('#join');b.fill('#remoteCode','INVALID');b.click('#apply');expect(b.locator('#problem')).not_to_be_empty()
        b.click('#back')
        connect(a,b)
        shot(a,'connected')
        send(a,b,'테스트 23.bin',os.urandom(3*1024**2+13))
        send(b,a,'기록.txt','안녕하세요!'.encode())
        send(a,b,'empty.bin',b'')
        shot(b,'records')
        if 'full' in sys.argv:full(a,b)
        assert not errors,errors
    except Exception:
        for page in [a,b]:
            fail(page);shot(page,'error'+str(page==a))
        raise
if __name__=='__main__':
    with sync_playwright() as p:run(p)
