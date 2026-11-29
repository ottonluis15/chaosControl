using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        const string StatementPage="Extrato de contas";
        DateTime statementMonth=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
        string statementAccount,statementSearch="";
        bool statementReady,confirmedBalance,showNotes;
        readonly string[] statementStatuses={"Pendentes","Agendados","Confirmados","Conciliados"};
        readonly HashSet<string> hiddenStatuses=new HashSet<string>();
        string[] BankNames(){return state.Movements.Select(AccountOf).Concat(new[]{state.Bank.Primary})
            .Concat(state.Bank.Transfers.SelectMany(t=>new[]{t.From,t.To})).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToArray();}
        void Statement(){
            Heading(StatementPage,statementMonth.ToString("MMMM yyyy",Rules.Br));
            if(statementReady){DrawStatement();return;}
            var loading=Text("Carregando extrato…",14,"Muted");body.Children.Add(loading);
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
                if(!body.Children.Contains(loading))return;
                try{state=db.Read();statementReady=true;Render();}
                catch(Exception ex){statementReady=false;body.Children.Clear();body.Children.Add(Section("Não foi possível carregar o extrato"));body.Children.Add(Text(ex.Message));body.Children.Add(Button("Tentar novamente",Render));}
            }));
        }
        void SelectMonth(DateTime date){statementMonth=new DateTime(date.Year,date.Month,1);Render();}
        void StatementCalendar(){
            var form=new Form(this,"Selecionar mês");var calendar=new Calendar{SelectedDate=statementMonth,DisplayDate=statementMonth,Language=System.Windows.Markup.XmlLanguage.GetLanguage("pt-BR")};form.Add(calendar);
            form.Run("Aplicar",()=>SelectMonth(calendar.SelectedDate??statementMonth));
        }
        void StatementPeriod(){
            var f=new Form(this,"Mês do extrato");
            var monthChoice=f.Choose("Mês",Rules.Months,statementMonth.Month-1);var y=f.Input("Ano",statementMonth.Year.ToString(),4);
            f.Run("Aplicar",()=>{int yr;Rules.Require(int.TryParse(y.Text,out yr) && yr>=1 && yr<=9999,"Informe um ano válido.");SelectMonth(new DateTime(yr,monthChoice.SelectedIndex+1,1));});
        }
        void RenameAccount(){
            string before=statementAccount;var f=new Form(this,"Editar conta");var input=f.Input("Nome da conta",before,60);
            f.Run("Salvar",()=>{string name=input.Text.Trim();Rules.Text(name,60,true);
                Rules.Require(!BankNames().Any(n=>!Same(n,before) && Same(n,name)),"Já existe uma conta com esse nome.");
                Change(s=>{foreach(var m in s.Movements)if(Same(m.Account??s.Bank.Primary,before))m.Account=name;
                    foreach(var t in s.Bank.Transfers){if(Same(t.From,before))t.From=name;if(Same(t.To,before))t.To=name;}
                    if(Same(s.Bank.Primary,before))s.Bank.Primary=name;},false);
                statementAccount=name;Render();});
        }
        static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        void NewAccountTransfer(){
            var f=new Form(this,"Transferir entre contas");
            f.Add(Text("Conta de origem · "+statementAccount));
            var dest=f.Input("Conta de destino","",60);var day=f.Input("Data (dd/mm/aaaa)",Rules.Display(Rules.Today),10);var value=f.Input("Valor (R$)","",25);
            var doc=f.Input("Número de documento","",80);var tags=f.Input("Tags (separadas por vírgula)","",250);
            f.Run("Transferir",()=>Change(s=>s.Bank.Transfers.Add(new AccountTransfer{Added=Rules.Today,Document=doc.Text.Trim(),Tags=tags.Text.Trim(),Id=Rules.Id(),From=statementAccount,To=dest.Text.Trim(),Date=Rules.Iso(Rules.ParseDate(day.Text,null,null)),Cents=Rules.ParseMoney(value.Text)})));
        }
        void StatementOptions(){
            var f=new Form(this,"Configurar extrato");var balance=f.Choose("Saldo acumulado na lista",new[]{"Projetado","Confirmado"},confirmedBalance?1:0);
            var note=f.Choose("Exibir observações",new[]{"Não","Sim"},showNotes?1:0);
            f.Run("Aplicar",()=>{confirmedBalance=balance.SelectedIndex==1;showNotes=note.SelectedIndex==1;Render();});
        }
        void DrawStatement(){
            var names=BankNames();if(!names.Contains(statementAccount,StringComparer.OrdinalIgnoreCase))statementAccount=state.Bank.Primary;
            string start=Rules.Iso(statementMonth),end=Rules.Iso(new DateTime(statementMonth.Year,statementMonth.Month,DateTime.DaysInMonth(statementMonth.Year,statementMonth.Month)));
            string openingDate=statementMonth>DateTime.MinValue?Rules.Display(Rules.Iso(statementMonth.AddDays(-1))):"—";
            var stmt=new AccountStatement(state,statementAccount,start,end,Rules.Today,r=>!hiddenStatuses.Contains(r.Status(Rules.Today)) &&
                (r.Item.Reason+" "+r.Item.Note).IndexOf(statementSearch,StringComparison.CurrentCultureIgnoreCase)>=0);
            var left=new StackPanel();var selector=PanelTitle("Conta");var strip=new DockPanel();
            var pen=BillIcon("\uE70F","Editar conta",RenameAccount);DockPanel.SetDock(pen,Dock.Right);strip.Children.Add(pen);
            strip.Children.Add(Glyph("\uE825",16,state.Theme=="escuro"?"#DFE5FF":Navy));
            var accounts=new ComboBox{ItemsSource=names,SelectedItem=statementAccount,MinWidth=85,Padding=new Thickness(5)};
            AutomationProperties.SetName(accounts,"Conta do extrato");accounts.SelectionChanged+=(o,e)=>{if(accounts.SelectedItem!=null){statementAccount=(string)accounts.SelectedItem;Render();}};strip.Children.Add(accounts);selector.Children.Add(strip);
            var controls=new WrapPanel{Margin=new Thickness(0,10,0,0)};
            var prev=BillIcon("\uE76B","Mês anterior",()=>SelectMonth(statementMonth.AddMonths(-1)));prev.IsEnabled=statementMonth>DateTime.MinValue;
            var next=BillIcon("\uE76C","Próximo mês",()=>SelectMonth(statementMonth.AddMonths(1)));next.IsEnabled=statementMonth.Year<9999 || statementMonth.Month<12;
            controls.Children.Add(prev);controls.Children.Add(Text(statementMonth.ToString("MMMM yyyy",Rules.Br),14));controls.Children.Add(next);
            controls.Children.Add(BillIcon("\uE787","Calendário",StatementCalendar));controls.Children.Add(BillIcon("\uE713","Selecionar mês e ano",StatementPeriod));selector.Children.Add(controls);left.Children.Add(Card(selector));
            var summary=PanelTitle("Situação confirmada/projetada (R$)");var c=stmt.Confirmed;var p=stmt.Projected;
            Action<string,string,string> line=(label,a,b)=>{var g=Columns(1.35,1,1);g.Margin=new Thickness(0,4,0,4);Put(g,Text(label,12),0);Put(g,Text(a,12),1);Put(g,Text(b,12),2);summary.Children.Add(g);};
            line("","Confirmado","Projetado");var labels=new[]{"Saldo anterior","Receitas","Transferências de entrada","Despesas","Transferências de saída","Resultado","Saldo final"};
            var cv=new[]{c.Opening,c.Income,c.In,c.Expense,c.Out,c.Result,c.Closing};var pv=new[]{p.Opening,p.Income,p.In,p.Expense,p.Out,p.Result,p.Closing};
            for(int i=0;i<labels.Length;i++)line(labels[i],Rules.Money(cv[i]),Rules.Money(pv[i]));left.Children.Add(Card(summary));
            var list=new StackPanel();var bar=new WrapPanel();list.Children.Add(bar);
            Action<Button> tool=b=>{b.Margin=new Thickness(0,1,4,4);bar.Children.Add(b);};
            tool(Button("Filtrar",()=>{var f=new Form(this,"Filtrar extrato");var input=f.Input("Descrição ou observação",statementSearch,140);f.Run("Aplicar",()=>{statementSearch=input.Text.Trim();Render();});}));
            foreach(var status in statementStatuses)tool(Button(status,()=>{if(!hiddenStatuses.Add(status))hiddenStatuses.Remove(status);Render();},!hiddenStatuses.Contains(status)));
            tool(BillIcon("\uE8AB","Transferir entre contas",NewAccountTransfer));tool(BillIcon("\uE713","Configurar extrato",StatementOptions));tool(BillIcon("\uE740","Alternar tela cheia",ToggleBillsFullscreen));
            string balanceTitle=confirmedBalance?"Saldo confirmado":"Saldo projetado";
            var report=new List<string[]>{new[]{"Status","Data","Descrição","Valor",balanceTitle},new[]{"",openingDate,"Saldo anterior","",Rules.Money(confirmedBalance?c.Opening:p.Opening)}};
            tool(BillIcon("\uE74E","Exportar extrato CSV",()=>ExportStatement(report)));tool(BillIcon("\uE749","Imprimir extrato",()=>PrintStatement(report)));
            list.Children.Add(Text(balanceTitle,13,"Muted",true));list.Children.Add(Line("Saldo anterior",openingDate,report[1][4],"Ink"));
            foreach(var row in stmt.Rows){
                var m=row.Item;var status=row.Status(Rules.Today);var total=Rules.Money(confirmedBalance?row.Confirmed:row.Projected);
                report.Add(new[]{status,Rules.Display(m.Date),m.Reason,Rules.Money(m.Cents),total});
                var g=Columns(.95,1.35,.85,.4,1);
                g.Margin=new Thickness(0,6,0,6);
                var info=new StackPanel();info.Children.Add(Text((status=="Pendentes"?"◷":status=="Agendados"?"◴":status=="Conciliados"?"✓✓":"✓")+" "+status,11,"Muted"));info.Children.Add(Text(Rules.Display(m.Date),11));Put(g,info,0);
                var desc=new StackPanel();desc.Children.Add(Text(m.Reason,13,"Ink",true));if(showNotes)desc.Children.Add(Text(m.Note??"",12,"Muted"));Put(g,desc,1);
                Put(g,Text(Rules.Money(m.Cents),13,m.Cents<0?"Red":"Green"),2);
                var menu=new ContextMenu();var details=new MenuItem{Header="Ver detalhes"};details.Click+=(o,e)=>MessageBox.Show(this,String.Join(Environment.NewLine,new[]{Rules.Display(m.Date),m.Reason,statementAccount,Rules.Money(m.Cents),m.Note}),"Lançamento");menu.Items.Add(details);
                if(!row.Transfer && !m.Pending && String.CompareOrdinal(m.Date,Rules.Today)<=0){var action=new MenuItem{Header=m.Reconciled?"Desfazer conciliação":"Marcar como conciliado"};action.Click+=(o,e)=>Guard(()=>Change(s=>s.Movements.Single(x=>x.Id==m.Id).Reconciled=!m.Reconciled));menu.Items.Add(action);}
                var more=Button("⋮",()=>menu.IsOpen=true);more.Padding=new Thickness(1);menu.PlacementTarget=more;AutomationProperties.SetName(more,"Opções de "+m.Reason);Put(g,more,3);Put(g,Text(total,13,"Ink",true),4);list.Children.Add(g);
            }
            if(stmt.Rows.Count==0)list.Children.Add(Text("Nenhum lançamento neste mês para a conta e os filtros selecionados.",14,"Muted"));
            var right=Card(list);var grid=Columns(1,1.7);grid.Children.Add(left);grid.Children.Add(right);grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            Action<double> arrange=w=>{bool wide=w>=825;grid.ColumnDefinitions[1].Width=new GridLength(wide?1.7:0,GridUnitType.Star);Grid.SetRow(right,wide?0:1);Grid.SetColumn(right,wide?1:0);right.Margin=new Thickness(wide?10:0,0,0,12);};
            arrange(body.ActualWidth);grid.SizeChanged+=(o,e)=>arrange(e.NewSize.Width);body.Children.Add(grid);
        }
        void ExportStatement(List<string[]> rows){
            string path=Save(CsvFilter,"Extrato-"+statementMonth.ToString("yyyy-MM")+".csv");if(path==null)return;
            Tables.SaveFile(path,tmp=>{using(var w=new StreamWriter(tmp,false,new UTF8Encoding(true)))foreach(var row in rows)w.WriteLine(String.Join(";",row.Select(v=>"\""+v.Replace("\"","\"\"")+"\"")));});Done("Extrato exportado.");
        }
        void PrintStatement(List<string[]> rows){
            var print=new PrintDialog();if(print.ShowDialog()!=true)return;
            var doc=new FlowDocument{PageWidth=print.PrintableAreaWidth,PageHeight=print.PrintableAreaHeight,PagePadding=new Thickness(30),ColumnWidth=Math.Max(1,print.PrintableAreaWidth-60)};
            doc.Blocks.Add(new Paragraph(new Bold(new Run(StatementPage+" · "+statementAccount+" · "+statementMonth.ToString("MMMM yyyy",Rules.Br)))));
            foreach(var row in rows)doc.Blocks.Add(new Paragraph(new Run(String.Join("   ",row))));
            print.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator,StatementPage);
        }
    }
}
