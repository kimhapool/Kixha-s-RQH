from qa import *
with sync_playwright() as p:
    a=openapp(p,'msedge')
    assert a.locator('#tabs').is_hidden()
    a.route('https://app.sidewire.test/**',lambda r:r.fulfill(path=root.parent/'outputs/Sidewire.html',content_type='text/html; charset=utf-8'))
    a.add_init_script("""window.commands=[];window.chrome.webview={
       addEventListener:(n,f)=>window.push=(k,v)=>f({data:k+'\\tlocal\\t'+v}),
       postMessage:s=>commands.push(s)}""")
    a.goto('https://app.sidewire.test/Sidewire.html')
    a.evaluate("""push('prefs',JSON.stringify({automatic:false,autostart:true,folder:'다운로드\\\\Sidewire',error:'',initial:true}))""")
    a.click('#settingsBtn')
    assert not a.evaluate('window.sidewirePrepareUpdate()')
    a.wait_for_timeout(650)
    shot(a,'settings-light')
    a.click('#autoToggle')
    assert a.evaluate('commands.pop()')=='pref\tauto\t1'
    a.evaluate("""push('prefs',JSON.stringify({automatic:true,autostart:true,folder:'다운로드\\\\Sidewire',error:''}))""")
    a.set_viewport_size(dict(width=360,height=680))
    a.emulate_media(color_scheme='dark')
    a.wait_for_timeout(250)
    shot(a,'settings-dark')
    assert a.evaluate("document.querySelector('#settings').clientWidth>=document.querySelector('#settings').scrollWidth")
    a.click('#settingsClose')
    a.set_viewport_size(dict(width=874,height=792))
    a.emulate_media(color_scheme='light')
    a.click('#tabVpn')
    assert a.evaluate("commands.pop()")== 'start\t\t'
    def publish(rows):
        a.evaluate('data=>push("list",JSON.stringify(data))',dict(ip='26.0.0.1',tree=True,self='내 노트북',rows=rows))
    rows=[dict(ip='26.0.0.'+str(i+2),state=state,name=name,groups=g)
          for i,(state,name,g) in enumerate([('online','하늘',['디자인']),('ready','Juno',['개발팀','디자인']),('busy','Seoul PC',['개발팀']),('unknown','미확인',['기타'])])]
    publish(rows)
    assert a.locator('.peer').count()==3 and a.locator('.peer button:enabled').count()==1
    assert '미확인' not in a.inner_text('#roster')
    a.wait_for_timeout(230)
    shot(a,'rvdesktop')
    a.select_option('#vpnGroup','개발팀')
    assert a.locator('.peer').count()==2
    a.select_option('#vpnGroup','')
    a.click('#addVpn')
    a.fill('#vpnIp','26.0.0.8')
    a.click('#probeIp')
    assert a.evaluate('commands.pop()')=='add\t\t26.0.0.8'
    a.set_viewport_size(dict(width=360,height=780))
    a.emulate_media(color_scheme='dark')
    a.wait_for_timeout(250)
    shot(a,'rvmobile')
    rows[0]['name']='a'*96+'<b>'
    rows[1]['groups']=['팀'*96]
    publish(rows)
    for width in [320,360,540,551,650,890]:
        a.set_viewport_size(dict(width=width,height=660))
        assert a.evaluate("document.documentElement.scrollWidth<=innerWidth && document.querySelector('#roster').scrollWidth<=document.querySelector('#roster').clientWidth"),width
    assert not a.locator('#roster b').count()
    a.click('.peer.ready button')
    assert a.evaluate('commands.pop()')=='dial\t\t26.0.0.3'
    a.evaluate("push('request','k|26.0.0.3')")
    assert a.evaluate('commands.pop()')=='yes\tk\t'
    assert a.locator('#vpnAccept').is_hidden()
    a.evaluate("push('ended','k|요청 종료')")
    a.evaluate("push('prefs',JSON.stringify({automatic:false,autostart:true,folder:'Downloads',error:''}))")
    a.evaluate("push('request','manual|26.0.0.3')")
    assert not a.evaluate('window.sidewirePrepareUpdate()')
    assert a.evaluate('commands.pop()').startswith('notice\trequest\t')
    a.click('#vpnAccept')
    assert a.evaluate('commands.pop()')=='yes\tmanual\t'
    a.evaluate("push('ended','manual|요청 종료')")
    publish([])
    assert a.locator('.peer').count()==0
    a.evaluate("push('fault','라드민 연결 확인')")
    assert a.locator('#problem').is_visible()
    a.click('#refreshVpn')
    assert a.evaluate("commands.pop()")== 'start\t\t'
    a.click('#tabDirect')
    assert a.evaluate("window.sidewirePrepareUpdate() && document.body.inert")
    a.evaluate("window.sidewireReleaseUpdate()")
    a.click('#join')
    assert not a.evaluate("window.sidewirePrepareUpdate()")
    a.click('#back')
    assert a.locator('#start').is_visible() and not errors
    print('PASS Radmin UI, group, IP, narrow viewports, filters, retry, fallback')
