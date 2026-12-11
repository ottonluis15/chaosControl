const {app,BrowserWindow,protocol,net,ipcMain}=require('electron');
const {existsSync}=require('node:fs');
const path=require('node:path');
const {pathToFileURL}=require('node:url');
const origin='chaos://app';
protocol.registerSchemesAsPrivileged([{scheme:'chaos',privileges:{standard:true,secure:true,supportFetchAPI:true}}]);
app.setName('Chaos Control');
if(!app.requestSingleInstanceLock())app.quit();
else {
  let win;
  function open(){
    win=new BrowserWindow({width:1180,height:800,minWidth:360,minHeight:480,autoHideMenuBar:true,
      icon:path.join(__dirname,'../www/icon-512.png'),webPreferences:{contextIsolation:true,sandbox:true,nodeIntegration:false,preload:path.join(__dirname,'preload.cjs')}});
    win.webContents.setWindowOpenHandler(()=>({action:'deny'}));
    win.webContents.on('will-navigate',(event,url)=>{if(url!==origin+'/index.html')event.preventDefault();});
    win.loadURL(origin+'/index.html');
  }
  const sync=()=>win?.webContents.send('sync-request');
  app.on('open-url',(event,url)=>{if(url==='chaoscontrol://sync'){event.preventDefault();sync();}});
  app.on('second-instance',(_event,argv)=>{if(argv.includes('chaoscontrol://sync'))sync();if(win){if(win.isMinimized())win.restore();win.focus();}});
  app.whenReady().then(()=>{
    if(app.isPackaged)app.setAsDefaultProtocolClient('chaoscontrol');
    require('./exchange.cjs').register(require('electron'),origin);
    const root=path.resolve(__dirname,'../www');
    protocol.handle('chaos',req=>{
      const url=new URL(req.url);
      const file=path.resolve(root,'.'+decodeURIComponent(url.pathname));
      if(url.host!=='app'||!file.startsWith(root+path.sep))return new Response('',{status:404});
      return net.fetch(pathToFileURL(file).href);
    });
    ipcMain.handle('legacy-ledger',event=>{
      if(event.senderFrame.url!==origin+'/index.html')throw new Error('Origem inválida.');
      if(process.platform!=='win32')return null;
      const old=path.join(process.env.LOCALAPPDATA,'ChaosControl','financeiro.sqlite3');
      return existsSync(old)?require('./legacy.cjs')(old):null;
    });
    open(); app.on('activate',()=>{if(!BrowserWindow.getAllWindows().length)open();});
  });
  app.on('window-all-closed',()=>{if(process.platform!=='darwin')app.quit();});
}

