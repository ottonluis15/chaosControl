import {day,money,balances} from './finance.js';
import {h,button,card,toolbar} from './ui.js';
export const appVersion='2.1.0';

export function financialExport(state,now=new Date()){
  const cutoff=day(now), months=new Map();
  function add(date,field,value){
    const month=date.slice(0,7);
    if(!months.has(month))months.set(month,{month,income:0,expense:0,savings:0});
    const entry=months.get(month);
    entry[field]+=value;
    if(!Number.isSafeInteger(entry[field]))throw Error('Valor fora da precisão suportada.');
  }
  for(const m of state.Movements){
    if(!m.Pending && m.Date<=cutoff)add(m.Date,m.Cents>0?'income':'expense',Math.abs(m.Cents));
  }
  for(const t of state.Transfers)if(t.Date<=cutoff)add(t.Date,'savings',t.Cents);
  if(months.size){
    const first=Array.from(months.keys()).sort()[0];
    let [year,month]=first.split('-').map(Number);
    while(true){
      const key=String(year).padStart(4,'0')+'-'+String(month).padStart(2,'0');
      if(key>cutoff.slice(0,7))break;
      if(!months.has(key))months.set(key,{month:key,income:0,expense:0,savings:0});
      if(++month===13){month=1;year++;}
      if(year>9999)break;
    }
  }
  const rows=Array.from(months.values()).sort((a,b)=>a.month.localeCompare(b.month)).map(r=>{
    const balance=r.income-r.expense-r.savings;
    if(!Number.isSafeInteger(balance))throw Error('Saldo fora da precisão suportada.');
    return {month:r.month,income:r.income/100,expense:r.expense/100,savings:r.savings/100,balance:balance/100};
  });
  return {contractVersion:1,app:'chaoscontrol',appVersion,updatedAt:now.toISOString(),currency:'BRL',months:rows,savingsTotal:balances(state,cutoff).reserved/100};
}
export function readPeer(text){
  const p=JSON.parse(text);
  if(p?.contractVersion!==1)throw Error('Versão de contrato incompatível.');
  const g=p.savingsGoal,s=p.summary;
  const rating=n=>n===0 || (Number.isFinite(n)&&n>=1&&n<=5);
  if(p.app!=='rottontina'||typeof p.appVersion!=='string'||!p.appVersion.trim()||
    typeof p.updatedAt!=='string'||!/^\d{4}-\d\d-\d\dT.*(?:Z|[+-]\d\d:\d\d)$/.test(p.updatedAt)||!Number.isFinite(Date.parse(p.updatedAt))||
    typeof g?.name!=='string'||!g.name.trim()||!Number.isFinite(g.target)||g.target<0||
    !Number.isSafeInteger(Math.round(g.target*100))||Math.round(g.target*100)/100!==g.target||
    !Number.isSafeInteger(s?.habitsStreakBest)||s.habitsStreakBest<0||!rating(s.moodAvgMonth)||!rating(s.energyAvgMonth)||
    !Number.isInteger(s.goalsDonePct)||s.goalsDonePct<0||s.goalsDonePct>100)throw Error('Resumo do Rottontina inválido.');
  return p;
}

export function integration(getState){
  const native=window.chaosDesktop?.exchange || (window.Capacitor?.getPlatform?.()==='android'?
    (method,args={})=>window.Capacitor.nativePromise('SharedExchange',method,args):null);
  let folder='',peer=null,readStatus='',writeStatus='',timer,queue=Promise.resolve();
  function panel(settings){
    if(!native || (!settings&&!folder))return '';
    let content='';
    if(settings){
      content='<p>'+h(folder||'Escolha a mesma pasta nos dois aplicativos.')+'</p>'+toolbar(button('integration-pick','Escolher pasta'),...(folder?[button('integration-disconnect','Desconectar pasta')]:[]),button('integration-open','Abrir Rottontina'));
    }
    if(peer){
      const total=balances(getState()).reserved,target=Math.round(peer.savingsGoal.target*100),s=peer.summary;
      content+='<strong>'+h(peer.savingsGoal.name)+'</strong><p>'+h(money(total))+' de '+h(money(target))+'</p>';
      if(target>0)content+='<progress class="plot" aria-label="Progresso da reserva" max="'+target+'" value="'+Math.min(target,Math.max(0,total))+'"></progress>';
      content+='<p>Melhor sequência: '+s.habitsStreakBest+' dias · Humor: '+(s.moodAvgMonth||'Sem registro')+' · Energia: '+(s.energyAvgMonth||'Sem registro')+' · Objetivos: '+s.goalsDonePct+'%</p><small>Atualizado em '+h(new Date(peer.updatedAt).toLocaleString('pt-BR'))+'</small>';
    }
    return card('Rottontina',content+'<p role="status">'+h([readStatus,writeStatus].filter(Boolean).join(' '))+'</p>');
  }
  function refresh(){
    for(const el of document.querySelectorAll('[data-integration]'))el.innerHTML=panel(el.dataset.integration==='settings');
  }
  function run(task){
    queue=queue.then(task).catch(e=>{writeStatus=e.message||'Falha na integração.';}).finally(refresh);
    return queue;
  }
  async function sync(publish,read){
    if(!native||!folder)return;
    if(publish)try{
      await native('write',{folder,text:JSON.stringify(financialExport(getState()))});writeStatus='';
    }catch(e){writeStatus=e.message||'Falha ao publicar.';}
    if(read)try{
      const result=await native('read');
      if(result.text==null){peer=null;readStatus='Aguardando o primeiro resumo do Rottontina.';}
      else{peer=readPeer(result.text);readStatus='';}
    }catch(e){readStatus='Falha na leitura. '+e.message;}
  }
  async function choose(method){
    const next=(await native(method)).folder;
    if(next!==folder){folder=next;peer=null;writeStatus=readStatus='';}
    await sync(true,true);
  }
  return {
    panel,
    start(){
      if(!native)return;
      run(()=>choose('folder'));
      const link=()=>run(()=>sync(true,true));
      window.chaosDesktop?.onSync(link);
      window.addEventListener('chaos-sync',link);
      window.addEventListener('focus',()=>run(()=>sync(false,true)));
      document.addEventListener('visibilitychange',()=>{if(!document.hidden)run(()=>sync(false,true));});
    },
    changed(){if(!native||!folder)return;clearTimeout(timer);timer=setTimeout(()=>run(()=>sync(true,false)),300);},
    action(method){return run(()=>method==='open'?native('open'):choose(method));}
  };
}
