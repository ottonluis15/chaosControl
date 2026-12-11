import test from 'node:test';
import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {mkdtemp,readFile,writeFile,rm,readdir} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import path from 'node:path';
import {financialExport,readPeer,appVersion} from '../app/integration.js';
import {emptyLedger} from '../app/finance.js';
import exchange from '../desktop/exchange.cjs';

test('resumo em reais distingue fluxo mensal e reserva histórica',()=>{
  const state=emptyLedger(),today=new Date(2026,11,10,12);
  assert.deepEqual(financialExport(state,today).months,[]);
  state.Movements=[
    {Date:'2026-12-01',Cents:100000,Investment:true},{Date:'2026-12-03',Cents:-30000},
    {Date:'2026-12-04',Cents:1234,Pending:true},{Date:'2026-12-11',Cents:-5678}];
  state.Transfers=[{Date:'2026-10-10',Cents:40000},{Date:'2026-12-06',Cents:15000},{Date:'2026-12-07',Cents:-5000}];
  state.Bank.Transfers=[{Date:'2026-12-03',From:'A',To:'B',Cents:10000}];
  const out=financialExport(state,today);
  assert.equal(out.savingsTotal,500);
  assert.deepEqual(out.months[1],{month:'2026-11',income:0,expense:0,savings:0,balance:0});
  assert.deepEqual(out.months[2],{month:'2026-12',income:1000,expense:300,savings:100,balance:600});
  assert.equal(appVersion,JSON.parse(readFileSync(new URL('../package.json',import.meta.url),'utf8')).version);
});


test('leitura do par tolera extensões e rejeita dados incompatíveis',()=>{
  const p={app:'rottontina',contractVersion:1,updatedAt:'2026-12-10T01:00:00Z',appVersion:'1.14.0',extra:true,savingsGoal:{name:'Reserva',target:5000},summary:{habitsStreakBest:7,moodAvgMonth:4.25,energyAvgMonth:0,goalsDonePct:50}};
  assert.equal(readPeer(JSON.stringify(p)).summary.habitsStreakBest,7);
  assert.throws(()=>readPeer('{'));
  assert.throws(()=>readPeer(JSON.stringify({...p,contractVersion:2})));
  assert.throws(()=>readPeer(JSON.stringify({...p,savingsGoal:{name:'Reserva',target:-1}})));
});

test('desktop publica, substitui e desconecta preservando os dois arquivos',async()=>{
  const root=await mkdtemp(path.join(tmpdir(),'chaos-exchange-'));
  try{
    let invoke;
    const origin='chaos://app',event={senderFrame:{url:origin+'/index.html'}};
    exchange.register({app:{getPath:()=>root},dialog:{showOpenDialog:()=>({filePaths:[root]})},ipcMain:{handle:(_,fn)=>{invoke=(...args)=>fn(event,...args);}}},origin);
    await invoke('pick');
    assert.deepEqual(await invoke('read'),{});
    const file=path.join(root,'rottontina-export.json');
    await writeFile(file,'{"peer":true}');
    for(const n of [1,2])await invoke('write',{folder:root,text:JSON.stringify({app:'chaoscontrol',n})});
    assert.deepEqual(await invoke('read'),{text:'{"peer":true}'});
    await invoke('disconnect');
    assert.deepEqual((await readdir(root)).sort(),['chaoscontrol-export.json','rottontina-export.json']);
    assert.equal(JSON.parse(await readFile(path.join(root,'chaoscontrol-export.json'))).n,2);
    assert.equal(await readFile(file,'utf8'),'{"peer":true}');
  }finally{await rm(root,{recursive:true,force:true});}
});
