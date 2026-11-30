const {DatabaseSync}=require('node:sqlite');

// O banco do WPF é aberto apenas para leitura, inclusive em instalações anteriores à 1.7.1.
module.exports=function readLegacy(filename){
  const db=new DatabaseSync(filename,{readOnly:true});
  try{
    db.exec('BEGIN');
    const all=(sql)=>db.prepare(sql).all();
    const tables=new Set(all("SELECT name FROM sqlite_master WHERE type='table'").map(r=>r.name));
    const rows=(table)=>tables.has(table)?all('SELECT * FROM '+table+' ORDER BY rowid'):[];
    const lookup=table=>new Map(rows(table).map(r=>[r.id,r]));
    const details=lookup('movement_details'),search=lookup('movement_search'),due=lookup('settled_due_dates');
    const investments=lookup('investment_links'),reconciled=lookup('reconciled_movements');
    const config=all('SELECT version,theme FROM settings WHERE id=1')[0];
    const result={Version:config.version,Theme:config.theme,Cards:rows('cards').map(r=>r.name),
      Movements:all('SELECT * FROM movements ORDER BY rowid').map(m=>{
        const d=details.get(m.id)||{},q=search.get(m.id)||{};
        return {Id:m.id,Date:m.day,Cents:m.cents,Reason:m.reason,Note:m.note,Account:d.account,Category:d.category,
          CardName:d.card,Pending:!!d.pending,Investment:investments.has(m.id),Reconciled:reconciled.has(m.id),
          OriginalDueDate:due.get(m.id)?.due,Added:q.added,Document:q.document,Tags:q.tags};
      }),
      Transfers:all('SELECT id AS Id,pocket AS PocketId,day AS Date,cents AS Cents FROM transfers ORDER BY rowid'),
      Pockets:all('SELECT id AS Id,name AS Name,goal AS Goal,color AS Color FROM pockets ORDER BY rowid')};
    const overview=rows('overview_preferences')[0],bank=rows('bank_book')[0],button=rows('floating_button')[0];
    if(overview)result.Overview=JSON.parse(overview.options);
    if(bank)result.Bank=JSON.parse(bank.data);
    if(button){result.ButtonX=button.x;result.ButtonY=button.y;}
    return result;
  }finally{db.close();}
};

