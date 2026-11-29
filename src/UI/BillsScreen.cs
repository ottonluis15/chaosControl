using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        const string BillsPage="Contas a pagar e receber";
        DateTime billStart=Monday(DateTime.Today),billEnd=Monday(DateTime.Today).AddDays(6);
        int billPeriod;
        bool receiving,showDue=true,showScheduled=true,billFullscreen,latestFirst,onlyLate;
        WindowStyle oldStyle; WindowState oldState;
        string billSearch="";
        static DateTime Monday(DateTime date){return date.AddDays(-(((int)date.DayOfWeek+6)%7));}
        void SetBillPeriod(DateTime anchor,int kind,DateTime end){
            DateTime start=kind==0?Monday(anchor):kind==1?new DateTime(anchor.Year,anchor.Month,1):anchor;
            DateTime last=kind==0?start.AddDays(6):kind==1?new DateTime(start.Year,start.Month,DateTime.DaysInMonth(start.Year,start.Month)):end;
            Rules.Require(last>=start,"A data final deve ser igual ou posterior à inicial.");
            billPeriod=kind;billStart=start;billEnd=last;Render();
        }
        void ShiftBills(int direction){
            if(billPeriod==1){SetBillPeriod(billStart.AddMonths(direction),1,billEnd);return;}
            int days=direction*((billEnd-billStart).Days+1);
            SetBillPeriod(billStart.AddDays(days),billPeriod,billEnd.AddDays(days));
        }
        void BillPeriodDialog(){
            var f=new Form(this,"Tipo de período");
            var type=f.Choose("Período",new[]{"Semana","Mês","Personalizado"},billPeriod);
            var start=f.Input("Data inicial (dd/mm/aaaa)",Rules.Display(Rules.Iso(billStart)),10);
            var end=f.Input("Data final (dd/mm/aaaa)",Rules.Display(Rules.Iso(billEnd)),10);
            end.IsEnabled=billPeriod==2;type.SelectionChanged+=(o,e)=>end.IsEnabled=type.SelectedIndex==2;
            f.Run("Aplicar",()=>SetBillPeriod(Rules.ParseDate(start.Text,null,null),type.SelectedIndex,
                type.SelectedIndex==2?Rules.ParseDate(end.Text,null,null):billEnd));
        }
        void BillCalendar(){
            var f=new Form(this,"Ir para uma data");var cal=new Calendar{SelectedDate=billStart,DisplayDate=billStart,Language=System.Windows.Markup.XmlLanguage.GetLanguage("pt-BR")};f.Add(cal);
            f.Run("Aplicar",()=>{var date=cal.SelectedDate??billStart;SetBillPeriod(date,billPeriod,billPeriod==2?date.AddDays((billEnd-billStart).Days):date);});
        }
        Button BillIcon(string glyph,string name,Action action){
            var b=Button("",action);b.Content=Glyph(glyph,16,state.Theme=="escuro"?"#DFE5FF":Navy);
            b.ToolTip=name;AutomationProperties.SetName(b,name);b.Padding=new Thickness(9,7,9,7);return b;
        }
        void BillEscape(object sender,KeyEventArgs e){if(e.Key==Key.Escape){ToggleBillsFullscreen();e.Handled=true;}}
        void ToggleBillsFullscreen(){
            if(!billFullscreen){oldStyle=WindowStyle;oldState=WindowState;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;WindowState=WindowState.Maximized;PreviewKeyDown+=BillEscape;}
            else{PreviewKeyDown-=BillEscape;WindowState=WindowState.Normal;WindowStyle=oldStyle;WindowState=oldState;}
            billFullscreen=!billFullscreen;
        }
        string BillRange(){return Rules.Display(Rules.Iso(billStart))+" – "+Rules.Display(Rules.Iso(billEnd));}
        void BillsScreen(){
            Heading(BillsPage,"Vencimentos e baixas do período");
            var tabs=Actions(Button("A pagar",()=>{receiving=false;Render();},!receiving),Button("A receber",()=>{receiving=true;Render();},receiving));
            tabs.HorizontalAlignment=HorizontalAlignment.Center;tabs.Margin=new Thickness(0,0,0,12);body.Children.Add(tabs);
            string start=Rules.Iso(billStart),end=Rules.Iso(billEnd);
            var outstanding=state.Movements.Where(m=>m.Pending && String.CompareOrdinal(m.Date,start)>=0 && String.CompareOrdinal(m.Date,end)<=0).ToList();
            var totals=Finance.Summary(outstanding);
            var left=new StackPanel();var periodBox=new StackPanel();
            var navDate=new WrapPanel();
            foreach(var b in new[]{BillIcon("\uE76B","Período anterior",()=>ShiftBills(-1)),BillIcon("\uE787","Abrir calendário",BillCalendar),BillIcon("\uE713","Tipo de período",BillPeriodDialog),BillIcon("\uE76C","Próximo período",()=>ShiftBills(1))})navDate.Children.Add(b);
            periodBox.Children.Add(Section(BillRange()));periodBox.Children.Add(navDate);left.Children.Add(Card(periodBox));
            var summary=PanelTitle("Resultado do período");summary.Children.Add(Line("A pagar","",Rules.Money(totals.Expense),"Red"));summary.Children.Add(Line("A receber","",Rules.Money(totals.Income),"Green"));summary.Children.Add(Line("Resultado","",Rules.Money(totals.Net),"Ink"));left.Children.Add(Card(summary));
            var list=new StackPanel();var bar=new WrapPanel();
            var filtered=outstanding.Where(m=>(m.Cents>0)==receiving && (String.CompareOrdinal(m.Date,Rules.Today)>0?showScheduled:showDue)
                && (!onlyLate || String.CompareOrdinal(m.Date,Rules.Today)<0)
                && (m.Reason+" "+AccountOf(m)+" "+m.Note).IndexOf(billSearch,StringComparison.CurrentCultureIgnoreCase)>=0);
            var rows=(latestFirst?filtered.OrderByDescending(m=>m.Date):filtered.OrderBy(m=>m.Date)).ToList();
            foreach(var b in new[]{Button("Filtrar",BillFilter),Button("Pendentes",()=>{showDue=!showDue;Render();},showDue),Button("Agendados",()=>{showScheduled=!showScheduled;Render();},showScheduled),
                BillIcon("\uE713","Configurar lista",BillOptions),BillIcon("\uE740","Alternar tela cheia",ToggleBillsFullscreen),
                BillIcon("\uE74E","Exportar lista CSV",()=>ExportBills(rows)),BillIcon("\uE749","Imprimir lista",()=>PrintBills(rows))}){
                b.Margin=new Thickness(0,0,4,4);bar.Children.Add(b);}
            list.Children.Add(bar);
            string include=receiving?"Incluir receita":"Incluir despesa";
            Action addBill=()=>MovementForm(null,DateTime.Today>=billStart && DateTime.Today<=billEnd?Rules.Today:start,true,receiving);
            if(rows.Count==0)EmptyPanel(list,"\uE73E",receiving?"Nenhuma conta a receber para o período e os filtros selecionados.":"Nenhuma conta a pagar para o período e os filtros selecionados.",include,addBill);
            else{
                foreach(var m in rows){
                    int compare=String.CompareOrdinal(m.Date,Rules.Today);string status=compare<0?"Atrasado":compare>0?"Agendado":"Vence hoje";
                    var row=new StackPanel{Margin=new Thickness(0,8,0,4)};row.Children.Add(Line(m.Reason,AccountOf(m),Rules.Money(Math.Abs(m.Cents)),receiving?"Green":"Red"));
                    var actions=new WrapPanel();var date=Text(status+" · "+Rules.Display(m.Date),13,compare<0?"Red":"Muted",compare<0);date.Margin=new Thickness(0,6,10,0);actions.Children.Add(date);
                    actions.Children.Add(Button(receiving?"Marcar como recebido":"Marcar como pago",()=>Change(s=>{
                        var current=s.Movements.Single(x=>x.Id==m.Id);
                        if(current.Pending){current.OriginalDueDate=current.Date;current.Date=Rules.Today;current.Pending=false;}
                    })));row.Children.Add(actions);list.Children.Add(row);
                }
                list.Children.Add(Button(include,addBill));
            }
            var right=Card(list);var grid=new Grid();grid.Children.Add(left);grid.Children.Add(right);grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
            Action<double> size=width=>{bool wide=width>=680;grid.ColumnDefinitions[0].Width=new GridLength(wide?0.8:1,GridUnitType.Star);grid.ColumnDefinitions[1].Width=new GridLength(wide?1.7:0,GridUnitType.Star);Grid.SetColumn(right,wide?1:0);Grid.SetRow(right,wide?0:1);right.Margin=new Thickness(wide?10:0,0,0,12);};
            size(body.ActualWidth);grid.SizeChanged+=(o,e)=>size(e.NewSize.Width);body.Children.Add(grid);
        }
        void BillFilter(){
            var f=new Form(this,"Filtrar lançamentos");var text=f.Input("Motivo, conta ou observação",billSearch,140);
            var late=f.Choose("Vencimento",new[]{"Todos","Somente atrasados"},onlyLate?1:0);
            f.Run("Aplicar",()=>{billSearch=text.Text.Trim();onlyLate=late.SelectedIndex==1;Render();});
        }
        void BillOptions(){
            var f=new Form(this,"Configurar lista");var order=f.Choose("Ordenar por vencimento",new[]{"Mais antigos primeiro","Mais recentes primeiro"},latestFirst?1:0);
            f.Run("Aplicar",()=>{latestFirst=order.SelectedIndex==1;Render();});
        }
        void ExportBills(List<Movement> rows){
            string path=Save(CsvFilter,(receiving?"A-receber-":"A-pagar-")+Rules.Iso(billStart)+".csv");
            if(path!=null){Tables.SaveFile(path,tmp=>Tables.Csv(tmp,rows));Done("Lista exportada.");}
        }
        void PrintBills(List<Movement> rows){
            var print=new PrintDialog();if(print.ShowDialog()!=true)return;
            var doc=new FlowDocument{PageWidth=print.PrintableAreaWidth,PageHeight=print.PrintableAreaHeight,PagePadding=new Thickness(32),ColumnWidth=Math.Max(1,print.PrintableAreaWidth-64)};
            doc.Blocks.Add(new Paragraph(new Bold(new Run((receiving?"A receber":"A pagar")+" · "+BillRange()))));
            foreach(var m in rows)doc.Blocks.Add(new Paragraph(new Run(Rules.Display(m.Date)+"   "+m.Reason+"   "+AccountOf(m)+"   "+Rules.Money(m.Cents))));
            var sum=rows.Sum(m=>Math.Abs(m.Cents));
            doc.Blocks.Add(new Paragraph(new Bold(new Run("Total da lista · "+Rules.Money(sum)))));
            print.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator,BillsPage);
        }
    }
}
