from pathlib import Path
import json,subprocess,struct,lief
ROOT=Path(__file__).resolve().parent
BIN=Path('C:/Program Files/LLVM/bin')
def run(*args):subprocess.run(list(map(str,args)),cwd=ROOT,check=True,capture_output=True)
def extend_shop(original):
    catalog={}
    def item(key,**rewards):catalog[key]={'id':'offline.'+key,'bonus':0,'discount':0,'items':[{'name':k,'value':v} for k,v in rewards.items()]}
    for tier,amount in zip([3,5,10,30,50],[100,250,500,1500,3000]):
        item('gold'+str(tier),Gold=tier)
        item('crystal'+str(tier),Crystal=amount)
    for n in [5,10,30,50]:
        item('auto'+str(n),AutoBattle=n)
        item('itembox'+str(n),ItemBox=n)
    for n in [3,10,20]:item('speed'+str(n),GameSpeed=n)
    for n,amount in enumerate([100,250,500,1500,3000],1):item('package'+str(n),Gold=n*5,Crystal=amount,ItemBox=n*5,AutoBattle=n*5)
    item('goldenHorn',GoldenHorn=1)
    item('unitSlot',UnitSlot=1)
    data={'Result':0,'ModifiedDate':'offline-v0.2.0','Items':catalog}
    (ROOT/'offline-catalog.json').write_text(json.dumps(data,indent=2),'utf8')
    header='static const char catalog_json[]=R"JSON('+json.dumps(data,separators=(',',':'))+')JSON";\n'
    header+='static const char catalog_ids[][40]={'+','.join(json.dumps(k) for k in catalog)+'};\n'
    (ROOT/'catalog.h').write_text(header,'utf8')
    image=lief.ELF.parse(list(original))
    original_layout={s.name:s.virtual_address for s in image.sections if s.virtual_address}
    assert image.relocate_phdr_table(lief.ELF.Binary.PHDR_RELOC.BSS_END)
    seg=lief.ELF.Segment();seg.type=lief.ELF.Segment.TYPE.LOAD
    seg.flags=lief.ELF.Segment.FLAGS.R|lief.ELF.Segment.FLAGS.X
    seg.alignment=0x4000;seg.content=[0]*0x10000
    segment=image.add(seg);base=segment.virtual_address
    symbols={'gc_string':0x161a560,'gc_parse':0x2c176a4,'gc_init_items':0x2bfc7e8,'gc_get_item':0x2bfdf28,'gc_class_init':0x161a548,'gc_metadata':0x15e7344,'gc_barrier':0x15e72e8,'gc_on_init':0x2bfde7c,'gc_crystal':0x2cd2228,'gc_gold':0x2cd2280,'gc_boxes':0x2cd22f0,'gc_auto':0x2cd2350,'gc_horn':0x2cd24cc,'gc_slot':0x2cd24e8,'gc_speed':0x2ceb300,'gc_tmp':0x328ed80,'gc_log':0x32d05b8}
    symbols.update(gc_save=0x2bafe8c,gc_notice=0x2a740b4,gc_hide=0x2a5aeec,
                   gc_victory_resume=0x2cb1838)
    symbols.update(gc_json=0x27b25cc,gc_box_price=0x2ceddcc,gc_box_count=0x2ced8ec,gc_box_set=0x2ce8380,gc_has_room=0x2ce55b4,gc_rune_room=0x2ce84a0,gc_generate=0x2c73e30,gc_rune_generate=0x2c939cc,gc_add_item=0x2ce5ba0,gc_add_rune=0x2ce5e74,gc_random=0x32ef6ec,gc_show=0x190c6e8,gc_find=0x190c230,gc_got=0x2ad6414,gc_inventory_ui=0x2acc214,gc_expansion_level=0x2ce6b88,gc_expansion_set=0x2cecc14)
    linker='SECTIONS { . = '+hex(base)+'; gc_anchor = .; .payload : { *(.text*) *(.rodata*) *(.data*) } /DISCARD/ : { *(.comment*) *(.note*) *(.eh_frame*) } }\n'
    linker+='\n'.join(f'{k} = {hex(v)};' for k,v in symbols.items())
    (ROOT/'offline-shop.ld').write_text(linker,'utf8')
    run(BIN/'clang++.exe','--target=aarch64-linux-android24','-Oz','-ffreestanding','-fno-exceptions','-fno-rtti','-fno-stack-protector','-fno-pic','-fno-unwind-tables','-fno-asynchronous-unwind-tables','-nostdlib',f'-DGC_BASE={base}ULL','-c','offline_shop.cpp','-o','offline-shop.o')
    run(BIN/'ld.lld.exe','-static','--no-undefined','-T','offline-shop.ld','offline-shop.o','-o','offline-shop.elf')
    run(BIN/'llvm-objcopy.exe','-O','binary','--only-section=.payload','offline-shop.elf','offline-shop.bin')
    raw=(ROOT/'offline-shop.bin').read_bytes();assert len(raw)<=0x10000
    segment.content=list(raw)+[0]*(0x10000-len(raw))
    syms=lief.parse(str(ROOT/'offline-shop.elf'))
    hooks={0x2bfc764:'offline_init',0x2bfd460:'offline_store',0x2b086a4:'offline_buy',0x2b063ac:'offline_extra_buy',0x2b08d68:'offline_price'}
    hooks.update({0x2ad53ac:'offline_open_box',0x2ad5568:'offline_box_odds',0x2cecd0c:'offline_expand',
                  0x2cb1834:'offline_victory'})
    info=[]
    for source,name in hooks.items():
        if name=='offline_victory':
            assert bytes(image.get_content_from_virtual_address(source,4))==struct.pack('<I',0xa9584ff4)
        dest=syms.get_symbol(name).value
        delta=dest-source;assert delta%4==0 and abs(delta)<0x8000000
        image.patch_address(source,list(struct.pack('<I',0x14000000|((delta//4)&0x3ffffff))))
        info.append({'source':hex(source),'target':hex(dest),'name':name})
    for section in image.sections:
        if section.name in original_layout:assert original_layout[section.name]==section.virtual_address
    image.write(str(ROOT/'shop-libil2cpp.so'))
    (ROOT/'shop-hooks.json').write_text(json.dumps({'segment':hex(base),'size':len(raw),'hooks':info},indent=2),'utf8')
    print('Offline catalog',len(catalog),'products. Native extension',len(raw),'bytes')
    return (ROOT/'shop-libil2cpp.so').read_bytes()
