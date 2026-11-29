using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        internal void TestButtonDrag(){
            var p=new Point(Canvas.GetLeft(add)+20,Canvas.GetTop(add)+20);
            BeginPress(p);MovePress(new Point(-200,-200));EndPress(new Point(-200,-200));
        }
    }
    internal static class Tests {
        static int checks; static string folder;
        static string FileAt(string name) {return Path.Combine(folder,name);}
        static void Equal<T>(T expected,T actual,string label) {
            if(!Object.Equals(expected,actual)) throw new Exception(label+" · esperado "+expected+", obtido "+actual); checks++;
        }
        static void Reject(Action action,string label) {
            try {action();} catch(ArgumentException) {checks++;return;} throw new Exception("Deveria rejeitar: "+label);
        }
        static Movement M(string date,long cents,string reason) {return new Movement{Id=Rules.Id(),Date=date,Cents=cents,Reason=reason,Note=""};}
        static Ledger Example() {
            var s=Ledger.Empty(); s.Movements.Add(M("2024-09-01",-200,"Bala na Cantina")); s.Movements.Add(M("2024-09-19",20000,"Pé de meia")); s.Movements.Add(M("2024-09-19",-6000,"Headset"));
            s.Pockets.Add(new Pocket{Id=Rules.Id(),Name="Notebook",Goal=300000,Color=Rules.Colors[0]}); return s;
        }
        static void Parsers() {
            Equal(-2204L,Rules.ParseMoney("-R$22,04"),"sinal e centavos"); Equal(123456L,Rules.ParseMoney(" R$ 1.234,56 "),"milhar"); Equal(-200L,Rules.ParseMoney("R$ -2,00"),"sinal após moeda");
            Equal(10L,Rules.ParseMoney("0,1"),"décimo"); Equal(100000L,Rules.ParseMoney("1.000"),"mil"); Equal(20000L,Rules.ParseMoney("R$200,00"),"positivo");
            foreach(string v in new[]{"","0","1.23","1,999","R$12.00,00","dois","--10","1.000.000.000.000,00"}) Reject(()=>Rules.ParseMoney(v),"valor "+v);
            Equal("2024-09-01",Rules.Iso(Rules.ParseDate("01/9",2024,9)),"data sem ano");
            Equal("2020-02-29",Rules.Iso(Rules.ParseDate("29/02/2020",2025,2)),"ano explícito"); Equal("2024-01-01",Rules.Iso(Rules.ParseDate("2024-01-01",null,null)),"ISO");
            Reject(()=>Rules.ParseDate("29/2",2023,2),"bissexto"); Reject(()=>Rules.ParseDate("01/9",null,9),"ano necessário"); Reject(()=>Rules.ParseDate("31/9",2024,9),"dia impossível"); Reject(()=>Rules.ParseDate("01/9",2024,10),"mês divergente");
        }
        static void Balances() {
            var s=Example(); var p=s.Pockets[0]; var t=Finance.Summary(s.Movements); Equal(20000L,t.Income,"entradas"); Equal(6200L,t.Expense,"saídas"); Equal(13800L,t.Net,"saldo");
            s.Move(p.Id,8000); s.Move(p.Id,-3000); Equal(5000L,s.Reserved(p.Id),"reserva"); Equal(8800L,s.Available(Rules.Today),"disponível");Equal(13800L,s.Total(Rules.Today),"transferências não afetam total");
            Reject(()=>s.Move(p.Id,-5001),"retirada excessiva"); Reject(()=>s.Move(p.Id,8801),"depósito excessivo"); Reject(()=>s.Move("inexistente",1),"órfão");
            s.Movements.Add(M(Rules.Iso(DateTime.Today.AddDays(1)),10000,"Futuro")); Equal(8800L,s.Available(Rules.Today),"futuro fora do disponível");
            s.Transfers.Clear();s.Pockets.Clear();Equal(13800L,s.Available(Rules.Today),"exclusão libera reserva");
            var invalid=Example(); invalid.Pockets[0].Goal=-100; Reject(()=>invalid.Validate(),"meta"); invalid=Example();invalid.Movements[0].Reason=" ";Reject(()=>invalid.Validate(),"motivo");
        }
        static void ImportExport() {
            var s=Example();s.Movements[0].Note="Texto com ; \"aspas\"\ne nova linha";
            var x=FileAt("teste.xlsx"); Workbook.Write(x,s.Movements,2024);
            using(var zip=ZipFile.OpenRead(x)) Equal(12,zip.Entries.Count(e=>e.FullName.StartsWith("xl/worksheets/")),"12 abas");
            var raw=Workbook.Read(x); Equal(3,raw.Count,"linhas Excel");
            var preview=Tables.PreviewRows(raw,Ledger.Empty(),2024);Equal(3,preview.Count(p=>p.Item!=null),"Excel válido");Equal(-200L,preview[0].Item.Cents,"sinal no Excel");Equal(s.Movements[0].Note,preview[0].Item.Note,"observação Excel");
            Equal(3,Tables.PreviewRows(raw,s,2024).Count(p=>p.Resultado=="Duplicada"),"duplicatas existentes");
            Equal(1,Tables.PreviewRows(new[]{raw[0],raw[0]},Ledger.Empty(),2024).Count(p=>p.Item!=null),"duplicata interna");
            var csv=FileAt("teste.csv");Tables.Csv(csv,s.Movements);var fromCsv=Tables.PreviewRows(Tables.ReadCsv(csv),Ledger.Empty(),null);Equal(3,fromCsv.Count(p=>p.Item!=null),"CSV");Equal(s.Movements[0].Note,fromCsv[0].Item.Note,"CSV multilinha");Equal("2024-09-01",fromCsv[0].Item.Date,"CSV com ano");
            File.WriteAllText(csv,"Motivo,Data,Valor\nHeadset,19/9,\"-R$60,00\"\nErro,31/9,\"1,00\"");
            var comma=Tables.PreviewRows(Tables.ReadCsv(csv),Ledger.Empty(),2024);Equal(-6000L,comma[0].Item.Cents,"CSV por vírgulas");Equal(null,comma[1].Item,"linha inválida ignorada");
            var ser=new InputRow{Day="61",Amount="12.34",Reason="Teste",SerialDay=true,NumericAmount=true}; Equal("1900-03-01",Tables.PreviewRows(new[]{ser},Ledger.Empty(),null)[0].Item.Date,"época Excel 1900");ser.Day="60";Equal(null,Tables.PreviewRows(new[]{ser},Ledger.Empty(),null)[0].Item,"dia inexistente Excel");ser.Epoch1904=true;ser.Day="0";Equal("1904-01-01",Tables.PreviewRows(new[]{ser},Ledger.Empty(),null)[0].Item.Date,"época Excel 1904");
            s.Theme="escuro";s.Move(s.Pockets[0].Id,500);var backup=FileAt("backup.json");Tables.Backup(backup,s);var restored=Tables.Restore(backup);Equal("escuro",restored.Theme,"tema do JSON");Equal(500L,restored.Reserved(),"reserva no JSON");Equal(s.Pockets[0].Id,restored.Transfers[0].PocketId,"relação no JSON");
            restored.Transfers[0].PocketId=Rules.Id();Reject(()=>restored.Validate(),"backup sem caixinha");File.WriteAllText(backup,"{}");Reject(()=>Tables.Restore(backup),"estrutura ausente");
            File.WriteAllText(backup,"preservado");try{Tables.SaveFile(backup,tmp=>{File.WriteAllText(tmp,"parcial");throw new IOException();});}catch(IOException){} Equal("preservado",File.ReadAllText(backup),"exportação atômica");
        }
        static IEnumerable<T> Desc<T>(DependencyObject root) where T:DependencyObject {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++) {
                var c=VisualTreeHelper.GetChild(root,i);if(c is T)yield return (T)c;foreach(var child in Desc<T>(c))yield return child;
            }
        }
        static Button Find(Window w,string name) {
            w.UpdateLayout();return Desc<Button>(w).First(b=>Object.Equals(b.Content,name)||AutomationProperties.GetName(b)==name);
        }
        static void Click(Button b) {b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
        static void ConfirmDialog(Window owner,Action<Window> inspect) {
            Exception failure=null;
            owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=owner.OwnedWindows.OfType<Window>().Single();
                try { inspect(dialog); }
                catch(Exception e) { failure=e; }
                finally { if(dialog.IsVisible) dialog.Close(); }
            }));
            Click(Find(owner,"Excluir"));
            if(failure!=null) throw failure;
        }
        static void EditMode(Window owner,Database db,DataGrid table) {
            var search=Desc<TextBox>(owner).First();
            search.Text="Bala"; table.SelectedIndex=0; owner.UpdateLayout();
            Equal(false,table.CanUserDeleteRows,"Delete nativo da tabela bloqueado");
            Equal(false,Desc<Button>(owner).Any(b=>Object.Equals(b.Content,"Excluir") && b.IsVisible),"exclusão oculta na consulta");
            Click(Find(owner,"Ativar modo de edição")); owner.UpdateLayout();
            Equal(true,Find(owner,"Excluir").IsEnabled,"exclusão permitida com seleção");
            Click(Find(owner,"Sair do modo de edição"));
            Equal(false,Find(owner,"Excluir").IsEnabled,"sair bloqueia exclusão");
            Click(Find(owner,"Ativar modo de edição"));
            ConfirmDialog(owner,dialog=>{
                var submit=Find(dialog,"Confirmar exclusão");
                var field=Desc<TextBox>(dialog).Single();
                Equal(false,submit.IsEnabled,"confirmação vazia");
                field.Text="EXCL"; Equal(false,submit.IsEnabled,"confirmação incompleta");
                Equal(true,Desc<TextBlock>(dialog).Any(t=>t.Text.Contains("01/09/2024") && t.Text.Contains(Rules.Money(-200))),"data e valor conferidos");
                field.Text="EXCLUIR"; Equal(true,submit.IsEnabled,"confirmação correta");
                Click(Find(dialog,"Cancelar"));
            });
            Equal(3,db.Read().Movements.Count,"cancelar preserva o banco");
            ConfirmDialog(owner,dialog=>{
                Desc<TextBox>(dialog).Single().Text="excluir";
                Click(Find(dialog,"Confirmar exclusão"));
            });
            var saved=db.Read(); Equal(2,saved.Movements.Count,"exclusão individual");
            Equal(false,saved.Movements.Any(m=>m.Reason=="Bala na Cantina"),"registro correto removido");
            Equal(14000L,saved.Total(Rules.Today),"saldo corrigido");
            Equal("Bala",search.Text,"filtro preservado"); Equal(0,table.Items.Count,"tabela atualizada");
            Equal(false,Find(owner,"Excluir").IsEnabled,"nenhuma outra linha selecionada");
            search.Text="";
            Click(Find(owner,"‹  Meses de 2024")); owner.UpdateLayout();
            var bar=Desc<ScrollBar>(owner).First(b=>b.IsVisible && b.Orientation==Orientation.Vertical);
            var track=(Track)bar.Template.FindName("PART_Track",bar);
            Equal(true,bar.Template.FindName("Grip",bar) is Thumb,"estilo de rolagem aplicado");
            Equal(true,track.Thumb.ActualHeight>0 && bar.Maximum>0,"alça proporcional disponível");
            var page=track.IncreaseRepeatButton;
            ((System.Windows.Input.RoutedCommand)page.Command).Execute(null,page.CommandTarget);
            owner.UpdateLayout();
            Equal(true,bar.Value>0,"clicar no trilho avança a página");
            Click(Find(owner,"Setembro · Saldo "+Rules.Money(14000)));
            Equal(true,Find(owner,"Ativar modo de edição").IsVisible,"mês reabre em consulta");
        }
        static void PopulatedOverview() {
            using(var db=new Database(FileAt("overview-screen.sqlite3"))) {
                var ledger=Ledger.Empty();var gain=M(Rules.Today,12000,"Bolsa");gain.Account="Carteira";gain.Investment=true;
                var cost=M(Rules.Today,-3000,"Ônibus");cost.Pending=true;cost.CardName="Transporte";cost.Category="Mobilidade";
                ledger.Cards.Add("Transporte");ledger.Movements.Add(gain);ledger.Movements.Add(cost);db.Change(old=>ledger);
                var window=new MainWindow(db){ShowInTaskbar=false,ShowActivated=false,Left=-31000,Top=-31000,WindowStartupLocation=WindowStartupLocation.Manual};
                window.Show();window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));window.UpdateLayout();
                Func<string,bool> visible=value=>Desc<TextBlock>(window).Any(t=>t.Text==value);
                Equal(true,visible("Total a pagar · "+Rules.Money(3000)),"pendência do mês");
                Equal(true,visible("Mobilidade"),"despesa agrupada por categoria");
                var check=Desc<CheckBox>(window).First(c=>((TextBlock)c.Content).Text=="Carteira");
                var total=Desc<TextBlock>(window).First(t=>t.Text=="Total");
                var grid=(Grid)total.Parent;
                Equal(Rules.Money(12000),((TextBlock)grid.Children[1]).Text,"total confirmado no card");
                Equal(Rules.Money(9000),((TextBlock)grid.Children[2]).Text,"total projetado no card");
                check.IsChecked=false;check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Equal(Rules.Money(-3000),((TextBlock)grid.Children[2]).Text,"checkbox exclui a conta do total");
                Click(Find(window,"Pizza"));window.UpdateLayout();Equal(true,Desc<Canvas>(window).Any(c=>c.Width==100),"gráfico de pizza");
                Click(Find(window,"Mês anterior"));window.UpdateLayout();Equal(false,visible("Mobilidade"),"navegação filtra despesas");
                window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                    var modal=window.OwnedWindows.OfType<Window>().Single();
                    var filter=Desc<TextBox>(modal).Single();filter.Text="Fluxo";
                    var master=Desc<CheckBox>(modal).First(c=>Object.Equals(c.Content,"Exibir"));
                    var radio=Desc<RadioButton>(modal).First(r=>AutomationProperties.GetName(r)=="Considerar despesas e receitas vinculadas a investimentos · Não");radio.IsChecked=true;
                    Desc<RadioButton>(modal).First(r=>AutomationProperties.GetName(r)=="Layout · 1 coluna").IsChecked=true;
                    Desc<RadioButton>(modal).First(r=>AutomationProperties.GetName(r)=="Barra de rolagem nos painéis · Não").IsChecked=true;
                    master.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Click(Find(modal,"Salvar"));
                }));
                Click(Find(window,"⚙  Personalizar visão geral"));window.UpdateLayout();
                var savedPrefs=db.Read().Overview;
                Equal(1,savedPrefs.Columns,"layout salvo");Equal(false,savedPrefs.Scroll,"rolagem salva");Equal(false,savedPrefs.Investments,"investimentos salvos");
                Click(Find(window,"Próximo mês"));window.UpdateLayout();Equal(false,visible("Bolsa"),"receita de investimento oculta");Equal(true,visible("Ônibus"),"despesa comum visível");
                Equal(true,visible("Fluxo de caixa"),"painel aplicado ao salvar");
                Equal(7,db.Read().Overview.Visible.Count,"preferência persistida sem perder painéis filtrados");
                Click(Find(window,"Despesas por categoria"));window.UpdateLayout();
                Equal(true,visible("Despesas mensais por categoria"),"relatório acessível no menu");
                string categoryLabel="Mobilidade · "+Rules.Money(3000)+"   ·   "+1m.ToString("P1",Rules.Br);
                var category=Find(window,categoryLabel);
                Exception detailError=null;
                window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                    var modal=window.OwnedWindows.OfType<Window>().Single();
                    try {modal.UpdateLayout();var table=Desc<DataGrid>(modal).Single();Equal(1,table.Items.Count,"detalhamento filtrado");Equal("Ônibus",((MovementView)table.Items[0]).Motivo,"lançamento da categoria");}
                    catch(Exception ex){detailError=ex;}finally{modal.Close();}
                }));
                Click(category);if(detailError!=null)throw detailError;
                Click(Find(window,"Barras"));window.UpdateLayout();Equal(true,Find(window,categoryLabel).IsVisible,"percentual disponível em barras");
                Desc<ComboBox>(window).Single().SelectedItem="Carteira";window.UpdateLayout();
                Equal(true,visible("Nenhuma despesa para o mês e a conta selecionados."),"conta sem despesas");
                Desc<ComboBox>(window).Single().SelectedIndex=0;window.UpdateLayout();Click(Desc<Button>(window).Single(b=>b.IsVisible && AutomationProperties.GetName(b)=="Mês anterior"));window.UpdateLayout();
                Equal(true,visible(Rules.Money(0)),"total zerado ao trocar de mês");
                Click(Find(window,"Contas a pagar e receber"));window.UpdateLayout();
                Equal(true,visible("Ônibus"),"despesa pendente no período");
                Click(Find(window,"A receber"));window.UpdateLayout();Equal(true,Find(window,"Incluir receita").IsVisible,"aba de recebimentos");
                Click(Find(window,"A pagar"));Click(Find(window,"Pendentes"));window.UpdateLayout();Equal(false,visible("Ônibus"),"chip remove vencimento de hoje");
                Click(Find(window,"Pendentes"));Click(Find(window,"Marcar como pago"));window.UpdateLayout();
                var settled=db.Read().Movements.Single(m=>m.Reason=="Ônibus");
                Equal(false,settled.Pending,"baixa da despesa persistida");Equal(Rules.Today,settled.OriginalDueDate,"vencimento preservado");
                Equal(false,visible("Ônibus"),"baixa remove item da lista");
                Click(Find(window,"Extrato de contas"));window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));window.UpdateLayout();
                Equal(true,visible("Situação confirmada/projetada (R$)"),"resumo do extrato");
                Equal(true,visible("Saldo anterior"),"extrato mostra abertura");Click(Find(window,"Buscar lançamentos"));window.UpdateLayout();
                Func<string,TextBox> field=n=>Desc<TextBox>(window).First(box=>AutomationProperties.GetName(box)==n);
                field("Buscar lançamentos").Text="onibus";Click(Find(window,"Buscar"));window.UpdateLayout();
                Equal(1,Desc<DataGrid>(window).Single().Items.Count,"busca sem acento");
                field("Data final (obrigatória)").Clear();Click(Find(window,"Buscar"));window.UpdateLayout();
                Equal(true,visible("Preencha a data final."),"validação da data final");
                Click(Find(window,"Limpar"));window.UpdateLayout();field("Valor em reais").Text="30,00";
                Click(Find(window,"Alternar sinal"));Click(Find(window,"Buscar"));window.UpdateLayout();
                Equal(1,Desc<DataGrid>(window).Single().Items.Count,"busca por valor negativo");
                Click(Find(window,"‹  Voltar"));window.UpdateLayout();
                window.Close();
            }
        }
        static void Interface(Database db) {
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var w=new MainWindow(db){ShowInTaskbar=false,ShowActivated=false,Left=-31000,Top=-31000,WindowStartupLocation=WindowStartupLocation.Manual};w.Show();w.UpdateLayout();
            w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));w.UpdateLayout();
            Equal(true,Desc<TextBlock>(w).Any(t=>t.Text=="Visão geral"),"dashboard");
            foreach(var title in new[]{"Saldos de caixa","Contas a pagar","Últimos lançamentos","Resultado do mês","Despesas por categoria","Cartões de crédito"})
                Equal(true,Desc<TextBlock>(w).Any(t=>t.Text==title),"card "+title);
            Click(Find(w,"Mês anterior"));Click(Find(w,"Próximo mês"));
            Click(Find(w,"Movimentações")); Click(Find(w,"2024 · Saldo "+Rules.Money(13800)));Click(Find(w,"Setembro · Saldo "+Rules.Money(13800))); w.UpdateLayout();var g=Desc<DataGrid>(w).Single(); Equal(3,g.Items.Count,"ano → mês → tabela");
            Desc<TextBox>(w).First().Text="Bala";Equal(1,g.Items.Count,"busca");EditMode(w,db,g);Click(Find(w,"Caixinhas"));Click(Find(w,"Importar e exportar")); Click(Find(w,"Configurações")); Click(Find(w,"Escuro"));Equal("escuro",db.Read().Theme,"salvar tema");
            Exception modalError=null;
            w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                var modal=app.Windows.OfType<Window>().First(v=>v!=w);
                try {
                    var inputs=Desc<TextBox>(modal).ToList(); inputs.First(v=>AutomationProperties.GetName(v)=="Valor (R$)").Text="1,50";
                    inputs.First(v=>AutomationProperties.GetName(v)=="Motivo").Text="Lanche";Click(Find(modal,"Salvar"));
                }catch(Exception ex){modalError=ex;modal.Close();}
            }));
            Click(Find(w,"Nova movimentação")); if(modalError!=null)throw modalError;Equal(-150L,db.Read().Movements.Last().Cents,"formulário de gasto");
            w.Width=700;Click(Find(w,"Dashboard"));w.UpdateLayout();Equal(true,Desc<TextBlock>(w).Any(t=>t.Text=="Cartões de crédito"),"janela estreita");
            w.TestButtonDrag();Equal(0,db.Read().ButtonX,"arrasto limitado à esquerda");Equal(0,db.Read().ButtonY,"arrasto limitado ao topo");
            w.Close();
            var reopened=new MainWindow(db){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-31000,Top=-31000};
            reopened.Show();reopened.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));reopened.UpdateLayout();
            var fab=Find(reopened,"Nova movimentação");Equal(12.0,Canvas.GetLeft(fab),"posição restaurada ao abrir");Equal(12.0,Canvas.GetTop(fab),"altura restaurada");
            Click(Find(reopened,"Configurações"));Click(Find(reopened,"Restaurar canto inferior direito"));Equal(10000,db.Read().ButtonX,"posição padrão salva");
            reopened.Width=700;reopened.Height=520;reopened.UpdateLayout();var layer=(Canvas)fab.Parent;
            Equal(true,Canvas.GetLeft(fab)+fab.Width<=layer.ActualWidth && Canvas.GetTop(fab)+fab.Height<=layer.ActualHeight,"botão visível após redimensionar");
            reopened.Close(); PopulatedOverview(); app.Shutdown();
        }
        [STAThread] public static int Main() {
            Thread.CurrentThread.CurrentCulture=Rules.Br;folder=Path.Combine(Path.GetTempPath(),"ChaosControl-tests-"+Rules.Id());Directory.CreateDirectory(folder);
            try {
                Parsers();Balances();ImportExport();
                var bank=Ledger.Empty();bank.Movements.Add(M("2024-08-31",10000,"Inicial"));
                bank.Movements.Add(M("2024-09-01",-1000,"Compra"));var expected=M("2024-09-02",2500,"Entrada prevista");expected.Pending=true;bank.Movements.Add(expected);
                bank.Bank.Transfers.Add(new AccountTransfer{Id=Rules.Id(),Date="2024-09-03",From=bank.Bank.Primary,To="Carteira",Cents=3000});
                using(var database=new Database(FileAt("statement.sqlite3"))){
                    database.Change(old=>bank);bank=database.Read();
                    var view=new AccountStatement(bank,bank.Bank.Primary,"2024-09-01","2024-09-30","2024-09-30",r=>true);
                    Equal(10000L,view.Confirmed.Opening,"saldo anterior");Equal(-3000L,view.Projected.Out,"transferência enviada");
                    Equal(6000L,view.Confirmed.Closing,"confirmado do extrato");Equal(8500L,view.Projected.Closing,"projetado do extrato");
                    Equal(view.Confirmed.Closing,view.Rows.Last().Confirmed,"acumulado confirmado");Equal(view.Projected.Closing,view.Rows.Last().Projected,"acumulado projetado");
                    var target=new AccountStatement(bank,"Carteira","2024-09-01","2024-09-30","2024-09-30",r=>true);Equal(3000L,target.Confirmed.In,"transferência recebida");
                }
                using(var db=new Database(FileAt("dashboard.sqlite3"))) {
                    var s=Example();s.Cards.Add("Viagem");var expense=s.Movements[0];expense.Pending=true;expense.Account="Carteira";expense.Category="Alimentação";expense.CardName="Viagem";db.Change(old=>s);
                    var read=db.Read(); Equal(14000L,read.Total("2024-09-30"),"pendência fora do confirmado");
                    Equal(13800L,Finance.Summary(read.Movements).Net,"projeção inclui pendência");
                    Tables.Backup(FileAt("dashboard.json"),read);var copy=Tables.Restore(FileAt("dashboard.json"));
                    Equal("Viagem",copy.Cards.Single(),"cartão no backup");Equal("Carteira",copy.Movements[0].Account,"conta no backup");
                    Equal("Alimentação",copy.Movements[0].Category,"categoria no backup");Equal(true,copy.Movements[0].Pending,"situação no backup");
                }
                string path=FileAt("teste.sqlite3");
                using(var db=new Database(path)){db.Change(s=>Example());Reject(()=>db.Change(s=>{s.Movements.Clear();s.Theme="inválido";return s;}),"rollback");Equal(3,db.Read().Movements.Count,"rollback mantém dados");}
                using(var db=new Database(path)){Equal(13800L,db.Read().Total(Rules.Today),"reabertura do banco"); Interface(db);}
                Console.WriteLine(checks+" verificações aprovadas.");return 0;
            }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            finally{foreach(string file in Directory.GetFiles(folder))File.Delete(file);Directory.Delete(folder);}
        }
    }
}
