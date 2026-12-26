from pathlib import Path
import os
from playwright.sync_api import sync_playwright
src=Path(__file__).resolve().parents[1]
out=src/'docs'
out.mkdir(exist_ok=True)
with sync_playwright() as sync:
 b=sync.chromium.launch(channel='msedge',headless=True)
 p=b.new_page(viewport={'width':1040,'height':706})
 p.route('https://sw.localhost/**',lambda r:r.fulfill(body=(src.parent/'outputs/embedded-ui.html').read_bytes(),content_type='text/html; charset=utf-8'))
 p.add_init_script('window.ipc={postMessage(){}};window.chrome.webview=new EventTarget()')
 p.goto('https://sw.localhost/')
 p.evaluate("document.fonts.ready")
 p.evaluate("""window.sidewireMessage('prefs\\t\\t'+JSON.stringify({initial:true,automatic:false,autostart:true,updates:true,installed:true,folder:'다운로드 / Sidewire',error:''}))""")
 def shot(name):
    p.wait_for_timeout(460)
    p.screenshot(path=str(out/(name+'.png')))
 assert p.locator('#vpn').is_visible()
 assert p.locator('#vpn h1').evaluate('el=>parseFloat(getComputedStyle(el).fontSize) / parseFloat(getComputedStyle(document.body).fontSize) >= 1.25')
 assert p.locator('#tabs,#pair,#invite').count()==0
 p.click('#settingsBtn')
 assert p.locator('.credits').inner_text().endswith('기여 : kophelthyst, jini0407')
 assert p.evaluate("window.sidewirePrepareUpdate()")
 p.evaluate("window.sidewireReleaseUpdate()")
 shot('settings')
 p.evaluate(r'''window.sidewireMessage('prefs\t\t'+JSON.stringify({initial:true,automatic:false,autostart:true,updates:true,installed:false,folder:'다운로드 / Sidewire',error:''}))''')
 assert p.locator('#updatesToggle').is_enabled()
 assert '포터블' in p.locator('#updatesText').inner_text()
 assert p.evaluate("window.sidewirePrepareUpdate()")
 p.evaluate("window.sidewireReleaseUpdate()")
 p.click('#settingsClose')
 p.evaluate("window.sidewireMessage('fault\\tpreview\\tRadmin VPN을 켜고 네트워크에 연결하세요.')")
 assert p.locator('#problem').is_visible()
 p.evaluate("""window.sidewireMessage('list\\tpreview\\t'+JSON.stringify({ip:'26.0.0.1',self:'Studio',rows:['Juno','Haru','Mina','Eden'].map((name,i)=>({ip:'26.0.0.'+(i+2),name,groups:['Studio'],state:['ready','ready','busy','online'][i]}))}))""")
 assert p.locator('#roster button:enabled').count()==2
 shot('radmin')
 p.evaluate(r'''window.sidewireMessage('request\tpreview\tsession|26.0.0.1')''')
 assert not p.evaluate('window.sidewirePrepareUpdate()')
 p.evaluate(r'''window.sidewireMessage('connected\tpreview\tsession|26.0.0.1|ABCD EFGH')''')
 assert p.locator('#transfer').is_visible()
 assert not p.evaluate('window.sidewirePrepareUpdate()')
 p.click('#leave')
 for w,h in [(390,730),(768,570),(1280,800)]:
    p.set_viewport_size(dict(width=w,height=h))
    assert p.evaluate('document.documentElement.scrollWidth<=innerWidth')
 b.close()

