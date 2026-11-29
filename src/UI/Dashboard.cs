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
