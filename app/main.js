import {account,cents,day,displayDate,money,requireValue,restore,status,uniqueKey} from './finance.js';
import {access} from './store.js';
import {csv,preview,workbook} from './exchange.js';
import * as pages from './pages.js';
import * as forms from './forms.js';
import {$,button,byDate,h,modal,monthEnd,toast} from './ui.js';
import {floatingButton} from './fab.js';

import {integration,appVersion} from './integration.js';
const exchangeLink=integration(()=>state);
const screens={'Visão geral':pages.overview,'Dashboard':pages.dashboard,'Movimentações':pages.history,'Extrato de contas':pages.statement,'A pagar e receber':pages.bills,'Despesas por categoria':pages.expenses,'Buscar lançamentos':pages.search,'Caixinhas':pages.pockets,'Importar e exportar':pages.exchange,'Configurações':pages.settings};
let state,screen='Visão geral';
const v={month:day().slice(0,7),year:new Date().getFullYear(),filters:{},query:'',order:'recente',edit:false,excluded:[],pie:false,catPie:false,projected:true,receive:false,oldest:false,page:1,billPeriod:'Semana'};
const channel=typeof BroadcastChannel!=='undefined'?new BroadcastChannel('chaos-ledger'):null;
const fail=e=>toast(e.message||'Não foi possível concluir a operação.');
const localDate=str=>new Date(str+'T12:00:00');
function billRange(period,start,end){
  const d=localDate(start),last=localDate(start);
  if(period==='Semana'){d.setDate(d.getDate()-(d.getDay()+6)%7);last.setTime(d.getTime());last.setDate(last.getDate()+6);}
  else if(period==='Mês'){d.setDate(1);last.setMonth(last.getMonth()+1,0);}
  else {requireValue(end>=start,'Confira as datas do intervalo.');last.setTime(localDate(end).getTime());}
  Object.assign(v,{billPeriod:period,billStart:day(d),billEnd:day(last)});
}
billRange('Semana',day(),day());
const defaultDate=()=>day().startsWith(v.month)?day():v.month+'-01';
const fab=floatingButton($('#fab'),()=>forms.movement(state,save,null,defaultDate()),(x,y)=>save(s=>{s.ButtonX=x;s.ButtonY=y;}).catch(fail));
function render(){
  document.documentElement.dataset.theme=state.Theme;
  $('nav').innerHTML=Object.keys(screens).map(p=>'<button data-action="go" data-value="'+h(p)+'" '+(p===screen?'aria-current="page"':'')+'>'+h(p)+'</button>').join('');
  $('#title').textContent=screen;$('#month').value=v.month;
  $('#period').style.display=['Visão geral','Dashboard','Movimentações','Extrato de contas','Despesas por categoria'].includes(screen)?'':'none';
  $('#content').innerHTML=screens[screen](state,v);if(screen==='Configurações'||screen==='Visão geral'){
    const settings=screen==='Configurações';
    const section=document.createElement('section');
    section.dataset.integration=settings?'settings':'overview';
    section.innerHTML=exchangeLink.panel(settings);
    $('#content').append(section);
    if(settings){
      const version=document.createElement('p');version.textContent='Chaos Control · Versão '+appVersion;
      $('#content').append(version);
    }
  }
  $('#fab').hidden=false;fab(state.ButtonX,state.ButtonY);
}
async function save(change){
  const previous=state;
  state=await access(change);
  if(JSON.stringify(previous.Movements)!==JSON.stringify(state.Movements) ||
     JSON.stringify(previous.Transfers)!==JSON.stringify(state.Transfers) ||
     JSON.stringify(previous.Bank.Transfers)!==JSON.stringify(state.Bank.Transfers)){
    exchangeLink.changed();
  }
  render();channel?.postMessage('update');
}
if(channel)channel.onmessage=async()=>{try{state=await access();render();}catch(e){fail(e);}};
function go(name){
  if(!Object.hasOwn(screens,name))return;
  screen=name;v.filters=name==='Buscar lançamentos'?{end:monthEnd(day().slice(0,7))}:{};v.applied=false;v.edit=false;v.query='';v.page=1;
  $('#sidebar').classList.remove('open');$('#menu').setAttribute('aria-expanded','false');window.scrollTo(0,0);render();
}
$('#menu').onclick=()=>$('#menu').setAttribute('aria-expanded',String($('#sidebar').classList.toggle('open')));
$('#dialog').onclick=e=>{if(e.target.closest('[data-close]'))$('#dialog').close();};
$('#month').onchange=e=>{if(!e.target.value)return;v.month=e.target.value;v.edit=false;render();};
async function download(name,data,type){
  const blob=new Blob([data],{type});
  if(window.Capacitor?.getPlatform?.()==='android'){
    const base64=await new Promise((resolve,reject)=>{const r=new FileReader();r.onload=()=>resolve(r.result.split(',')[1]);r.onerror=()=>reject(r.error);r.readAsDataURL(blob);});
    await window.Capacitor.nativePromise('DocumentExport','save',{name,type,base64});
    return;
  }
  const url=URL.createObjectURL(blob),link=document.createElement('a');link.download=name;link.href=url;document.body.append(link);link.click();link.remove();setTimeout(()=>URL.revokeObjectURL(url),60000);
}
function filePicker(accept,callback){
  const picker=document.createElement('input');picker.type='file';picker.accept=accept;
  picker.onchange=async()=>{try{if(picker.files[0])await callback(picker.files[0]);}catch(e){fail(e);}};
  picker.click();
}
function restoreFile(file){
  return file.text().then(text=>{
    const next=restore(JSON.parse(text.replace(/^\uFEFF/,'')));
    modal('Restaurar backup completo','<p>Substituir os dados deste aparelho pelos dados de <b>'+h(file.name)+'</b>?</p><p>'+next.Movements.length+' lançamentos, '+next.Pockets.length+' caixinhas e '+next.Cards.length+' cartões.</p>',()=>save(s=>Object.assign(s,next)),'Restaurar');
  });
}
async function importSheet(file){
  const batch=await preview(file,state,v.year),ready=batch.filter(i=>i.movement);
  modal('Prévia da importação','<p>'+ready.length+' de '+batch.length+' linhas prontas.</p><div class="scroll">'+batch.map(i=>'<p>'+h([i.source,i.label,i.message].filter(Boolean).join(' · '))+'</p>').join('')+'</div>',async()=>{
    let count=0;
    await save(s=>{const keys=new Set(s.Movements.map(uniqueKey));for(const item of ready){const key=uniqueKey(item.movement);if(!keys.has(key)){s.Movements.push(item.movement);keys.add(key);count++;}}});
    toast(count+' lançamentos importados.');
  },'Confirmar importação');
}
function shiftBills(sign){
  const start=localDate(v.billStart),end=localDate(v.billEnd);
  if(v.billPeriod==='Mês')start.setMonth(start.getMonth()+sign);
  else {const days=Math.round((end-start)/86400000)+1;start.setDate(start.getDate()+sign*days);end.setDate(end.getDate()+sign*days);}
  billRange(v.billPeriod,day(start),day(end));render();
}
async function act(action,value){
  if(['integration-open','integration-pick','integration-disconnect'].includes(action))return exchangeLink.action(action.slice(12));
  const rerender=(key,val)=>{v[key]=val;render();};
  switch(action){
    case 'go':return go(value);
    case 'open-month':v.month=value;return go('Movimentações');
    case 'new':case 'edit':return forms.movement(state,save,value,defaultDate());
    case 'new-bill':case 'expense':return forms.movement(state,save,null,action==='new-bill'?v.billStart:defaultDate(),{Cents:action==='new-bill'&&v.receive?1:-1,Pending:true});
    case 'remove':case 'remove-pocket':return forms.removeRecord(state,save,action==='remove'?'movement':'pocket',value);
    case 'edit-mode':return rerender('edit',!v.edit);
    case 'customize':return forms.customize(state,save);
    case 'chart':return rerender('pie',!v.pie);
    case 'cat-chart':return rerender('catPie',!v.catPie);
    case 'card':return forms.newCard(save);
    case 'pocket':return forms.pocket(state,save,value);
    case 'deposit':case 'withdraw':case 'pocket-history':return forms.pocketAction(state,save,value,action==='pocket-history'?'history':action);
    case 'transfer':return forms.transfer(state,save,v.filters.account||state.Bank.Primary);
    case 'notes':return rerender('notes',!v.notes);
    case 'rename-account':return forms.renameAccount(state,save,v.filters.account||state.Bank.Primary,name=>{v.filters.account=name;render();});
    case 'statement-csv':{
      const {opening,rows,sums}=pages.statementData(state,v);
      const data=[['Situação','Data','Descrição','Valor',v.projected?'Saldo projetado':'Saldo confirmado'],['','','Saldo anterior','',money(opening)],
        ...rows.map((m,i)=>[status(m),displayDate(m.Date),m.Reason,money(m.Cents),money(sums[i])])];
      const content=data.map(r=>r.map(cell=>'"'+String(cell).replaceAll('"','""')+'"').join(';')).join('\r\n');
      return download('Extrato-'+v.month+'.csv','\uFEFF'+content,'text/csv');
    }
    case 'reconcile':return save(s=>{const m=s.Movements.find(m=>m.Id===value);requireValue(m&&!m.Pending && m.Date<=day(),'Somente lançamentos confirmados.');m.Reconciled=!m.Reconciled;});
    case 'settle':{
      const m=state.Movements.find(m=>m.Id===value);
      return modal('Confirmar baixa','<p>'+h(m.Reason)+' · '+h(money(m.Cents))+'</p><p>Registrar a baixa em '+displayDate(day())+'?</p>',()=>save(s=>{
        const item=s.Movements.find(r=>r.Id===value);requireValue(item?.Pending && item.Date===m.Date && item.Cents===m.Cents,'O lançamento foi alterado.');item.OriginalDueDate=item.OriginalDueDate||item.Date;item.Date=day();item.Pending=false;
      }),'Confirmar baixa');
    }
    case 'projection':return rerender('projected',!v.projected);
    case 'pay':case 'receive':return rerender('receive',action==='receive');
    case 'sort':return rerender('oldest',!v.oldest);
    case 'prev':case 'next':return rerender('page',Math.max(1,v.page+(action==='next'?1:-1)));
    case 'bill-next':case 'bill-prev':return shiftBills(action==='bill-next'?1:-1);
    case 'bill-csv':return download('contas-'+v.billStart+'.csv',csv(pages.billRows(state,v)),'text/csv');
    case 'print':return window.print();
    case 'fullscreen':if(document.fullscreenElement)return document.exitFullscreen();if(document.documentElement.requestFullscreen)return document.documentElement.requestFullscreen();return toast('Tela cheia indisponível neste aparelho.');
    case 'clear':v.filters={};v.page=1;v.applied=false;return render();
    case 'reset-fab':return save(s=>{s.ButtonX=s.ButtonY=10000;});
    case 'backup':return download('ChaosControl-'+day()+'.json',JSON.stringify(state,null,2),'application/json');
    case 'restore':return filePicker('.json,application/json',restoreFile);
    case 'import':return filePicker('.csv,.xlsx',importSheet);
    case 'csv':case 'xlsx':{
      requireValue(/^[1-9]\d{3}$/.test(v.year),'Informe um ano de quatro dígitos.');
      const rows=state.Movements.filter(m=>m.Date.startsWith(v.year+'-')).sort(byDate);
      return download('Movimentacoes-'+v.year+'.'+action,action==='xlsx'?workbook(rows):csv(rows),action==='xlsx'?'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet':'text/csv');
    }
  }
}
document.addEventListener('click',e=>{const el=e.target.closest('[data-action]');if(el)act(el.dataset.action,el.dataset.value).catch(fail);});
$('#content').addEventListener('change',e=>{
  const el=e.target;
  if(el.name==='theme')save(s=>{s.Theme=el.value;}).catch(fail);
  if(el.name==='year')v.year=el.value;
  if(el.name==='order'){v.order=el.value;render();}
  if(el.name==='cash-account'){v.excluded=el.checked?v.excluded.filter(a=>a!==el.value):[...v.excluded,el.value];render();}
});
$('#content').addEventListener('input',e=>{
  if(screen==='Movimentações'&&e.target.name==='query'){const pos=e.target.selectionStart;v.query=e.target.value;render();const el=$('#content input[name=query]');el.focus();el.setSelectionRange(pos,pos);}
});
$('#content').addEventListener('submit',e=>{
  if(e.target.id!=='filters')return;
  e.preventDefault();
  try{
    const f=Object.fromEntries(new FormData(e.target));
    requireValue(!f.start || !f.end || f.start<=f.end,'Confira o intervalo de datas.');
    requireValue(!f.addStart || !f.addEnd || f.addStart<=f.addEnd,'Confira o intervalo de inclusão.');
    if(f.amount?.trim())f.amountCents=cents(f.amount);
    if(f.period)billRange(f.period,f.billStart,f.billEnd);
    v.filters=f;v.page=1;v.applied=true;render();
  }catch(error){fail(error);}
});
try{
  state=await access();
  if(window.chaosDesktop){
    const {initializeLegacy}=await import('./store.js');
    await initializeLegacy(window.chaosDesktop.readLegacy);
    state=await access();
  }
  render();exchangeLink.start();
}catch(error){$('#content').textContent='Falha ao abrir os dados: '+error.message;}
if(!window.chaosDesktop && !window.Capacitor?.isNativePlatform?.() && 'serviceWorker' in navigator)navigator.serviceWorker.register('./sw.js').catch(()=>toast('Não foi possível preparar o uso offline.'));

