using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;

namespace ChaosControl {
    internal sealed partial class MainWindow : Window {
        readonly Database db; Ledger state; string page="Dashboard"; int year=DateTime.Today.Year, month;
        readonly DockPanel shell=new DockPanel(), side=new DockPanel(); readonly StackPanel body=new StackPanel();
        readonly StackPanel nav=new StackPanel(); TextBlock crumb; Button add; ScrollViewer scroll;
        const string Accent="#4858CA", Navy="#172142", SideText="#C4CBE4";
        public MainWindow(Database database) {
            db=database; state=Ledger.Empty(); Title="Chaos Control"; Width=1180; Height=820; MinWidth=700; MinHeight=520;
            WindowStartupLocation=WindowStartupLocation.CenterScreen; FontFamily=new FontFamily("Segoe UI");
            UseLayoutRounding=true; TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Styles")) Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
            Palette(); Content=shell; Ref(shell,Panel.BackgroundProperty,"Canvas"); SetResourceReference(BackgroundProperty,"Canvas");
            side.Background=Brush(Navy); side.Width=218; side.LastChildFill=true; DockPanel.SetDock(side,Dock.Left); shell.Children.Add(side);
            var brand=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(18,28,4,36)};
            brand.Children.Add(new Border{Background=Brush("#7181FC"),CornerRadius=new CornerRadius(8),Width=34,Height=34,Child=Glyph("\uE9D9",18,"#FFFFFF")});
            brand.Children.Add(new TextBlock{Text="Chaos Control",FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=Brush("#FFFFFF"),Margin=new Thickness(9,3,0,0)});
            DockPanel.SetDock(brand,Dock.Top); side.Children.Add(brand);
            var foot=new TextBlock{Text="●   Armazenamento local",Foreground=Brush("#B6DAD2"),Margin=new Thickness(16,20,4,20),FontSize=11};
            DockPanel.SetDock(foot,Dock.Bottom); side.Children.Add(foot); DockPanel.SetDock(monthRail,Dock.Bottom); side.Children.Add(monthRail); side.Children.Add(nav);
            var main=new DockPanel(); shell.Children.Add(main);
            var head=new DockPanel{Margin=new Thickness(26,15,26,15)}; add=Button("+   Nova movimentação",()=>MovementForm(null,page=="Dashboard"?DefaultDay:null),true); DockPanel.SetDock(add,Dock.Right); head.Children.Add(add);
            var searchButton=BillIcon("\uE721","Buscar lançamentos",()=>{if(page!=SearchPage){searchReturn=page;Go(SearchPage);}});
            DockPanel.SetDock(searchButton,Dock.Right);searchButton.Margin=new Thickness(0,0,8,0);head.Children.Add(searchButton);
            crumb=Text("",13,"Muted"); crumb.VerticalAlignment=VerticalAlignment.Center; head.Children.Add(crumb);
            var band=new Border{Child=head,BorderThickness=new Thickness(0,0,0,1)}; Ref(band,Border.BackgroundProperty,"Surface"); Ref(band,Border.BorderBrushProperty,"Edge"); DockPanel.SetDock(band,Dock.Top); main.Children.Add(band);
            scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}; main.Children.Add(scroll); body.Margin=new Thickness(26,20,26,25);
            SizeChanged+=(o,e)=>{ bool compact=ActualWidth<900; side.Width=compact?66:218;
                brand.Children[1].Visibility=foot.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
                foreach(Button link in nav.Children) ((StackPanel)link.Content).Children[1].Visibility=compact?Visibility.Collapsed:Visibility.Visible; body.Margin=new Thickness(ActualWidth<960?14:26,20,ActualWidth<960?14:26,25); };
            Render();
        }
        static SolidColorBrush Brush(string hex) { var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }
        static void Ref(FrameworkElement e,DependencyProperty p,string key) { e.SetResourceReference(p,key); }
        void Palette() {
            bool dark=state.Theme=="escuro";
            string[] keys={"Canvas","Surface","Ink","Muted","Edge","Focus","Green","Red","Selected","BarIn","BarOut"};
            string[] colors=dark?new[]{"#151A26","#202736","#F2F4FA","#B7C0D3","#414A60","#ABB8FF","#73D8BB","#FFA59D","#3B496F","#88ACFF","#EDAB92"}:
              new[]{"#F4F5F9","#FFFFFF","#20283E","#586479","#D8DDE7","#223FBA","#11715C","#AB413A","#DFE5FF","#546CDA","#D68569"};
            for(int i=0;i<keys.Length;i++) Resources[keys[i]]=Brush(colors[i]);
        }
        TextBlock Text(string text,double size=14,string color="Ink",bool bold=false) {
            var t=new TextBlock{Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal}; Ref(t,TextBlock.ForegroundProperty,color); return t;
        }
        static TextBlock Glyph(string glyph,int size,string color) {
            return new TextBlock{Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=size,Foreground=Brush(color),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        }
        Button Button(string label,Action action,bool primary=false) {
            var b=new Button{Content=label,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
            if(primary) { b.Background=Brush(Accent); b.Foreground=Brush("#FFFFFF"); b.BorderBrush=Brush(Accent); }
            b.Click+=(o,e)=>Guard(action); return b;
        }
        void Guard(Action a) { try { a(); } catch(Exception ex) { MessageBox.Show(this,ex.Message,"Chaos Control",MessageBoxButton.OK,MessageBoxImage.Warning); } }
        void Change(Action<Ledger> action,bool redraw=true) {
            state=db.Change(s=>{action(s); return s;});
            if(redraw) Render();
        }
        static bool Ask(Window owner,string question) { return MessageBox.Show(owner,question,"Confirmar alteração",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes; }
        Border Card(UIElement child,int padding=17) {
            var b=new Border{CornerRadius=new CornerRadius(12),Padding=new Thickness(padding),Child=child,BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,12)};
            Ref(b,Border.BackgroundProperty,"Surface"); Ref(b,Border.BorderBrushProperty,"Edge"); return b;
        }
        void Nav(string name,string glyph,Action go) {
            bool active=page==name; var b=Button(name,go);
            b.Margin=new Thickness(9,2,9,2); b.Padding=new Thickness(12,12,5,12); b.Background=Brush(active?"#334375":Navy); b.BorderBrush=b.Background; b.HorizontalContentAlignment=HorizontalAlignment.Left;
            var row=new StackPanel{Orientation=Orientation.Horizontal}; row.Children.Add(Glyph(glyph,16,active?"#B6C1FF":SideText));
            row.Children.Add(new TextBlock{Text=name,Margin=new Thickness(10,0,0,0),Foreground=Brush(active?"#FFFFFF":SideText),FontSize=13});
            row.Children[1].Visibility=side.Width<100?Visibility.Collapsed:Visibility.Visible; b.ToolTip=name; b.Content=row; AutomationProperties.SetName(b,name); nav.Children.Add(b);
        }
        void Go(string name) { statementReady=false; if(billFullscreen && name!=BillsPage) ToggleBillsFullscreen(); if(!dashboardReady && name!="Dashboard" && name!=StatementPage) state=db.Read(); page=name; Render(); scroll.ScrollToTop(); }
        void Render() {
            monthRail.Visibility=page=="Dashboard"?Visibility.Visible:Visibility.Collapsed;
            Palette(); nav.Children.Clear(); body.Children.Clear();
            Nav("Dashboard","\uE80F",()=>Go("Dashboard")); Nav("Movimentações","\uE81C",()=>{month=0; year=0; Go("Movimentações");}); Nav(StatementPage,"\uE8A5",()=>Go(StatementPage)); Nav(BillsPage,"\uE8C7",()=>Go(BillsPage)); Nav(ExpensePage,"\uE9EB",()=>Go(ExpensePage)); Nav("Caixinhas","\uE7B8",()=>Go("Caixinhas")); Nav("Importar e exportar","\uE8B7",()=>Go("Importar e exportar")); Nav("Configurações","\uE713",()=>Go("Configurações"));
            crumb.Text="Finanças pessoais   /   "+page;
            if(page=="Dashboard") Dashboard(); else if(page=="Movimentações") History(); else if(page==SearchPage) SearchScreen(); else if(page==StatementPage) Statement(); else if(page==BillsPage) BillsScreen(); else if(page==ExpensePage) MonthlyExpenses(); else if(page=="Caixinhas") Pockets(); else if(page=="Configurações") Settings(); else ExchangePage();
        }
        void Heading(string title,string subtitle) {
            body.Children.Add(Text(title,30,"Ink",true)); var t=Text(subtitle,14,"Muted"); t.Margin=new Thickness(0,3,0,21); body.Children.Add(t);
        }
        TextBlock Section(string title) { var t=Text(title,17,"Ink",true); t.Margin=new Thickness(0,0,0,10); return t; }
        StackPanel Actions(params Button[] buttons) {
            var p=new StackPanel{Orientation=Orientation.Horizontal}; foreach(var b in buttons) { b.Margin=new Thickness(0,0,7,0); p.Children.Add(b); } return p;
        }
        DataGrid Table(object items,params string[] columns) {
            var g=new DataGrid{IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,AutoGenerateColumns=false,SelectionMode=DataGridSelectionMode.Single,CanUserReorderColumns=false,AlternationCount=2,MinHeight=44,MaxHeight=430,ItemsSource=(System.Collections.IEnumerable)items};
            foreach(var col in columns) {
                var parts=col.Split('|'); string path=parts.Length>1?parts[1]:parts[0];
                g.Columns.Add(new DataGridTextColumn{Header=parts[0],Binding=new Binding(path),SortMemberPath=parts.Length>2?parts[2]:path,Width=new DataGridLength(path=="Motivo" || path=="Observacao"?1.65:1,DataGridLengthUnitType.Star),MinWidth=74});
            }
            return g;
        }
    }
}
