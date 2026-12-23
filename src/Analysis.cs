using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class Swatch {
    public Color Color;
    public int[] Contacts;
    public double Share;
    public int R => Color.R;
    public int G => Color.G;
    public int B => Color.B;
    public string Hex => $"#{R:X2}{G:X2}{B:X2}";
    public double[] HSV {
        get {
            double hi=Math.Max(R,Math.Max(G,B)), d=hi-Math.Min(R,Math.Min(G,B));
            double h=d==0 ? 0 : 60*(hi==R ? (G-B)/d : hi==G ? 2+(B-R)/d : 4+(R-G)/d);
            return new[]{(h+360)%360,hi==0 ? 0 : 100*d/hi,hi*100/255};
        }
    }
    static double Linear(double c) => c<=.04045 ? c/12.92 : Math.Pow((c+.055)/1.055,2.4);
    static double F(double x) => x>.00885645 ? Math.Pow(x,1.0/3) : (903.2963*x+16)/116;
    public double[] Lab {
        get {
            double r=Linear(R/255.0),g=Linear(G/255.0),b=Linear(B/255.0);
            double x=F((.4124564*r+.3575761*g+.1804375*b)/.95047);
            double y=F(.2126729*r+.7151522*g+.072175*b);
            double z=F((.0193339*r+.119192*g+.9503041*b)/1.08883);
            return new[]{116*y-16,500*(x-y),200*(y-z)};
        }
    }
    public string Format(string mode) {
        if(mode=="HEX") return Hex;
        if(mode=="RGB") return $"{R}, {G}, {B}";
        var v=mode=="HSV"?HSV:Lab;
        return mode=="HSV" ? $"{v[0]:0.#}° {v[1]:0.#}% {v[2]:0.#}%" : $"{v[0]:0.0}, {v[1]:0.0}, {v[2]:0.0}";
    }
}

class Item {
    public string Name, File;
    public BitmapSource Thumb, Memory;
    public Int32Rect Box;
    public Swatch[] Palette;
    public int K;
    public bool Ignore;
    public BitmapSource Load() => Memory ?? Imaging.Read(File);
    public BitmapSource Area(BitmapSource src) {
        if(Box.IsEmpty) return src;
        var result=new CroppedBitmap(src,Box); result.Freeze(); return result;
    }
    public Swatch[] Compute(BitmapSource src,int k,bool ignore,CancellationToken token) {
        if(Palette!=null && K==k && Ignore==ignore) return Palette;
        return Analysis.Compute(Area(src),k,ignore,token);
    }
}

static class Imaging {
    public static BitmapSource Read(string path,int thumb=0) {
        using(var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
            int w=frame.PixelWidth,h=frame.PixelHeight;
            if((long)w*h>64000000) throw new Exception("请先将图片缩小到 6400 万像素以内。");
            int orientation=1;
            try {
                var meta=frame.Metadata as BitmapMetadata;
                if(meta!=null) orientation=Convert.ToInt32(meta.GetQuery("/app1/ifd/{ushort=274}")??meta.GetQuery("/ifd/{ushort=274}")??1);
            } catch {}
            stream.Position=0;
            var bmp=new BitmapImage();
            bmp.BeginInit(); bmp.StreamSource=stream; bmp.CacheOption=BitmapCacheOption.OnLoad;
            if(thumb>0 && Math.Max(w,h)>thumb) { if(w>h) bmp.DecodePixelWidth=thumb; else bmp.DecodePixelHeight=thumb; }
            if(orientation==3||orientation==4) bmp.Rotation=Rotation.Rotate180;
            if(orientation==5||orientation==6) bmp.Rotation=Rotation.Rotate90;
            if(orientation==7||orientation==8) bmp.Rotation=Rotation.Rotate270;
            bmp.EndInit(); bmp.Freeze();
            if(orientation==2||orientation==4||orientation==5||orientation==7) {
                var flipped=new TransformedBitmap(bmp,new ScaleTransform(-1,1)); flipped.Freeze(); return flipped;
            }
            return bmp;
        }
    }
}

