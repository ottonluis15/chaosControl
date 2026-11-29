using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        void OptionsRow(Form form,string label,string[] options,int current,Action<int> select) {
            var row=Columns(1.2,1.8);
            row.Margin=new Thickness(0,6,0,10);
            Put(row,Text(label,14),0);
            var choices=new WrapPanel();
            for(int i=0;i<options.Length;i++){
                int index=i;
                var radio=new RadioButton{GroupName=label,Content=Text(options[i],13),IsChecked=i==current,Margin=new Thickness(4,2,8,2)};
                AutomationProperties.SetName(radio,label+" · "+options[i]);
                radio.Checked+=(o,e)=>select(index);
                choices.Children.Add(radio);
            }
            Put(row,choices,1);form.Add(row);
        }
        void CustomizeOverview(){
            var form=new Form(this,"Personalizar visão geral",720);
            form.Window.Height=Math.Min(660,SystemParameters.WorkArea.Height-35);
            form.Window.SizeToContent=SizeToContent.Manual;
            var current=state.Overview;
            var draft=new OverviewOptions{Columns=current.Columns,Scroll=current.Scroll,Investments=current.Investments};
            var selected=new HashSet<string>(current.Visible);
            form.Add(Section("Exibição"));
            OptionsRow(form,"Layout",new[]{"1 coluna","2 colunas","3 colunas"},draft.Columns-1,i=>draft.Columns=i+1);
            OptionsRow(form,"Barra de rolagem nos painéis",new[]{"Sim","Não"},draft.Scroll?0:1,i=>draft.Scroll=i==0);
            OptionsRow(form,"Considerar despesas e receitas vinculadas a investimentos",new[]{"Sim","Não"},draft.Investments?0:1,i=>draft.Investments=i==0);
            form.Add(Section("Painéis"));
            var filter=form.Input("Filtrar painéis","",100);
            var head=new DockPanel();var master=new CheckBox{Content="Exibir",IsThreeState=false,ToolTip="Selecionar ou limpar os painéis filtrados"};
            DockPanel.SetDock(master,Dock.Right);head.Children.Add(master);
            var count=Text("",13,"Muted");head.Children.Add(count);form.Add(head);
            var list=new StackPanel();form.Add(list);
            var checks=new Dictionary<string,CheckBox>();
            Action refresh=()=>{
                var matches=checks.Where(pair=>pair.Value.Visibility==Visibility.Visible).ToList();
                int on=matches.Count(pair=>selected.Contains(pair.Key));
                master.IsEnabled=matches.Count>0;master.IsChecked=on==0?false:on==matches.Count?(bool?)true:null;
                count.Text=selected.Count+" de "+OverviewOptions.Names.Length+" visíveis";
            };
            foreach(var name in OverviewOptions.Names.OrderBy(n=>n)){
                var row=new DockPanel{Margin=new Thickness(2,5,2,5)};
                var check=new CheckBox{Content="Exibir",IsChecked=selected.Contains(name),VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(check,Dock.Right);row.Children.Add(check);row.Children.Add(Text(name));
                AutomationProperties.SetName(check,"Exibir "+name);checks.Add(name,check);list.Children.Add(row);
                check.Click+=(o,e)=>{if(check.IsChecked==true)selected.Add(name);else selected.Remove(name);refresh();};
            }
            var empty=Text("Nenhum painel encontrado.",13,"Muted");form.Add(empty);empty.Visibility=Visibility.Collapsed;
            filter.TextChanged+=(o,e)=>{
                foreach(var pair in checks)((DockPanel)pair.Value.Parent).Visibility=pair.Value.Visibility=Rules.Br.CompareInfo.IndexOf(pair.Key,filter.Text.Trim(),System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace)>=0?Visibility.Visible:Visibility.Collapsed;
                refresh();empty.Visibility=master.IsEnabled?Visibility.Collapsed:Visibility.Visible;
            };
            master.Click+=(o,e)=>{
                var matches=checks.Where(pair=>pair.Value.Visibility==Visibility.Visible).ToList();
                bool show=matches.Any(pair=>!selected.Contains(pair.Key));
                foreach(var pair in matches){pair.Value.IsChecked=show;if(show)selected.Add(pair.Key);else selected.Remove(pair.Key);}
                refresh();
            };
            refresh();
            form.Run("Salvar",()=>{draft.Visible=OverviewOptions.Names.Where(selected.Contains).ToList();Change(s=>s.Overview=draft);});
        }
    }
}
