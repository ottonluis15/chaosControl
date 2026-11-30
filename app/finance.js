export const months = ['Janeiro','Fevereiro','Março','Abril','Maio','Junho','Julho','Agosto','Setembro','Outubro','Novembro','Dezembro'];
export const panels = ['Saldos de caixa','Contas a pagar','Últimos lançamentos','Resultado do mês','Despesas por categoria','Cartões de crédito','Balanço patrimonial','Contas a receber','Despesas por centro','Fluxo de caixa','Metas de despesa'];
export const colors = ['#4967DB','#1C866E','#A15386','#B36C29','#8054C4','#487A90'];
export const id = () => Array.from(crypto.getRandomValues(new Uint8Array(16)), b => b.toString(16).padStart(2,'0')).join('');
export const day = (d = new Date()) => [d.getFullYear(),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')].join('-');
export const displayDate = s => s.split('-').reverse().join('/');
export const money = n => (n/100).toLocaleString('pt-BR',{style:'currency',currency:'BRL'});
export const fold = s => String(s ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().trim();
export function requireValue(ok, message) { if (!ok) throw new Error(message); }
export function emptyLedger() {
  return {Version:1,Theme:'escuro',Movements:[],Pockets:[],Transfers:[],Cards:[],
    ButtonX:10000,ButtonY:10000,Bank:{Primary:'Conta principal',Transfers:[]},
    Overview:{Columns:3,Scroll:true,Investments:true,Visible:panels.slice(0,6)}};
}
function amount(n) {
  requireValue(Number.isSafeInteger(n) && n !== 0 && Math.abs(n)<=99999999999999,'Valor inválido ou acima do limite.');
  return n;
}
export function cents(value) {
  const raw=String(value).trim();
  requireValue(!/\d\s+\d/.test(raw),'Não use espaços entre os dígitos.');
  const compact=raw.replace(/\s+/g,'');
  requireValue(/^(?:[+-]?R\$|R\$[+-]?|[+-]?)(?:\d{1,3}(?:\.\d{3})+|\d+)(?:,\d{1,2})?$/.test(compact),'Informe um valor como 1.234,56.');
  const s=compact.replace('R$','');
  const [whole,fraction='']=s.replace(/[.+-]/g,'').split(',');
  return amount((s.startsWith('-')?-1:1)*Number(whole+fraction.padEnd(2,'0')));
}
export function validDate(s) {
  const d=new Date(s+'T12:00:00Z');
  requireValue(typeof s==='string' && /^\d{4}-\d\d-\d\d$/.test(s) && s>'0000' && !s.startsWith('0000') && Number.isFinite(d.getTime()) && d.toISOString().slice(0,10)===s,'Data inválida.');
  return s;
}
function textField(v,max,required=false) {
  requireValue(v==null ? !required : typeof v==='string' && (!required || v.trim()) && v.length<=max && !/[\x00-\x08\x0b\x0c\x0e-\x1f]/.test(v),'Texto inválido (limite de '+max+' caracteres).');
}
export function sum(rows) {
  return rows.reduce((n,r)=>{
    const total=n+r.Cents;
    requireValue(Number.isSafeInteger(total),'Total acima da precisão suportada.');
    return total;
  },0);
}
export function balances(s,date=day()) {
  const total=sum(s.Movements.filter(m=>!m.Pending && m.Date<=date));
  const reserved=sum(s.Transfers.filter(t=>t.Date<=date));
  return {total,reserved,available:total-reserved};
}
export function validate(s) {
  requireValue(s?.Version===1 && ['claro','escuro'].includes(s.Theme) && [s.Movements,s.Pockets,s.Transfers,s.Cards,s.Bank?.Transfers].every(Array.isArray),'Estrutura ou versão de backup inválida.');
  const ids=new Set();
  function record(r) {
    requireValue(r && typeof r.Id==='string' && /^[\da-f]{32}$/i.test(r.Id) && !ids.has(r.Id),'Identificador inválido ou repetido.');
    ids.add(r.Id);
  }
  function movementFields(r) {
    validDate(r.Date); amount(r.Cents);
    if(r.Added!=null) validDate(r.Added);
    textField(r.Tags,250); textField(r.Document,80);
  }
  textField(s.Bank.Primary,60,true);
  requireValue(s.Cards.every(c=>typeof c==='string') && new Set(s.Cards.map(c=>c.toLowerCase())).size===s.Cards.length,'Cartões repetidos ou inválidos.');
  s.Cards.forEach(c=>textField(c,60,true));
  for(const m of s.Movements) {
    record(m); movementFields(m); textField(m.Reason,140,true); textField(m.Note,2000);
    textField(m.Account,60); textField(m.Category,60);
    if(m.OriginalDueDate!=null) validDate(m.OriginalDueDate);
    for(const k of ['Pending','Investment','Reconciled']) requireValue(m[k]===undefined || typeof m[k]==='boolean','Situação inválida.');
    requireValue(m.CardName==null || s.Cards.includes(m.CardName),'Cartão desconhecido.');
  }
  const pockets=new Map();
  for(const p of s.Pockets) {
    record(p); textField(p.Name,80,true);
    requireValue(colors.includes(p.Color),'Cor de caixinha inválida.');
    if(p.Goal!=null) requireValue(amount(p.Goal)>0,'A meta deve ser positiva.');
    pockets.set(p.Id,0);
  }
  for(const t of s.Transfers) {
    record(t); validDate(t.Date); amount(t.Cents);
    const balance=pockets.get(t.PocketId)+t.Cents;
    requireValue(Number.isSafeInteger(balance) && balance>=0,'Reserva ou histórico da caixinha inválido.');
    pockets.set(t.PocketId,balance);
  }
  for(const t of s.Bank.Transfers) {
    record(t); movementFields(t); textField(t.From,60,true); textField(t.To,60,true);
    requireValue(t.From.toLowerCase()!==t.To.toLowerCase() && t.Cents>0,'Informe contas diferentes e valor positivo.');
  }
  const o=s.Overview;
  requireValue(o && [1,2,3].includes(o.Columns) && typeof o.Investments==='boolean' && typeof o.Scroll==='boolean' && Array.isArray(o.Visible) && o.Visible.every(p=>panels.includes(p)) && new Set(o.Visible).size===o.Visible.length,'Preferências inválidas.');
  requireValue([s.ButtonX,s.ButtonY].every(n=>Number.isInteger(n)&&n>=0&&n<=10000),'Posição inválida.');
  sum(s.Movements.filter(m=>m.Cents>0)); sum(s.Movements.filter(m=>m.Cents<0)); balances(s);
  return s;
}
export function restore(raw) {
  requireValue(raw && raw.Version===1 && ['Movements','Pockets','Transfers','Theme'].every(k=>Object.hasOwn(raw,k)),'O arquivo não é um backup do Chaos Control.');
  return validate({...emptyLedger(),...raw});
}
export function reserve(s,pocketId,value,date=day()) {
  requireValue(s.Pockets.some(p=>p.Id===pocketId),'Caixinha desconhecida.');
  amount(value);
  const held=sum(s.Transfers.filter(t=>t.PocketId===pocketId));
  requireValue(value>0 ? value<=balances(s,date).available : -value<=held,value>0?'Saldo disponível insuficiente.':'Saldo da caixinha insuficiente.');
  s.Transfers.push({Id:id(),PocketId:pocketId,Date:date,Cents:value});
}
export function entries(s) {
  return [...s.Movements,...s.Bank.Transfers.flatMap(t=>[
    {...t,Account:t.From,Cents:-t.Cents,Reason:'Transferência para '+t.To,IsTransfer:true},
    {...t,Account:t.To,Reason:'Transferência de '+t.From,IsTransfer:true}
  ])];
}
export function status(m,today=day()) {
  if(m.Date>today) return 'Agendado';
  if(m.Pending) return 'Pendente';
  return m.Reconciled?'Conciliado':'Confirmado';
}
export const account=(s,m)=>m.Account || s.Bank.Primary;
export const category=m=>m.Category || m.Reason;
export const uniqueKey=m=>[m.Date,m.Cents,m.Reason.trim().replace(/\s+/g,' ').toLocaleUpperCase('pt-BR')].join('|');

