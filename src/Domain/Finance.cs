using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ChaosControl {
    public sealed class Movement {
        public string Id { get; set; }
        public string Date { get; set; }
        public long Cents { get; set; }
        public string Reason { get; set; }
        public string Note { get; set; }
        public string Account { get; set; }
        public string Category { get; set; }
        public string CardName { get; set; }
        public bool Investment { get; set; }
        public bool Reconciled {get;set;}
        public string OriginalDueDate {get;set;}
        public string Added {get;set;} public string Document {get;set;} public string Tags {get;set;}
        public bool Pending { get; set; }
    }
    public sealed class Pocket {
        public string Id { get; set; }
        public string Name { get; set; }
        public long? Goal { get; set; }
        public string Color { get; set; }
    }
    public sealed class Transfer {
        public string Id { get; set; }
        public string PocketId { get; set; }
        public string Date { get; set; }
        public long Cents { get; set; }
    }
    public sealed class OverviewOptions {
        public static readonly string[] Names={"Saldos de caixa","Contas a pagar","Últimos lançamentos","Resultado do mês","Despesas por categoria","Cartões de crédito","Balanço patrimonial","Contas a receber","Despesas por centro","Fluxo de caixa","Metas de despesa"};
        public int Columns {get;set;}
        public bool Scroll {get;set;}
        public bool Investments {get;set;}
        public List<string> Visible {get;set;}
        public OverviewOptions(){Columns=3;Scroll=true;Investments=true;Visible=Names.Take(6).ToList();}
        public void Validate(){
            Rules.Require(Columns>=1 && Columns<=3 && Visible!=null && Visible.All(Names.Contains) && Visible.Distinct().Count()==Visible.Count,"Preferências da visão geral inválidas.");
        }
    }
    public sealed class Ledger {
        public OverviewOptions Overview {get;set;}
        public BankBook Bank {get;set;}
        public int ButtonX {get;set;}
        public int ButtonY {get;set;}
        public Ledger() { ButtonX=ButtonY=10000; Bank=new BankBook(); Overview=new OverviewOptions(); Cards=new List<string>(); }
        public List<string> Cards { get; set; }
        public int Version { get; set; }
        public string Theme { get; set; }
        public List<Movement> Movements { get; set; }
        public List<Pocket> Pockets { get; set; }
        // A ordem de inserção preserva o histórico, inclusive no mesmo dia.
        public List<Transfer> Transfers { get; set; }
        public static Ledger Empty() {
            return new Ledger { Version=1, Theme="escuro", Movements=new List<Movement>(), Pockets=new List<Pocket>(), Transfers=new List<Transfer>() };
        }
        public long Reserved(string id=null) { return Transfers.Where(t=>id==null || t.PocketId==id).Sum(t=>t.Cents); }
        public long Total(string day) { return Movements.Where(m=>!m.Pending && String.CompareOrdinal(m.Date,day)<=0).Sum(m=>m.Cents); }
        public long Available(string day) { return checked(Total(day)-Reserved()); }
        public void Move(string id, long cents) {
            Rules.Require(Pockets.Any(p=>p.Id==id),"Caixinha desconhecida.");
            Rules.Amount(cents);
            Rules.Require(cents>0 ? cents<=Available(Rules.Today) : checked(Reserved(id)+cents)>=0,
                cents>0 ? "O depósito ultrapassa o saldo disponível." : "A retirada ultrapassa o saldo da caixinha.");
            Transfers.Add(new Transfer {Id=Rules.Id(),PocketId=id,Date=Rules.Today,Cents=cents});
        }
        public void Validate() {
            Rules.Require(Version==1 && (Theme=="claro" || Theme=="escuro") && Movements!=null && Pockets!=null && Transfers!=null,"Estrutura ou versão de backup inválida.");
            Rules.Require(Cards!=null && Cards.Distinct(StringComparer.OrdinalIgnoreCase).Count()==Cards.Count,"Lista de cartões inválida.");
            foreach(var card in Cards) Rules.Text(card,60,true);
            Rules.Require(Overview!=null,"Preferências ausentes."); Overview.Validate(); Rules.Require(ButtonX>=0 && ButtonX<=10000 && ButtonY>=0 && ButtonY<=10000,"Posição do botão inválida."); Rules.Require(Bank!=null,"Dados bancários ausentes.");Bank.Validate();
            var ids=new HashSet<string>();
            foreach (var m in Movements) {
                Rules.Require(m!=null,"Movimentação vazia."); Rules.Unique(ids,m.Id);
                if(m.Added!=null) Rules.CheckDate(m.Added); Rules.Text(m.Document,80,false); Rules.Text(m.Tags,250,false);
                Rules.Text(m.Account,60,false); Rules.Text(m.Category,60,false); Rules.Require(m.CardName==null || Cards.Contains(m.CardName),"Cartão desconhecido.");
                if(m.OriginalDueDate!=null)Rules.CheckDate(m.OriginalDueDate);
                Rules.CheckDate(m.Date); Rules.Amount(m.Cents); Rules.Text(m.Reason,140,true); Rules.Text(m.Note,2000,false);
            }
            var balances=new Dictionary<string,long>();
            foreach (var p in Pockets) {
                Rules.Require(p!=null,"Caixinha vazia."); Rules.Unique(ids,p.Id); Rules.Text(p.Name,80,true);
                Rules.Require(Rules.Colors.Contains(p.Color),"Cor de caixinha inválida.");
                if(p.Goal.HasValue) { Rules.Amount(p.Goal.Value); Rules.Require(p.Goal>0,"A meta deve ser positiva."); }
                balances.Add(p.Id,0);
            }
            foreach (var t in Transfers) {
                Rules.Require(t!=null,"Transferência vazia."); Rules.Unique(ids,t.Id); Rules.CheckDate(t.Date); Rules.Amount(t.Cents);
                Rules.Require(t.PocketId!=null && balances.ContainsKey(t.PocketId),"Transferência sem caixinha.");
                balances[t.PocketId]=checked(balances[t.PocketId]+t.Cents);
                Rules.Require(balances[t.PocketId]>=0,"Histórico com retirada superior à reserva.");
            }
            // Verifica também overflow nos agregados antes de gravar qualquer alteração.
            Finance.Summary(Movements); Available(Rules.Today);
        }
    }
    public sealed class Totals { public long Income, Expense; public long Net { get { return Income-Expense; } } }
    public static class Finance {
        public static Totals Summary(IEnumerable<Movement> rows) {
            var total=new Totals();
            checked { foreach(var m in rows) { if(m.Cents>0) total.Income+=m.Cents; else total.Expense-=m.Cents; } }
            return total;
        }
    }
    public static class Rules {
        public static readonly CultureInfo Br=CultureInfo.GetCultureInfo("pt-BR");
        public static readonly string[] Months={"Janeiro","Fevereiro","Março","Abril","Maio","Junho","Julho","Agosto","Setembro","Outubro","Novembro","Dezembro"};
        public static readonly string[] Colors={"#4967DB","#1C866E","#A15386","#B36C29","#8054C4","#487A90"};
        public static readonly string[] ColorNames={"Azul","Verde","Rosa","Âmbar","Violeta","Petróleo"};
        public static string Today { get { return Iso(DateTime.Today); } }
        public static string Iso(DateTime d) { return d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture); }
        public static string Display(string iso) { return CheckDate(iso).ToString("dd/MM/yyyy",Br); }
        public static string Id() { return Guid.NewGuid().ToString("N"); }
        public static void Require(bool ok,string message) { if(!ok) throw new ArgumentException(message); }
        public static void Unique(HashSet<string> ids,string id) { Guid g; Require(Guid.TryParseExact(id,"N",out g) && ids.Add(id),"Identificador inválido ou repetido."); }
        public static void Text(string v,int max,bool required) { Require((!required || !String.IsNullOrWhiteSpace(v)) && (v==null || v.Length<=max),"Texto obrigatório ausente ou acima do limite de "+max+" caracteres.");
            try { if(v!=null) System.Xml.XmlConvert.VerifyXmlChars(v); }
            catch(System.Xml.XmlException) { throw new ArgumentException("O texto contém caracteres de controle inválidos."); }
        }
        public static void Amount(long v) { Require(v!=0 && v>=-99999999999999L && v<=99999999999999L,"Informe um valor diferente de zero, até R$ 999.999.999.999,99."); }
        public static string Money(long cents) { return (cents/100m).ToString("C2",Br); }
        public static long ParseMoney(string source) {
            Require(!Regex.IsMatch(source??"", @"\d\s+\d"),"Espaço entre os dígitos do valor.");
            string s=Regex.Replace((source??"").Trim(),@"\s+","");
            Require(Regex.IsMatch(s,@"^(?:[+-]?R\$|R\$[+-]?|[+-]?)(?:\d{1,3}(?:\.\d{3})+|\d+)(?:,\d{1,2})?$"),"Valor inválido. Exemplo: -R$ 1.234,56.");
            s=s.Replace("R$","").Replace(".","").Replace(',','.');
            decimal value;
            Require(decimal.TryParse(s,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value),"Valor fora do limite.");
            return DecimalCents(value);
        }
        public static long DecimalCents(decimal v) {
            Require(v<=999999999999.99m && v>=-999999999999.99m && decimal.Round(v,2)==v,"Valor fora do limite ou com mais de duas casas decimais.");
            long cents=(long)(v*100m); Amount(cents); return cents;
        }
        public static DateTime CheckDate(string s) {
            DateTime d; Require(DateTime.TryParseExact(s,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d),"Data inválida."); return d;
        }
        public static bool MissingYear(string s) { return Regex.IsMatch((s??"").Trim(),@"^\d{1,2}/\d{1,2}$"); }
        public static DateTime ParseDate(string s,int? year,int? month) {
            s=(s??"").Trim();
            if(MissingYear(s)) { Require(year.HasValue,"Escolha o ano para datas sem ano."); s+="/"+year.Value.ToString("0000"); }
            DateTime d; Require(DateTime.TryParseExact(s,new[]{"d/M/yyyy","dd/MM/yyyy","yyyy-MM-dd"},CultureInfo.InvariantCulture,DateTimeStyles.None,out d),"Data inválida.");
            Require(!month.HasValue || month.Value==d.Month,"O mês da data difere do mês da aba."); return d;
        }
        public static string Key(Movement m) { return m.Date+"|"+m.Cents.ToString(CultureInfo.InvariantCulture)+"|"+Regex.Replace(m.Reason.Trim(),@"\s+"," ").ToUpper(Br); }
    }
}

