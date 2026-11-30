import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {mkdtemp,readFile,rm} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {setTimeout as delay} from 'node:timers/promises';

const profile=await mkdtemp(join(tmpdir(),'chaos-interface-'));
const port=process.env.TEST_PORT||'4178';
const server=spawn(process.execPath,['scripts/serve.js'],{env:{...process.env,PORT:port},windowsHide:true,stdio:'ignore'});
const origin='http://127.0.0.1:'+port;
const chrome=process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe';
let browser,ws;
async function until(fn,ms=15000){const start=Date.now();while(Date.now()-start<ms){try{const value=await fn();if(value)return value;}catch{}await delay(100);}throw Error('Tempo esgotado: '+String(fn).slice(0,140));}
try{
  await until(async()=>(await fetch(origin)).ok);
  const extra=JSON.parse(process.env.TEST_BROWSER_FLAGS||'[]');
  browser=spawn(chrome,[...extra,'--headless=new','--disable-gpu','--disable-extensions','--disable-background-networking','--no-first-run','--remote-debugging-port=0','--user-data-dir='+profile,origin],{windowsHide:true,stdio:'ignore'});
  const debug=await until(async()=>Number((await readFile(join(profile,'DevToolsActivePort'),'utf8')).split('\n')[0]));
  const target=await until(async()=>(await (await fetch('http://127.0.0.1:'+debug+'/json/list')).json()).find(t=>t.url.startsWith(origin)));
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((r,j)=>{ws.onopen=r;ws.onerror=j;});
  let seq=0;const waiting=new Map();
  ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.id){const cb=waiting.get(m.id);waiting.delete(m.id);if(cb)(m.error?cb.reject:cb.resolve)(m.error||m.result);}};
  const call=(method,params={})=>new Promise((resolve,reject)=>{
    const id=++seq,timer=setTimeout(()=>{waiting.delete(id);reject(Error('Sem resposta para '+method));},10000);
    waiting.set(id,{resolve:value=>{clearTimeout(timer);resolve(value);},reject:error=>{clearTimeout(timer);reject(error);}});
    ws.send(JSON.stringify({id,method,params}));
  });
  const run=async expression=>{const r=await call('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);return r.result.value;};
  await until(()=>run("document.querySelector('#fab')?.hidden===false"));
  await run("document.querySelector('#fab').click();document.querySelector('[name=amount]').value='123,45';document.querySelector('[name=reason]').value='Teste de interface';document.querySelector('#editor').requestSubmit()");
  await until(()=>run("!document.querySelector('dialog').open && document.querySelector('main').innerText.includes('123,45')"));
  const result=await run("(async()=>{const {access}=await import('./store.js'),{preview,workbook,csv}=await import('./exchange.js'),s=await access(),m=s.Movements[0],answers=[];for(const ext of ['csv','xlsx']){const data=ext==='csv'?csv([m]):workbook([m]);const f=new File([data],'teste.'+ext);const [a]=await preview(f,{Movements:[]},2026);const [b]=await preview(f,s,2026);answers.push([a.movement?.Cents,b.message]);}return answers})()");
  assert.deepEqual(result,[[12345,'Duplicada'],[12345,'Duplicada']]);
  await call('Emulation.setDeviceMetricsOverride',{width:360,height:740,deviceScaleFactor:2,mobile:true});
  await call('Emulation.setTouchEmulationEnabled',{enabled:true});
  const titles=await run("Array.from(document.querySelectorAll('nav button'),b=>b.textContent)");
  for(const title of titles){
    await run("document.querySelector('#menu').click();Array.from(document.querySelectorAll('nav button')).find(b=>b.textContent==="+JSON.stringify(title)+").click()");
    assert.equal(await run("document.querySelector('#title').textContent"),title);
    assert.equal(await run("document.documentElement.scrollWidth<=window.innerWidth"),true,title+' ultrapassa a tela');
  }
  const box=await run("document.querySelector('#fab').getBoundingClientRect().toJSON()");
  const pos={x:box.x+20,y:box.y+20};
  await call('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[pos]});
  await call('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[{x:120,y:300}]});
  await call('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
  await until(()=>run("(async()=>{const s=await (await import('./store.js')).access();return s.ButtonX<9000 && s.ButtonY<9000 && !document.querySelector('dialog').open})()"));
  await until(()=>run("Boolean(navigator.serviceWorker.controller)"));
  await call('Network.enable');await call('Network.emulateNetworkConditions',{offline:true,latency:0,downloadThroughput:0,uploadThroughput:0});
  await call('Page.reload');await until(()=>run("document.querySelector('main')?.innerText.includes('123,45')"));
  console.log('Interface aprovada: lançamento persistido, 10 telas a 360 px, arrasto por toque, importação CSV/XLSX e reabertura offline.');
}finally{
  ws?.close();browser?.kill();server.kill();await delay(500);
  await rm(profile,{recursive:true,force:true,maxRetries:4,retryDelay:200}).catch(()=>{});
}

