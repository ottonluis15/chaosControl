import {day,money,displayDate,account,category,status} from './finance.js';
export const $=s=>document.querySelector(s);
export const h=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'})[c]);
export const button=(action,label,value='',cls='')=>'<button type="button" class="'+cls+'" data-action="'+h(action)+'" data-value="'+h(value)+'">'+h(label)+'</button>';
export const card=(name,body)=>'<section class="card"><h2>'+h(name)+'</h2>'+body+'</section>';
export const blank=(s='Nenhum lançamento neste período.')=>'<p class="empty">'+h(s)+'</p>';
export const row=(label,value,detail='')=>'<div class="row"><span>'+h(label)+(detail?'<small>'+h(detail)+'</small>':'')+'</span><b>'+h(value)+'</b></div>';
export const metrics=items=>'<div class="metrics">'+items.map(([name,value])=>'<section class="metric"><small>'+h(name)+'</small><strong>'+h(value)+'</strong></section>').join('')+'</div>';
export const toolbar=(...items)=>'<div class="toolbar">'+items.join('')+'</div>';
export function field(label,name,value='',options={}){
  const {type='text',required=false,max,wide=false,list='',step}=options;
  return '<label class="field '+(wide?'wide':'')+'">'+h(label)+'<input name="'+h(name)+'" type="'+type+'" value="'+h(value)+'"'+(required?' required':'')+(max?' maxlength="'+max+'"':'')+(list?' list="'+h(list)+'"':'')+(step?' step="'+h(step)+'"':'')+'></label>';
}
export const check=(label,name,on,value='on')=>'<label class="check"><input type="checkbox" name="'+h(name)+'" value="'+h(value)+'" '+(on?'checked':'')+'>'+h(label)+'</label>';
export function select(label,name,values,selected){
  return '<label class="field">'+h(label)+'<select name="'+h(name)+'">'+values.map(v=>{
    const [key,text]=Array.isArray(v)?v:[v,v];return '<option value="'+h(key)+'" '+(String(key)===String(selected)?'selected':'')+'>'+h(text)+'</option>';
  }).join('')+'</select></label>';
}
export const choices=(id,values)=>'<datalist id="'+id+'">'+values.map(v=>'<option value="'+h(v)+'"></option>').join('')+'</datalist>';
export const grid=fields=>'<div class="form-grid">'+fields.join('')+'</div>';
export const accounts=s=>[...new Set([s.Bank.Primary,...s.Movements.map(m=>account(s,m)),...s.Bank.Transfers.flatMap(t=>[t.From,t.To])])].sort();
export const byDate=(a,b)=>a.Date.localeCompare(b.Date);
export function ledgerTable(s,rows,actions=()=>'',balance){
  if(!rows.length)return blank();
  return '<div class="table-wrap"><table><thead><tr><th>Data</th><th>Lançamento</th><th>Valor</th>'+(balance?'<th>Acumulado</th>':'')+'<th></th></tr></thead><tbody>'+rows.map((m,i)=>'<tr><td>'+h(displayDate(m.Date))+'</td><td><b>'+h(m.Reason)+'</b><small>'+h([account(s,m),m.IsTransfer?'Transferência':category(m),status(m)].join(' · '))+'</small></td><td class="amount '+(m.Cents<0?'loss':'gain')+'">'+h(money(m.Cents))+'</td>'+(balance?'<td>'+h(money(balance[i]))+'</td>':'')+'<td>'+actions(m)+'</td></tr>').join('')+'</tbody></table></div>';
}
export const monthEnd=month=>{const [y,m]=month.split('-').map(Number);return day(new Date(y,m,0));};
export const periodRows=(s,month)=>s.Movements.filter(m=>m.Date.slice(0,7)===month).sort(byDate);
export const normalizedAmount=n=>(Math.abs(n)/100).toFixed(2).replace('.',',');
export function toast(msg){$('#notice').textContent=msg;clearTimeout(toast.timer);toast.timer=setTimeout(()=>$('#notice').textContent='',4200);}
export function modal(title,html,callback,submit='Salvar'){
  const dialog=$('#dialog'),form=$('#editor');$('#dialog h2').textContent=title;$('#fields').innerHTML=html;$('#form-error').textContent='';$('#submit').textContent=submit;
  form.onsubmit=async event=>{
    event.preventDefault();if($('#submit').disabled)return;
    $('#submit').disabled=true;
    try{await callback(new FormData(form));dialog.close();}
    catch(error){$('#form-error').textContent=error.message;}
    finally{$('#submit').disabled=false;}
  };
  dialog.showModal();
}

