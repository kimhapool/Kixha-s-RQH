"""Render the embedded production bundle with sample IPC messages and dummy files."""
from pathlib import Path
from playwright.sync_api import sync_playwright
import json
source=Path(__file__).resolve().parents[1]
out=source.parent/'outputs'/'screens'
out.mkdir(exist_ok=True,parents=True)
with sync_playwright() as pw:
    browser=pw.chromium.launch(channel='msedge',headless=True)
    p=browser.new_page(viewport={'width':1100,'height':820},device_scale_factor=1.25)
    p.route('https://sw.localhost/**',lambda r:r.fulfill(body=(source.parent/'outputs/embedded-ui.html').read_bytes(),content_type='text/html; charset=utf-8'))
    p.add_init_script(r"""
    window.posts=[];window.ipc={postMessage:x=>posts.push(x)};
    window.fetch=async(url,o)=>{
        if(url.startsWith('/choose/'))return new Response(JSON.stringify({name:'Sunken - master.mov',size:1073741824}));
        if(url.startsWith('/stream/'))return new Response('');
        if(url.startsWith('/commit/')){await new Promise(resolve=>window.writeOK=resolve);return new Response('Materials.zip')}
        if(url.startsWith('/bind/'))return new Response(String(window.prefix||0));
        return new Response('');
    };
    window.msg=(op,value)=>sidewireMessage(op+'\tqa\twire|'+value);
    window.packet=(cmd,obj={})=>msg('text',JSON.stringify({cmd,id:'a'.repeat(32),...obj}));
    window.confirm=()=>true
    """)
    p.on('pageerror',lambda e:print('SCRIPT ERROR',str(e)))
    def send(k,v):p.evaluate("v=>sidewireMessage(v)",k+'\tqa\t'+v)
    def click(id):p.locator('#'+id).click(timeout=3000)
    def init():
        p.goto('https://sw.localhost/')
        p.evaluate('document.fonts.ready')
        send('prefs',json.dumps(dict(initial=True,automatic=False,autostart=True,updates=True,installed=True,folder='다운로드 / Sidewire',error='')))
    def shot(name):
        p.wait_for_timeout(330)
        assert p.evaluate('document.documentElement.scrollWidth<=innerWidth'),name
        p.screenshot(path=out/(name+'.jpg'),type='jpeg',quality=94,animations="disabled")
    def roster(stress=False):
        names=['Studio 01','Edit 02'] if not stress else ['Team Studio — 편집과 컬러 그레이딩을 담당하는 보조 노트북 (서브 프로젝트) • Windows','진']
        send('list',json.dumps(dict(ip='26.0.0.1',self='Studio',rows=[dict(ip='26.0.0.'+str(i+2),name=n,groups=['Sunken Team'],state='ready' if i==0 else 'busy') for i,n in enumerate(names)])))
    def connect():
        p.evaluate("msg('request','26.0.0.2');msg('connected','26.0.0.2|A1B2C3D4');msg('lanes','6');msg('adaptive','1')")
    init()
    shot('01-start')
    send('fault','Radmin VPN을 켜고 네트워크에 연결하세요.')
    shot('02-offline')
    init()
    send('list',json.dumps(dict(ip='26.0.0.1',self='Studio',rows=[])))
    shot('03-empty')
    click('recent');shot('04-empty-history');click('exitHistory')
    roster();shot('05-members')
    click('addVpn');p.fill('#vpnIp','26.0.0.2');shot('06-address');click('addVpn')
    click('settingsBtn');shot('07-settings-credits')
    send('update','연결과 전송이 끝나면 업데이트합니다.');shot('08-update');click('settingsClose')
    click('how');shot('09-help');click('close')
    p.evaluate("msg('calling','26.0.0.2')");shot('10-dial');p.evaluate("msg('ended','연결 요청 취소')")
    p.evaluate("msg('request','26.0.0.2')");shot('11-request');click('vpnAccept')
    p.evaluate("msg('connected','26.0.0.2|A1B2C3D4');msg('lanes','6');msg('adaptive','1')")
    shot('12-transfer')
    click('drop');shot('13-wait')
    p.evaluate(r"""()=>{
       const offer=JSON.parse(posts.find(x=>x.includes('"cmd":"offer"')).split('\t')[2]);
       window.tid=offer.id;packet('ok',{id:tid,offset:0})
    }""")
    p.wait_for_selector('#pause',timeout=2000)
    click('pause');shot('14-paused');click('pause')
    p.evaluate("packet('offer',{name:'Materials.zip',size:8388608})");shot('15-accept')
    click('acceptRam')
    p.wait_for_timeout(100)
    for i in range(1,10):
        p.evaluate("i=>{msg('progress',String(393216*i));packet('ack',{id:tid,offset:i*262144})}",i)
        p.wait_for_timeout(135)
    shot('16-duplex')
    p.evaluate("msg('ended','연결이 끊겼습니다. 같은 상대에게 다시 연결해 이어받으세요.')")
    shot('17-interrupted')
    connect();p.evaluate("window.prefix=3538944;packet('offer',{name:'Materials.zip',size:8388608})")
    shot('18-resume')
    click('resumeRx');p.wait_for_timeout(200)
    p.evaluate("msg('progress','8388608')");shot('19-verifying')
    p.evaluate("packet('end',{hash:'b'.repeat(64)})");p.wait_for_function('!!window.writeOK')
    shot('20-saving')
    p.evaluate("writeOK()");p.wait_for_selector('#entries .entry')
    click('canceltx');shot('21-saved')
    click('recent');shot('22-history');click('exitHistory')
    click('diagnose');shot('23-diagnostics');click('close')
    p.evaluate("sidewireMessage('drag\\tinvalid')");shot('24-invalid')
    click('leave');roster(True)
    for w,h in [(390,730),(768,570),(1366,768)]:
        p.set_viewport_size(dict(width=w,height=h))
        assert p.evaluate('document.documentElement.scrollWidth<=innerWidth'),w
    shot('25-long-name')
    p.set_viewport_size(dict(width=1050,height=810))
    init();roster();connect()
    p.evaluate("window.prefix=0;packet('offer',{name:'부산 야경 — 2026년 12월 (촬영 원본) — 부산항대교 2160p 카메라 B 최종본.mp4',size:268435456})")
    click('acceptRam')
    for i in range(1,9):
        p.evaluate("i=>msg('progress',String(16384*i))",i);p.wait_for_timeout(215)
    assert p.locator('#rxUnit').inner_text()=='KB/s'
    assert '0.1% 미만' in p.locator('#rx').inner_text()
    shot('26-slow')
    p.evaluate("packet('end',{hash:'invalid'})")
    assert p.locator('#problem').is_visible()
    shot('27-integrity')
    click('leave')
    p.evaluate("sidewireMessage('prefs\\tqa\\t'+JSON.stringify({initial:true,automatic:true,autostart:false,updates:true,installed:false,folder:'다운로드 / Sidewire',error:''}))")
    click('settingsBtn');shot('28-portable')
    send('update','설치 실패 · 15분 후 재시도합니다. Updates 폴더의 로그를 확인하세요.');shot('29-update-error')
    browser.close()
    print('PASS 29 views')
