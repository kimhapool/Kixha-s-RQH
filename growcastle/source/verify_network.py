from pathlib import Path
import zipfile,hashlib,json,subprocess
r=Path.cwd(); old=r.parent/'release/GrowCastle-1.51.12-Offline-v0.2.0.apk'; new=r/'GrowCastle-1.51.12-Network-v0.3.0.apk'
with zipfile.ZipFile(old) as a,zipfile.ZipFile(new) as b:
 assert b.testzip() is None
 changed=[n for n in a.namelist() if not n.startswith('META-INF/') and a.read(n)!=b.read(n)]
 assert changed==['AndroidManifest.xml'],changed
 assert set(a.namelist())==set(b.namelist())
tools=Path(r'C:\Users\rhkim\Desktop\CodexWork\2026-10-18\new-chat\BattleCatsUnitStudio\tools\android')
sigs=[]
for apk in [old,new]:
 s=subprocess.check_output(['java','-jar',str(tools/'lib/apksigner.jar'),'verify','--print-certs',str(apk)],text=True)
 sigs.append(next(x for x in s.splitlines() if 'certificate SHA-256 digest' in x))
assert sigs[0]==sigs[1]
p=subprocess.check_output([str(tools/'aapt.exe'),'dump','permissions',str(new)],text=True)
assert "name='android.permission.INTERNET'" in p and "name='android.permission.ACCESS_NETWORK_STATE'" in p
assert 'BILLING' not in p and 'AD_ID' not in p
(r/'network-permissions.txt').write_text(p,'utf8')
result={'sha256':hashlib.sha256(new.read_bytes()).hexdigest(),'changed_entries':changed,'same_signer':True,'zip_check':True,'size':new.stat().st_size}
(r/'network-verification.json').write_text(json.dumps(result,indent=2),'utf8');print(result)
