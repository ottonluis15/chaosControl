using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        DateTime period=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
        readonly StackPanel monthRail=new StackPanel{Margin=new Thickness(4,8,4,8)};
        readonly HashSet<string> excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool dashboardReady, expensePie=true, resultPie;
        string DefaultDay {get{return period.Year==DateTime.Today.Year && period.Month==DateTime.Today.Month?Rules.Today:Rules.Iso(period);}}
        void MonthStep(int direction) {period=period.AddMonths(direction); Render();}
        void MonthHistory(){year=period.Year;month=period.Month;Go("Movimentações");}
        void NewExpense(){MovementForm(null,DefaultDay,true);}
        string AccountOf(Movement m){return String.IsNullOrWhiteSpace(m.Account)?state.Bank.Primary:m.Account;}
        void Dashboard() {
            monthRail.Children.Clear();
            foreach(int step in new[]{-1,0,1}) {
                if(step==0) {
                    var t=Text(period.ToString("MMM yy",Rules.Br).Replace(".",""),14,"Ink",true);
                    t.Foreground=Brush("#FFFFFF");t.HorizontalAlignment=HorizontalAlignment.Center;monthRail.Children.Add(t);
                } else {
                    int delta=step;var b=Button(step<0?"⌃":"⌄",()=>MonthStep(delta));
                    b.ToolTip=step<0?"Mês anterior":"Próximo mês";AutomationProperties.SetName(b,(string)b.ToolTip);
                    b.Background=Brush(Navy);b.BorderBrush=b.Background;b.Foreground=Brush("#DBE2FF");b.Padding=new Thickness(6,2,6,2);
                    b.IsEnabled=step<0?period.Year>1 || period.Month>1:period.Year<9999 || period.Month<12;monthRail.Children.Add(b);
                }
            }
            if(dashboardReady){OverviewCards();return;}
            var loading=Text("Carregando visão geral…",16,"Muted");body.Children.Add(loading);
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
                if(!body.Children.Contains(loading))return;
                try {state=db.Read();dashboardReady=true;Render();}
                catch(Exception ex){dashboardReady=false;body.Children.Clear();body.Children.Add(Section("Não foi possível carregar a visão geral"));body.Children.Add(Text(ex.Message));body.Children.Add(Button("Tentar novamente",Render));}
            }));
        }
        StackPanel PanelTitle(string title,string subtitle=null){
            var p=new StackPanel();p.Children.Add(Section(title));
            if(subtitle!=null)p.Children.Add(Text(subtitle,12,"Muted"));return p;
        }
        void EmptyPanel(StackPanel panel,string glyph,string message,string label,Action action,bool history=false){
            var area=new StackPanel{Margin=new Thickness(2,19,2,8),HorizontalAlignment=HorizontalAlignment.Stretch};
            area.Children.Add(Glyph(glyph,27,state.Theme=="escuro"?"#B4BFFF":Accent));
            var t=Text(message,13,"Muted");t.TextAlignment=TextAlignment.Center;t.Margin=new Thickness(2,9,2,12);area.Children.Add(t);
            var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
            buttons.Children.Add(Button(label,action,true));
            if(history){var h=Button("Ver movimentações",MonthHistory);h.Margin=new Thickness(4,0,0,0);buttons.Children.Add(h);}
            area.Children.Add(buttons);panel.Children.Add(area);
        }
        void OverviewCards(){
            string last=Rules.Iso(new DateTime(period.Year,period.Month,DateTime.DaysInMonth(period.Year,period.Month)));
            string start=Rules.Iso(period);
            var through=state.Movements.Where(m=>(state.Overview.Investments || !m.Investment) && String.CompareOrdinal(m.Date,last)<=0).ToList();
            var rows=through.Where(m=>String.CompareOrdinal(m.Date,start)>=0).Reverse().OrderByDescending(m=>m.Date).ToList();
            Heading("Visão geral",Rules.Months[period.Month-1]+" de "+period.Year);
            var gear=Button("⚙  Personalizar visão geral",CustomizeOverview);
            gear.HorizontalAlignment=HorizontalAlignment.Right;gear.Margin=new Thickness(0,0,0,10);body.Children.Add(gear);
            var cards=new List<Border>();
            foreach(var name in OverviewOptions.Names.Where(state.Overview.Visible.Contains)){
                StackPanel panel;
                switch(name){
                    case "Saldos de caixa":panel=Cash(through,last);break;
                    case "Contas a pagar":panel=Bills(rows);break;
                    case "Últimos lançamentos":panel=Recent(rows);break;
                    case "Resultado do mês":panel=Result(rows);break;
                    case "Despesas por categoria":panel=Expenses(rows);break;
                    case "Cartões de crédito":panel=Credit(rows);break;
                    case "Contas a receber":
                        panel=PanelTitle(name);var pending=rows.Where(m=>m.Pending && m.Cents>0).ToList();
                        if(pending.Count==0)panel.Children.Add(Text("Nenhuma receita pendente neste mês.",13,"Muted"));
                        foreach(var m in pending)panel.Children.Add(Line(m.Reason,Rules.Display(m.Date),Rules.Money(m.Cents),"Green"));break;
                    case "Fluxo de caixa":
                        panel=PanelTitle(name);
                        if(rows.Count==0)panel.Children.Add(Text("Nenhum lançamento neste mês.",13,"Muted"));
                        foreach(var day in rows.GroupBy(m=>m.Date).OrderBy(g=>g.Key))panel.Children.Add(Line(Rules.Display(day.Key),"Resultado do dia",Rules.Money(day.Sum(m=>m.Cents)),"Ink"));break;
                    default: panel=PanelTitle(name);panel.Children.Add(Text("Nenhum dado disponível para este painel.",13,"Muted"));break;
                }
                UIElement content=panel;
                if(state.Overview.Scroll)content=new ScrollViewer{Content=panel,MaxHeight=360,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
                cards.Add(Card(content));
            }
            if(cards.Count==0){body.Children.Add(Text("Nenhum painel visível. Use a engrenagem para escolher os painéis.",14,"Muted"));return;}
            var layout=new Grid();body.Children.Add(layout);int previous=0;
            Action<double> arrange=width=>{
                int count=Math.Min(state.Overview.Columns,width>=850?3:width>=625?2:1);
                if(count==previous)return;previous=count;
                foreach(var col in layout.Children.OfType<StackPanel>())col.Children.Clear();
                layout.Children.Clear();layout.ColumnDefinitions.Clear();
                var columns=new List<StackPanel>();
                for(int i=0;i<count;i++){layout.ColumnDefinitions.Add(new ColumnDefinition());var col=new StackPanel{Margin=new Thickness(i==0?0:6,0,i==count-1?0:6,0)};
                    Grid.SetColumn(col,i);layout.Children.Add(col);columns.Add(col);}
                foreach(var card in cards){
                    int index=cards.IndexOf(card);int preferred=index%count;
                    if(cards.Count>=6 && state.Overview.Visible.Take(6).SequenceEqual(OverviewOptions.Names.Take(6)) && index<6)
                        preferred=count==3?(index<3?0:index<5?1:2):count==2?(index<3?0:1):0;
                    columns[preferred].Children.Add(card);
                }
            };
            arrange(body.ActualWidth);layout.SizeChanged+=(o,e)=>arrange(e.NewSize.Width);
        }
        StackPanel Cash(List<Movement> through,string last){
            var p=PanelTitle("Saldos de caixa");var header=Columns(1.2,1,1);
            Put(header,Text("Conta",12,"Muted"),0);Put(header,Text("Confirmado",12,"Muted"),1);Put(header,Text("Projetado",12,"Muted"),2);p.Children.Add(header);
            string cutoff=String.CompareOrdinal(last,Rules.Today)<0?last:Rules.Today;
            through=through.Concat(state.Bank.Legs(last)).ToList();
            var names=through.Select(AccountOf).Concat(new[]{state.Bank.Primary}).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x);
            var totalRow=Columns(1.2,1,1);var confirmed=Text("",13,"Ink",true);var projected=Text("",13,"Ink",true);
            Put(totalRow,Text("Total",13,"Ink",true),0);Put(totalRow,confirmed,1);Put(totalRow,projected,2);
            Action update=()=>{var included=through.Where(m=>!excluded.Contains(AccountOf(m)));confirmed.Text=Rules.Money(included.Where(m=>!m.Pending && String.CompareOrdinal(m.Date,cutoff)<=0).Sum(m=>m.Cents));projected.Text=Rules.Money(included.Sum(m=>m.Cents));};
            foreach(var name in names){var group=through.Where(m=>String.Equals(AccountOf(m),name,StringComparison.OrdinalIgnoreCase));var row=Columns(1.2,1,1);
                row.Margin=new Thickness(0,7,0,7);var check=new CheckBox{Content=Text(name,13),IsChecked=!excluded.Contains(name),VerticalContentAlignment=VerticalAlignment.Center};
                check.Click+=(o,e)=>{if(check.IsChecked==true)excluded.Remove(name);else excluded.Add(name);update();};
                Put(row,check,0);Put(row,Text(Rules.Money(group.Where(m=>!m.Pending && String.CompareOrdinal(m.Date,cutoff)<=0).Sum(m=>m.Cents)),13),1);
                Put(row,Text(Rules.Money(group.Sum(m=>m.Cents)),13),2);p.Children.Add(row);}
            update();p.Children.Add(totalRow);
            long reserve=state.Transfers.Where(t=>String.CompareOrdinal(t.Date,cutoff)<=0).Sum(t=>t.Cents);
            p.Children.Add(Text("Em caixinhas · "+Rules.Money(reserve),12,"Muted"));
            p.Children.Add(Text("Disponível geral · "+Rules.Money(through.Where(m=>!m.Pending && String.CompareOrdinal(m.Date,cutoff)<=0).Sum(m=>m.Cents)-reserve),12,"Green"));return p;
        }
        StackPanel Bills(List<Movement> rows){
            var p=PanelTitle("Contas a pagar");var bills=rows.Where(m=>m.Pending && m.Cents<0).OrderBy(m=>m.Date).ToList();
            if(bills.Count==0){EmptyPanel(p,"\uE73E","Nenhuma despesa pendente neste mês.","Incluir despesa",NewExpense,true);return p;}
            foreach(var m in bills.Take(4))p.Children.Add(Line(m.Reason,Rules.Display(m.Date),Rules.Money(m.Cents),"Red"));
            p.Children.Add(Text("Total a pagar · "+Rules.Money(-bills.Sum(m=>m.Cents)),13,"Ink",true));
            p.Children.Add(Button("Ver movimentações",MonthHistory));return p;
        }
        StackPanel Recent(List<Movement> rows){
            var p=PanelTitle("Últimos lançamentos");
            if(rows.Count==0){EmptyPanel(p,"\uE81C","Nenhum lançamento neste mês.","Fazer lançamento",()=>MovementForm(null,DefaultDay));return p;}
            foreach(var m in rows.Take(5)){
                var row=new DockPanel{Margin=new Thickness(0,5,0,5)};var menu=new ContextMenu();
                var details=new MenuItem{Header="Ver detalhes"};details.Click+=(o,e)=>MessageBox.Show(this,Rules.Display(m.Date)+" · "+Rules.Money(m.Cents)+"\n"+AccountOf(m)+" · "+(m.Pending?"Pendente":"Confirmado")+"\n"+m.Note,m.Reason);menu.Items.Add(details);
                var history=new MenuItem{Header="Abrir movimentações do mês"};history.Click+=(o,e)=>MonthHistory();menu.Items.Add(history);
                var more=Button("⋮",()=>menu.IsOpen=true);more.Padding=new Thickness(5,2,5,2);menu.PlacementTarget=more;AutomationProperties.SetName(more,"Opções de "+m.Reason);
                DockPanel.SetDock(more,Dock.Right);row.Children.Add(more);
                var amount=Text(Rules.Money(m.Cents),13,m.Cents>0?"Green":"Red",true);amount.Margin=new Thickness(5,0,5,0);DockPanel.SetDock(amount,Dock.Right);row.Children.Add(amount);
                var left=new StackPanel();left.Children.Add(Text(m.Date==Rules.Today?"hoje":Rules.Display(m.Date),11,"Muted"));left.Children.Add(Text(m.Reason,14,"Ink",true));
                var tag=new Border{CornerRadius=new CornerRadius(5),Padding=new Thickness(5,1,5,1),HorizontalAlignment=HorizontalAlignment.Left,Child=Text(AccountOf(m),11)};Ref(tag,Border.BackgroundProperty,"Selected");left.Children.Add(tag);row.Children.Add(left);p.Children.Add(row);
            }return p;
        }
        StackPanel Credit(List<Movement> rows){
            var p=PanelTitle("Cartões de crédito");
            if(state.Cards.Count==0){EmptyPanel(p,"\uE8C7","Nenhum cartão cadastrado.","Adicionar um cartão",NewCard);return p;}
            foreach(var name in state.Cards){var charges=rows.Where(m=>m.CardName==name && m.Cents<0);p.Children.Add(Line(name,"Compras no mês",Rules.Money(-charges.Sum(m=>m.Cents)),"Ink"));}
            p.Children.Add(Button("Adicionar um cartão",NewCard));return p;
        }
        void NewCard(){
            var form=new Form(this,"Adicionar um cartão");var field=form.Input("Nome do cartão","",60);
            form.Run("Adicionar",()=>Change(s=>{var name=field.Text.Trim();Rules.Text(name,60,true);Rules.Require(!s.Cards.Contains(name,StringComparer.OrdinalIgnoreCase),"Já existe um cartão com esse nome.");s.Cards.Add(name);}));
        }
        StackPanel Result(List<Movement> rows){
            var p=PanelTitle("Resultado do mês","Situação projetada");var t=Finance.Summary(rows);
            if(rows.Count==0)EmptyPanel(p,"\uE9D9","Registre uma receita ou despesa para acompanhar o resultado.","Fazer lançamento",()=>MovementForm(null,DefaultDay),true);
            else {p.Children.Add(Line("Resultado","Entradas menos saídas",Rules.Money(t.Net),t.Net>=0?"Green":"Red"));
                Chart(p,new[]{"Entradas","Saídas"},new[]{t.Income,t.Expense},resultPie,value=>resultPie=value);}
            return p;
        }
        StackPanel Expenses(List<Movement> rows){
            var p=PanelTitle("Despesas por categoria","Situação projetada");
            var groups=ExpenseCategories(rows);
            if(groups.Length==0)EmptyPanel(p,"\uE9EB","Nenhuma despesa no mês selecionado.","Incluir despesa",NewExpense);
            else Chart(p,groups.Select(g=>g.Key).ToArray(),groups.Select(ExpenseAmount).ToArray(),expensePie,value=>expensePie=value);
            return p;
        }
        void Chart(StackPanel panel,string[] labels,long[] values,bool pie,Action<bool> select,Action<int> openCategory=null){
            var chart=new StackPanel();var switches=Actions(Button("Pizza",()=>{select(true);Render();},pie),Button("Barras",()=>{select(false);Render();},!pie));
            switches.Margin=new Thickness(0,8,0,8);panel.Children.Add(switches);panel.Children.Add(chart);
            decimal total=values.Sum(x=>(decimal)x);double angle=-Math.PI/2;
            var canvas=new Canvas{Width=100,Height=100,Margin=new Thickness(0,2,0,8)};
            if(pie)chart.Children.Add(canvas);
            for(int i=0;i<labels.Length;i++){
                var color=Brush(Rules.Colors[i%Rules.Colors.Length]);double share=(double)(values[i]/total);
                if(pie && values[i]>0){
                    if(values[i]==total)canvas.Children.Add(new Ellipse{Width=100,Height=100,Fill=color});
                    else {double end=angle+share*2*Math.PI;var figure=new PathFigure{StartPoint=new Point(50,50),IsClosed=true};
                        figure.Segments.Add(new LineSegment(new Point(50+50*Math.Cos(angle),50+50*Math.Sin(angle)),true));
                        figure.Segments.Add(new ArcSegment(new Point(50+50*Math.Cos(end),50+50*Math.Sin(end)),new Size(50,50),0,share>.5,SweepDirection.Clockwise,true));
                        canvas.Children.Add(new Path{Data=new PathGeometry(new[]{figure}),Fill=color});angle=end;}
                }
                var legend=new DockPanel{Margin=new Thickness(0,4,0,2)};legend.Children.Add(new Border{Width=8,Height=8,Background=color,Margin=new Thickness(0,0,6,0),CornerRadius=new CornerRadius(4)});
                var valueLabel=Rules.Money(values[i]);
                if(openCategory!=null)valueLabel+="   ·   "+(values[i]/total).ToString("P1",Rules.Br);
                var amount=Text(valueLabel,12,"Ink",true);DockPanel.SetDock(amount,Dock.Right);legend.Children.Add(amount);legend.Children.Add(Text(labels[i],13));if(openCategory==null)chart.Children.Add(legend);
                else {
                    int index=i;
                    var button=Button(labels[i],()=>openCategory(index));
                    button.Content=legend;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    AutomationProperties.SetName(button,labels[i]+" · "+valueLabel);
                    button.Margin=new Thickness(0,3,0,1);chart.Children.Add(button);
                }
                if(!pie)chart.Children.Add(Meter((double)values[i]/values.Max(),color));
            }
        }
    }
}
