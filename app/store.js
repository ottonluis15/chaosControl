import {emptyLedger,restore,validate} from './finance.js';
const connection=new Promise((resolve,reject)=>{
  const request=indexedDB.open('chaos-control',1);
  request.onupgradeneeded=()=>request.result.createObjectStore('financeiro');
  request.onsuccess=()=>resolve(request.result);
  request.onerror=()=>reject(request.error);
});
export async function access(change){
  const db=await connection;
  return new Promise((resolve,reject)=>{
    const tx=db.transaction('financeiro',change?'readwrite':'readonly');
    const store=tx.objectStore('financeiro'), read=store.get('perfil');
    let state, failure;
    read.onsuccess=()=>{
      try {
        state=read.result===undefined?emptyLedger():restore(read.result);
        if(change){ change(state); store.put(validate(state),'perfil'); }
      }catch(error){failure=error;tx.abort();}
    };
    tx.oncomplete=()=>resolve(state);
    tx.onabort=()=>reject(failure || tx.error || new Error('Gravação cancelada.'));
  });
}

export async function initializeLegacy(readLegacy){
  const db=await connection;
  const exists=await new Promise((resolve,reject)=>{
    const req=db.transaction('financeiro').objectStore('financeiro').count('perfil');
    req.onsuccess=()=>resolve(req.result>0);
    req.onerror=()=>reject(req.error);
  });
  if(exists)return;
  const legacy=await readLegacy();
  const initial=legacy?restore(legacy):emptyLedger();
  return new Promise((resolve,reject)=>{
    const tx=db.transaction('financeiro','readwrite'),store=tx.objectStore('financeiro');
    const count=store.count('perfil');
    count.onsuccess=()=>{if(!count.result)store.add(initial,'perfil');};
    tx.oncomplete=resolve;
    tx.onabort=()=>reject(tx.error);
  });
}
