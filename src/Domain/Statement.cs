using System;
using System.Collections.Generic;
using System.Linq;

namespace ChaosControl {
    public sealed class AccountTransfer {
        public string Id {get;set;} public string Date {get;set;}
        public string Added {get;set;} public string Document {get;set;} public string Tags {get;set;}
        public string From {get;set;} public string To {get;set;} public long Cents {get;set;}
    }
    public sealed class BankBook {
        public string Primary {get;set;} public List<AccountTransfer> Transfers {get;set;}
        public BankBook(){Primary="Conta principal";Transfers=new List<AccountTransfer>();}
        public void Validate(){
            Rules.Text(Primary,60,true);Rules.Require(Transfers!=null,"Transferências ausentes.");
            var ids=new HashSet<string>();foreach(var t in Transfers){
                Rules.Require(t!=null,"Transferência inválida.");Rules.Unique(ids,t.Id);Rules.CheckDate(t.Date);
                if(t.Added!=null) Rules.CheckDate(t.Added); Rules.Text(t.Document,80,false); Rules.Text(t.Tags,250,false);
                Rules.Text(t.From,60,true);Rules.Text(t.To,60,true);Rules.Amount(t.Cents);
                Rules.Require(t.Cents>0 && !String.Equals(t.From,t.To,StringComparison.OrdinalIgnoreCase),"Escolha contas diferentes e um valor positivo.");
            }
        }
        public IEnumerable<Movement> Legs(string end){
            foreach(var t in Transfers.Where(t=>String.CompareOrdinal(t.Date,end)<=0)){
                yield return new Movement{Id=t.Id,Date=t.Date,Added=t.Added,Document=t.Document,Tags=t.Tags,Account=t.From,Cents=-t.Cents,Reason="Transferência para "+t.To};
                yield return new Movement{Id=t.Id,Date=t.Date,Added=t.Added,Document=t.Document,Tags=t.Tags,Account=t.To,Cents=t.Cents,Reason="Transferência de "+t.From};
            }
        }
    }
    internal sealed class StatementEntry {
        public Movement Item; public bool Transfer;
        public long Confirmed,Projected;
        public string Status(string today){
            if(String.CompareOrdinal(Item.Date,today)>0)return "Agendados";
            if(Item.Pending)return "Pendentes";return Item.Reconciled?"Conciliados":"Confirmados";
        }
    }
    internal sealed class StatementTotals {
        public long Opening,Income,In,Expense,Out;
        public long Result{get{return checked(Income+Expense+In+Out);}}
        public long Closing{get{return checked(Opening+Result);}}
        public void Add(StatementEntry row,bool opening){
            long value=row.Item.Cents;
            checked {if(opening)Opening+=value;else if(row.Transfer){if(value>0)In+=value;else Out+=value;}
                else if(value>0)Income+=value;else Expense+=value;}
        }
    }
    internal sealed class AccountStatement {
        public readonly StatementTotals Confirmed=new StatementTotals(),Projected=new StatementTotals();
        public readonly List<StatementEntry> Rows=new List<StatementEntry>();
        public AccountStatement(Ledger ledger,string account,string start,string end,string today,Func<StatementEntry,bool> include){
            var entries=ledger.Movements.Where(m=>String.CompareOrdinal(m.Date,end)<=0).Select(m=>new StatementEntry{Item=m})
                .Concat(ledger.Bank.Legs(end).Select(m=>new StatementEntry{Item=m,Transfer=true}));
            foreach(var row in entries.Where(r=>String.Equals(r.Item.Account??ledger.Bank.Primary,account,StringComparison.OrdinalIgnoreCase)).OrderBy(r=>r.Item.Date)){
                bool opening=String.CompareOrdinal(row.Item.Date,start)<0;
                if(!opening && !include(row))continue;
                Projected.Add(row,opening);
                if(!row.Item.Pending && String.CompareOrdinal(row.Item.Date,today)<=0)Confirmed.Add(row,opening);
                if(!opening){row.Confirmed=Confirmed.Closing;row.Projected=Projected.Closing;Rows.Add(row);}
            }
        }
    }
}
