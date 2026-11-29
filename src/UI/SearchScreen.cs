using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ChaosControl {
    internal sealed class SearchRow {
        public Movement Model {get;set;}
        public string Tipo {get;set;}
        public string Categoria {get;set;}
        public string Conta {get;set;}
        public string Status {get;set;}
        public string Data {get{return Rules.Display(Model.Date);}}
        public string Valor {get{return Rules.Money(Model.Cents);}}
        public string Motivo {get{return Model.Reason;}}
        public string ID {get{return Model.Id;}}
    }
    internal sealed partial class MainWindow {
        const string SearchPage="Buscar lançamentos";
        string searchReturn="Dashboard";
        bool newestSearch=true;
        static string SearchDate(string raw,bool required=false){
            if(String.IsNullOrWhiteSpace(raw)){Rules.Require(!required,"Preencha a data final.");return null;}
            return Rules.Iso(Rules.ParseDate(raw.Trim(),null,null));
        }
        static bool Within(string day,string from,string to){
            if(from==null && to==null)return true;
            return day!=null && (from==null || String.CompareOrdinal(day,from)>=0) && (to==null || String.CompareOrdinal(day,to)<=0);
        }
        static bool ContainsText(string source,string term){
            return Rules.Br.CompareInfo.IndexOf(source??"",term,System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace)>=0;
        }
        IEnumerable<SearchRow> SearchEntries(string end){
            var entries=state.Movements.Select(m=>new StatementEntry{Item=m})
                .Concat(state.Bank.Legs(end).Select(m=>new StatementEntry{Item=m,Transfer=true}));
            foreach(var entry in entries){
                var m=entry.Item;
                yield return new SearchRow{Model=m,Conta=AccountOf(m),Status=entry.Status(Rules.Today),
                    Tipo=entry.Transfer?(m.Cents<0?"Transf. saída":"Transf. entrada"):(m.Cents<0?"Despesas":"Receitas"),
                    Categoria=entry.Transfer?"":String.IsNullOrWhiteSpace(m.Category)?m.Reason:m.Category};
            }
        }
        void SearchScreen(){
            var form=new StackPanel();var top=new DockPanel();
            var back=Button("‹  Voltar",()=>Go(searchReturn));DockPanel.SetDock(back,Dock.Left);top.Children.Add(back);
            var query=new TextBox{Margin=new Thickness(8,0,0,0),ToolTip="Buscar por descrição ou observação"};
            AutomationProperties.SetName(query,SearchPage);top.Children.Add(query);
            form.Children.Add(Section(SearchPage));form.Children.Add(top);
            var grid=new UniformGrid{Columns=2,Margin=new Thickness(0,12,0,6)};
            form.Children.Add(grid);
            grid.SizeChanged+=(o,e)=>{grid.Columns=e.NewSize.Width<590?1:2;};
            Action<string,FrameworkElement> field=(name,control)=>{
                var wrap=new StackPanel{Margin=new Thickness(0,3,10,5)};
                wrap.Children.Add(Text(name,12,"Muted"));AutomationProperties.SetName(control,name);
                wrap.Children.Add(control);grid.Children.Add(wrap);
            };
            Func<string,TextBox> input=name=>{var box=new TextBox();field(name,box);return box;};
            var amountBox=new DockPanel();bool negative=false;Button sign=null;
            sign=Button("+",()=>{negative=!negative;sign.Content=negative?"−":"+";});
            sign.ToolTip="Alternar sinal";AutomationProperties.SetName(sign,"Alternar sinal");DockPanel.SetDock(sign,Dock.Left);amountBox.Children.Add(sign);
            var amount=new TextBox{MaxLength=27};AutomationProperties.SetName(amount,"Valor em reais");amountBox.Children.Add(amount);field("Valor (R$)",amountBox);
            var document=input("Número de documento");var start=input("Data inicial");var finish=input("Data final (obrigatória)");
            var today=DateTime.Today;finish.Text=Rules.Display(Rules.Iso(new DateTime(today.Year,today.Month,DateTime.DaysInMonth(today.Year,today.Month))));
            var createdStart=input("Incluído a partir de");var createdEnd=input("Incluído até");
            var category=input("Categoria");var account=input("Conta");var tags=input("Tags (separadas por vírgula)");
            Func<string,string[],List<CheckBox>> multi=(name,options)=>{
                var choices=new WrapPanel();var checks=new List<CheckBox>();
                foreach(var option in options){var c=new CheckBox{Content=option,IsChecked=true,Margin=new Thickness(0,4,8,4)};choices.Children.Add(c);checks.Add(c);}
                field(name,choices);return checks;
            };
            var statuses=multi("Status",statementStatuses);var types=multi("Tipo de lançamento",new[]{"Despesas","Receitas","Transf. saída","Transf. entrada"});
            var id=input("ID do lançamento");var error=Text("",13,"Red");form.Children.Add(error);
            var results=new StackPanel();var matches=new List<SearchRow>();int pageNumber=0;const int pageSize=25;
            Action display=null;
            display=()=>{
                results.Children.Clear();
                if(matches.Count==0){results.Children.Add(Card(Text("Nenhum lançamento encontrado para os filtros selecionados.",14,"Muted")));return;}
                var panel=PanelTitle("Resultados",matches.Count+" lançamento(s)");
                var slice=matches.Skip(pageNumber*pageSize).Take(pageSize).ToList();
                panel.Children.Add(Table(slice,"Data|Data|Model.Date","Descrição|Motivo","Conta","Tipo","Status","Valor|Valor|Model.Cents","ID"));
                int pages=(matches.Count+pageSize-1)/pageSize;
                var previous=Button("Anterior",()=>{pageNumber--;display();});previous.IsEnabled=pageNumber>0;
                var next=Button("Próxima",()=>{pageNumber++;display();});next.IsEnabled=pageNumber+1<pages;
                panel.Children.Add(Text("Página "+(pageNumber+1)+" de "+pages,13,"Muted"));panel.Children.Add(Actions(previous,next));results.Children.Add(Card(panel));
            };
            Action search=()=>{
                try{
                    string from=SearchDate(start.Text),to=SearchDate(finish.Text,true),addedFrom=SearchDate(createdStart.Text),addedTo=SearchDate(createdEnd.Text);
                    Rules.Require(from==null || String.CompareOrdinal(from,to)<=0,"A data inicial deve ser anterior ou igual à final.");
                    Rules.Require(addedFrom==null || addedTo==null || String.CompareOrdinal(addedFrom,addedTo)<=0,"Confira o intervalo de inclusão.");
                    long? cents=null;if(!String.IsNullOrWhiteSpace(amount.Text)){long magnitude=Rules.ParseMoney(amount.Text);Rules.Require(magnitude>0,"Informe o valor positivo e escolha o sinal no botão.");cents=negative?-magnitude:magnitude;}
                    var allowedStatus=statuses.Where(c=>c.IsChecked==true).Select(c=>(string)c.Content).ToList();
                    var allowedTypes=types.Where(c=>c.IsChecked==true).Select(c=>(string)c.Content).ToList();
                    var terms=tags.Text.Split(',').Select(t=>t.Trim()).Where(t=>t.Length>0).ToArray();
                    var filtered=SearchEntries(to).Where(r=>Within(r.Model.Date,from,to) && Within(r.Model.Added,addedFrom,addedTo)
                        && (!cents.HasValue || r.Model.Cents==cents) && allowedStatus.Contains(r.Status) && allowedTypes.Contains(r.Tipo)
                        && ContainsText(r.Motivo+" "+r.Model.Note,query.Text.Trim()) && ContainsText(r.Categoria,category.Text.Trim()) && ContainsText(r.Conta,account.Text.Trim())
                        && (document.Text.Trim()=="" || Same(r.Model.Document,document.Text.Trim()))
                        && (id.Text.Trim()=="" || Same(r.ID,id.Text.Trim()))
                        && terms.All(t=>(r.Model.Tags??"").Split(',').Any(x=>Same(t,x.Trim()))));
                    matches=(newestSearch?filtered.OrderByDescending(r=>r.Model.Date):filtered.OrderBy(r=>r.Model.Date)).ToList();
                    pageNumber=0;error.Text="";display();
                }catch(ArgumentException ex){error.Text=ex.Message;results.Children.Clear();}
            };
            var settingsButton=BillIcon("\uE713","Opções da busca",()=>{
                var f=new Form(this,"Opções da busca");var sort=f.Choose("Ordenação",new[]{"Mais recentes primeiro","Mais antigos primeiro"},newestSearch?0:1);
                f.Run("Aplicar",()=>{newestSearch=sort.SelectedIndex==0;search();});
            });
            var submit=Button("Buscar",search,true);form.Children.Add(Actions(settingsButton,Button("Limpar",Render),submit));
            form.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter && e.OriginalSource is TextBox){e.Handled=true;search();}};
            body.Children.Add(Card(form));body.Children.Add(results);query.Loaded+=(o,e)=>query.Focus();
        }
    }
}
