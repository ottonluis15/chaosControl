import test from 'node:test';
import assert from 'node:assert/strict';
import {mkdtempSync,rmSync} from 'node:fs';
import {join} from 'node:path';
import {tmpdir} from 'node:os';
import {DatabaseSync} from 'node:sqlite';
import readLegacy from '../desktop/legacy.cjs';
import {balances,cents,emptyLedger,entries,id,reserve,restore,validate,validDate} from '../app/finance.js';
const date='2026-11-30';
const item=(c,extra={})=>({Id:id(),Date:date,Cents:c,Reason:'Teste',...extra});

test('valores em centavos e datas de calendário',()=>{
  assert.equal(cents('-R$ 1.234,56'),-123456);
  for(const v of ['0','1,234','1 2','1.20','1e2'])assert.throws(()=>cents(v));
  assert.equal(validDate('2024-02-29'),'2024-02-29');assert.throws(()=>validDate('2026-02-29'));
});
test('reservas descontam somente saldo confirmado e impedem excesso',()=>{
  const s=emptyLedger(),p={Id:id(),Name:'Viagem',Goal:null,Color:'#4967DB'};
  s.Pockets.push(p);s.Movements.push(item(13800),item(5000,{Pending:true}),item(3000,{Date:'2026-12-01'}));
  reserve(s,p.Id,5000,date);reserve(s,p.Id,-1000,date);
  assert.deepEqual(balances(s,date),{total:13800,reserved:4000,available:9800});
  assert.throws(()=>reserve(s,p.Id,9801,date));assert.throws(()=>reserve(s,p.Id,-4001,date));validate(s);
});
test('transferência gera duas pontas e conserva o saldo geral',()=>{
  const s=emptyLedger();s.Bank.Transfers.push({Id:id(),Date:date,From:'Banco A',To:'Banco B',Cents:850});
  validate(s);assert.deepEqual(entries(s).map(m=>m.Cents),[-850,850]);assert.equal(balances(s,date).total,0);
});
test('backups antigos preservam dados e campos opcionais recebem os padrões',()=>{
  const m=item(-345,{OriginalDueDate:'2026-11-28',Tags:'mercado',Document:'1',Reconciled:true});
  const s=restore({Version:1,Theme:'claro',Movements:[m],Pockets:[],Transfers:[]});
  assert.deepEqual(restore(JSON.parse(JSON.stringify(s))),s);assert.equal(s.ButtonX,10000);
  assert.throws(()=>restore({...s,Movements:[m,m]}));assert.throws(()=>restore({...s,Version:2}));
  assert.throws(()=>restore({...s,Transfers:[{Id:id(),PocketId:id(),Date:date,Cents:1}]}));
});
test('migração somente leitura de um banco Windows anterior à tabela de detalhes',()=>{
  const dir=mkdtempSync(join(tmpdir(),'chaos-finance-')),file=join(dir,'fixture.sqlite3');
  try{
    const db=new DatabaseSync(file);
    db.exec("CREATE TABLE settings(id,version,theme);INSERT INTO settings VALUES(1,1,'claro');CREATE TABLE movements(id,day,cents,reason,note);CREATE TABLE pockets(id,name,goal,color);CREATE TABLE transfers(id,pocket,day,cents);");
    db.prepare('INSERT INTO movements VALUES(?,?,?,?,?)').run(id(),date,9900,'Entrada',null);db.close();
    const s=restore(readLegacy(file));assert.equal(s.Movements[0].Cents,9900);assert.equal(s.Theme,'claro');
    const db2=new DatabaseSync(file,{readOnly:true});assert.equal(db2.prepare("SELECT count(*) AS n FROM sqlite_master WHERE type='table'").get().n,4);db2.close();
  }finally{rmSync(dir,{recursive:true,force:true});}
});

