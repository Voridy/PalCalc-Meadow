using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using static Meadow.UI;

namespace Meadow;

// Build the artwork once. WPF can replay transforms on the composition thread
// even when the dispatcher is busy publishing a large search result.
internal sealed class LoaderArt : Grid {
    readonly LoaderOptions options;
    readonly Canvas stage=new(){Width=360,Height=190,ClipToBounds=true};
    readonly List<(Animatable Target,DependencyProperty Property,DoubleAnimationBase Clip)> loops=[];
    readonly List<(Path Arc,Ellipse Pin)> rings=[];
    readonly List<Line> seams=[];
    readonly bool hatch;
    Image left,right;
    Window window;
    bool paused,playing;
    int phase=-1;
    double Speed=>options.Motion==LoaderMotion.Full?1:.64;
    internal LoaderArt(LoaderOptions options,ImageSource target,bool hatching=false){
        this.options=options;hatch=hatching;
        Height=options.Style==LoaderStyle.Tree?177:181;
        IsHitTestVisible=false;
        Children.Add(new Viewbox{Child=stage,Stretch=Stretch.Uniform});
        switch(options.Style){
            case LoaderStyle.Tree: Tree(target);break;
            case LoaderStyle.Orbital: Orbit(target);break;
            case LoaderStyle.Incubation: Incubate(target);break;
        }
        Loaded+=(s,e)=>{window=Window.GetWindow(this);if(window!=null)window.StateChanged+=Sync;Sync();};
        IsVisibleChanged+=(s,e)=>Sync();
        Unloaded+=(s,e)=>{if(window!=null)window.StateChanged-=Sync;window=null;Sync();};
    }
    void Sync(object sender=null,EventArgs e=null){
        bool next=IsLoaded&&IsVisible&&window!=null&&window.WindowState!=WindowState.Minimized&&!paused&&LoaderPanel.MotionAllowed(options);
        if(next==playing)return;
        playing=next;
        foreach(var (target,prop,clip) in loops)target.BeginAnimation(prop,next?clip:null);
    }
    void Loop(Animatable target,DependencyProperty prop,double from,double to,double seconds){
        loops.Add((target,prop,new DoubleAnimation(from,to,TimeSpan.FromSeconds(seconds/Speed)){RepeatBehavior=RepeatBehavior.Forever}));
    }
    T Put<T>(Canvas host,T item,double x,double y) where T:FrameworkElement{
        host.Children.Add(item);Canvas.SetLeft(item,x);Canvas.SetTop(item,y);return item;
    }
    Ellipse Dot(Canvas host,double x,double y,double r,string color,double opacity=1)=>
        Put(host,new Ellipse{Width=r*2,Height=r*2,Fill=B(color),Opacity=opacity},x-r,y-r);
    Image Portrait(ImageSource source,double x,double y,double radius,string color){
        Dot(stage,x,y,radius+2,color);Dot(stage,x,y,radius,Side);
        if(source==null)for(int j=-1;j<=1;j++)Dot(stage,x+j*8,y,2.4,Dim);
        var portrait=Img(source,2*radius);
        portrait.Clip=new EllipseGeometry(new Point(radius,radius),radius-1,radius-1);
        return Put(stage,portrait,x-radius,y-radius);
    }
    void Tree(ImageSource target){
        foreach(int d in new[]{-1,1}){
            var start=new Point(180+d*106,137);var end=new Point(180,62);
            var figure=new PathFigure{StartPoint=start};
            figure.Segments.Add(new BezierSegment(new Point(start.X,89),new Point(180,121),end,true));
            var path=new PathGeometry([figure]);path.Freeze();
            stage.Add(new Path{Data=path,Stroke=B("SelectedEdge"),StrokeThickness=3});
            var move=new TranslateTransform();
            var pulse=new Canvas{RenderTransform=move,CacheMode=new BitmapCache(),Width=20,Height=20};
            Dot(pulse,10,10,9,Mint,.21);Dot(pulse,10,10,3,Mint);
            Put(stage,pulse,-10,-10);
            foreach(bool horizontal in new[]{true,false}){
                var clip=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromSeconds(1.6/Speed),RepeatBehavior=RepeatBehavior.Forever};
                for(int i=0;i<=24;i++){
                    path.GetPointAtFractionLength(i/24d,out var p,out _);
                    clip.KeyFrames.Add(new LinearDoubleKeyFrame(horizontal?p.X:p.Y,KeyTime.FromPercent(i/24d)));
                }
                loops.Add((move,horizontal?TranslateTransform.XProperty:TranslateTransform.YProperty,clip));
            }
        }
        left=Portrait(null,74,151,28,"SelectedEdge");right=Portrait(null,286,151,28,"SelectedEdge");
        Dot(stage,180,46,42,Mint,.12);Portrait(target,180,46,34,Mint);
    }
    void Orbit(ImageSource target){
        for(int i=0;i<3;i++){
            double r=51+i*17;
            Put(stage,new Ellipse{Width=r*2,Height=r*2,Stroke=B(UI.Line)},180-r,95-r);
            var spin=new RotateTransform(i*121,94,94);
            var ring=Put(stage,new Canvas{Width=188,Height=188,RenderTransform=spin,CacheMode=new BitmapCache()},86,1);
            var fig=new PathFigure{StartPoint=new Point(94,94-r)};
            fig.Segments.Add(new ArcSegment(new Point(94+r,94),new Size(r,r),0,false,SweepDirection.Clockwise,true));
            var arc=ring.Add(new Path{Data=new PathGeometry([fig]),Stroke=B(Mint),StrokeThickness=2.6});
            rings.Add((arc,Dot(ring,94,94-r,4,Mint)));
            Loop(spin,RotateTransform.AngleProperty,i*121,i*121+(i==1?-360:360),6+i*1.1);
        }
        Dot(stage,180,95,44,Mint,.1);Portrait(target,180,95,36,Mint);
    }
    void Incubate(ImageSource target){
        Dot(stage,180,95,78,Mint,.06);
        var spin=new RotateTransform(0,90,90);
        var sparks=Put(stage,new Canvas{Width=180,Height=180,RenderTransform=spin,CacheMode=new BitmapCache()},90,5);
        for(int i=0;i<6;i++){
            double angle=i*Math.PI/3;
            Put(sparks,new Path{Data=Geometry.Parse("M 0,-7 Q 0,0 6,0 Q 0,0 0,7 Q 0,0 -6,0 Q 0,0 0,-7Z"),
                Fill=B(i%2==0?Mint:Gold)},90+80*Math.Cos(angle),90+80*Math.Sin(angle));
        }
        Loop(spin,RotateTransform.AngleProperty,0,360,19);
        if(hatch)Portrait(target,180,95,43,Mint);
        void Shell(int side){
            var transform=new TransformGroup();
            var rotation=new RotateTransform(0,55,121);
            transform.Children.Add(rotation);
            var shift=new TranslateTransform();
            transform.Children.Add(shift);
            var egg=Put(stage,new Canvas{Width=110,Height=134,RenderTransform=transform,CacheMode=new BitmapCache()},125,28);
            egg.Add(new Path{Data=Geometry.Parse("M55,4 C84,4 106,54 106,82 C106,113 84,129 55,129 C26,129 4,113 4,82 C4,54 26,4 55,4Z"),
                Fill=B("Selected"),Stroke=B(Mint),StrokeThickness=2.5});
            Dot(egg,36,43,11,Mint);Dot(egg,52,24,4,Mint);Dot(egg,85,88,13,Mint);Dot(egg,67,105,5,Mint);
            var edge=new Point[]{new(4,75),new(21,64),new(35,77),new(51,61),new(66,75),new(81,60),new(94,72),new(106,66)};
            for(int i=1;i<edge.Length;i++)seams.Add(egg.Add(new Line{X1=edge[i-1].X,Y1=edge[i-1].Y,X2=edge[i].X,Y2=edge[i].Y,
                Stroke=B(Gold),StrokeThickness=2.4,Opacity=hatch?1:0}));
            if(hatch){
                egg.Clip=Geometry.Parse("M4,75 L21,64 35,77 51,61 66,75 81,60 94,72 106,66 "+(side>0?"110,135 0,135Z":"110,0 0,0Z"));
                shift.Y=side*110;
                loops.Add((shift,TranslateTransform.YProperty,new DoubleAnimation(0,side*110,TimeSpan.FromSeconds(.55))
                    {EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}}));
            }else{
                double tilt=options.Motion==LoaderMotion.Full?7:3.5;
                var clip=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromSeconds(1.8/Speed),RepeatBehavior=RepeatBehavior.Forever};
                foreach(var (angle,time) in new[]{(0d,0d),(-tilt,.14),(tilt,.3),(-tilt*.47,.46),(0d,.61),(0d,1d)})
                    clip.KeyFrames.Add(new EasingDoubleKeyFrame(angle,KeyTime.FromPercent(time),new SineEase{EasingMode=EasingMode.EaseInOut}));
                loops.Add((rotation,RotateTransform.AngleProperty,clip));
            }
        }
        if(hatch){Shell(-1);Shell(1);}else Shell(0);
    }
    internal void Set(LoaderFrame next,ImageSource a=null,ImageSource b=null){
        if(paused!=next.Still){paused=next.Still;Sync();}
        if(paused)return;
        if(left!=null){left.Source=a;right.Source=b;}
        if(phase!=next.Ring){
            phase=next.Ring;
            for(int i=0;i<rings.Count;i++){
                var (arc,pin)=rings[i];
                arc.Stroke=pin.Fill=B(i==phase?Mint:i<phase?"Positive":"ControlEdge");
            }
        }
        int count=phase>=2?seams.Count:phase==1?1+(int)((next.Fraction??0)*5):0;
        for(int i=0;i<seams.Count;i++)seams[i].Opacity=i<count?1:0;
    }
}
