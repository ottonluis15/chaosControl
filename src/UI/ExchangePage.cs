using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        const string JsonFilter="Backup JSON (*.json)|*.json";
        const string XlsxFilter="Pasta de trabalho Excel (*.xlsx)|*.xlsx";
        const string CsvFilter="CSV (*.csv)|*.csv";
        void ExchangePage() {
            Heading("Importar e exportar","Transfira movimentações por planilha ou faça uma cópia completa do aplicativo.");
            Group("Importar movimentações","Escolha uma planilha Excel com abas mensais ou um arquivo CSV. Você poderá conferir as linhas antes de salvar.",Button("Escolher planilha",ImportTable,true));
            Group("Exportar movimentações","Escolha o ano. O Excel contém uma aba por mês. O CSV reúne o ano inteiro e usa ponto e vírgula como separador.",Button("Exportar Excel",()=>ExportTable(true)),Button("Exportar CSV",()=>ExportTable(false)));
            Group("Backup completo","O JSON inclui movimentações, caixinhas, histórico e tema. Restaurar substitui os dados atuais.",Button("Salvar backup",Backup),Button("Restaurar backup",Restore));
        }
        void Group(string title,string description,params Button[] buttons) {
            var p=new StackPanel();p.Children.Add(Section(title));p.Children.Add(Text(description,14,"Muted")); var a=Actions(buttons);a.Margin=new Thickness(0,12,0,0);p.Children.Add(a);body.Children.Add(Card(p));
        }
        string Open(string filter) {var d=new OpenFileDialog{Filter=filter};return d.ShowDialog(this)==true?d.FileName:null;}
        string Save(string filter,string name) {var d=new SaveFileDialog{Filter=filter,FileName=name,AddExtension=true,OverwritePrompt=true};return d.ShowDialog(this)==true?d.FileName:null;}
        int? YearDialog(string title,string explanation) {
            int y=0; var f=new Form(this,title); f.Add(Text(explanation,14,"Muted")); var v=f.Input("Ano",DateTime.Today.Year.ToString(),4);
            bool ok=f.Run("Continuar",()=>Rules.Require(v.Text.Length==4 && Int32.TryParse(v.Text,out y) && y>=1000 && y<=9999,"Informe um ano de quatro dígitos.")); return ok?(int?)y:null;
        }
        void ImportTable() {
            string path=Open(XlsxFilter+"|"+CsvFilter);if(path==null)return;
            List<InputRow> rows=Path.GetExtension(path).Equals(".xlsx",StringComparison.OrdinalIgnoreCase)?Workbook.Read(path):Tables.ReadCsv(path);
            int? y=null; if(rows.Any(r=>r.Error==null && !r.SerialDay && Rules.MissingYear(r.Day))) {y=YearDialog("Ano da importação","Qual ano deve ser aplicado às datas sem ano, como 01/9? As datas completas conservam o ano original."); if(!y.HasValue)return;}
            var preview=Tables.PreviewRows(rows,state,y); int valid=preview.Count(r=>r.Item!=null);
            var f=new Form(this,"Pré-visualização da importação",1000);
            f.Add(Text(valid+" pronta(s) para importar   ·   "+preview.Count(r=>r.Resultado=="Duplicada")+" duplicada(s)   ·   "+preview.Count(r=>r.Item==null && r.Resultado!="Duplicada")+" com erro ou ignorada(s)",14,"Ink",true));
            if(rows.Count==0) f.Add(Text("Nenhuma linha de dados encontrada.",14,"Muted")); else f.Add(Table(preview,"Origem","Data","Valor","Motivo","Observação|Observacao","Resultado"));
            f.Run("Importar "+valid+" linha(s)",()=>Change(s=>{var keys=new HashSet<string>(s.Movements.Select(Rules.Key));foreach(var p in preview.Where(r=>r.Item!=null))if(keys.Add(Rules.Key(p.Item)))s.Movements.Add(p.Item);}),valid>0);
        }
        void ExportTable(bool excel) {
            int? y=YearDialog("Ano da exportação","Escolha o ano das movimentações que deseja exportar.");if(!y.HasValue)return;
            string path=Save(excel?XlsxFilter:CsvFilter,"Chaos-Control-"+y+(excel?".xlsx":".csv")); if(path==null)return;
            var rows=state.Movements.Where(m=>Rules.CheckDate(m.Date).Year==y).ToList();
            Tables.SaveFile(path,tmp=>{if(excel)Workbook.Write(tmp,rows,y.Value);else Tables.Csv(tmp,rows);}); Done("Exportação concluída.");
        }
        void Backup() {string path=Save(JsonFilter,"Chaos-Control-"+Rules.Today+".json"); if(path!=null){Tables.SaveFile(path,tmp=>Tables.Backup(tmp,state));Done("Backup salvo.");}}
        void Restore() {
            string path=Open(JsonFilter);if(path==null)return; var incoming=Tables.Restore(path);
            if(Ask(this,"Substituir todos os dados atuais pelo backup de "+Path.GetFileName(path)+"?\n\n"+incoming.Movements.Count+" movimentações, "+incoming.Pockets.Count+" caixinhas e "+incoming.Transfers.Count+" transferências.")){
                state=db.Change(old=>incoming);Render();Done("Backup restaurado.");
            }
        }
        void Done(string message) {MessageBox.Show(this,message,"Chaos Control",MessageBoxButton.OK,MessageBoxImage.Information);}
    }
}
