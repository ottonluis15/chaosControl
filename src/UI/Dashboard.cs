using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        Grid Columns(params double[] weights) {
            var grid=new Grid(); foreach(var w in weights) grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)}); return grid;
        }
        static void Put(Grid grid,FrameworkElement item,int col) {
            Grid.SetColumn(item,col); if(col>0) item.Margin=new Thickness(8,item.Margin.Top,item.Margin.Right,item.Margin.Bottom); grid.Children.Add(item);
        }
        Border Metric(string label,long value,string detail,string color,bool featured=false) {
            var box=new StackPanel(); var title=Text(label,13,"Muted",true); var number=Text(Rules.Money(value),24,color,true); number.Margin=new Thickness(0,8,0,5); var note=Text(detail,12,"Muted");
            box.Children.Add(title); box.Children.Add(number); box.Children.Add(note); var card=Card(box);
            if(featured) { card.Background=Brush("#354497"); card.BorderBrush=card.Background; title.Foreground=note.Foreground=Brush("#DFE5FF"); number.Foreground=Brush("#FFFFFF"); }
            return card;
        }
        void Dashboard() {
            DateTime now=DateTime.Today; int y=now.Year; string prefix=now.ToString("yyyy-MM");
            long total=state.Total(Rules.Today),reserved=state.Reserved(); var monthTotals=Finance.Summary(state.Movements.Where(m=>m.Date.StartsWith(prefix)));
            Heading("Visão geral",Rules.Months[now.Month-1]+" de "+y);
            var metrics=Columns(1.18,1,1); Put(metrics,Metric("Saldo disponível",total-reserved,"Saldo total de "+Rules.Money(total)+" menos "+Rules.Money(reserved)+" em caixinhas.","Ink",true),0);
            Put(metrics,Metric("Entradas do mês",monthTotals.Income,"Ganhos em "+Rules.Months[now.Month-1].ToLower(Rules.Br),"Green"),1);
            Put(metrics,Metric("Saídas do mês",monthTotals.Expense,"Gastos em "+Rules.Months[now.Month-1].ToLower(Rules.Br),"Red"),2); body.Children.Add(metrics);
            var chart=new StackPanel(); var chartHead=new DockPanel(); var yr=Text(y.ToString(),13,"Muted",true); DockPanel.SetDock(yr,Dock.Right); chartHead.Children.Add(yr); chartHead.Children.Add(Section("Fluxo de caixa")); chart.Children.Add(chartHead);
            var legend=new StackPanel{Orientation=Orientation.Horizontal}; foreach(bool income in new[]{true,false}) {
                var dot=new Border{Width=9,Height=9,CornerRadius=new CornerRadius(3),VerticalAlignment=VerticalAlignment.Center};
                Ref(dot,Border.BackgroundProperty,income?"BarIn":"BarOut"); legend.Children.Add(dot);
                var label=Text(income?"Entradas":"Saídas",12,"Muted",true); label.Margin=new Thickness(5,0,16,0); legend.Children.Add(label);
            } chart.Children.Add(legend);
            var totals=Enumerable.Range(1,12).Select(i=>Finance.Summary(state.Movements.Where(m=>m.Date.StartsWith(y+"-"+i.ToString("00")+"-")))).ToArray();
            long max=totals.Max(t=>Math.Max(t.Income,t.Expense));
            var plot=new Grid{Height=150,Margin=new Thickness(0,10,0,0)};
            for(int i=0;i<3;i++) {
                var line=new Border{Height=1,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,10+52*i,0,0)}; Ref(line,Border.BackgroundProperty,"Edge"); plot.Children.Add(line);
            }
            var bars=new UniformGrid{Columns=12}; plot.Children.Add(bars);
            for(int i=0;i<12;i++) {
                int selected=i+1; var t=totals[i]; string description=Rules.Months[i]+" · Entradas "+Rules.Money(t.Income)+" · Saídas "+Rules.Money(t.Expense);
                var group=new StackPanel(); var pair=new StackPanel{Height=115,Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom};
                foreach(bool income in new[]{true,false}) {
                    long cents=income?t.Income:t.Expense; var bar=new Border{Width=7,Height=cents==0?0:Math.Max(2,104.0*cents/max),Margin=new Thickness(1,0,1,0),VerticalAlignment=VerticalAlignment.Bottom,CornerRadius=new CornerRadius(2,2,0,0)};
                    Ref(bar,Border.BackgroundProperty,income?"BarIn":"BarOut"); pair.Children.Add(bar);
                }
                group.Children.Add(pair); var tag=Text(Rules.Months[i].Substring(0,3),11,"Muted"); tag.HorizontalAlignment=HorizontalAlignment.Center; group.Children.Add(tag);
                var b=Button("",()=>{year=y; month=selected; Go("Movimentações");}); b.VerticalContentAlignment=VerticalAlignment.Top; b.Padding=new Thickness(0); b.BorderThickness=new Thickness(0); b.Background=Brushes.Transparent; b.Content=group; b.ToolTip=description; AutomationProperties.SetName(b,description); bars.Children.Add(b);
            }
            if(max>0) {
                var graph=Columns(.15,1); var axis=new Grid{Height=150,Margin=new Thickness(0,10,0,0)};
                for(int tick=0;tick<3;tick++) {
                    var label=Text(Rules.Money((long)((decimal)max*(2-tick)/2)),10,"Muted");
                    label.VerticalAlignment=VerticalAlignment.Top; label.Margin=new Thickness(0,5+52*tick,0,0); axis.Children.Add(label);
                }
                Put(graph,axis,0); Put(graph,plot,1); chart.Children.Add(graph);
            } else chart.Children.Add(plot); if(max==0) chart.Children.Add(Text("As barras aparecem com a primeira movimentação de "+y+".",12,"Muted")); body.Children.Add(Card(chart));
            var lower=Columns(1.2,1); var latest=new StackPanel(); latest.Children.Add(Section("Últimas movimentações"));
            var entries=state.Movements.AsEnumerable().Reverse().OrderByDescending(m=>m.Date).Take(5);
            if(!state.Movements.Any()) latest.Children.Add(Text("Você ainda não registrou ganhos ou gastos.",13,"Muted"));
            foreach(var m in entries) latest.Children.Add(Line(m.Reason,Rules.Display(m.Date),Rules.Money(m.Cents),m.Cents>0?"Green":"Red"));
            Put(lower,Card(latest),0); var pockets=new StackPanel(); pockets.Children.Add(Section("Minhas caixinhas")); pockets.Children.Add(Text(Rules.Money(reserved)+" reservados",14,"Green",true));
            foreach(var p in state.Pockets.Take(3)) { pockets.Children.Add(Line(p.Name,p.Goal.HasValue?"Meta de "+Rules.Money(p.Goal.Value):"Sem meta",Rules.Money(state.Reserved(p.Id)),"Ink")); if(p.Goal.HasValue) pockets.Children.Add(Progress(p)); }
            if(!state.Pockets.Any()) pockets.Children.Add(Text("Separe parte do saldo para um objetivo.",13,"Muted"));
            var open=Button("Ver caixinhas  ›",()=>Go("Caixinhas")); open.HorizontalAlignment=HorizontalAlignment.Left; open.Margin=new Thickness(0,10,0,0); pockets.Children.Add(open); Put(lower,Card(pockets),1); body.Children.Add(lower);
            var reasons=state.Movements.Where(m=>m.Date.StartsWith(prefix) && m.Cents<0).GroupBy(m=>m.Reason.Trim(),StringComparer.CurrentCultureIgnoreCase).Select(g=>new {Name=g.Key,Amount=-g.Sum(m=>m.Cents),Count=g.Count()}).OrderByDescending(g=>g.Count).ThenByDescending(g=>g.Amount).Take(5).ToArray();
            if(reasons.Length>0) {
                var box=new StackPanel(); box.Children.Add(Section("Motivos de gasto mais frequentes no mês"));
                foreach(var g in reasons) { box.Children.Add(Line(g.Name,g.Count+" lançamento(s)",Rules.Money(g.Amount),"Ink")); box.Children.Add(Meter((double)g.Count/reasons[0].Count,(Brush)Resources["BarOut"])); }
                body.Children.Add(Card(box));
            }
        }
        Grid Line(string label,string subtitle,string value,string tone) {
            var g=Columns(1.25,1); g.Margin=new Thickness(0,7,0,5); var l=new StackPanel(); l.Children.Add(Text(label,14,"Ink",true)); l.Children.Add(Text(subtitle,12,"Muted")); Put(g,l,0);
            var t=Text(value,14,tone,true); t.TextAlignment=TextAlignment.Right; t.VerticalAlignment=VerticalAlignment.Center; Put(g,t,1); return g;
        }
        Border Meter(double fraction,Brush fill) {
            var grid=Columns(Math.Max(0,Math.Min(1,fraction)),Math.Max(0,1-Math.Min(1,fraction)));
            grid.Children.Add(new Border{Background=fill,CornerRadius=new CornerRadius(3)}); var track=new Border{Height=6,CornerRadius=new CornerRadius(3),Child=grid}; Ref(track,Border.BackgroundProperty,"Edge"); return track;
        }
        Border Progress(Pocket p) { return Meter((double)state.Reserved(p.Id)/p.Goal.Value,Brush(p.Color)); }
    }
}
