"""Restore network permissions without changing the validated v0.2.0 payload."""
from pathlib import Path
import argparse, hashlib, io, json, zipfile
from build_mod import manifest
ROOT=Path(__file__).resolve().parent
def main():
    p=argparse.ArgumentParser()
    p.add_argument('apks',type=Path)
    p.add_argument('--offline-apk',type=Path,default=ROOT.parent/'release/GrowCastle-1.51.12-Offline-v0.2.0.apk')
    args=p.parse_args()
    assert hashlib.sha256(args.offline_apk.read_bytes()).hexdigest()=='983f9d47e856be4f00e7d8bcf61b2d21684e6180475e0e5c5c8457c148e99a1d'
    with zipfile.ZipFile(args.apks) as package:
        with zipfile.ZipFile(io.BytesIO(package.read('base.apk'))) as base:
            xml,removed=manifest(base.read('AndroidManifest.xml'),offline=False)
    count=0
    with zipfile.ZipFile(args.offline_apk) as old,zipfile.ZipFile(ROOT/'unsigned.apk','w') as new:
        for item in old.infolist():
            if item.filename.startswith('META-INF/') and item.filename.upper().endswith(('.RSA','.DSA','.EC','.SF','MANIFEST.MF')):continue
            data=xml if item.filename=='AndroidManifest.xml' else old.read(item)
            new.writestr(item,data)
            if item.filename!='AndroidManifest.xml':count+=1
    result={'unchanged_payload_entries':count,'restored_permissions':['android.permission.INTERNET','android.permission.ACCESS_NETWORK_STATE'],'removed_nodes':removed}
    (ROOT/'network-build.json').write_text(json.dumps(result,indent=2),'utf8')
    print(json.dumps(result))
if __name__=='__main__':main()
