using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Collections.Generic;
using static Meadow.UI;
namespace Meadow;

internal sealed class OfflineMap:FrameworkElement {
    internal Spot[] Points=[];
    internal Spot Selected;
    internal HashSet<string> Visited=new();
    internal List<Leg> PathLines=new();
    internal LapGuide Guide;
    // Keep separate hit targets for repeated locations (cave out and back,
    // shuttle returns). The underlying world position always stays unchanged.
    readonly List<(Point Point,int Index)> numbers=new();
    internal int PickedStep=-1;
    internal Action<string> HoverStep;
    internal void FocusStep(int index){
        if(index<0||index>=PathLines.Count)return;
        PickedStep=index;Center(PathLines[index].To,Math.Max(12,zoom));
    }
    internal int StepAt(Point p){
        int best=-1;double distance=13*13;
        foreach(var (point,index) in numbers){
            double d=(p-point).LengthSquared;
            if(d<=distance){best=index;distance=d;}
        }
        return best;
    }
    internal string World="palpagos";
    internal Action<Spot> PickSpot,AddPin;
    internal Action<string> Position;
    readonly Dictionary<string,BitmapImage> maps=new();
    readonly List<(Point point,Spot spot)> hits=new();
    double zoom=1,u=.5,v=.5;
    internal (double Zoom,double X,double Y) View99{
        get=>(zoom,u,v);
        set{(zoom,u,v)=value;InvalidateVisual();}
    }
    double side=>Math.Max(1,Math.Min(ActualHeight,ActualWidth)*zoom);
    double span=>World=="worldtree"?341797:1448800;
    double west=>World=="worldtree"?-818197:-724400;
    double north=>World=="worldtree"?689148.5:349400;
    Point start,last;
    bool drag;
    internal OfflineMap(){
        ClipToBounds=true;Cursor=Cursors.Hand;
        MouseWheel+=(s,e)=>{Zoom(e.Delta>0?1.45:1/1.45,e.GetPosition(this));e.Handled=true;};
        MouseLeftButtonDown+=(s,e)=>{start=last=e.GetPosition(this);drag=false;CaptureMouse();};
        MouseLeftButtonUp+=(s,e)=>{
            ReleaseMouseCapture();
            if(drag)return;
            var pt=e.GetPosition(this);
            PickedStep=StepAt(pt);
            if(PickedStep>=0&&PickedStep<PathLines.Count)PickSpot?.Invoke(PathLines[PickedStep].To);
            else if(Nearest(pt) is Spot p)PickSpot?.Invoke(p);
        };
        MouseRightButtonUp+=(s,e)=>{
            var p=AtMouse(e.GetPosition(this));
            if(p.X>=north-span&&p.X<=north&&p.Y>=west&&p.Y<=west+span)AddPin?.Invoke(p);
        };
        var hint=T("",13,Ink,false,true);hint.MaxWidth=335;
        var popup=new System.Windows.Controls.ToolTip{Content=hint,PlacementTarget=this,
            Background=B(Card),BorderBrush=B(Mint),Padding=new Thickness(12),IsHitTestVisible=false,
            Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,HorizontalOffset=15,VerticalOffset=16};
        int hovered=-1;
        void Hover(int i){
            if(i<0||i>=PathLines.Count||Guide==null||i>=Guide.Steps.Length){
                popup.IsOpen=false;hovered=-1;HoverStep?.Invoke("");return;
            }
            var step=Guide.Steps[i];
            if(hovered!=i||!popup.IsOpen){
                hint.Text=step.Hover;HoverStep?.Invoke(step.Number+". "+step.Action);hovered=i;
                popup.IsOpen=true;
            }
        }
        MouseLeave+=(s,e)=>Hover(-1);
        IsVisibleChanged+=(s,e)=>{if(!IsVisible)Hover(-1);};
        Unloaded+=(s,e)=>Hover(-1);
        MouseWheel+=(s,e)=>Hover(-1);
        MouseMove+=(s,e)=>{
            var p=e.GetPosition(this);
            if(IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed){
                if((p-start).Length>3)drag=true;
                if(drag){u=Math.Clamp(u-(p.X-last.X)/side,0,1);v=Math.Clamp(v-(p.Y-last.Y)/side,0,1);InvalidateVisual();}
                last=p;
            }
            var a=AtMouse(p);int number=IsMouseCaptured?-1:StepAt(p);
            Hover(number);
            var hit=number>=0&&number<PathLines.Count?PathLines[number].To:Nearest(p);
            Position?.Invoke($"{a.East:F1}, {a.North:F1}"+(hit==null?"":"    /    "+hit.Name));
        };
    }
    Spot Nearest(Point pt){
        double dist=180;Spot found=null;
        foreach(var h in hits){
            double d=(pt-h.point).LengthSquared;
            if(d<=dist){dist=d;found=h.spot;}
        }
        return found;
    }
    Spot AtMouse(Point p)=>new(){Id="pin-"+Guid.NewGuid().ToString("N"),Kind="My pins",World=World,
        Y=west+(u+(p.X-ActualWidth/2)/side)*span,X=north-(v+(p.Y-ActualHeight/2)/side)*span};
    Point Screen(Spot p)=>new(ActualWidth/2+side*((p.Y-west)/span-u),ActualHeight/2+side*((north-p.X)/span-v));
    internal void Center(Spot p=null,double scale=10){
        if(p!=null)World=p.World;
        u=p==null?.5:(p.Y-west)/span;v=p==null?.5:(north-p.X)/span;zoom=p==null?1:scale;InvalidateVisual();
    }
    internal void FitRoute(){
        var markers=Points.Where(p=>p.World==World).ToList();
        if(markers.Count==0)return;
        var x=markers.Min(p=>p.X);var y=markers.Min(p=>p.Y);
        var width=markers.Max(p=>p.Y)-y;var height=markers.Max(p=>p.X)-x;
        Center(new Spot{World=World,X=x+height/2,Y=y+width/2},Math.Clamp(.74*span/Math.Max(6000,Math.Max(width,height)),1,128));
    }
    internal void Zoom(double multiplier,Point? at=null){
        var pos=at??new Point(ActualWidth/2,ActualHeight/2);
        double old=side;zoom=Math.Clamp(zoom*multiplier,1,1024);
        u=Math.Clamp(u+(pos.X-ActualWidth/2)*(1/old-1/side),0,1);
        v=Math.Clamp(v+(pos.Y-ActualHeight/2)*(1/old-1/side),0,1);InvalidateVisual();
    }
    static string Color(Spot p)=>p.Kind switch{
        "Aura habitats"=>Gold,"Habitats"=>p.Aura?Gold:Lilac,"Base storage"=>Mint,"Bases"=>Gold,"My pins"=>Ink,"Bounty Targets"=>"Danger",
        "Observation"=>Gold,"Fast Travel"=>Blue,"Alpha Pals"=>"Rose","Chest"=>Gold,"Pal Effigy"=>"Water",_=>"Jade"};
    protected override void OnRender(DrawingContext dc){
        base.OnRender(dc);
        dc.DrawRectangle(B("Side"),null,new Rect(RenderSize));
        hits.Clear();numbers.Clear();
        if(ActualWidth<1||ActualHeight<1)return;
        if(!maps.TryGetValue(World,out var bitmap)){
            var path=Path.Combine(AppContext.BaseDirectory,World=="worldtree"?"wori.jpg":"pali.jpg");
            try{
                bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                bitmap.UriSource=new Uri(path);bitmap.EndInit();bitmap.Freeze();
            }catch(Exception){bitmap=null;Position?.Invoke("Meadow couldn’t find the map image. Extract the entire ZIP and try again.");}
            maps[World]=bitmap;
        }
        var r=new Rect(ActualWidth/2-side*u,ActualHeight/2-side*v,side,side);
        if(bitmap!=null)dc.DrawImage(bitmap,r);
        // At base scale a survey grid is more useful than terrain pixels.
        double five=500*side/span;
        if(five>21&&Points.Any(p=>p.Kind=="Bases")){
            var baseAt=Points.Where(p=>p.Kind=="Bases").MinBy(p=>(Screen(p)-new Point(ActualWidth/2,ActualHeight/2)).LengthSquared);
            var origin=Screen(baseAt);
            dc.PushOpacity(.78);dc.DrawRectangle(B(Side),null,new Rect(RenderSize));dc.Pop();
            var fine=new Pen(B("ControlEdge"),.8);
            for(double x=origin.X%five;x<ActualWidth;x+=five)dc.DrawLine(fine,new(x,0),new(x,ActualHeight));
            for(double y=origin.Y%five;y<ActualHeight;y+=five)dc.DrawLine(fine,new(0,y),new(ActualWidth,y));
            var label=new FormattedText("N ↑    /    5 m grid    /    gold = center",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,B(Ink),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(label,new Point(12,10));
        }
        var occupied=new HashSet<(int,int)>();
        var edge=new Pen(B(Side),1.2);
        void Mark(Spot p,bool selected=false){
            var pos=Screen(p);
            if(pos.X< -12||pos.Y< -12||pos.X>ActualWidth+12||pos.Y>ActualHeight+12)return;
            if(!selected&&Points.Length>350&&!occupied.Add(((int)(pos.X/9),(int)(pos.Y/9))))return;
            hits.Add((pos,p));var color=B(Visited.Contains(p.Id)?Dim:Color(p));
            if(p.Radius>0&&(selected||Points.Length<130)){
                var rad=p.Radius/span*side;
                dc.PushOpacity(.19);dc.DrawEllipse(color,null,pos,rad,rad);dc.Pop();
                dc.PushOpacity(.55);dc.DrawEllipse(null,new Pen(color,1),pos,rad,rad);dc.Pop();
            }
            var size=selected?6.5:Points.Length>350?3.2:4.6;
            dc.DrawEllipse(color,edge,pos,size,size);
            if(selected)dc.DrawEllipse(null,new Pen(B(Ink),2.1),pos,10,10);
        }
        foreach(var p in Points)Mark(p);
        if(Selected!=null&&Selected.World==World)Mark(Selected,true);
        var pathPen=new Pen(B(Mint),2.8);var warpPen=new Pen(B(Blue),2){DashStyle=DashStyles.Dash};
        foreach(var l in PathLines){
            if(l.From.World!=World)continue;
            var a=Screen(l.From);var b=Screen(l.To);
            if(l.Via==null)dc.DrawLine(pathPen,a,b);
            else{var m=Screen(l.Via);var n=Screen(l.Landing);dc.DrawLine(pathPen,a,m);dc.DrawLine(warpPen,m,n);dc.DrawLine(pathPen,n,b);}
        }
        if(PathLines.FirstOrDefault()?.From is Spot firstPoint&&firstPoint.World==World){
            var mark=Screen(firstPoint);
            dc.DrawEllipse(B("Fill"),new Pen(B(Mint),2),mark,11,11);
            var s=new FormattedText("S",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,B(OnFill),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(s,new Point(mark.X-s.Width/2,mark.Y-s.Height/2));
            if(PathLines.Any(l=>l.To.Id=="guide-V1-1")){
                var pos=Screen(RunCatalog.VisitorLookout);
                var gold=new Pen(B(Gold),2){DashStyle=DashStyles.Dot};
                dc.DrawLine(gold,Screen(PathLines.First(l=>l.To.Id=="guide-V1-1").To),pos);
                dc.DrawEllipse(B(Gold),null,pos,7,7);
            }
        }
        var busy=new List<Point>();
        if(PathLines.FirstOrDefault()?.From is Spot startSpot)busy.Add(Screen(startSpot));
        for(int i=0;i<PathLines.Count;i++){
            var l=PathLines[i];
            if(l.To.World!=World)continue;
            var site=Screen(l.To);
            if(site.X< -15||site.Y< -15||site.X>ActualWidth+15||site.Y>ActualHeight+15)continue;
            // Spread only the labels. Draw a leader back to the actual stop.
            var b=site;
            bool Free(Point p)=>p.X>=13&&p.Y>=13&&p.X<ActualWidth-13&&p.Y<ActualHeight-13&&!busy.Any(t=>(p-t).LengthSquared<26*26);
            if(!Free(b)){
                for(int j=0;j<48;j++){
                    double angle=j*Math.PI/4+(j/8%2)*Math.PI/8;
                    double distance=28*(1+j/8);
                    var test=site+new Vector(distance*Math.Cos(angle),distance*Math.Sin(angle));
                    if(Free(test)){b=test;break;}
                }
                dc.DrawLine(new Pen(B(Dim),1.2),site,b);
            }
            busy.Add(b);numbers.Add((b,i));
            bool done=Guide?.Checked.Contains(i+1)==true,next=Guide?.Next==i;
            var outline=next?Mint:done?Dim:Ink;
            dc.DrawEllipse(B(next?"Fill":Side),new Pen(B(outline),next?2.6:1.5),b,12,12);
            if(i==PickedStep&&Selected==l.To)dc.DrawEllipse(null,new Pen(B(Gold),1.6),b,15,15);
            var label=new FormattedText((i+1).ToString(),System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),i>=99?9:11,B(next?OnFill:outline),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(label,new Point(b.X-label.Width/2,b.Y-label.Height/2));
        }
    }
}
