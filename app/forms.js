import {day,id,cents,requireValue,colors,panels,reserve,sum,money,displayDate} from './finance.js';
import {modal,grid,field,select,check,choices,accounts,normalizedAmount,row,blank} from './ui.js';

const positive=value=>{const n=cents(value);requireValue(n>0,'Informe um valor positivo.');return n;};
function find(list,key){const item=list.find(v=>v.Id===key);requireValue(item,'O registro já foi excluído.');return item;}
function unchanged(item,previous){requireValue(JSON.stringify(item)===JSON.stringify(previous),'O registro mudou em outra janela. Feche e abra o formulário novamente.');}
export function movement(s,save,key,defaultDate=day(),preset={}){
  const old=key?find(s.Movements,key):null,m=old||preset;
  modal(old?'Editar movimentação':'Nova movimentação',grid([
    select('Tipo','sign',['Ganho','Gasto'],(m.Cents||0)<0?'Gasto':'Ganho'),
    field('Valor (R$)','amount',old?normalizedAmount(m.Cents):'',{required:true}),
    field('Data','date',m.Date||defaultDate,{type:'date',required:true}),
    select('Situação','pending',['Confirmada','Pendente'],m.Pending?'Pendente':'Confirmada'),
    field('Motivo','reason',m.Reason,{required:true,max:140,wide:true}),
    field('Conta','account',m.Account||s.Bank.Primary,{max:60,list:'accounts'}),
    field('Categoria','category',m.Category,{max:60,list:'categories'}),
    select('Cartão','card',[['','Sem cartão'],...s.Cards],m.CardName||''),
    field('Documento','document',m.Document,{max:80}),field('Tags (separadas por vírgula)','tags',m.Tags,{max:250,wide:true}),
    '<label class="field wide">Observação<textarea name="note" rows="3" maxlength="2000">'+escapeText(m.Note)+'</textarea></label>',
    check('Vinculado a investimento','investment',m.Investment),
    choices('accounts',accounts(s)),choices('categories',[...new Set(s.Movements.map(v=>v.Category).filter(Boolean))])
  ]),async f=>{
    const v=k=>String(f.get(k)||'').trim();
    await save(next=>{
      const item=old?find(next.Movements,key):{Id:id(),Added:day()};
      if(old)unchanged(item,old);
      Object.assign(item,{Date:v('date'),Cents:positive(v('amount'))*(v('sign')==='Gasto'?-1:1),Reason:v('reason'),Note:v('note'),Account:v('account')||null,Category:v('category')||null,CardName:v('card')||null,Pending:v('pending')==='Pendente',Investment:f.has('investment'),Document:v('document'),Tags:v('tags')});
      if(item.Pending)item.Reconciled=false;
      if(!old)next.Movements.push(item);
    });
  });
}
import {h as escapeText} from './ui.js';
export function removeRecord(s,save,kind,key){
  const isPocket=kind==='pocket',list=isPocket?s.Pockets:s.Movements,item=find(list,key);
  modal(isPocket?'Excluir caixinha':'Excluir lançamento','<p>'+escapeText(isPocket?item.Name+' · A reserva será liberada.':item.Reason+' · '+displayDate(item.Date)+' · '+money(item.Cents))+'</p>'+field('Digite EXCLUIR para confirmar','confirmation','',{required:true}),async f=>{
    requireValue(f.get('confirmation')==='EXCLUIR','Digite EXCLUIR para confirmar.');
    await save(next=>{
      unchanged(find(isPocket?next.Pockets:next.Movements,key),item);
      if(isPocket){next.Pockets=next.Pockets.filter(p=>p.Id!==key);next.Transfers=next.Transfers.filter(t=>t.PocketId!==key);}
      else next.Movements=next.Movements.filter(m=>m.Id!==key);
    });
  },'Confirmar exclusão');
}
export function pocket(s,save,key){
  const old=key?find(s.Pockets,key):null;
  modal(key?'Editar caixinha':'Nova caixinha',grid([field('Nome','name',old?.Name,{required:true,max:80,wide:true}),field('Meta opcional (R$)','goal',old?.Goal?normalizedAmount(old.Goal):''),select('Cor','color',colors.map((c,i)=>[c,['Azul','Verde','Rosa','Âmbar','Violeta','Petróleo'][i]]),old?.Color||colors[0])]),f=>save(next=>{
    const item=old?find(next.Pockets,key):{Id:id()};if(old)unchanged(item,old);
    Object.assign(item,{Name:f.get('name').trim(),Color:f.get('color'),Goal:f.get('goal').trim()?positive(f.get('goal')):null});
    if(!old)next.Pockets.push(item);
  }));
}
export function pocketAction(s,save,key,action){
  const p=find(s.Pockets,key),rows=s.Transfers.filter(t=>t.PocketId===key);
  if(action==='history'){modal(p.Name,rows.map(t=>row(displayDate(t.Date),money(t.Cents),t.Cents>0?'Depósito':'Retirada')).join('')||blank('Nenhuma transferência.'),()=>{},'Fechar');return;}
  modal((action==='deposit'?'Depositar em ':'Retirar de ')+p.Name,row('Reservado',money(sum(rows)))+field('Valor (R$)','amount','',{required:true}),f=>save(next=>reserve(next,key,positive(f.get('amount'))*(action==='deposit'?1:-1))));
}
export function transfer(s,save,from=s.Bank.Primary){
  modal('Transferir entre contas',grid([field('Conta de origem','from',from,{list:'bank-names',required:true,max:60}),field('Conta de destino','to','',{list:'bank-names',required:true,max:60}),field('Valor (R$)','amount','',{required:true}),field('Data','date',day(),{type:'date',required:true}),field('Documento','document','',{max:80}),field('Tags','tags','',{max:250}),choices('bank-names',accounts(s))]),f=>save(next=>{
    next.Bank.Transfers.push({Id:id(),Added:day(),Date:f.get('date'),From:f.get('from').trim(),To:f.get('to').trim(),Cents:positive(f.get('amount')),Tags:f.get('tags').trim(),Document:f.get('document').trim()});
  }));
}
export function newCard(save){
  modal('Adicionar cartão',field('Apelido do cartão','name','',{required:true,max:60}),f=>save(next=>next.Cards.push(f.get('name').trim())));
}
export function customize(s,save){
  const o=s.Overview;
  modal('Personalizar visão geral',grid([select('Colunas','columns',[1,2,3],o.Columns),check('Rolagem nos painéis','scroll',o.Scroll),check('Incluir investimentos','investments',o.Investments),...panels.map(p=>check(p,'panel',o.Visible.includes(p),p))]),f=>save(next=>{
    next.Overview={Columns:Number(f.get('columns')),Scroll:f.has('scroll'),Investments:f.has('investments'),Visible:f.getAll('panel')};
  }));
}


export function renameAccount(s,save,before,after){
  const same=(a,b)=>a.toLowerCase()===b.toLowerCase();
  modal('Renomear conta',field('Nome da conta','name',before,{required:true,max:60}),async f=>{
    const name=f.get('name').trim();
    await save(next=>{
      requireValue(name && accounts(next).some(a=>same(a,before)),'Conta indisponível.');
      requireValue(!accounts(next).some(a=>!same(a,before)&&same(a,name)),'Já existe uma conta com esse nome.');
      for(const m of next.Movements)if(same(m.Account||next.Bank.Primary,before))m.Account=name;
      for(const t of next.Bank.Transfers){
        if(same(t.From,before))t.From=name;
        if(same(t.To,before))t.To=name;
      }
      if(same(next.Bank.Primary,before))next.Bank.Primary=name;
    });
    after(name);
  });
}
