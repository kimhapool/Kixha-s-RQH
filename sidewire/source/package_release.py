from pathlib import Path
from zipfile import ZipFile,ZIP_DEFLATED
from hashlib import sha256
here=Path(__file__).parent
out=here.parent/'outputs'
def package(name,paths):
    with ZipFile(out/name,'w',ZIP_DEFLATED,compresslevel=9) as z:
        for path in paths:
            z.write(path,path.name)
    with ZipFile(out/name) as z:
        assert z.testzip() is None
        assert all(z.read(path.name)==path.read_bytes() for path in paths)
        print(name, (out/name).stat().st_size,z.namelist())
    print(sha256((out/name).read_bytes()).hexdigest())
readme=here/'사용법.txt'
readme.write_bytes(readme.read_text(encoding='utf-8-sig').replace('\n','\r\n').encode('utf-8-sig'))
package('Sidewire-1.3.0-Windows.zip',[out/'Sidewire-1.3.0.msi',out/'Sidewire.html',readme,here/'sdk/LICENSE.txt',here/'sdk/NOTICE.txt'])
package('Sidewire-1.3.0-Source.zip',[here/s for s in ['app.js','page.html','Launcher.cs','Desktop.cs','Radmin.cs','Roster.cs','Icon.cs','Sidewire.manifest','build.mjs','build.ps1','package.json','package-lock.json','qa.py','check_pair.py','roster_ui.py','NativeCheck.cs','check-native.ps1','VpnCheck.cs','RosterCheck.cs','check-vpn.ps1','BUILD.md','package_release.py','사용법.txt','Sidewire.wxs','installer.ps1','Updater.cs','UpdatePublic.xml','SignFeed.cs','UpdateCheck.cs','check-update.ps1','check-installer.ps1','InstallerProbe.cs']])
