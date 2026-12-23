using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

partial class Charts {
    const double centerX=310,centerY=332,pieRadius=208;
    static readonly Rect singleBox=new Rect(79,101,462,462);
    static readonly Rect albumBox=new Rect(81,101,919,462);
    readonly List<Rect> blocks=new List<Rect>();
    public int SourceRow(int index)=>Album?index/16:0;
    public Swatch At(int index)=>Album?Sources[SourceRow(index)].Palette[index%16]:Data[index];
    Rect CropBounds(){
        if(Kind==ChartKind.Mosaic)return Album?albumBox:singleBox;
        if(Kind==ChartKind.Pie)return Data.Any(s=>s.Share<.052)?new Rect(24,92,572,480):new Rect(78,100,464,464);
        return new Rect(31,87,565,498);
    }
    string ShareNote(){
        if(Album)return "每行对应一张图片，色块从左到右按占比降序排列，宽度表示该颜色在本图中的占比。";
        string metric=Kind==ChartKind.Pie?"扇区面积":Kind==ChartKind.Bars?"柱长":"色块面积";
        return metric+"表示主色占比。"+(Images>1?"每张图片权重相同，按图库二次聚类结果汇总。":"按分析范围内的有效像素统计。");
    }
    int HitShare(Point p){
        if(Kind==ChartKind.Pie){
            var v=p-Pt(centerX,centerY);
            if(v.Length>pieRadius)return -1;
            double f=(Math.Atan2(v.X,-v.Y)/(2*Math.PI)+1)%1;
            for(int i=0;i<Data.Length;i++)if((f-=Data[i].Share)<0)return i;
            return Data.Length-1;
        }
        if(Album){
            if(!albumBox.Contains(p))return -1;
            int row=Math.Min(Images-1,(int)((p.Y-albumBox.Y)*Images/albumBox.Height));
            double f=(p.X-albumBox.X)/albumBox.Width;
            var colors=Sources[row].Palette;
            for(int j=0;j<colors.Length;j++)if((f-=colors[j].Share)<0)return 16*row+j;
            return 16*row+colors.Length-1;
        }
        return blocks.FindIndex(b=>b.Contains(p));
    }
    void DrawShares(){
        if(Kind==ChartKind.Pie)Pie();
        else if(Kind==ChartKind.Bars)Bars();
        else Mosaic();
    }
    static Brush Contrast(Swatch s){
        double l=.2126*s.Color.ScR+.7152*s.Color.ScG+.0722*s.Color.ScB;
        return l>.21?Brushes.Black:Brushes.White;
    }
    static string Percent(double f)=>f<.0005?"<0.1%":f.ToString("0.0%");
    void Pie(){
        var center=Pt(centerX,centerY);
        Point Polar(double f,double r)=>Pt(centerX+r*Math.Sin(f*Math.PI*2),centerY-r*Math.Cos(f*Math.PI*2));
        double start=0;
        var small=new List<(int id,Point edge)>();
        for(int i=0;i<Data.Length;i++){
            var s=Data[i];
            double end=i==Data.Length-1?1:start+s.Share;
            Geometry segment;
            if(Data.Length==1)segment=new EllipseGeometry(center,pieRadius,pieRadius);
            else {
                var slice=new StreamGeometry();
                using(var path=slice.Open()){
                    path.BeginFigure(center,true,true);
                    path.LineTo(Polar(start,pieRadius),true,false);
                    path.ArcTo(Polar(end,pieRadius),new Size(pieRadius,pieRadius),0,s.Share>.5,SweepDirection.Clockwise,true,false);
                }
                segment=slice;
            }
            dc.DrawGeometry(new SolidColorBrush(s.Color),null,segment);
            if(Focus==i)dc.DrawGeometry(null,new Pen(Contrast(s),2.5),segment);
            var p=Data.Length==1?center:Polar((start+end)/2,pieRadius*(s.Share<.12?.79:.65));
            if(s.Share>=.052)Label(Percent(s.Share),p.X,p.Y,s.Share<.085?15:18,Contrast(s),mono,.5);
            else small.Add((i,Polar((start+end)/2,pieRadius)));
            start=end;
        }
        dc.DrawEllipse(null,new Pen(Ink("#28000000"),1),center,pieRadius,pieRadius);
        // Reserve a separate label lane on each side for narrow slices.
        foreach(int sign in new[]{-1,1}){
            var lane=small.Where(v=>(v.edge.X<centerX?-1:1)==sign).OrderBy(v=>v.edge.Y).ToArray();
            var ys=new double[lane.Length];
            double next=centerY-218;
            for(int i=0;i<lane.Length;i++){
                ys[i]=Math.Max(next,lane[i].edge.Y);
                next=ys[i]+21;
            }
            next=centerY+218;
            for(int i=lane.Length-1;i>=0;i--){
                ys[i]=Math.Min(next,ys[i]);
                next=ys[i]-21;
            }
            bool dense=lane.Where((v,i)=>Math.Abs(ys[i]-v.edge.Y)>30).Any();
            for(int i=0;i<lane.Length;i++){
                var item=lane[i];double y=ys[i];
                double x=centerX+sign*225;
                if(dense){
                    var key=new Rect(x-(sign>0?12:0),y-6,12,12);
                    dc.DrawRectangle(new SolidColorBrush(Data[item.id].Color),new Pen(line,.6),key);
                }else{
                    var elbow=Pt(centerX+sign*192,item.edge.Y);
                    if(Math.Abs(item.edge.X-centerX)>192)elbow=item.edge;
                    Line(item.edge,elbow,muted);
                    Line(elbow,Pt(x,y),muted);
                }
                Label(Percent(Data[item.id].Share),x+sign*5,y,14,dark,mono,sign<0?1:0);
            }
        }
    }
    void Bars(){
        const double x=77,w=430;
        double span=Math.Min(430,Data.Length*85),top=325-span/2,step=span/Data.Length;
        double cap=Math.Min(1,Math.Ceiling(Data[0].Share*10-1e-9)/10);
        for(int j=0;j<=5;j++){
            double tick=x+w*j/5;
            Line(Pt(tick,top),Pt(tick,top+span),j==0?muted:line,1,j!=0);
            Label((cap*j/5).ToString("0%"),tick,top+span+20,14,muted,mono,.5);
        }
        for(int i=0;i<Data.Length;i++){
            var s=Data[i];double cy=top+step*(i+.5),height=Math.Min(54,step*.72);
            double width=w*s.Share/cap;
            var box=new Rect(x,cy-height/2,width,height);
            blocks.Add(box);
            dc.DrawRectangle(new SolidColorBrush(s.Color),new Pen(Focus==i?dark:Ink("#28000000"),Focus==i?2:.65),box);
            Label((i+1).ToString("D2"),x-14,cy,15,muted,mono,1);
            Label(Percent(s.Share),x+width+10,cy,16,dark,mono);
        }
    }
    // Peel strips from the longer side, using the remaining area as the denominator.
    internal static Rect[] Tiles(Swatch[] colors,Rect space){
        var result=new Rect[colors.Length];
        double left=colors.Sum(s=>s.Share);
        for(int i=0;i<colors.Length;i++){
            double f=i==colors.Length-1?1:Math.Min(1,colors[i].Share/left);
            if(space.Width>space.Height){
                double w=space.Width*f;
                result[i]=new Rect(space.X,space.Y,w,space.Height);
                space=new Rect(space.X+w,space.Y,space.Width-w,space.Height);
            }else{
                double h=space.Height*f;
                result[i]=new Rect(space.X,space.Y,space.Width,h);
                space=new Rect(space.X,space.Y+h,space.Width,space.Height-h);
            }
            left-=colors[i].Share;
        }
        return result;
    }
    void Mosaic(){
        var layer=new DrawingGroup();
        RenderOptions.SetEdgeMode(layer,EdgeMode.Aliased);
        Rect selected=Rect.Empty;
        using(var brush=layer.Open()){
            if(Album){
                double h=albumBox.Height/Images;
                int every=Math.Max(1,(int)Math.Ceiling(19/h));
                for(int i=0;i<Images;i++){
                    double y=albumBox.Top+i*h;
                    if(i%every==0)Label((i+1).ToString("D2"),albumBox.Left-11,y+h/2,14,muted,mono,1);
                    double x=albumBox.Left;
                    var palette=Sources[i].Palette;
                    for(int j=0;j<palette.Length;j++){
                        double right=j==palette.Length-1?albumBox.Right:x+palette[j].Share*albumBox.Width;
                        var box=new Rect(x,y,Math.Max(0,right-x),h);
                        brush.DrawRectangle(new SolidColorBrush(palette[j].Color),null,box);
                        if(Focus==16*i+j)selected=box;
                        x=right;
                    }
                }
            }else{
                blocks.AddRange(Tiles(Data,singleBox));
                for(int i=0;i<blocks.Count;i++){
                    brush.DrawRectangle(new SolidColorBrush(Data[i].Color),null,blocks[i]);
                    if(Focus==i)selected=blocks[i];
                }
            }
        }
        dc.DrawDrawing(layer);
        var frame=Album?albumBox:singleBox;
        frame.Inflate(.5,.5);
        dc.DrawRectangle(null,new Pen(Ink("#18000000"),1),frame);
        if(!selected.IsEmpty)dc.DrawRectangle(null,new Pen(Contrast(At(Focus)),2),selected);
    }
}
