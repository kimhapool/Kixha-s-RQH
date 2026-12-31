from pathlib import Path
import struct, hashlib, json, zipfile
from elftools.elf.elffile import ELFFile
from capstone import Cs, CS_ARCH_ARM64, CS_MODE_ARM

ROOT = Path(__file__).resolve().parent
RET = 0xD65F03C0
def words(*values):
    return struct.pack('<' + 'I' * len(values), *values)

def string_pool(chunk):
    _, header, _ = struct.unpack_from('<HHI', chunk)
    count, _, flags, start, _ = struct.unpack_from('<5I', chunk, 8)
    def length(p, utf8):
        if utf8:
            a=chunk[p]; p+=1
            if a & 128: a=((a & 127)<<8)|chunk[p]; p+=1
        else:
            a=struct.unpack_from('<H',chunk,p)[0]; p+=2
            if a & 32768: a=((a & 32767)<<16)|struct.unpack_from('<H',chunk,p)[0]; p+=2
        return a,p
    result=[]
    for i in range(count):
        p=start+struct.unpack_from('<I',chunk,header+i*4)[0]
        n,p=length(p,bool(flags & 256))
        if flags & 256:
            n,p=length(p,True); result.append(chunk[p:p+n].decode('utf8'))
        else: result.append(chunk[p:p+n*2].decode('utf-16-le'))
    return result

def manifest(data, offline=True):
    output=[]; p=8; skip=0; changes=[]
    while p<len(data):
        kind,header,size=struct.unpack_from('<HHI',data,p)
        assert size>=8 and p+size<=len(data)
        c=bytearray(data[p:p+size]); p+=size
        if kind==1: pool=string_pool(c)
        if skip:
            if kind==0x102: skip+=1
            elif kind==0x103: skip-=1
            continue
        if kind==0x102:
            tag=pool[struct.unpack_from('<I',c,20)[0]]
            offset,attrsize,count=struct.unpack_from('<HHH',c,24)
            assert attrsize==20
            attrs=[c[16+offset+i*20:16+offset+(i+1)*20] for i in range(count)]
            def name(a): return pool[struct.unpack_from('<I',a,4)[0]]
            def value(a):
                raw=struct.unpack_from('<I',a,8)[0]
                return pool[raw] if raw!=0xffffffff else None
            named={name(a):value(a) for a in attrs}
            n=named.get('name','') or ''
            blocked=['com.android.vending.BILLING','com.google.android.gms.permission.AD_ID']
            if offline: blocked += ['android.permission.INTERNET','android.permission.ACCESS_NETWORK_STATE']
            remove=(tag.startswith('uses-permission') and (n in blocked or n.startswith('android.permission.ACCESS_ADSERVICES_')))
            remove |= tag=='provider' and n=='com.google.android.gms.ads.MobileAdsInitProvider'
            remove |= tag=='meta-data' and n in ['com.android.vending.splits','com.android.vending.splits.required']
            if remove:
                changes.append(tag+' '+n); skip=1; continue
            if tag=='manifest':
                assert 'sharedUserId' not in named
                keep=[i for i,a in enumerate(attrs) if name(a) not in ['requiredSplitTypes','splitTypes']]
                for loc in [30,32,34]:
                    idx=struct.unpack_from('<H',c,loc)[0]
                    if idx: struct.pack_into('<H',c,loc,keep.index(idx-1)+1 if idx-1 in keep else 0)
                c=c[:16+offset]+b''.join(attrs[i] for i in keep)+c[16+offset+20*count:]
                struct.pack_into('<H',c,28,len(keep)); struct.pack_into('<I',c,4,len(c))
        output.append(c)
    assert skip==0
    result=b''.join(output)
    return data[:4]+struct.pack('<I',len(result)+8)+result,changes

