using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.VisualBasic.FileIO;

namespace ChaosControl {
    internal sealed class InputRow {
        public string Source, Day, Amount, Reason, Note, Error;
        public int? Month;
        public bool NumericAmount, SerialDay, Epoch1904;
    }
    internal sealed class Preview {
        public string Origem {get;set;} public string Data {get;set;} public string Valor {get;set;}
        public string Motivo {get;set;} public string Observacao {get;set;} public string Resultado {get;set;}
        public Movement Item;
    }
    internal static class Tables {
        public static List<Preview> PreviewRows(IEnumerable<InputRow> rows,Ledger state,int? year) {
            var keys=new HashSet<string>(state.Movements.Select(Rules.Key)); var result=new List<Preview>();
            foreach(var row in rows) {
                var p=new Preview{Origem=row.Source,Data=row.Day,Valor=row.Amount,Motivo=row.Reason,Observacao=row.Note};
                try {
                    if(row.Error!=null) throw new ArgumentException(row.Error);
                    string day=row.Day;
                    if(row.SerialDay) {
                        decimal n; Rules.Require(decimal.TryParse(day,NumberStyles.Float,CultureInfo.InvariantCulture,out n) && n>=0 && n<3000000,"Data numérica inválida.");
                        int serial=(int)decimal.Floor(n);
                        Rules.Require(row.Epoch1904 || serial!=60,"Data inexistente no calendário do Excel.");
                        day=Rules.Iso((row.Epoch1904?new DateTime(1904,1,1):new DateTime(1899,12,31)).AddDays(serial-(!row.Epoch1904 && serial>60?1:0)));
                    }
                    var date=Rules.ParseDate(day,year,row.Month); long value;
                    if(row.NumericAmount) {
                        decimal n; Rules.Require(decimal.TryParse(row.Amount,NumberStyles.Float,CultureInfo.InvariantCulture,out n),"Valor numérico inválido."); value=Rules.DecimalCents(n);
                    } else value=Rules.ParseMoney(row.Amount);
                    Rules.Text(row.Reason,140,true); Rules.Text(row.Note,2000,false);
                    var m=new Movement{Id=Rules.Id(),Added=Rules.Today,Date=Rules.Iso(date),Cents=value,Reason=row.Reason.Trim(),Note=(row.Note??"").Trim()};
                    p.Data=Rules.Display(m.Date); p.Valor=Rules.Money(value);
                    if(keys.Add(Rules.Key(m))) { p.Item=m; p.Resultado="Pronta"; } else p.Resultado="Duplicada";
                } catch(Exception ex) { p.Resultado="Ignorada · "+ex.Message; }
                result.Add(p);
            }
            return result;
        }
        internal sealed class Header {
            int day,amount,reason,note;
            public Header(string[] fields) {
                var f=fields.Select(v=>(v??"").Trim().ToLower(Rules.Br)).ToList();
                day=f.IndexOf("data"); amount=f.IndexOf("valor"); reason=f.IndexOf("motivo"); note=f.IndexOf("observação"); if(note<0) note=f.IndexOf("observacao");
                Rules.Require(day>=0 && amount>=0 && reason>=0,"Cabeçalho esperado: Data, Valor e Motivo.");
            }
            public int Day {get{return day;}} public int Amount {get{return amount;}}
            public InputRow Row(string[] cells,string source,int? month) {
                Func<int,string> at=i=>i>=0 && i<cells.Length?cells[i]??"":"";
                return new InputRow{Day=at(day),Amount=at(amount),Reason=at(reason),Note=at(note),Source=source,Month=month};
            }
        }
        public static List<InputRow> ReadCsv(string path) {
            var rows=new List<InputRow>();
            string first; using(var r=new StreamReader(path,true)) first=r.ReadLine()??"";
            string sep=first.Contains(";")?";":first.Contains("\t")?"\t":",";
            using(var reader=new TextFieldParser(path,new UTF8Encoding(false,true),true)) {
                reader.TextFieldType=FieldType.Delimited; reader.SetDelimiters(sep); reader.HasFieldsEnclosedInQuotes=true;
                Header header; int columnCount;
                try { var titles=reader.ReadFields()??new string[0]; columnCount=titles.Length; header=new Header(titles); }
                catch(Exception e) {rows.Add(new InputRow{Source="CSV · 1",Error=e.Message}); return rows;}
                while(!reader.EndOfData) {
                    long line=reader.LineNumber;
                    try {
                        var fields=reader.ReadFields();
                        if(fields.Length>columnCount) rows.Add(new InputRow{Source="CSV · "+line,Error="Colunas excedentes. Confira o separador e as aspas."});
                        else rows.Add(header.Row(fields,"CSV · "+line,null));
                    }
                    catch(MalformedLineException) { rows.Add(new InputRow{Source="CSV · "+line,Error="Aspas ou separador inválido."}); }
                }
            }
            return rows;
        }
        public static void Csv(string path,IEnumerable<Movement> rows) {
            using(var w=new StreamWriter(path,false,new UTF8Encoding(true))) {
                w.WriteLine("Data;Valor;Motivo;Observação");
                foreach(var m in rows.OrderBy(x=>x.Date))
                    w.WriteLine(String.Join(";",new[]{Rules.Display(m.Date),(m.Cents/100m).ToString("0.00",Rules.Br),m.Reason,m.Note??""}.Select(v=>"\""+v.Replace("\"","\"\"")+"\"")));
            }
        }
        static JavaScriptSerializer Json() { return new JavaScriptSerializer {MaxJsonLength=64*1024*1024}; }
        public static void Backup(string path,Ledger s) { s.Validate(); File.WriteAllText(path,Json().Serialize(s),new UTF8Encoding(false)); }
        public static Ledger Restore(string path) {
            var s=Json().Deserialize<Ledger>(File.ReadAllText(path)); Rules.Require(s!=null,"Backup vazio."); s.Validate(); return s;
        }
        public static void SaveFile(string destination,Action<string> write) {
            string temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(destination)),Rules.Id()+".tmp");
            try { write(temp); if(File.Exists(destination)) File.Replace(temp,destination,null); else File.Move(temp,destination); }
            finally { if(File.Exists(temp)) File.Delete(temp); }
        }
    }
}
