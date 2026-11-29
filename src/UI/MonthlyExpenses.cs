using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        const string ExpensePage="Despesas por categoria";
        DateTime expenseMonth=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
        string expenseAccount;
        bool monthlyPie=true;

        static long ExpenseAmount(IEnumerable<Movement> expenses){return -expenses.Sum(m=>m.Cents);}
        static IGrouping<string,Movement>[] ExpenseCategories(IEnumerable<Movement> movements){
            return movements.Where(m=>m.Cents<0)
                .GroupBy(m=>String.IsNullOrWhiteSpace(m.Category)?m.Reason:m.Category,StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(ExpenseAmount).ThenBy(g=>g.Key,StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
        void MonthlyExpenses(){
            Heading("Despesas mensais por categoria","Despesas confirmadas e pendentes do período.");
            var controls=new WrapPanel{Margin=new Thickness(0,0,0,12)};
            var previous=Button("‹",()=>{expenseMonth=expenseMonth.AddMonths(-1);Render();});
            var next=Button("›",()=>{expenseMonth=expenseMonth.AddMonths(1);Render();});
            previous.IsEnabled=expenseMonth>DateTime.MinValue;next.IsEnabled=expenseMonth.Year<9999 || expenseMonth.Month<12;
            AutomationProperties.SetName(previous,"Mês anterior");AutomationProperties.SetName(next,"Próximo mês");
            var monthName=Rules.Months[expenseMonth.Month-1]+" de "+expenseMonth.Year;
            var label=Text(monthName,15,"Ink",true);label.VerticalAlignment=VerticalAlignment.Center;label.Margin=new Thickness(10,0,10,0);
            controls.Children.Add(previous);controls.Children.Add(label);controls.Children.Add(next);
            var accounts=state.Movements.Select(AccountOf).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToList();
            int selected=accounts.FindIndex(a=>String.Equals(a,expenseAccount,StringComparison.OrdinalIgnoreCase))+1;
            if(selected==0)expenseAccount=null;
            var combo=new ComboBox{ItemsSource=new[]{"Todas as contas"}.Concat(accounts).ToList(),SelectedIndex=selected,MinWidth=145,MaxWidth=240,VerticalContentAlignment=VerticalAlignment.Center};
            var accountLabel=new Label{Content="Conta",Target=combo,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)};
            Ref(accountLabel,Control.ForegroundProperty,"Muted");controls.Children.Add(accountLabel);controls.Children.Add(combo);
            AutomationProperties.SetName(combo,"Filtrar por conta");
            combo.SelectionChanged+=(o,e)=>{if(combo.SelectedIndex<0)return;expenseAccount=combo.SelectedIndex==0?null:accounts[combo.SelectedIndex-1];Render();};
            body.Children.Add(controls);
            string prefix=Rules.Iso(expenseMonth).Substring(0,7);
            var groups=ExpenseCategories(state.Movements.Where(m=>m.Date.StartsWith(prefix,StringComparison.Ordinal)
                && (expenseAccount==null || String.Equals(AccountOf(m),expenseAccount,StringComparison.OrdinalIgnoreCase))));
            var totals=groups.Select(ExpenseAmount).ToArray();
            var summary=PanelTitle("Total de despesas");summary.Children.Add(Text(Rules.Money(totals.Sum()),26,"Ink",true));body.Children.Add(Card(summary));
            var chart=PanelTitle("Distribuição por categoria");
            if(groups.Length==0)chart.Children.Add(Text("Nenhuma despesa para o mês e a conta selecionados.",14,"Muted"));
            else {
                chart.Children.Add(Text("Selecione uma categoria para consultar os lançamentos.",13,"Muted"));
                Chart(chart,groups.Select(g=>g.Key).ToArray(),totals,monthlyPie,v=>monthlyPie=v,i=>{
                    var details=new Form(this,groups[i].Key,760);
                    details.Add(Text(monthName+" · "+(expenseAccount??"Todas as contas")+" · "+Rules.Money(totals[i]),14,"Muted"));
                    var items=groups[i].OrderByDescending(m=>m.Date).Select(m=>new MovementView{Model=m}).ToList();
                    details.Add(Table(items,"Data|Data|Model.Date","Motivo","Conta","Valor|Valor|Model.Cents","Observação|Observacao"));details.Run("Concluir");
                });
            }
            body.Children.Add(Card(chart));
        }
    }
}
