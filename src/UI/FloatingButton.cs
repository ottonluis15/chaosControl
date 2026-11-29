using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ChaosControl {
    internal sealed partial class MainWindow {
        readonly Canvas buttonLayer=new Canvas{ClipToBounds=true};
        Point pressPoint,pressOrigin;
        bool tracking,dragging;
        TouchDevice finger;
        const double ButtonMargin=12;
        double TravelX {get{return Math.Max(0,buttonLayer.ActualWidth-add.Width-2*ButtonMargin);}}
        double TravelY {get{return Math.Max(0,buttonLayer.ActualHeight-add.Height-2*ButtonMargin);}}
        void PlaceFloatingButton(){
            if(add==null || tracking)return;
            Canvas.SetLeft(add,ButtonMargin+TravelX*state.ButtonX/10000);
            Canvas.SetTop(add,ButtonMargin+TravelY*state.ButtonY/10000);
        }
        void StorePosition(int x,int y){
            try {db.SaveButtonPosition(x,y);state.ButtonX=x;state.ButtonY=y;}
            finally {PlaceFloatingButton();}
        }
        void BeginPress(Point p){
            tracking=true;dragging=false;pressPoint=p;
            pressOrigin=new Point(Canvas.GetLeft(add),Canvas.GetTop(add));add.Focus();
        }
        void MovePress(Point p){
            Vector delta=p-pressPoint;
            if(!dragging && Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            dragging=true;
            Canvas.SetLeft(add,ButtonMargin+Math.Max(0,Math.Min(TravelX,pressOrigin.X+delta.X-ButtonMargin)));
            Canvas.SetTop(add,ButtonMargin+Math.Max(0,Math.Min(TravelY,pressOrigin.Y+delta.Y-ButtonMargin)));
        }
        void CancelPress(){
            if(!tracking)return;
            var device=finger;finger=null;tracking=false;dragging=false;
            if(device!=null){if(device.Captured==add)device.Capture(null);}else if(add.IsMouseCaptured)add.ReleaseMouseCapture();
            PlaceFloatingButton();
        }
        void EndPress(Point p){
            MovePress(p);
            bool moved=dragging;
            int x=TravelX==0?state.ButtonX:(int)Math.Round(10000*(Canvas.GetLeft(add)-ButtonMargin)/TravelX);
            int y=TravelY==0?state.ButtonY:(int)Math.Round(10000*(Canvas.GetTop(add)-ButtonMargin)/TravelY);
            bool inside=new Rect(Canvas.GetLeft(add),Canvas.GetTop(add),add.Width,add.Height).Contains(p);
            CancelPress();
            if(moved)Guard(()=>StorePosition(x,y));
            else if(inside)add.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent,add));
        }
        void SetupFloatingButton(){
            add=Button("+",()=>MovementForm(null,page=="Dashboard"?DefaultDay:null),true);
            add.Width=add.Height=52;add.FontSize=27;add.Padding=new Thickness(0);
            var face=new FrameworkElementFactory(typeof(Border));face.SetValue(Border.CornerRadiusProperty,new CornerRadius(26));
            face.SetValue(Border.BackgroundProperty,Brush(Accent));
            var label=new FrameworkElementFactory(typeof(ContentPresenter));label.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            label.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);face.AppendChild(label);
            add.Template=new ControlTemplate(typeof(Button)){VisualTree=face};
            AutomationProperties.SetName(add,"Nova movimentação");add.ToolTip="Nova movimentação · Arraste para mover";
            Stylus.SetIsPressAndHoldEnabled(add,false);buttonLayer.Children.Add(add);
            buttonLayer.SizeChanged+=(o,e)=>{CancelPress();PlaceFloatingButton();};
            add.PreviewMouseLeftButtonDown+=(o,e)=>{e.Handled=true;if(!tracking && add.CaptureMouse())BeginPress(e.GetPosition(buttonLayer));};
            add.PreviewMouseMove+=(o,e)=>{if(tracking && finger==null){MovePress(e.GetPosition(buttonLayer));e.Handled=true;}};
            add.PreviewMouseLeftButtonUp+=(o,e)=>{e.Handled=true;if(tracking && finger==null)EndPress(e.GetPosition(buttonLayer));};
            add.LostMouseCapture+=(o,e)=>{if(finger==null)CancelPress();};
            add.PreviewTouchDown+=(o,e)=>{e.Handled=true;if(!tracking && e.TouchDevice.Capture(add)){finger=e.TouchDevice;BeginPress(e.GetTouchPoint(buttonLayer).Position);}};
            add.PreviewTouchMove+=(o,e)=>{e.Handled=true;if(finger==e.TouchDevice)MovePress(e.GetTouchPoint(buttonLayer).Position);};
            add.PreviewTouchUp+=(o,e)=>{e.Handled=true;if(finger==e.TouchDevice)EndPress(e.GetTouchPoint(buttonLayer).Position);};
            add.LostTouchCapture+=(o,e)=>{if(finger==e.TouchDevice)CancelPress();};
        }
    }
}
