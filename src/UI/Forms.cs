using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        sealed class Form {
            readonly MainWindow host; public readonly Window Window; readonly StackPanel fields=new StackPanel();
            readonly StackPanel buttons; readonly TextBlock error; Control first;
            public Form(MainWindow host,string title,int width=440) {
                this.host=host; Window=new Window{Title=title,Owner=host,WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.Height,Width=Math.Min(width,SystemParameters.WorkArea.Width-30),MaxHeight=SystemParameters.WorkArea.Height-35,ResizeMode=ResizeMode.CanResizeWithGrip,ShowInTaskbar=false,FontFamily=host.FontFamily};
                Window.Resources.MergedDictionaries.Add(host.Resources); Window.SetResourceReference(Window.BackgroundProperty,"Canvas");
                var outer=new DockPanel{Margin=new Thickness(20)}; var h=host.Section(title); DockPanel.SetDock(h,Dock.Top); outer.Children.Add(h);
                var bottom=new StackPanel(); error=host.Text("",13,"Red"); error.Margin=new Thickness(0,5,0,5); bottom.Children.Add(error);
                buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right}; bottom.Children.Add(buttons);
                DockPanel.SetDock(bottom,Dock.Bottom); outer.Children.Add(bottom); outer.Children.Add(new ScrollViewer{Content=fields,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}); Window.Content=outer;
                Window.ContentRendered+=(o,e)=>{if(first!=null)first.Focus();};
            }
            public void Add(UIElement element) { fields.Children.Add(element); }
            void Field(string label,Control element) {
                var text=new Label{Content=label,Target=element,Padding=new Thickness(0,5,0,4)}; text.SetResourceReference(Label.ForegroundProperty,"Ink"); fields.Children.Add(text);
                AutomationProperties.SetName(element,label); element.Margin=new Thickness(0,0,0,6); fields.Children.Add(element); if(first==null) first=element;
            }
            public TextBox Input(string label,string value,int max,bool multiline=false) {
                var c=new TextBox{Text=value??"",MaxLength=max,AcceptsReturn=multiline,MinHeight=multiline?61:32,TextWrapping=multiline?TextWrapping.Wrap:TextWrapping.NoWrap}; Field(label,c);return c;
            }
            public ComboBox Choose(string label,string[] options,int current) {
                var c=new ComboBox{ItemsSource=options,SelectedIndex=current,Padding=new Thickness(8,5,8,5),MinHeight=32}; Field(label,c); return c;
            }
            public bool Run(string confirm,Action save=null,bool enabled=true,TextBox verification=null) {
                var cancel=host.Button("Cancelar",()=>Window.DialogResult=false); cancel.IsCancel=true; buttons.Children.Add(cancel);
                Func<bool> ready=()=>enabled && (verification==null ||
                    String.Equals(verification.Text.Trim(),"EXCLUIR",StringComparison.OrdinalIgnoreCase));
                var ok=host.Button(confirm,()=>{
                    if(!ready()) return;
                    try { if(save!=null) save(); Window.DialogResult=true; } catch(Exception ex) { error.Text=ex.Message; }
                },true);
                if(verification!=null) verification.TextChanged+=(o,e)=>ok.IsEnabled=ready();
                ok.Margin=new Thickness(8,0,0,0); ok.IsDefault=verification==null; ok.IsEnabled=ready(); buttons.Children.Add(ok); return Window.ShowDialog()==true;
            }
        }
        void MovementForm(Movement original,string defaultDay=null,bool payable=false,bool income=false) {
            var f=new Form(this,original==null?"Nova movimentação":"Editar movimentação");
            var type=f.Choose("Tipo",new[]{"Ganho","Gasto"},original==null?(income?0:1):(original.Cents<0?1:0));
            var day=f.Input("Data (dd/mm/aaaa)",Rules.Display(original==null?(defaultDay??Rules.Today):original.Date),10);
            var amount=f.Input("Valor (R$)",original==null?"":(Math.Abs(original.Cents)/100m).ToString("0.00",Rules.Br),27);
            var reason=f.Input("Motivo",original==null?"":original.Reason,140);
            var account=f.Input("Conta",original==null?state.Bank.Primary:AccountOf(original),60);
            var category=f.Input("Categoria (opcional)",original==null?"":original.Category,60);
            var status=f.Choose("Situação",new[]{"Confirmada","Pendente"},(original==null?payable:original.Pending)?1:0);
            var cards=new[]{"Sem cartão"}.Concat(state.Cards).ToArray();
            var card=f.Choose("Cartão",cards,original==null?0:Math.Max(0,Array.IndexOf(cards,original.CardName)));
            var investment=new CheckBox{Content="Vinculado a investimento",IsChecked=original!=null && original.Investment};f.Add(investment);
            var document=f.Input("Número de documento",original==null?"":original.Document,80);
            var tags=f.Input("Tags (separadas por vírgula)",original==null?"":original.Tags,250);
            var note=f.Input("Observação (opcional)",original==null?"":original.Note,2000,true);
            f.Run("Salvar",()=>{
                long cents=Rules.ParseMoney(amount.Text); Rules.Require(cents>0,"Digite o valor positivo e escolha Ganho ou Gasto.");
                var item=new Movement{Id=original==null?Rules.Id():original.Id,Date=Rules.Iso(Rules.ParseDate(day.Text,null,null)),Cents=type.SelectedIndex==0?cents:-cents,Document=document.Text.Trim(),Tags=tags.Text.Trim(),Added=original==null?Rules.Today:original.Added,Reason=reason.Text.Trim(),Note=note.Text.Trim(),Account=String.IsNullOrWhiteSpace(account.Text)?state.Bank.Primary:account.Text.Trim(),Category=category.Text.Trim(),CardName=card.SelectedIndex>0?cards[card.SelectedIndex]:null,Pending=status.SelectedIndex==1,Investment=investment.IsChecked==true,OriginalDueDate=status.SelectedIndex==1 || original==null?null:original.OriginalDueDate};
                Change(s=>{ if(original==null) s.Movements.Add(item); else s.Movements[s.Movements.FindIndex(m=>m.Id==item.Id)]=item; });
            });
        }
        void Settings() {
            Heading("Configurações","Personalize a aparência do aplicativo."); var p=new StackPanel(); p.Children.Add(Section("Tema do aplicativo"));
            p.Children.Add(Text("Tema atual · "+(state.Theme=="claro"?"Claro":"Escuro"),14,"Muted"));
            var light=Button("Claro",()=>Change(s=>s.Theme="claro"),state.Theme=="claro"); var dark=Button("Escuro",()=>Change(s=>s.Theme="escuro"),state.Theme=="escuro");
            var a=Actions(light,dark); a.Margin=new Thickness(0,14,0,0); p.Children.Add(a); body.Children.Add(Card(p));
            var placement=PanelTitle("Botão de nova movimentação","Arraste o botão + com o mouse ou por toque.");placement.Children.Add(Button("Restaurar canto inferior direito",()=>StorePosition(10000,10000)));body.Children.Add(Card(placement));
        }
        void Pockets() {
            Heading("Caixinhas","Separe dinheiro para seus objetivos. Depósitos reduzem o disponível e retiradas devolvem o valor ao disponível.");
            Back("+   Criar caixinha",()=>PocketForm(null));
            if(state.Pockets.Count==0) body.Children.Add(Card(Text("Crie sua primeira caixinha para começar a reservar dinheiro.",14,"Muted")));
            foreach(var p in state.Pockets) {
                var box=new StackPanel(); long saved=state.Reserved(p.Id); var name=Line(p.Name,p.Goal.HasValue?"Meta de "+Rules.Money(p.Goal.Value):"Sem meta definida",Rules.Money(saved),"Ink"); box.Children.Add(name);
                if(p.Goal.HasValue) {box.Children.Add(Progress(p)); box.Children.Add(Text((100m*saved/p.Goal.Value).ToString("0.#",Rules.Br)+"% da meta",12,"Muted"));}
                var buttons=new WrapPanel{Margin=new Thickness(0,10,0,0)};
                foreach(var b in new[]{Button("Depositar",()=>TransferForm(p,true),true),Button("Retirar",()=>TransferForm(p,false)),Button("Histórico",()=>PocketHistory(p)),Button("Editar",()=>PocketForm(p)),Button("Excluir",()=>DeletePocket(p))}) {b.Margin=new Thickness(0,0,5,4);buttons.Children.Add(b);}
                box.Children.Add(buttons); var card=Card(box); card.BorderBrush=Brush(p.Color); card.BorderThickness=new Thickness(4,1,1,1); body.Children.Add(card);
            }
        }
        void PocketForm(Pocket original) {
            var f=new Form(this,original==null?"Criar caixinha":"Editar caixinha");
            var name=f.Input("Nome",original==null?"":original.Name,80);
            var goal=f.Input("Meta em R$ (opcional)",original==null || !original.Goal.HasValue?"":(original.Goal.Value/100m).ToString("0.00",Rules.Br),27);
            var color=f.Choose("Cor",Rules.ColorNames,original==null?0:Array.IndexOf(Rules.Colors,original.Color));
            f.Run("Salvar",()=>{var p=new Pocket{Id=original==null?Rules.Id():original.Id,Name=name.Text.Trim(),Goal=String.IsNullOrWhiteSpace(goal.Text)?(long?)null:Rules.ParseMoney(goal.Text),Color=Rules.Colors[color.SelectedIndex]};
                Change(s=>{if(original==null)s.Pockets.Add(p);else s.Pockets[s.Pockets.FindIndex(x=>x.Id==p.Id)]=p;});});
        }
        void DeletePocket(Pocket pocket) {
            if(Ask(this,"Excluir “"+pocket.Name+"” e seu histórico? Os "+Rules.Money(state.Reserved(pocket.Id))+" reservados voltarão ao disponível."))
                Change(s=>{s.Transfers.RemoveAll(t=>t.PocketId==pocket.Id);s.Pockets.RemoveAll(p=>p.Id==pocket.Id);});
        }
        void TransferForm(Pocket p,bool deposit) {
            var f=new Form(this,(deposit?"Depositar em ":"Retirar de ")+p.Name);
            f.Add(Text(deposit?"Disponível para reservar · "+Rules.Money(state.Total(Rules.Today)-state.Reserved()):"Reservado na caixinha · "+Rules.Money(state.Reserved(p.Id)),14,"Muted"));
            var value=f.Input("Valor em R$","",27);
            f.Run(deposit?"Depositar":"Retirar",()=>{long cents=Rules.ParseMoney(value.Text); Rules.Require(cents>0,"Informe um valor positivo."); Change(s=>s.Move(p.Id,deposit?cents:-cents));});
        }
        void PocketHistory(Pocket pocket) {
            var f=new Form(this,"Histórico · "+pocket.Name,590);
            var rows=state.Transfers.Where(t=>t.PocketId==pocket.Id).Reverse().Select(t=>new{Data=Rules.Display(t.Date),Tipo=t.Cents>0?"Depósito":"Retirada",Valor=Rules.Money(t.Cents),Centavos=t.Cents,Dia=t.Date}).ToList();
            if(rows.Count==0) f.Add(Text("Nenhum depósito ou retirada registrado.",14,"Muted")); else f.Add(Table(rows,"Data|Data|Dia","Tipo","Valor|Valor|Centavos")); f.Run("Concluir",()=>{});
        }
    }
}
