import sys,pathlib
sys.path.insert(0,str(pathlib.Path(__file__).resolve().parents[1]))
from qa import *
with sync_playwright() as p:
 a,b=openapp(p,'msedge'),openapp(p,'chrome')
 connect(a,b)
 b.evaluate("""async()=>{const dir=await navigator.storage.getDirectory();window.fh=await dir.getFileHandle('rate.dat',{create:true});window.showSaveFilePicker=async()=>window.fh}""")
 f=root/'large-test.bin'
 if not f.exists():
    with f.open('wb') as out:
        for i in range(192):out.write(os.urandom(1024*1024))
 a.wait_for_timeout(2400)
 a.set_input_files('#picker',str(f))
 b.locator('#acceptDisk').wait_for()
 start=time.perf_counter()
 b.click('#acceptDisk')
 a.wait_for_timeout(3200)
 shot(a,'speed')
 a.locator('#tx').wait_for(state='hidden',timeout=120000)
 print('average',round(f.stat().st_size/1e6/(time.perf_counter()-start),2),'MB/s',flush=True)
 assert hashlib.sha256(f.read_bytes()).hexdigest() in a.locator('.entry').first.get_attribute('title')
 print(a.locator('#log').text_content(),flush=True)
