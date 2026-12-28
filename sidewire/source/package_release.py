from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
from hashlib import sha256

src=Path(__file__).resolve().parent
out=src.parent/'outputs'
names="""app.js pulse.js pulse.css page.html build.mjs build.rs build.ps1
Cargo.toml Cargo.lock package.json package-lock.json BUILD.md Icon.cs sidewire.ico
InstallerProbe.cs Sidewire.manifest Sidewire.wxs SignFeed.cs UpdatePublic.xml
PretendardVariable.woff2 OFL.txt WebView2-LICENSE.txt WebView2-NOTICE.txt THIRD-PARTY.txt
notices.py installer.ps1 check-installer.ps1 package_release.py 사용법.txt .gitattributes""".split()
def package(name,files):
    path=out/('Sunken-NAS-1.7.0-'+name+'.zip')
    with ZipFile(path,'w',ZIP_DEFLATED,compresslevel=9) as z:
        for member,item in sorted(files.items()):
            z.write(item,member)
    with ZipFile(path) as z:
        assert z.testzip() is None
        assert all(z.read(member)==item.read_bytes() for member,item in files.items())
    print(path.name,len(files),sha256(path.read_bytes()).hexdigest())

sources={name:src/name for name in names}
for pattern in ['src/*.rs','tests/*.js','tests/*.py','tests/feed.json','docs/*.png','icon-*.png']:
    for item in src.glob(pattern):
        sources[item.relative_to(src).as_posix()]=item
package('Source',sources)
package('Windows',{('Sunken-NAS.exe' if f.suffix=='.exe' else 'Sunken-NAS-1.7.0.msi' if f.suffix=='.msi' else f.name):f for f in [out/'Sidewire-1.7.0.msi',out/'Sidewire.exe',src/'사용법.txt',src/'THIRD-PARTY.txt']})
