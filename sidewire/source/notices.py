from pathlib import Path
import json,subprocess
root=Path(__file__).resolve().parent
meta=json.loads(subprocess.check_output(['cargo','metadata','--locked','--filter-platform','x86_64-pc-windows-msvc','--format-version','1'],cwd=root))
parts=['Sidewire 1.4.0 | Third-party notices\n']
licenses={}
for p in sorted(meta['packages'],key=lambda s:s['name']):
 if not p['source']: continue
 name=p['name']+' '+p['version']
 parts.append(name+' | '+(p['license'] or 'see license')+' | '+(p['repository'] or 'https://crates.io/crates/'+p['name']))
 folder=Path(p['manifest_path']).parent
 for pat in ['LICENSE*','COPYING*','NOTICE*','LICENCE*','license*.txt']:
    for item in folder.glob(pat):
        if not item.is_file() or item.stat().st_size>150000:continue
        line=item.read_text('utf8',errors='replace').strip()
        if line:licenses.setdefault(line,set()).add(name)
for item,names in licenses.items():parts.append('\n'+' | '.join(sorted(names))+'\n'+item+'\n')
for f in ['OFL.txt','node_modules/@noble/hashes/LICENSE','WebView2-LICENSE.txt','WebView2-NOTICE.txt']:
 parts.append((root/f).read_text('utf-8-sig'))
(root/'THIRD-PARTY.txt').write_text('\n'.join(parts),encoding='utf8')
