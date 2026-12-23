using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

enum ChartKind { Pie, Bars, Mosaic, Model, Network }
partial class Charts {
    public const int Width=1040,Height=650;
    public ChartKind Kind;
    public bool Network=>Kind==ChartKind.Network;
    public bool Model=>Kind==ChartKind.Model;
    public bool Album=>Kind==ChartKind.Mosaic && Images>1;
    public Item[] Sources;
    public Swatch[] Data;
    public int Images=1;
    public double Angle=-28,Tilt=22;
    public int Focus=-1;
    public string Title=>Kind switch {
        ChartKind.Pie=>"色彩占比饼图",ChartKind.Bars=>"色彩占比柱状图",
        ChartKind.Mosaic=>Album?"图库主色拼接图":"主色拼接图",
        ChartKind.Model=>"HSV 色彩模型",_=>"色彩占比网图"
    };
    public string Metric=>Images>1?"共现图片数":"相邻像素边数";
    public string Scope=>Images>1?$"图库二次聚类   /   {Images} 张图片":"当前图片";
    public bool Cropped,Ignore;
    DrawingContext dc;
    static readonly Brush dark=Ink("#163B33"), muted=Ink("#58736B"),line=Ink("#D9E2DC");
    static Brush Ink(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    static readonly Typeface text=new Typeface("Microsoft YaHei UI");
    static readonly Typeface mono=new Typeface("Consolas");
    static readonly Typeface bold=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.DemiBold,FontStretches.Normal);
    void Label(string value,double x,double y,double size,Brush color,Typeface face=null,double align=0) {
        var t=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face??text,size,color,1);
        dc.DrawText(t,new Point(x-align*t.Width,y-t.Height/2));
    }
    static Point Pt(double x,double y)=>new Point(x,y);
    void Line(Point a,Point b,Brush brush,double weight=1,bool dashed=false) {
        var pen=new Pen(brush,weight);
        if(dashed)pen.DashStyle=DashStyles.Dash;
        dc.DrawLine(pen,a,b);
    }
    readonly Dictionary<int,Point> markers=new Dictionary<int,Point>();
    readonly Dictionary<int,Rect> legend=new Dictionary<int,Rect>();
    double Radius(int i)=>Math.Max(4,Math.Sqrt(Data[i].Share/Data[0].Share)*(Network?31:23));
    public int Hit(Point p){
        foreach(var r in legend)if(r.Value.Contains(p))return r.Key;
        if(!Network&&!Model)return HitShare(p);
        return markers.Where(kv=>(kv.Value-p).Length<=Radius(kv.Key)+4)
                      .OrderBy(kv=>(kv.Value-p).Length).Select(kv=>kv.Key).DefaultIfEmpty(-1).First();
    }
    void Marker(int i,Point p){
        double r=Radius(i);
        markers[i]=p;
        if(Focus==i) dc.DrawEllipse(null,new Pen(dark,2),p,r+5,r+5);
        dc.DrawEllipse(Brushes.White,new Pen(Ink("#CCD6D2"),1),p,r+2,r+2);
        dc.DrawEllipse(new SolidColorBrush(Data[i].Color),new Pen(Ink("#29000000"),1),p,r,r);
    }
    void Key(){
        double x=615;
        Line(Pt(x,91),Pt(x,574),line);
        Label("色号",x+23,101,13,muted);
        Label("HEX",x+96,101,13,muted);
        if(Network) Label(Focus<0?"关联色数":$"与 {Focus+1:D2} 的{(Images>1?"共现":"邻接")}",x+256,101,13,muted,text,.5);
        else for(int j=0;j<3;j++)Label(Model?new[]{"H°","S%","V%"}[j]:"RGB"[j].ToString(),x+210+46*j,101,13,muted,text,.5);
        Label("占比",997,101,13,muted,text,1);
        Line(Pt(x+20,120),Pt(1002,120),line);
        double step=Math.Min(54,451.0/Data.Length);
        for(int i=0;i<Data.Length;i++) {
            double cy=125+(i+.5)*step;
            var s=Data[i];
            Rect row=new Rect(x+14,cy-step/2,382,step);
            legend[i]=row;
            if(Focus==i)dc.DrawRoundedRectangle(Ink("#E8F2ED"),null,row,5,5);
            Label((i+1).ToString("D2"),x+23,cy,15,muted,mono);
            dc.DrawRoundedRectangle(new SolidColorBrush(s.Color),new Pen(Ink("#20000000"),1),new Rect(x+51,cy-9,28,18),3,3);
            Label(s.Hex,x+96,cy,16,dark,mono);
            if(Network){
                string value=Focus<0?s.Contacts.Count(v=>v>0).ToString():i==Focus?"—":s.Contacts[Focus].ToString();
                Label(value,x+256,cy,16,dark,mono,.5);
            } else {
                var values=Model?s.HSV:new double[]{s.R,s.G,s.B};
                for(int j=0;j<3;j++)Label(Math.Round(values[j]).ToString(),x+210+46*j,cy,15,dark,mono,.5);
            }
            Label(Percent(s.Share),997,cy,16,dark,mono,1);
        }
    }
    void Graph(){
        int n=Data.Length;
        const double ring=168;
        Point Place(int i,double r){
            double a=2*Math.PI*i/n;
            return Pt(305+Math.Sin(a)*r,329-Math.Cos(a)*r);
        }
        if(n>1)dc.DrawEllipse(null,new Pen(line,1.2),Pt(305,329),ring,ring);
        int max=Data.Max(s=>s.Contacts.Max());
        for(int i=0;i<n;i++)for(int j=i+1;j<n;j++){
            int count=Data[i].Contacts[j];if(count==0)continue;
            double t=Math.Sqrt((double)count/max);
            bool dim=Focus>=0&&Focus!=i&&Focus!=j;
            var ink=new SolidColorBrush(Color.FromArgb((byte)(dim?18:55+116*t),47,98,84));
            Line(Place(i,ring),Place(j,ring),ink,dim?1:1+5*t);
        }
        for(int i=0;i<n;i++){
            var p=Place(i,n==1?0:ring);
            Marker(i,p);
            var q=Place(i,n==1?62:224);
            double anchor=q.X>330?0:q.X<280?1:.5;
            Label((i+1).ToString("D2"),q.X,q.Y-7,15,dark,mono,anchor);
            Label(Data[i].Share.ToString("0.0%"),q.X,q.Y+10,14,muted,mono,anchor);
        }
    }
    const double Rad=Math.PI/180;
    static Color Hue(int degrees){
        int h=(degrees%360+360)%360; byte v=(byte)(255*(h%60)/60),u=(byte)(255-v);
        switch(h/60){
            case 0:return Color.FromRgb(255,v,0);
            case 1:return Color.FromRgb(u,255,0);
            case 2:return Color.FromRgb(0,255,v);
            case 3:return Color.FromRgb(0,u,255);
            case 4:return Color.FromRgb(v,0,255);
            default:return Color.FromRgb(255,0,u);
        }
    }
    // A unit HSV disc at V=1. Project it using the same rotation as the swatches.
    static readonly Lazy<BitmapSource> disc=new Lazy<BitmapSource>(MakeDisc);
    static BitmapSource MakeDisc(){
        const int size=900;
        var pixels=new byte[size*size*4];
        var hues=Enumerable.Range(0,360).Select(Hue).ToArray();
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            double a=(x+.5)*2/size-1,b=1-(y+.5)*2/size;
            double s=Math.Sqrt(a*a+b*b);
            if(s>1)continue;
            Color c=hues[((int)Math.Round(Math.Atan2(b,a)/Rad)+360)%360];
            int i=(y*size+x)*4;
            pixels[i]=(byte)(255-(255-c.B)*s);
            pixels[i+1]=(byte)(255-(255-c.G)*s);
            pixels[i+2]=(byte)(255-(255-c.R)*s);
            pixels[i+3]=255;
        }
        var image=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,size*4);
        image.Freeze();return image;
    }
    void Cylinder(){
        const double cx=312,cy=337,r=207;
        double height=253*Math.Cos(Tilt*Rad),ry=r*Math.Sin(Tilt*Rad);
        Point P(double h,double s,double v) {
            double angle=(h+Angle)*Rad;
            return Pt(cx+r*s*Math.Cos(angle),cy-ry*s*Math.Sin(angle)+height*(.5-v));
        }
        double bottom=cy+height/2,top=cy-height/2;
        dc.DrawEllipse(Ink("#F3F6F4"),null,Pt(cx,bottom),r,ry);
        var grid=Ink("#C4D2CB");
        for(int j=0;j<=4;j++)dc.DrawEllipse(null,new Pen(grid,j==0?1.6:1),P(0,0,j/4.0),r,ry);
        for(int h=0;h<360;h+=30)Line(P(h,1,0),P(h,1,1),line,1);
        dc.PushTransform(new TranslateTransform(cx,top));
        dc.PushTransform(new ScaleTransform(1,ry/r));
        dc.PushTransform(new RotateTransform(-Angle));
        dc.PushOpacity(.52);
        dc.DrawImage(disc.Value,new Rect(-r,-r,2*r,2*r));
        dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        dc.DrawEllipse(null,new Pen(Brushes.White,1.1){DashStyle=DashStyles.Dash},Pt(cx,top),r/2,ry/2);
        for(int h=0;h<360;h+=2){
            var color=Hue(h);
            Line(P(h,1,1),P(h+2.4,1,1),new SolidColorBrush(color),6);
        }
        for(int h=0;h<360;h+=60){
            var p=P(h,1.12,1);
            Label(h+"°",p.X,p.Y+(p.Y<top?-6:6),15,dark,mono,.5);
            Line(P(h,0,1),P(h,1,1),Brushes.White,1);
        }
        Line(P(0,0,1),P(0,0,0),muted,1.2,true);
        Line(Pt(58,top),Pt(58,bottom),muted,1.2);
        Label("V",58,top-24,17,dark,bold,.5);
        for(int j=0;j<=4;j++){
            double y=bottom-height*j/4;
            Line(Pt(54,y),Pt(63,y),muted);
            Label((j*25).ToString(),48,y,14,muted,mono,1);
        }
        var spots=Data.Select(s=>s.HSV).ToArray();
        var order=Enumerable.Range(0,Data.Length).OrderByDescending(i=>Math.Sin((spots[i][0]+Angle)*Rad)*spots[i][1]).ToList();
        if(Focus>=0){order.Remove(Focus);order.Add(Focus);}
        foreach(int i in order){
            var a=spots[i];
            var p=P(a[0],a[1]/100,a[2]/100);
            var basePt=P(a[0],a[1]/100,0);
            Line(p,basePt,muted,1,true);
            dc.DrawEllipse(new SolidColorBrush(Data[i].Color),null,basePt,3,3);
            if(Focus==i)Line(P(0,0,a[2]/100),p,dark,2);
        }
        var tags=new List<Rect>();
        foreach(int i in order)Marker(i,P(spots[i][0],spots[i][1]/100,spots[i][2]/100));
        foreach(int i in order.AsEnumerable().Reverse()){
            Point start=markers[i];
            Point end=start;
            bool found=false;
            for(int step=0;step<12&&!found;step++)for(int j=0;j<12;j++){
                double t=(j*30-45)*Rad;
                var vec=new Vector(Math.Cos(t),Math.Sin(t));
                var p=start+vec*(Radius(i)+18+step*12);
                var box=new Rect(p.X-14,p.Y-11,28,22);
                if(p.X<85||p.X>577||p.Y<105||p.Y>568||tags.Any(b=>box.IntersectsWith(b))||
                    markers.Any(m=>(p-m.Value).Length<Radius(m.Key)+14))continue;
                end=p;tags.Add(box);found=true;break;
            }
            if(!found)continue;
            var d=end-start;d.Normalize();
            Line(start+d*(Radius(i)+2),end,muted);
            dc.DrawRoundedRectangle(Brushes.White,null,new Rect(end.X-11,end.Y-9,22,18),4,4);
            Label((i+1).ToString("D2"),end.X,end.Y,15,dark,mono,.5);
        }
    }
    public DrawingGroup Draw() {
        var group=new DrawingGroup();
        markers.Clear();legend.Clear();blocks.Clear();
        using(dc=group.Open()){
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,Width,Height));
            Label(Title,38,41,24,dark,bold);
            string detail=(Album?$"按导入顺序   /   {Images} 张图片":Scope)+(Cropped?"   ·   含选区":"")+(Ignore?"   ·   忽略近白色":"")+(Album?"":$"   ·   {Data.Length} 种主色");
            Label(detail,1000,42,15,muted,text,1);
            Line(Pt(38,73),Pt(1002,73),line);
            if(Network)Graph();else if(Model)Cylinder();else DrawShares();
            if(!Album)Key();
            Line(Pt(38,593),Pt(1002,593),line);
            string note=!Model&&!Network?ShareNote():Network?$"节点大小表示主色占比，连线越粗，{Metric}越多。"+(Images>1?"每张图片等权，每对颜色在一张图中最多计一次。":"只统计横向和纵向相邻的不同色像素。"):
                "H 色相对应圆周角度，S 饱和度对应半径，V 明度对应高度。圆点大小表示主色占比。";
            Label(note,38,619,14,muted);
        }
        return group;
    }
    public BitmapSource Render(bool simple=false){
        int focus=Focus;Focus=-1;
        var visual=new DrawingVisual();
        Rect area=simple?CropBounds():new Rect(0,0,Width,Height);
        try{using(var c=visual.RenderOpen()){
            c.PushTransform(new TranslateTransform(-area.X,-area.Y));
            c.DrawDrawing(Draw());
            c.Pop();
        }}finally{Focus=focus;}
        var result=new RenderTargetBitmap((int)area.Width*3,(int)area.Height*3,288,288,PixelFormats.Pbgra32);
        result.Render(visual);result.Freeze();return result;
    }
}
