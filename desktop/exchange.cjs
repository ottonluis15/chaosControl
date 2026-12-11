const fs=require('node:fs/promises');
const path=require('node:path');
const {randomUUID}=require('node:crypto');

async function atomic(file,text){
  const tmp=path.join(path.dirname(file),'.chaoscontrol-'+randomUUID()+'.tmp');
  const handle=await fs.open(tmp,'wx',0o600);
  try{
    try{await handle.writeFile(text,'utf8');await handle.sync();}finally{await handle.close();}
    await fs.rename(tmp,file);
  }finally{await fs.rm(tmp,{force:true});}
}
function register({app,dialog,ipcMain,shell},origin){
  const config=path.join(app.getPath('userData'),'exchange-folder.json');
  async function folder(){
    try{return JSON.parse(await fs.readFile(config,'utf8')).folder;}catch(e){if(e.code==='ENOENT')return '';throw e;}
  }
  ipcMain.handle('shared-exchange',async(event,method,args={})=>{
    if(event.senderFrame.url!==origin+'/index.html')throw Error('Origem inválida.');
    if(method==='open'){await shell.openExternal('rottontina://sync');return;}
    let dir=await folder();
    if(method==='pick'){
      const result=await dialog.showOpenDialog({properties:['openDirectory']});
      if(!result.canceled){dir=result.filePaths[0];await atomic(config,JSON.stringify({folder:dir}));}
    }else if(method==='disconnect'){await fs.rm(config,{force:true});dir='';}
    else if(method==='read'&&dir){
      try{return {text:await fs.readFile(path.join(dir,'rottontina-export.json'),'utf8')};}
      catch(e){if(e.code==='ENOENT'){await fs.access(dir);return {};}throw e;}
    }else if(method==='write'&&dir&&dir===args.folder){
      if(typeof args.text!=='string'||JSON.parse(args.text).app!=='chaoscontrol')throw Error('Resumo inválido.');
      await atomic(path.join(dir,'chaoscontrol-export.json'),args.text);return {};
    }else if(method!=='folder')throw Error('Pasta ou operação indisponível.');
    return {folder:dir};
  });
}
module.exports={register,atomic};
