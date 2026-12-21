from qa import *
with sync_playwright() as p:
    a=openapp(p,'msedge');b=openapp(p,'chrome')
    f=Path(os.environ['SW_EXTRACT'])
    assert f.read_bytes()==(root.parent/'outputs/Sidewire.html').read_bytes()
    a.goto(f.as_uri())
    b.set_viewport_size({'width':320,'height':740})
    b.emulate_media(color_scheme='dark',reduced_motion='reduce')
    a.click('#how');a.keyboard.press('Escape')
    b.click('#join');b.fill('#remoteCode','SW1I.wrong')
    b.click('#apply');expect(b.locator('#problem')).to_contain_text('코드를 읽을 수 없습니다.')
    b.click('#back')
    connect(a,b)
    data=[os.urandom(1024*1024+7),os.urandom(1024*1024*2+33)]
    for i,page in enumerate([a,b]):
        page.set_input_files('#picker',{'name':'P2P-'+str(i)+'.bin','mimeType':'application/octet-stream','buffer':data[i]})
    for page in (a,b):
        page.locator('#acceptRam').wait_for()
        assert page.evaluate('document.documentElement.scrollWidth <= innerWidth')
        page.click('#acceptRam')
    for i,page in enumerate([a,b]):
        page.locator('#tx').wait_for(state='hidden')
        page.locator('#rx').wait_for(state='hidden')
        with page.expect_download() as dl:page.locator('#entries a').click()
        assert dl.value.path().read_bytes()==data[1-i]
        page.click('#diagnose')
        print(page.locator('#log').text_content())
        assert 'SW1I.' not in page.inner_text('#log')
        page.keyboard.press('Escape')
        page.click('#clear')
        expect(page.locator('#history')).to_be_hidden()
    print('Both local files / simultaneous bidirectional transfers verified. Errors',errors)
    assert not errors
