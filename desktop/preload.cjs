const {contextBridge,ipcRenderer}=require('electron');
contextBridge.exposeInMainWorld('chaosDesktop',{
  exchange:(method,args)=>ipcRenderer.invoke('shared-exchange',method,args),
  onSync:callback=>{ipcRenderer.on('sync-request',()=>callback());},
  readLegacy:()=>ipcRenderer.invoke('legacy-ledger')});
