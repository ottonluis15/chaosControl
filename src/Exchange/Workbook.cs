using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace ChaosControl {
    internal static class Workbook {
        static readonly XNamespace S="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        static readonly XNamespace P="http://schemas.openxmlformats.org/package/2006/relationships";
        static readonly XNamespace C="http://schemas.openxmlformats.org/package/2006/content-types";
        const string Office="application/vnd.openxmlformats-officedocument.spreadsheetml.";
        static XElement Rel(string id,string type,string target) { return new XElement(P+"Relationship",new XAttribute("Id",id),new XAttribute("Type",R.NamespaceName+"/"+type),new XAttribute("Target",target)); }
        static XElement Override(string path,string type) { return new XElement(C+"Override",new XAttribute("PartName","/"+path),new XAttribute("ContentType",Office+type+"+xml")); }
        static void Part(ZipArchive zip,string path,XElement xml) { using(var stream=zip.CreateEntry(path).Open()) xml.Save(stream); }
        static XElement Row(int number,params object[] values) {
            var row=new XElement(S+"row",new XAttribute("r",number));
            for(int i=0;i<values.Length;i++) {
                var cell=new XElement(S+"c",new XAttribute("r",((char)('A'+i)).ToString()+number));
                if(values[i] is decimal) cell.Add(new XAttribute("s",1),new XElement(S+"v",((decimal)values[i]).ToString(CultureInfo.InvariantCulture)));
                else cell.Add(new XAttribute("t","inlineStr"),new XElement(S+"is",new XElement(S+"t",new XAttribute(XNamespace.Xml+"space","preserve"),values[i]??"")));
                row.Add(cell);
            }
            return row;
        }
        public static void Write(string path,IEnumerable<Movement> movements,int year) {
            using(var zip=ZipFile.Open(path,ZipArchiveMode.Create)) {
                var types=new XElement(C+"Types",new XElement(C+"Default",new XAttribute("Extension","rels"),new XAttribute("ContentType","application/vnd.openxmlformats-package.relationships+xml")),Override("xl/workbook.xml","sheet.main"),Override("xl/styles.xml","styles"));
                var rels=new XElement(P+"Relationships",Rel("styles","styles","styles.xml")); var sheets=new XElement(S+"sheets");
                for(int month=1;month<=12;month++) {
                    string file="worksheets/sheet"+month+".xml"; string id="rId"+month;
                    types.Add(Override("xl/"+file,"worksheet")); rels.Add(Rel(id,"worksheet",file));
                    sheets.Add(new XElement(S+"sheet",new XAttribute("name",Rules.Months[month-1]),new XAttribute("sheetId",month),new XAttribute(R+"id",id)));
                    var data=new XElement(S+"sheetData",Row(1,"Data","Valor","Motivo","Observação")); int n=1;
                    string prefix=year.ToString("0000")+"-"+month.ToString("00")+"-";
                    foreach(var m in movements.Where(m=>m.Date.StartsWith(prefix)).OrderBy(m=>m.Date))
                        data.Add(Row(++n,Rules.CheckDate(m.Date).ToString("dd/M",CultureInfo.InvariantCulture),m.Cents/100m,m.Reason,m.Note));
                    var cols=new XElement(S+"cols");
                    for(int i=1;i<=4;i++) cols.Add(new XElement(S+"col",new XAttribute("min",i),new XAttribute("max",i),new XAttribute("width",new[]{12,20,38,60}[i-1]),new XAttribute("customWidth",1)));
                    Part(zip,"xl/"+file,new XElement(S+"worksheet",cols,data));
                }
                string style="<styleSheet xmlns='"+S+"'><numFmts count='1'><numFmt numFmtId='164' formatCode='&quot;R$&quot; #,##0.00;-&quot;R$&quot; #,##0.00'/></numFmts><fonts count='1'><font><sz val='11'/><name val='Calibri'/></font></fonts><fills count='2'><fill><patternFill patternType='none'/></fill><fill><patternFill patternType='gray125'/></fill></fills><borders count='1'><border/></borders><cellStyleXfs count='1'><xf numFmtId='0' fontId='0' fillId='0' borderId='0'/></cellStyleXfs><cellXfs count='2'><xf numFmtId='0' fontId='0' fillId='0' borderId='0' xfId='0'/><xf numFmtId='164' fontId='0' fillId='0' borderId='0' xfId='0' applyNumberFormat='1'/></cellXfs><cellStyles count='1'><cellStyle name='Normal' xfId='0' builtinId='0'/></cellStyles></styleSheet>";
                Part(zip,"xl/styles.xml",XElement.Parse(style));
                Part(zip,"[Content_Types].xml",types); Part(zip,"_rels/.rels",new XElement(P+"Relationships",Rel("doc","officeDocument","xl/workbook.xml")));
                Part(zip,"xl/workbook.xml",new XElement(S+"workbook",new XAttribute(XNamespace.Xmlns+"r",R),sheets));
                Part(zip,"xl/_rels/workbook.xml.rels",rels);
            }
        }
        static XElement Xml(ZipArchive zip,string name) {
            var entry=zip.GetEntry(name); Rules.Require(entry!=null,"Parte ausente na planilha: "+name);
            using(var s=entry.Open()) using(var r=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64000000})) return XElement.Load(r);
        }
        static int Col(string reference) {
            int n=0; foreach(char c in reference.TakeWhile(Char.IsLetter)) n=checked(n*26+c-'A'+1);
            Rules.Require(n>=1 && n<=16384,"Referência de coluna inválida."); return n-1;
        }
        static string Target(string path) { return new Uri(new Uri("http://local/xl/workbook.xml"),path).AbsolutePath.TrimStart('/'); }
        static string RichText(XElement container) {
            if(container==null) return "";
            return String.Concat(container.Elements().Select(x=>x.Name==S+"t"?x.Value:x.Name==S+"r"?(string)x.Element(S+"t"):""));
        }
        public static List<InputRow> Read(string path) {
            var rows=new List<InputRow>();
            using(var zip=ZipFile.OpenRead(path)) {
                var book=Xml(zip,"xl/workbook.xml"); var prop=book.Element(S+"workbookPr");
                string epoch=prop==null?null:(string)prop.Attribute("date1904"); bool old=epoch=="1" || epoch=="true";
                var rel=Xml(zip,"xl/_rels/workbook.xml.rels").Elements().ToDictionary(x=>(string)x.Attribute("Id"));
                var ss=rel.Values.FirstOrDefault(x=>((string)x.Attribute("Type")??"").EndsWith("/sharedStrings"));
                var shared=ss==null?new string[0]:Xml(zip,Target((string)ss.Attribute("Target"))).Elements(S+"si").Select(RichText).ToArray();
                foreach(var sheet in book.Descendants(S+"sheet")) {
                    string name=(string)sheet.Attribute("name");
                    int month=Array.FindIndex(Rules.Months,m=>String.Equals(m,name.Trim(),StringComparison.OrdinalIgnoreCase))+1;
                    if(month==0) { rows.Add(new InputRow{Source=name,Error="Aba sem nome de mês."}); continue; }
                    var part=rel[(string)sheet.Attribute(R+"id")]; var xml=Xml(zip,Target((string)part.Attribute("Target")));
                    Tables.Header header=null; int seq=0;
                    foreach(var row in xml.Descendants(S+"row")) {
                        seq++; string source=name+" · "+((string)row.Attribute("r")??seq.ToString());
                        try {
                            var cells=new Dictionary<int,string>(); var numeric=new HashSet<int>(); int col=-1;
                            foreach(var cell in row.Elements(S+"c")) {
                                string reference=(string)cell.Attribute("r"); col=reference==null?col+1:Col(reference);
                                string type=(string)cell.Attribute("t")??"n", v=(string)cell.Element(S+"v")??"";
                                if(type=="inlineStr") v=RichText(cell.Element(S+"is"));
                                else if(type=="s") v=shared[int.Parse(v)];
                                else if(type=="n" && v!="") numeric.Add(col);
                                else if(type=="d") { DateTime d; if(DateTime.TryParse(v,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out d)) v=Rules.Iso(d); }
                                cells[col]=v;
                            }
                            if(cells.Count==0 || cells.Values.All(String.IsNullOrWhiteSpace)) continue;
                            string[] values=new string[cells.Keys.Max()+1]; foreach(var c in cells) values[c.Key]=c.Value;
                            if(header==null) { try { header=new Tables.Header(values); } catch(ArgumentException e) { rows.Add(new InputRow{Source=source,Error=e.Message+" Aba ignorada."}); break; } continue; }
                            var line=header.Row(values,source,month); line.NumericAmount=numeric.Contains(header.Amount); line.SerialDay=numeric.Contains(header.Day); line.Epoch1904=old; rows.Add(line);
                        } catch(Exception ex) { rows.Add(new InputRow{Source=source,Error="Célula inválida. "+ex.Message}); }
                    }
                }
            }
            return rows;
        }
    }
}
