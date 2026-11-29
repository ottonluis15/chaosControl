using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace ChaosControl {
    internal sealed class MovementView {
        public Movement Model {get;set;}
        public string Conta {get{return String.IsNullOrWhiteSpace(Model.Account)?"Conta principal":Model.Account;}}
        public string Data {get{return Rules.Display(Model.Date);}}
        public string Valor {get{return Rules.Money(Model.Cents);}}
        public string Motivo {get{return Model.Reason;}}
        public string Observacao {get{return Model.Note;}}
    }
    internal sealed partial class MainWindow {
        void History() {
            if(year==0) {
                Heading("Movimentações","Escolha um ano para consultar o histórico.");
                foreach(var y in state.Movements.Select(m=>Rules.CheckDate(m.Date).Year).Concat(new[]{DateTime.Today.Year}).Distinct().OrderByDescending(i=>i)) {
                    int selected=y; Period(y.ToString(),Finance.Summary(state.Movements.Where(m=>Rules.CheckDate(m.Date).Year==y)),()=>{year=selected; Render();});
                }
            } else if(month==0) {
                Back("‹  Todos os anos",()=>{year=0;Render();}); Heading(year.ToString(),"Resumo das entradas e saídas de cada mês.");
                for(int i=1;i<=12;i++) { int selected=i; string prefix=year.ToString("0000")+"-"+i.ToString("00")+"-"; Period(Rules.Months[i-1],Finance.Summary(state.Movements.Where(m=>m.Date.StartsWith(prefix))),()=>{month=selected;Render();scroll.ScrollToTop();}); }
            } else {
                Back("‹  Meses de "+year,()=>{month=0;Render();}); Heading(Rules.Months[month-1]+" de "+year,"Busque pelo motivo ou pela observação. Clique nos títulos para ordenar.");
                var box=new StackPanel(); var search=new TextBox{Margin=new Thickness(0,4,0,12)}; box.Children.Add(Text("Buscar movimentação",13,"Muted")); AutomationProperties.SetName(search,"Buscar movimentação"); box.Children.Add(search);
                string prefix=year.ToString("0000")+"-"+month.ToString("00")+"-";
                var rows=state.Movements.Where(m=>m.Date.StartsWith(prefix)).OrderByDescending(m=>m.Date).Select(m=>new MovementView{Model=m}).ToList();
                var g=Table(rows,"Data|Data|Model.Date","Valor|Valor|Model.Cents","Motivo","Observação|Observacao"); box.Children.Add(g);
                var footer=Text("",13,"Ink",true); footer.Margin=new Thickness(0,12,0,12); box.Children.Add(footer);
                Action filter=()=>{var matches=rows.Where(r=>(r.Motivo+" "+r.Observacao).IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0).ToList(); g.ItemsSource=matches; var t=Finance.Summary(matches.Select(r=>r.Model)); footer.Text=matches.Count+" registro(s)   ·   Entradas "+Rules.Money(t.Income)+"   ·   Saídas "+Rules.Money(t.Expense)+"   ·   Saldo "+Rules.Money(t.Net);}; search.TextChanged+=(o,e)=>filter(); filter();
                bool editing=false;
                var toggle=new Button{Content="Ativar modo de edição"};
                var edit=Button("Editar",()=>{
                    var selected=g.SelectedItem as MovementView;
                    if(editing && selected!=null) MovementForm(selected.Model);
                });
                var remove=Button("Excluir",()=>{
                    var selected=g.SelectedItem as MovementView;
                    if(!editing || selected==null) return;
                    var movement=selected.Model;
                    if(!ConfirmMovementRemoval(movement)) return;
                    Change(ledger=>{
                        var current=ledger.Movements.SingleOrDefault(m=>m.Id==movement.Id);
                        Rules.Require(current!=null && current.Date==movement.Date && current.Cents==movement.Cents
                            && current.Reason==movement.Reason && current.Note==movement.Note,
                            "O lançamento mudou. Reabra o mês para conferir os dados.");
                        ledger.Movements.Remove(current);
                    },false);
                    rows.Remove(selected);
                    filter();
                    g.SelectedItem=null;
                    toggle.Focus();
                });
                Ref(remove,Control.ForegroundProperty,"Red");
                Ref(remove,Control.BorderBrushProperty,"Red");
                var actions=Actions(edit,remove);
                var help=Text("Modo de edição ativo · Selecione uma movimentação para editar ou excluir.",13,"Ink",true);
                help.Margin=new Thickness(0,8,0,8);
                Action update=()=>{
                    help.Visibility=actions.Visibility=editing?Visibility.Visible:Visibility.Collapsed;
                    edit.IsEnabled=remove.IsEnabled=editing && g.SelectedItem!=null;
                    toggle.Content=editing?"Sair do modo de edição":"Ativar modo de edição";
                };
                toggle.Click+=(o,e)=>{editing=!editing; update();};
                g.SelectionChanged+=(o,e)=>update();
                update();
                var toolbar=new StackPanel();
                toggle.HorizontalAlignment=HorizontalAlignment.Left;
                toolbar.Children.Add(toggle); toolbar.Children.Add(help); toolbar.Children.Add(actions);
                toolbar.Margin=new Thickness(0,0,0,10);
                box.Children.Insert(0,toolbar);
                body.Children.Add(Card(box));
            }
        }
        bool ConfirmMovementRemoval(Movement movement) {
            var dialog=new Form(this,"Excluir movimentação");
            dialog.Add(Text(movement.Reason,17,"Ink",true));
            string type=movement.Cents>0?"Ganho":"Gasto";
            dialog.Add(Text(type+" · "+Rules.Money(movement.Cents)+" · "+Rules.Display(movement.Date),14,"Muted"));
            if(!String.IsNullOrEmpty(movement.Note)) dialog.Add(Text(movement.Note,13,"Muted"));
            var field=dialog.Input("Digite EXCLUIR para confirmar","",20);
            return dialog.Run("Confirmar exclusão",verification:field);
        }
        void Back(string label,Action go) { var b=Button(label,go); b.HorizontalAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,0,0,10);body.Children.Add(b); }
        void Period(string name,Totals totals,Action open) {
            var b=Button(name,open); b.HorizontalContentAlignment=HorizontalAlignment.Stretch; b.Margin=new Thickness(0,0,0,7);
            var row=Columns(1,1.2,1.2,1.2);
            Put(row,Text(name+"  ›",15,"Ink",true),0); Put(row,Text("Entradas\n"+Rules.Money(totals.Income),13,"Green"),1);
            Put(row,Text("Saídas\n"+Rules.Money(totals.Expense),13,"Red"),2); Put(row,Text("Saldo\n"+Rules.Money(totals.Net),13,"Ink",true),3);
            b.Content=row; AutomationProperties.SetName(b,name+" · Saldo "+Rules.Money(totals.Net)); body.Children.Add(b);
        }
    }
}
