import {cp,mkdir,readFile,readdir,writeFile} from 'node:fs/promises';
import {createHash} from 'node:crypto';
await cp('app','www',{recursive:true});
await mkdir('www/vendor',{recursive:true});
await cp('node_modules/fflate/esm/browser.js','www/vendor/fflate.js');
await cp('node_modules/fflate/LICENSE','www/vendor/fflate-LICENSE.txt');
const files=(await readdir('app',{recursive:true,withFileTypes:true})).filter(f=>f.isFile()).map(f=>(f.parentPath+'/'+f.name).replaceAll('\\','/').replace(/^.*?app\//,'')).concat(['vendor/fflate.js','vendor/fflate-LICENSE.txt']).sort();
const hash=createHash('sha256');
for(const file of files) hash.update(await readFile('www/'+file));
const cache='chaos-control-'+hash.digest('hex').slice(0,16);
await writeFile('www/sw.js',`
const prefix='chaos-control@'+self.registration.scope+'|';
const cacheName=prefix+${JSON.stringify(cache)},files=${JSON.stringify(files)};
self.addEventListener('install',e=>e.waitUntil(caches.open(cacheName).then(c=>c.addAll(files))));
self.addEventListener('activate',e=>e.waitUntil(caches.keys().then(keys=>Promise.all(keys.filter(k=>k.startsWith(prefix) && k!==cacheName).map(k=>caches.delete(k)))).then(()=>self.clients.claim())));
self.addEventListener('fetch',e=>{
  if(e.request.method!=='GET'||new URL(e.request.url).origin!==self.location.origin)return;
  e.respondWith(caches.open(cacheName).then(async cache=>(await cache.match(e.request))|| (e.request.mode==='navigate'?await cache.match(new URL('index.html',self.registration.scope).href):null)||fetch(e.request)));
});
`);
console.log('Aplicativo preparado em www');

