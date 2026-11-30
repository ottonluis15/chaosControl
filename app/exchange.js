import {cents,day,displayDate,fold,id,months,requireValue,uniqueKey,validDate} from './finance.js';
import {unzipSync,zipSync,strFromU8,strToU8} from './vendor/fflate.js';

function csvRows(text) {
  text=text.replace(/^\uFEFF/,'');
  const first=text.split(/\r?\n/,1)[0], sep=first.includes(';')?';':first.includes('\t')?'\t':',';
  const rows=[]; let row=[],value='',quoted=false;
  for(let i=0;i<text.length;i++){
    const c=text[i];
    if(c==='"' && (quoted || !value)){
      if(quoted && text[i+1]==='"'){value+='"';i++;} else quoted=!quoted;
    }else if(!quoted && c===sep){row.push(value);value='';}
    else if(!quoted && (c==='\n'||c==='\r')){
      if(c==='\r' && text[i+1]==='\n')i++;
      row.push(value); rows.push(row); row=[];value='';
    }else value+=c;
  }
  requireValue(!quoted,'Aspas não fechadas no CSV.');
  if(value || row.length)rows.push([...row,value]);
  return rows;
}
const esc=s=>String(s??'').replace(/[<>&"]/g,c=>({'<':'&lt;','>':'&gt;','&':'&amp;','"':'&quot;'})[c]);
const ns='http://schemas.openxmlformats.org/spreadsheetml/2006/main';
const rel='http://schemas.openxmlformats.org/officeDocument/2006/relationships';
const rels='http://schemas.openxmlformats.org/package/2006/relationships';
function xml(source){
  const doc=new DOMParser().parseFromString(source,'application/xml');
  requireValue(!doc.querySelector('parsererror'),'XML inválido na planilha.');
  return doc;
}
const nodes=(el,tag)=>Array.from(el.getElementsByTagNameNS('*',tag));
const strings=el=>nodes(el,'t').map(t=>t.textContent).join('');
function sheets(bytes){
  let expanded=0;
  const files=unzipSync(bytes,{filter:f=>{
    if(!/^xl\/.*(?:\.xml|\.rels)$/.test(f.name))return false;
    expanded+=f.originalSize;
    requireValue(expanded<=64*1024*1024,'Planilha acima do limite de leitura.');
    return true;
  }});
  function read(path){requireValue(files[path],'Componente da planilha ausente.');return xml(strFromU8(files[path]));}
  const book=read('xl/workbook.xml'), links=nodes(read('xl/_rels/workbook.xml.rels'),'Relationship');
  const shared=files['xl/sharedStrings.xml']?nodes(read('xl/sharedStrings.xml'),'si').map(strings):[];
  const epoch1904=['true','1'].includes(nodes(book,'workbookPr')[0]?.getAttribute('date1904'));
  const result=[];
  for(const sheet of nodes(book,'sheet')){
    const name=sheet.getAttribute('name'),month=months.findIndex(m=>fold(m)===fold(name))+1;
    if(!month)continue;
    const target=links.find(l=>l.getAttribute('Id')===sheet.getAttributeNS(rel,'id'))?.getAttribute('Target');
    requireValue(target,'Aba inválida.');
    const path=new URL(target,'https://local.invalid/xl/workbook.xml').pathname.slice(1);
    const rows=nodes(read(path),'row').map(row=>{
      const cells=[];
      for(const c of nodes(row,'c')){
        const col=c.getAttribute('r')?.match(/^[A-Z]+/)?.[0];
        const index=col?Array.from(col).reduce((v,l)=>v*26+l.charCodeAt(0)-64,0)-1:cells.length;
        requireValue(index<=16383,'Coluna inválida.');
        const v=nodes(c,'v')[0]?.textContent??'',type=c.getAttribute('t');
        cells[index]=type==='inlineStr'?strings(c):type==='s'?shared[Number(v)]??'':(!type||type==='n')&&v!==''?Number(v):v;
      }
      return cells;
    });
    result.push({name,month,rows,epoch1904});
  }
  requireValue(result.length,'Use abas com nomes de meses, como Janeiro.');
  return result;
}
function readDate(value,year,epoch1904){
  if(typeof value==='number'){
    const serial=Math.floor(value);
    requireValue(serial>=0 && serial<3000000 && (epoch1904 || serial!==60),'Data do Excel inválida.');
    return validDate(new Date((epoch1904?Date.UTC(1904,0,1):Date.UTC(1899,11,31))+(serial-(!epoch1904 && serial>60?1:0))*86400000).toISOString().slice(0,10));
  }
  const s=String(value??'').trim(),m=s.match(/^(\d{1,2})\/(\d{1,2})(?:\/(\d{4}))?$/);
  return validDate(m?[m[3]||year,m[2].padStart(2,'0'),m[1].padStart(2,'0')].join('-'):s);
}
export async function preview(file,state,year){
  requireValue(file.size<=64*1024*1024,'Arquivo acima de 64 MB.');
  const groups=/\.xlsx$/i.test(file.name)?sheets(new Uint8Array(await file.arrayBuffer())):[{name:'CSV',rows:csvRows(await file.text())}];
  const keys=new Set(state.Movements.map(uniqueKey)), result=[];
  for(const {name,month,rows,epoch1904} of groups){
    const nonempty=rows.filter(r=>r.some(v=>v!=null && v!==''));
    if(!nonempty.length)continue;
    const header=nonempty.shift().map(fold);
    const columns=['data','valor','motivo','observacao'].map(k=>header.indexOf(k));
    if(columns.slice(0,3).includes(-1)){result.push({source:name,message:'Cabeçalho esperado: Data, Valor e Motivo.'});continue;}
    nonempty.forEach((row,i)=>{
      const item={source:name+' · '+(i+2)};
      try{
        requireValue(row.length<=header.length,'Colunas excedentes.');
        const [date,value,reason,note]=columns.map(c=>row[c]);
        const DateValue=readDate(date,year,epoch1904);
        requireValue(!month || Number(DateValue.slice(5,7))===month,'Mês diferente da aba.');
        const numeric=typeof value==='number';
        if(numeric)requireValue(Number.isFinite(value)&&Math.abs(value-Math.round(value*100)/100)<0.0000001,'Valor com mais de duas casas.');
        const m={Id:id(),Date:DateValue,Added:day(),Cents:cents(numeric?value.toFixed(2).replace('.',','):value),Reason:String(reason??'').trim(),Note:String(note??'').trim()};
        requireValue(m.Reason && m.Reason.length<=140 && m.Note.length<=2000,'Motivo ou observação inválidos.');
        const key=uniqueKey(m); item.label=m.Reason+' · '+displayDate(m.Date);
        if(keys.has(key))item.message='Duplicada';
        else{keys.add(key);item.movement=m;item.message='Pronta';}
      }catch(error){item.message=error.message;}
      result.push(item);
    });
  }
  return result;
}
export function csv(rows){
  const quote=v=>'"'+String(v??'').replace(/"/g,'""')+'"';
  return '\uFEFFData;Valor;Motivo;Observação\r\n'+rows.map(m=>[displayDate(m.Date),(m.Cents/100).toFixed(2).replace('.',','),m.Reason,m.Note].map(quote).join(';')).join('\r\n');
}
export function workbook(rows){
  const files={};
  const put=(path,data)=>{files[path]=strToU8('<?xml version="1.0" encoding="UTF-8"?>'+data);};
  const refs=months.map((name,i)=>({name,index:i+1,path:'worksheets/sheet'+(i+1)+'.xml'}));
  const mime='application/vnd.openxmlformats-officedocument.spreadsheetml.';
  put('[Content_Types].xml','<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="'+mime+'sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="'+mime+'styles+xml"/>'+refs.map(r=>'<Override PartName="/xl/'+r.path+'" ContentType="'+mime+'worksheet+xml"/>').join('')+'</Types>');
  put('_rels/.rels','<Relationships xmlns="'+rels+'"><Relationship Id="book" Type="'+rel+'/officeDocument" Target="xl/workbook.xml"/></Relationships>');
  put('xl/workbook.xml','<workbook xmlns="'+ns+'" xmlns:r="'+rel+'"><sheets>'+refs.map(r=>'<sheet name="'+r.name+'" sheetId="'+r.index+'" r:id="s'+r.index+'"/>').join('')+'</sheets></workbook>');
  put('xl/_rels/workbook.xml.rels','<Relationships xmlns="'+rels+'"><Relationship Id="styles" Type="'+rel+'/styles" Target="styles.xml"/>'+refs.map(r=>'<Relationship Id="s'+r.index+'" Type="'+rel+'/worksheet" Target="'+r.path+'"/>').join('')+'</Relationships>');
  put('xl/styles.xml','<styleSheet xmlns="'+ns+'"><numFmts count="2"><numFmt numFmtId="164" formatCode="dd/m"/><numFmt numFmtId="165" formatCode="&quot;R$&quot; #,##0.00"/></numFmts><fonts count="1"><font><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf/></cellStyleXfs><cellXfs count="3"><xf/><xf numFmtId="164" applyNumberFormat="1"/><xf numFmtId="165" applyNumberFormat="1"/></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>');
  for(const r of refs){
    const data=[['Data','Valor','Motivo','Observação'],...rows.filter(m=>Number(m.Date.slice(5,7))===r.index).map(m=>[m.Date,m.Cents/100,m.Reason,m.Note??''])];
    put('xl/'+r.path,'<worksheet xmlns="'+ns+'"><sheetData>'+data.map((row,i)=>'<row r="'+(i+1)+'">'+row.map((v,j)=>{
      const cell=' r="'+String.fromCharCode(65+j)+(i+1)+'"';
      if(i>0 && j===0 && v>='1900-01-01'){
        const serial=(Date.parse(v+'T00:00:00Z')-Date.UTC(1899,11,31))/86400000+(v>='1900-03-01'?1:0);
        return '<c'+cell+' s="1"><v>'+serial+'</v></c>';
      }
      return typeof v==='number'?'<c'+cell+' s="2"><v>'+v+'</v></c>' :'<c'+cell+' t="inlineStr"><is><t xml:space="preserve">'+esc(v)+'</t></is></c>';
    }).join('')+'</row>').join('')+'</sheetData></worksheet>');
  }
  return zipSync(files);
}