def main():
    import argparse
    parser=argparse.ArgumentParser()
    parser.add_argument('--network-enabled',action='store_true')
    args=parser.parse_args()
    original=(ROOT/'libil2cpp.so').read_bytes()
    assert hashlib.sha256(original).hexdigest()=='22a6b4fcda1f5e78ce9b6d772db0280690cc57d57a1829b83975c7ee238c10e1', 'Unsupported game binary'
    lib=bytearray(original); report=[]
    with (ROOT/'libil2cpp.so').open('rb') as f:
        elf=ELFFile(f)
        segs=[dict(s.header) for s in elf.iter_segments() if s['p_type']=='PT_LOAD']
    def patch(name,address,code):
        seg=next(s for s in segs if s['p_vaddr']<=address and address+len(code)<=s['p_vaddr']+s['p_filesz'])
        assert seg['p_flags'] & 1
        off=address-seg['p_vaddr']+seg['p_offset']
        before=bytes(lib[off:off+len(code)])
        lib[off:off+len(code)]=code
        dis=[i.mnemonic+' '+i.op_str for i in Cs(CS_ARCH_ARM64,CS_MODE_ARM).disasm(code,address)]
        assert len(dis)==len(code)//4 and dis[-1].strip()=='ret'
        report.append(dict(method=name,rva=hex(address),offset=hex(off),before=before.hex(),after=code.hex(),instructions=dis))
    yes=words(0x52800020,RET); no=words(0x52800000,RET)
    # Native game convenience settings. No receipt processing is changed.
    patch('GameSpeed.get_MaxValue',0x2CEA534,words(0x1E211000,RET)) # fmov s0, 3.0
    patch('AutoBattle.get_LeftSubcribeSeconds',0x2A1CB34,words(0x52800000|(35996400 & 65535)<<5,0x72A00000|((35996400>>16)&65535)<<5,RET))
    patch('AutoBattle.get_LeftSubscribeHours',0x2A1D26C,words(0x52800000|(9999<<5),RET))
    patch('AutoBattle.get_Price',0x2A1CC18,words(0xD2800000,RET))
    patch('AutoBattle.SpendPrice',0x2A1C43C,words(RET))
    patch('AutoBattle.OnSpendSubcribeTime',0x2A1CDA4,words(RET))
    patch('AutoBattle.get_IsSubcribePlay',0x2A1CB90,yes)
    patch('AutoBattle.get_IsGoldPlay',0x2A1D514,no)
    patch('GoldenHorn.get_Exists',0x2CEC748,yes)
    patch('AD.Init',0x2A12B2C,words(RET))
    patch('AD.CreateAdmobRewardAD',0x2A12E60,words(RET))
    patch('AD.IsEnabled',0x2A14138,no)
    patch('AD.get_IsReadyRewardAD',0x2A133FC,no)
    patch('AD.get_IsRewardAdLoaded',0x2A13390,no)
    from build_shop import extend_shop
    lib=extend_shop(lib)
    with zipfile.ZipFile(ROOT/'base.apk') as base,zipfile.ZipFile(ROOT/'split_config.arm64_v8a.apk') as split,zipfile.ZipFile(ROOT/'unsigned.apk','w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as out:
        for e in base.infolist():
            if e.filename.startswith('META-INF/') and e.filename.upper().endswith(('.RSA','.DSA','.EC','.SF','MANIFEST.MF')): continue
            data=base.read(e)
            if e.filename=='AndroidManifest.xml': data,changes=manifest(data,offline=not args.network_enabled)
            out.writestr(e,data)
        for e in split.infolist():
            if e.filename.startswith('lib/') and not e.is_dir():
                out.writestr(e,bytes(lib) if e.filename.endswith('/libil2cpp.so') else split.read(e))
    (ROOT/'patch-report.json').write_text(json.dumps(dict(patches=report,manifest_removed=changes),indent=2),'utf8')
    print('Patched',len(report),'methods. Removed manifest nodes',len(changes))
    print('Unsigned single APK', (ROOT/'unsigned.apk').stat().st_size)
if __name__=='__main__':main()
