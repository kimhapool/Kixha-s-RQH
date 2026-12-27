"""Check the last-byte, slow-disk, duplicate and timeout states in the bundled UI."""
from pathlib import Path
from playwright.sync_api import sync_playwright

ui = Path(__file__).resolve().parents[2] / 'outputs' / 'embedded-ui.html'
with sync_playwright() as pw:
    browser = pw.chromium.launch(channel="msedge", headless=True)
    page = browser.new_page()
    page.route('https://sw.localhost/**', lambda r: r.fulfill(body=ui.read_bytes(),content_type='text/html; charset=utf-8'))
    page.add_init_script(r"""
        window.calls=[];
        window.ipc={postMessage:m=>calls.push(m)};
        window.fetch=async u=>{
            calls.push(u);
            if(u.startsWith('/commit'))await new Promise(resolve=>window.finishWrite=resolve);
            return new Response(u.startsWith('/bind')?'0':'sample.bin')
        };
        window.msg=cmd=>window.sidewireMessage('text\tqa\twire|'+JSON.stringify({cmd,id:'a'.repeat(32),name:'sample.bin',size:100768154,hash:'b'.repeat(64)}));
        const interval=window.setInterval;
        window.timers=[];
        window.setInterval=(fn,n,...args)=>{if(n===500)timers.push(fn);return interval(fn,n,...args)};
        window.fastForward=()=>{
            const t=performance.now();
            for(let i=1;i<=7;i++){
                performance.now=()=>t+i*13000;
                timers.forEach(fn=>fn());
            }
        }
    """)
    for slow in [False,True]:
        page.goto('https://sw.localhost/')
        page.evaluate(r"""()=>{
            const m=window.sidewireMessage;
            m('prefs\t\t'+JSON.stringify({initial:true,automatic:true,autostart:false,updates:true,installed:true,folder:'Downloads',error:''}));
            m('request\tqa\twire|26.0.0.1');m('connected\tqa\twire|26.0.0.1|ABCD1234');
            msg('offer');
        }""")
        page.wait_for_function("calls.some(x=>x.includes('\"ok\"'))")
        page.evaluate(r"""window.sidewireMessage('progress\tqa\twire|100768154')""")
        visible=page.locator('#rx').inner_text()
        assert '100.0%' not in visible and '검증 정보 확인 중' in visible,visible
        if slow:
            page.evaluate("msg('end')")
            page.wait_for_function("!!window.finishWrite")
            page.evaluate("fastForward()")
            assert page.evaluate("calls.some(x=>x.includes('\"saving\"'))")
            assert page.locator('#entries').inner_text()==''
            page.evaluate("finishWrite();msg('end')")
            page.wait_for_function("calls.filter(x=>x.includes('\"done\"')).length===2")
            assert page.evaluate("calls.filter(x=>x.startsWith('/commit')).length===1")
            assert page.locator('#entries .entry').count()==1
        else:
            page.evaluate('fastForward()')
            assert page.evaluate("calls.filter(x=>x.includes('\"needEnd\"')).length===6")
            assert not page.evaluate("calls.some(x=>x.includes('/commit')||x.includes('/abort'))")
            assert page.locator('#restore').is_visible()
            assert page.evaluate("window.sidewirePending()")
    browser.close()
    print('PASS receipt states, retry limit, pending transfer retained, delayed commit and idempotent receipt')
