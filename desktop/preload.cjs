const {contextBridge,ipcRenderer}=require('electron');
contextBridge.exposeInMainWorld('chaosDesktop',{readLegacy:()=>ipcRenderer.invoke('legacy-ledger')});