static class Analysis {
    struct Point3 {
        public double R,G,B;
        public Point3(int c) {R=(c>>16)&255;G=(c>>8)&255;B=c&255;}
        public double Distance(Point3 p) {double x=R-p.R,y=G-p.G,z=B-p.B;return x*x+y*y+z*z;}
        public void Add(Point3 p,double weight=1) {R+=p.R*weight;G+=p.G*weight;B+=p.B*weight;}
        public void Divide(double n) {R/=n;G/=n;B/=n;}
        public Color Color => Color.FromRgb((byte)Math.Round(R),(byte)Math.Round(G),(byte)Math.Round(B));
    }
    static int Nearest(Point3 p,Point3[] centers,out double best) {
        best=double.MaxValue; int id=0;
        for(int j=0;j<centers.Length;j++) {
            double d=p.Distance(centers[j]);
            if(d<best){best=d; id=j;}
        }
        return id;
    }
    // Deterministic k-means++ initialisation, then Lloyd iterations.
    static Point3[] Fit(Point3[] sample,int k,Random random,CancellationToken token,out double error,double[] weights=null) {
        var chosen=new List<Point3>{sample[random.Next(sample.Length)]};
        double[] ds=Enumerable.Repeat(double.MaxValue,sample.Length).ToArray();
        while(chosen.Count<k) {
            double sum=0; Point3 last=chosen[chosen.Count-1];
            for(int i=0;i<sample.Length;i++) sum+=ds[i]=Math.Min(ds[i],last.Distance(sample[i])*(weights?[i]??1));
            if(sum<=1e-18) break;
            double t=random.NextDouble()*sum;
            int pick=ds.Length-1;
            for(int i=0;i<ds.Length;i++) if((t-=ds[i])<0){pick=i;break;}
            chosen.Add(sample[pick]);
        }
        Point3[] centers=chosen.ToArray();error=0;
        for(int it=0;it<35;it++) {
            token.ThrowIfCancellationRequested();
            var total=new Point3[centers.Length]; var counts=new double[centers.Length];
            error=0;
            for(int i=0;i<sample.Length;i++) {
                var p=sample[i]; double weight=weights?[i]??1;
                int id=Nearest(p,centers,out double d);total[id].Add(p,weight);counts[id]+=weight;error+=weight*d;
            }
            double change=0;
            for(int i=0;i<counts.Length;i++) if(counts[i]>0) {
                total[i].Divide(counts[i]);change+=centers[i].Distance(total[i]);centers[i]=total[i];
            }
            if(change<.01) break;
        }
        return centers;
    }
    public static Swatch[] Group(Swatch[][] albums,int k,CancellationToken token) {
        var rows=albums.SelectMany(a=>a).ToArray();
        var points=rows.Select(s=>new Point3((s.R<<16)|(s.G<<8)|s.B)).ToArray();
        var weights=rows.Select(s=>s.Share).ToArray();
        var random=new Random(42);
        Point3[] best=null; double min=double.MaxValue;
        for(int attempt=0;attempt<8;attempt++) {
            var fit=Fit(points,k,random,token,out double error,weights);
            if(error<min){min=error;best=fit;}
        }
        int m=best.Length,index=0;
        var sums=new Point3[m];var shares=new double[m];var links=new int[m,m];
        foreach(var album in albums) {
            var seen=new HashSet<int>();
            foreach(var swatch in album) {
                var point=points[index++];
                int id=Nearest(point,best,out _);
                sums[id].Add(point,swatch.Share);
                shares[id]+=swatch.Share;
                seen.Add(id);
            }
            foreach(int i in seen)foreach(int j in seen)if(i!=j)links[i,j]++;
        }
        var order=Enumerable.Range(0,m).Where(i=>shares[i]>0).OrderByDescending(i=>shares[i]).ToArray();
        return order.Select(i=>{
            sums[i].Divide(shares[i]);
            return new Swatch{Color=sums[i].Color,Share=shares[i]/albums.Length,
                Contacts=order.Select(j=>links[i,j]).ToArray()};
        }).ToArray();
    }
    static bool Skip(int c,bool white) => (c>>24)==0 || (white && (c&255)>=240 && ((c>>8)&255)>=240 && ((c>>16)&255)>=240);
    public static Swatch[] Compute(BitmapSource src,int k,bool white,CancellationToken token) {
        if(src.Format!=PixelFormats.Bgra32) src=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
        int w=src.PixelWidth,h=src.PixelHeight;
        var pixels=new int[checked(w*h)];
        src.CopyPixels(pixels,w*4,0);
        var sample=new Point3[Math.Min(60000,pixels.Length)];
        var rand=new Random(42);
        int n=0;
        for(int i=0;i<pixels.Length;i++) {
            if((i&65535)==0) token.ThrowIfCancellationRequested();
            int c=pixels[i]; if(Skip(c,white)) continue;
            int j=n<sample.Length?n:rand.Next(n+1);
            if(j<sample.Length) sample[j]=new Point3(c);
            n++;
        }
        if(n==0) throw new Exception(white?"没有可分析的像素，请取消「忽略近白色」或重新框选。":"所选区域全透明，请重新选择。");
        if(n<sample.Length) Array.Resize(ref sample,n);
        Point3[] best=null;double min=double.MaxValue;
        for(int i=0;i<3;i++) {
            var fit=Fit(sample,k,rand,token,out double error);
            if(error<min){min=error;best=fit;}
        }
        // Recount all included pixels and refine the representative RGB means.
        var counts=new int[best.Length];var sums=new Point3[best.Length];
        var links=new int[best.Length,best.Length];
        var previous=new int[w];
        int left=0;
        for(int i=0;i<pixels.Length;i++) {
            if((i&65535)==0) token.ThrowIfCancellationRequested();
            int x=i%w;
            if(x==0)left=0;
            int c=pixels[i];if(Skip(c,white)){left=previous[x]=0;continue;}
            Point3 p=new Point3(c); int id=Nearest(p,best,out _);
            counts[id]++;sums[id].Add(p);
            // One-based labels reserve zero for excluded pixels. Count each boundary once.
            if(left!=0 && left!=id+1) links[id,left-1]++;
            if(previous[x]!=0 && previous[x]!=id+1) links[id,previous[x]-1]++;
            left=previous[x]=id+1;
        }
        var order=Enumerable.Range(0,counts.Length).Where(i=>counts[i]>0).OrderByDescending(i=>counts[i]).ToArray();
        return order.Select(i=>{
            sums[i].Divide(counts[i]);
            return new Swatch{Color=sums[i].Color,Share=counts[i]/(double)n,
                Contacts=order.Select(j=>links[i,j]+links[j,i]).ToArray()};
        }).ToArray();
    }
}
