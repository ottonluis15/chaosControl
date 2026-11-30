import {account,balances,category,day,displayDate,entries,fold,money,months,panels,status,sum} from './finance.js';
import {accounts,blank,button,byDate,card,check,field,grid,h,ledgerTable,metrics,monthEnd,periodRows,row,select,toolbar} from './ui.js';

const split=rows=>[sum(rows.filter(m=>m.Cents>0)),-sum(rows.filter(m=>m.Cents<0))];
const totalMetrics=rows=>{const [income,expense]=split(rows);return metrics([['Receitas',money(income)],['Despesas',money(expense)],['Resultado',money(income-expense)]]);};
const sortNewest=rows=>rows.slice().sort((a,b)=>byDate(b,a));
const edit=m=>m.IsTransfer?'':button('edit','Editar',m.Id);
function group(rows,key){
  const totals=new Map();
  for(const m of rows){const name=key(m);totals.set(name,(totals.get(name)||0)+m.Cents);}
  return [...totals.entries()].sort((a,b)=>Math.abs(b[1])-Math.abs(a[1]));
}
function chart(items,pie){
  const positive=items.map(([name,n])=>[name,Math.abs(n)]),total=positive.reduce((n,item)=>n+item[1],0);
  if(!total)return blank();
  const palette=['#55a98f','#6987ce','#b077ad','#c29255','#6ba0b3','#a690cb'];
  let cumulative=0;
  const stops=positive.map(([,n],i)=>{const start=cumulative;cumulative+=100*n/total;return palette[i%palette.length]+' '+start+'% '+cumulative+'%';});
  return (pie?'<div class="pie" aria-hidden="true" style="background:conic-gradient('+stops.join(',')+')"></div>':'')+positive.map(([name,n])=>row(name,money(n),(100*n/total).toFixed(1).replace('.',',')+'%')+(pie?'':'<progress class="plot" value="'+n+'" max="'+total+'"></progress>')).join('');
}
function balancesCard(s,through,cutoff,v){
  const current=through.filter(m=>!m.Pending && m.Date<=cutoff);
  const chosen=through.filter(m=>!v.excluded.includes(account(s,m)));
  return accounts(s).map(a=>'<div class="row">'+check(a,'cash-account',!v.excluded.includes(a),a)+'<span>'+h(money(sum(current.filter(m=>account(s,m)===a))))+' / '+h(money(sum(through.filter(m=>account(s,m)===a))))+'</span></div>').join('')+row('Confirmado',money(sum(chosen.filter(m=>!m.Pending&&m.Date<=cutoff))))+row('Projetado',money(sum(chosen)));
}
export function overview(s,v){
  const end=monthEnd(v.month),cutoff=end<day()?end:day(),include=m=>s.Overview.Investments||!m.Investment;
  const rows=periodRows(s,v.month).filter(include),through=entries(s).filter(m=>m.Date<=end && include(m));
  const [inc,exp]=split(rows),b=balances({...s,Movements:s.Movements.filter(include)},cutoff);
  const items=rows=>sortNewest(rows).slice(0,6).map(m=>row(m.Reason,money(m.Cents),displayDate(m.Date))).join('')||blank();
  const pay=rows.filter(m=>m.Pending&&m.Cents<0),receive=rows.filter(m=>m.Pending&&m.Cents>0);
  const content=[
    ()=>balancesCard(s,through,cutoff,v),
    ()=>items(pay)+row('Total a pagar',money(-sum(pay)))+button('expense','Incluir despesa'),
    ()=>items(rows)+button('go','Ver movimentações','Movimentações'),
    ()=>chart([['Receitas',inc],['Despesas',exp]],v.pie)+button('chart','Alternar pizza / barras'),
    ()=>chart(group(rows.filter(m=>m.Cents<0),category),v.catPie)+button('cat-chart','Alternar pizza / barras'),
    ()=>s.Cards.map(c=>row(c,money(-sum(rows.filter(m=>m.CardName===c && m.Cents<0))))).join('')+button('card','Adicionar cartão'),
    ()=>row('Saldo confirmado',money(b.total))+row('Em caixinhas',money(b.reserved)),
    ()=>items(receive)+row('Total a receber',money(sum(receive))),
    ()=>blank('Nenhum centro de despesa cadastrado.'),
    ()=>group(rows,m=>m.Date).sort().map(([d,n])=>row(displayDate(d),money(n))).join('')||blank(),
    ()=>blank('Nenhuma meta de despesa cadastrada.')
  ];
  return metrics([['Disponível',money(b.available)],['Reservado',money(b.reserved)],['Resultado do mês',money(inc-exp)]])+toolbar(button('customize','Personalizar painéis'))+'<div class="grid" style="--cols:'+s.Overview.Columns+'">'+s.Overview.Visible.map(p=>card(p,'<div class="'+(s.Overview.Scroll?'scroll':'')+'">'+content[panels.indexOf(p)]()+'</div>')).join('')+'</div>';
}
export function dashboard(s,v){
  const b=balances(s),year=v.month.slice(0,4),annual=s.Movements.filter(m=>m.Date.startsWith(year));
  return metrics([['Saldo disponível',money(b.available)],['Saldo confirmado',money(b.total)],['Em caixinhas',money(b.reserved)]])+card('Receitas e despesas em '+year,totalMetrics(annual)+months.map((name,i)=>{
    const m=year+'-'+String(i+1).padStart(2,'0'),[inc,exp]=split(annual.filter(r=>r.Date.startsWith(m)));
    return '<div class="row">'+button('open-month',name,m)+'<span class="gain">'+h(money(inc))+'</span><span class="loss">'+h(money(exp))+'</span></div>';
  }).join(''))+card('Últimas movimentações',ledgerTable(s,sortNewest(s.Movements).slice(0,5),edit));
}
export function history(s,v){
  const rows=periodRows(s,v.month).filter(m=>fold(m.Reason+' '+(m.Note||'')).includes(fold(v.query)));
  if(v.order==='maior')rows.sort((a,b)=>b.Cents-a.Cents);
  if(v.order==='motivo')rows.sort((a,b)=>a.Reason.localeCompare(b.Reason,'pt-BR'));
  if(v.order==='recente')rows.reverse();
  return toolbar(field('Buscar no mês','query',v.query),select('Ordenar','order',[['recente','Mais recentes'],['antigo','Mais antigos'],['maior','Maior valor'],['motivo','Motivo']],v.order),button('edit-mode',v.edit?'Concluir edição':'Ativar modo de edição'),button('new','Nova movimentação'))+totalMetrics(rows)+card('Lançamentos do mês',ledgerTable(s,rows,m=>v.edit?edit(m)+button('remove','Excluir',m.Id):''));
}
function filterForm(fields){return '<form id="filters">'+grid(fields)+toolbar('<button class="primary">Aplicar filtros</button>',button('clear','Limpar filtros'))+'</form>';}
const statuses=['Pendente','Agendado','Confirmado','Conciliado'];
const types=['Receita','Despesa','Transferência de entrada','Transferência de saída'];
const any=(label,name,opts,value)=>select(label,name,[['','Todos'],...opts],value);
const typeOf=m=>types[(m.IsTransfer?2:0)+(m.Cents<0?1:0)];
function matches(s,m,f){
  const conditions=[
    !f.query || fold(m.Reason+' '+(m.Note||'')).includes(fold(f.query)),
    !f.account || fold(account(s,m))===fold(f.account),
    !f.category || fold(category(m))===fold(f.category),
    !f.status || status(m)===f.status,!f.type || typeOf(m)===f.type,
    !f.start || m.Date>=f.start,!f.end || m.Date<=f.end,
    !f.addStart || (m.Added && m.Added>=f.addStart),!f.addEnd || (m.Added && m.Added<=f.addEnd),
    !f.doc || m.Document===f.doc,!f.id || m.Id===f.id,!f.card || m.CardName===f.card,
    f.amountCents==null || m.Cents===f.amountCents
  ];
  const tags=fold(m.Tags).split(',').map(t=>t.trim());
  return conditions.every(Boolean) && fold(f.tags).split(',').map(t=>t.trim()).every(t=>!t||tags.includes(t));
}
export function search(s,v){
  const f=v.filters,rows=entries(s).filter(m=>matches(s,m,f)).sort(byDate);
  if(!v.oldest)rows.reverse();
  const pages=Math.max(1,Math.ceil(rows.length/25));v.page=Math.min(pages,v.page);
  const fields=[field('Descrição ou observação','query',f.query),any('Conta','account',accounts(s),f.account),any('Tipo','type',types,f.type),any('Situação','status',statuses,f.status),field('Data inicial','start',f.start,{type:'date'}),field('Data final','end',f.end,{type:'date'}),field('Incluído a partir de','addStart',f.addStart,{type:'date'}),field('Incluído até','addEnd',f.addEnd,{type:'date'}),field('Categoria','category',f.category),any('Cartão','card',s.Cards,f.card),field('Valor com sinal (R$)','amount',f.amount),field('Documento exato','doc',f.doc),field('ID exato','id',f.id),field('Tags','tags',f.tags)];
  return '<details '+(v.applied?'':'open')+'><summary>Filtros da busca</summary>'+filterForm(fields)+'</details>'+toolbar(button('sort',v.oldest?'Mais antigos primeiro':'Mais recentes primeiro'))+card(rows.length+' resultados',ledgerTable(s,rows.slice((v.page-1)*25,v.page*25),m=>edit(m)+'<small>'+h(m.Id)+'</small>'))+toolbar(button('prev','Anterior'),'Página '+v.page+' de '+pages,button('next','Próxima'));
}
export function statementData(s,v){
  const f=v.filters,selected=f.account||s.Bank.Primary,start=v.month+'-01',end=monthEnd(v.month);
  const all=entries(s).filter(m=>fold(account(s,m))===fold(selected) && m.Date<=end).sort(byDate);
  const effective=m=>!m.Pending&&m.Date<=day();
  const before=all.filter(m=>m.Date<start);
  const rows=all.filter(m=>m.Date>=start && matches(s,m,f));
  const considered=v.projected?rows:rows.filter(effective);
  let running=sum(v.projected?before:before.filter(effective));const opening=running;
  const sums=rows.map(m=>{if(v.projected||effective(m))running+=m.Cents;return running;});
  return {f,selected,effective,considered,opening,running,sums,rows};
}
export function statement(s,v){
  const {f,selected,effective,considered,opening,running,sums,rows}=statementData(s,v);
  return filterForm([select('Conta','account',accounts(s),selected),field('Descrição ou observação','query',f.query),any('Situação','status',statuses,f.status),any('Tipo','type',types,f.type)])+toolbar(button('transfer','Transferir entre contas'),button('rename-account','Renomear conta'),button('statement-csv','Exportar CSV'),button('print','Imprimir'),button('fullscreen','Tela cheia'),button('notes',v.notes?'Ocultar observações':'Exibir observações'),button('projection',v.projected?'Acumulado projetado':'Acumulado confirmado'))+metrics([['Saldo anterior',money(opening)],['Receitas',money(sum(considered.filter(m=>!m.IsTransfer&&m.Cents>0)))],['Despesas',money(-sum(considered.filter(m=>!m.IsTransfer&&m.Cents<0)))],['Transferências recebidas',money(sum(considered.filter(m=>m.IsTransfer&&m.Cents>0)))],['Transferências enviadas',money(-sum(considered.filter(m=>m.IsTransfer&&m.Cents<0)))],['Saldo final',money(running)]])+card('Extrato',ledgerTable(s,rows,m=>(v.notes&&m.Note?'<small>'+h(m.Note)+'</small>':'')+edit(m)+(!m.IsTransfer&&effective(m)?button('reconcile',m.Reconciled?'Desfazer conciliação':'Conciliar',m.Id):''),sums));
}
export function billRows(s,v){
  const f=v.filters;
  return s.Movements.filter(m=>m.Pending && m.Date>=v.billStart && m.Date<=v.billEnd && (v.receive?m.Cents>0:m.Cents<0) && matches(s,m,f) && (!f.late||m.Date<day())).sort(v.oldest?byDate:(a,b)=>byDate(b,a));
}
export function bills(s,v){
  const f=v.filters,rows=billRows(s,v),all=s.Movements.filter(m=>m.Pending && m.Date>=v.billStart&&m.Date<=v.billEnd),[inc,exp]=split(all);
  return toolbar(button('pay','A pagar','',v.receive?'':'primary'),button('receive','A receber','',v.receive?'primary':''),button('new-bill',v.receive?'Incluir receita':'Incluir despesa'))+metrics([['A pagar',money(exp)],['A receber',money(inc)],['Resultado do período',money(inc-exp)]])+filterForm([select('Período','period',['Semana','Mês','Personalizado'],v.billPeriod),field('Início ou referência','billStart',v.billStart,{type:'date',required:true}),field('Fim do intervalo','billEnd',v.billEnd,{type:'date',required:true}),field('Busca','query',f.query),any('Situação','status',['Pendente','Agendado'],f.status),check('Somente vencidos','late',f.late)])+toolbar(button('bill-prev','Período anterior'),button('bill-next','Próximo período'),button('sort','Inverter ordem'),button('bill-csv','Exportar CSV'),button('print','Imprimir'),button('fullscreen','Tela cheia'))+card(v.receive?'A receber':'A pagar',ledgerTable(s,rows,m=>button('settle','Dar baixa',m.Id)+edit(m)));
}
export function expenses(s,v){
  const f=v.filters,rows=periodRows(s,v.month).filter(m=>m.Cents<0 && (!f.account || account(s,m)===f.account)),total=-sum(rows);
  const groups=group(rows,category);
  return filterForm([any('Conta','account',accounts(s),f.account)])+metrics([['Despesas no mês',money(total)]])+card('Participação por categoria',groups.map(([name,value])=>'<details><summary>'+h(name)+' · '+h(money(-value))+' · '+(-value/total*100).toFixed(1).replace('.',',')+'%</summary>'+ledgerTable(s,rows.filter(m=>category(m)===name),edit)+'</details>').join('')||blank());
}
export function pockets(s){
  const b=balances(s);
  return metrics([['Disponível',money(b.available)],['Reservado',money(b.reserved)]])+toolbar(button('pocket','Nova caixinha'))+'<div class="grid">'+(s.Pockets.map(p=>{
    const held=sum(s.Transfers.filter(t=>t.PocketId===p.Id));
    return card(p.Name,row('Reservado',money(held))+(p.Goal?row('Meta',money(p.Goal))+'<progress class="plot" style="accent-color:'+p.Color+'" max="'+p.Goal+'" value="'+held+'"></progress>':'')+toolbar(...[['deposit','Depositar'],['withdraw','Retirar'],['pocket-history','Histórico'],['pocket','Editar'],['remove-pocket','Excluir']].map(([a,l])=>button(a,l,p.Id))));
  }).join('')||blank('Nenhuma caixinha cadastrada.'))+'</div>';
}
export function exchange(s,v){
  return '<div class="stack">'+card('Backup completo','<p>O JSON inclui os lançamentos, cartões, caixinhas e preferências. Use-o para levar seus dados a outro aparelho.</p>'+toolbar(button('backup','Exportar JSON'),button('restore','Restaurar JSON')))+card('Planilha de movimentações',field('Ano de exportação e ano para datas sem ano','year',v.year,{type:'number'})+toolbar(button('xlsx','Exportar XLSX'),button('csv','Exportar CSV'),button('import','Importar XLSX ou CSV'))+'<p class="muted">Colunas: Data, Valor, Motivo e Observação. No Excel, use uma aba por mês.</p>')+'</div>';
}
export function settings(s){
  return '<div class="stack">'+card('Aparência',toolbar(select('Tema','theme',['claro','escuro'],s.Theme),button('customize','Personalizar visão geral')))+card('Botão de nova movimentação','<p>Arraste o botão + com o mouse ou com o dedo.</p>'+toolbar(button('reset-fab','Restaurar canto inferior direito')))+card('Cartões de crédito',(s.Cards.map(c=>row(c,'')).join('')||blank('Nenhum cartão cadastrado.'))+button('card','Adicionar cartão'))+'</div>';
}

