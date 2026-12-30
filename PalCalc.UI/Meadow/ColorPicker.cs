using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Meadow.UI;

namespace Meadow;

internal static partial class Appearance {
    // The field and hue strip use normalized positions so dragging stays
    // accurate after resizing the editor or changing monitor scale.
    sealed class ColorField : FrameworkElement {
        const double Strip=14,Gap=13;
        readonly Action<SwatchRgb> changed;
        readonly LinearGradientBrush rainbow=new();
        readonly LinearGradientBrush shade=new(Color.FromArgb(0,0,0,0),Colors.Black,90);
        double hue,saturation,value;
        bool draggingHue;
        double AreaHeight=>Math.Max(1,ActualHeight-Gap-Strip-6);
        double Range=>Math.Max(1,ActualWidth-12);
        public ColorField(Action<SwatchRgb> changed){
            this.changed=changed;Height=151;Cursor=Cursors.Cross;
            AutomationProperties.SetName(this,"Select saturation and brightness above, hue below. You can also enter RGB or hex values.");
            for(int i=0;i<=6;i++)rainbow.GradientStops.Add(new GradientStop(Rgb(SwatchRgb.FromHsv(i/6d,1,1)),i/6d));
            rainbow.StartPoint=new Point(0,.5);rainbow.EndPoint=new Point(1,.5);
        }
        internal void Set(SwatchRgb c){
            var hsv=c.Hsv();if(hsv.Saturation>0)hue=hsv.Hue;
            saturation=hsv.Saturation;value=hsv.Value;InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc){
            if(ActualWidth<16)return;
            var plane=new Rect(6,3,Range,AreaHeight);
            var hueColor=Rgb(SwatchRgb.FromHsv(hue,1,1));
            dc.DrawRoundedRectangle(new LinearGradientBrush(Colors.White,hueColor,0),null,plane,7,7);
            dc.DrawRoundedRectangle(shade,null,plane,7,7);
            dc.DrawRoundedRectangle(rainbow,null,new Rect(6,plane.Bottom+Gap,Range,Strip),7,7);
            void Handle(Point at,Color color){
                dc.DrawEllipse(new SolidColorBrush(color),new Pen(Brushes.Black,2.5),at,6,6);
                dc.DrawEllipse(null,new Pen(Brushes.White,1.6),at,5.5,5.5);
            }
            Handle(new(6+Range*saturation,3+AreaHeight*(1-value)),Rgb(SwatchRgb.FromHsv(hue,saturation,value)));
            Handle(new(6+Range*hue,plane.Bottom+Gap+Strip/2),hueColor);
        }
        void Drag(Point p){
            double x=Math.Clamp((p.X-6)/Range,0,1);
            if(draggingHue)hue=x;
            else{saturation=x;value=Math.Clamp(1-(p.Y-3)/AreaHeight,0,1);}
            changed(SwatchRgb.FromHsv(hue,saturation,value));InvalidateVisual();
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
            base.OnMouseLeftButtonDown(e);
            var p=e.GetPosition(this);draggingHue=p.Y>3+AreaHeight+Gap/2;
            CaptureMouse();Drag(p);e.Handled=true;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            if(IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed)Drag(e.GetPosition(this));
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
            base.OnMouseLeftButtonUp(e);
            if(IsMouseCaptured){Drag(e.GetPosition(this));ReleaseMouseCapture();e.Handled=true;}
        }
    }

    sealed class ColorPicker : StackPanel {
        readonly ColorField field;
        readonly TextBox hex=Planner.Edit("",7,"Color hex value");
        readonly TextBox[] channels=new[]{"Red","Green","Blue"}.Select(n=>Planner.Edit("",3,n+" component")).ToArray();
        readonly Action<SwatchRgb,bool> update;
        readonly Action error;
        bool syncing;
        internal bool Valid{get;private set;}=true;
        internal ColorPicker(Action<SwatchRgb,bool> update,Action error){
            this.update=update;this.error=error;
            field=this.Add(new ColorField(c=>{
                Set(c,false);this.update(c,true);
            }).Sp(-5,0,-5,8));
            var values=this.Add(new Grid());
            void AddComponent(string caption,TextBox box,int column){
                values.ColumnDefinitions.Add(new(){Width=new GridLength(column==0?1.6:1,GridUnitType.Star)});
                var group=values.Add(Col(Label(caption).Sp(2,0,0,5),box).Sp(column==0?0:9));
                Grid.SetColumn(group,column);
                box.TextChanged+=(s,e)=>Read(box);
            }
            AddComponent("Hex",hex,0);
            for(int i=0;i<3;i++)AddComponent(new[]{"Red","Green","Blue"}[i],channels[i],i+1);
        }
        void Read(TextBox changed){
            if(syncing)return;
            SwatchRgb result;
            if(changed==hex)Valid=SwatchRgb.Try(hex.Text,out result);
            else{
                byte[] rgb=new byte[3];Valid=true;
                for(int i=0;i<3;i++){
                    if(!byte.TryParse(channels[i].Text,NumberStyles.None,CultureInfo.InvariantCulture,out rgb[i]))Valid=false;
                }
                result=new(rgb[0],rgb[1],rgb[2]);
            }
            if(!Valid){error();return;}
            Set(result,true,changed);update(result,false);
        }
        internal void Set(SwatchRgb color,bool repaint=true,TextBox except=null){
            syncing=true;
            try{
                Valid=true;
                if(repaint)field.Set(color);
                if(except!=hex)hex.Text=color.Hex;
                var rgb=new[]{color.R,color.G,color.B};
                for(int i=0;i<3;i++)if(channels[i]!=except)channels[i].Text=rgb[i].ToString(CultureInfo.InvariantCulture);
            }finally{syncing=false;}
        }
    }
}
