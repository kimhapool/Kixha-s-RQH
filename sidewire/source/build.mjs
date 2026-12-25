import {build} from 'esbuild';
import fs from 'node:fs';
const js=(await build({entryPoints:['app.js'],bundle:true,minify:true,write:false,target:'es2022'})).outputFiles[0].text;
const license=fs.readFileSync('node_modules/@noble/hashes/LICENSE','utf8');
const favicons=[16,20,24,32,48,64,96].map(n=>'<link rel="icon" type="image/png" sizes="'+n+'x'+n+'" href="data:image/png;base64,'+fs.readFileSync('icon-'+n+'.png').toString('base64')+'">').join('\n');
const font=fs.readFileSync('PretendardVariable.woff2').toString('base64');
const css=fs.readFileSync('pulse.css','utf8').replace('FONTDATA',font);
const page=fs.readFileSync('page.html','utf8').replace('/* CSS */',()=>css).replace('</head>',favicons+'\n</head>').replace('/* APP */',()=>js.replaceAll('</script','<\\/script'));
fs.writeFileSync('../outputs/Sidewire.html',page+'\n<!-- @noble/hashes\n' + license + fs.readFileSync('OFL.txt','utf8') + '-->\n');
