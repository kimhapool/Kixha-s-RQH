"""Extract only the two required APKs from the supplied 1.51.12 APKS."""
from pathlib import Path
import argparse,zipfile,hashlib
p=argparse.ArgumentParser();p.add_argument('apks',type=Path);args=p.parse_args()
root=Path(__file__).resolve().parent
with zipfile.ZipFile(args.apks) as z:
    base=z.read('base.apk');split=z.read('split_config.arm64_v8a.apk')
import io
with zipfile.ZipFile(io.BytesIO(split)) as z:lib=z.read('lib/arm64-v8a/libil2cpp.so')
assert hashlib.sha256(lib).hexdigest()=='22a6b4fcda1f5e78ce9b6d772db0280690cc57d57a1829b83975c7ee238c10e1','Unsupported original game version'
for name,data in [('base.apk',base),('split_config.arm64_v8a.apk',split),('libil2cpp.so',lib)]:
    (root/name).write_bytes(data)
print('Prepared GrowCastle 1.51.12 ARM64 inputs')
