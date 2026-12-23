using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
static class Checks {
    static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static void Snapshot(FrameworkElement root,string path) {
        root.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(root);Reports.Png(path,bmp);
    }
    public static async Task Run(Studio app,string[] args) {
        string dir=Path.GetFullPath(args[1]);Directory.CreateDirectory(dir);
        Assert(app.current.Palette.Length==5,"Sample clustering");
        Snapshot((FrameworkElement)app.W.Content,Path.Combine(dir,"window.png"));
        var charts=new ChartWindow(app,ChartKind.Model){WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,ShowActivated=false};
        charts.Show();
        Snapshot((FrameworkElement)charts.Content,Path.Combine(dir,"HSV.png"));
        Reports.Png(Path.Combine(dir,"HSV-report.png"),charts.Plot.Render());
        charts.Switch(ChartKind.Network);
        Snapshot((FrameworkElement)charts.Content,Path.Combine(dir,"net.png"));
        Reports.Png(Path.Combine(dir,"net-report.png"),charts.Plot.Render());
        Reports.ChartBook(Path.Combine(dir,"net.xlsx"),charts.Plot,5,app.current);
        CheckViews(charts,dir,"single");
        charts.Close();
        foreach(int n in new[]{1,16}){
            var palette=Enumerable.Range(0,n).Select(i=>new Swatch{Color=Color.FromRgb((byte)(130+7*i),(byte)(18+8*i),(byte)(66+i*5)),Share=n==1?1:i==0?.85:.01}).ToArray();
            var stress=new Charts{Data=palette};
            foreach(var kind in new[]{ChartKind.Pie,ChartKind.Bars,ChartKind.Mosaic}){
                stress.Kind=kind;
                var pic=stress.Render(true);
                Assert(pic.PixelWidth>1000&&pic.PixelHeight>1000,"Simple chart");
                if(kind==ChartKind.Pie){
                    Reports.Png(Path.Combine(dir,"test"+n+".png"),pic);
                    var preview=new System.Windows.Controls.Image{Source=pic,Width=572,Height=480,Stretch=Stretch.Uniform};
                    preview.Measure(new Size(572,480));preview.Arrange(new Rect(0,0,572,480));
                    Snapshot(preview,Path.Combine(dir,"check"+n+".png"));
                }
            }
        }
        bool opened=false;
        _ = app.W.Dispatcher.BeginInvoke(new Action(()=>{
            var dialog=app.W.OwnedWindows.Cast<Window>().FirstOrDefault();
            if(dialog==null)return;
            try{
                dialog.Left=-20000;
                Snapshot((FrameworkElement)dialog.Content,Path.Combine(dir,"preview.png"));
                opened=true;
            }finally{dialog.Close();}
        }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        app.U<Button>("Export").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(opened,"Export preview");
        var pixels=new int[]{unchecked((int)0xffff0000),unchecked((int)0xffff0000),unchecked((int)0xff0000ff),-1,0};
        var test=BitmapSource.Create(5,1,96,96,PixelFormats.Bgra32,null,pixels,20);test.Freeze();
        var data=Analysis.Compute(test,5,true,CancellationToken.None);
        Assert(data.Length==2&&data[0].Hex=="#FF0000"&&Math.Abs(data[0].Share-2.0/3)<1e-9,"White and transparency filter");
        Assert(data[0].Contacts[1]==1&&data[1].Contacts[0]==1&&data[0].Contacts[0]==0,"Spatial adjacency");
        var grid=BitmapSource.Create(3,2,96,96,PixelFormats.Bgra32,null,new[]{pixels[0],0,pixels[2],pixels[2],-1,pixels[0]},12);
        var filtered=Analysis.Compute(grid,3,true,CancellationToken.None);
        Assert(filtered.Length==2&&filtered[0].Contacts[1]==2,"Vertical edges, masked pixels and row boundaries");
        Assert(data[0].HSV[0]==0&&data[1].HSV[0]==240,"HSV coordinates");
        var pair=new[]{new Swatch{Color=Colors.Red,Share=.5},new Swatch{Color=Colors.Green,Share=.5}};
        var group=Analysis.Group(new[]{data,pair,pair},3,CancellationToken.None);
        Assert(group.Length==3&&Math.Abs(group[0].Share-5.0/9)<1e-9&&group[0].Contacts.SequenceEqual(new[]{0,2,1})&&group[1].Contacts[2]==0,"Weighted group and co-occurrence");
        var merged=Analysis.Group(new[]{data,pair,pair},1,CancellationToken.None);
        Assert(merged.Length==1&&merged[0].Contacts[0]==0&&merged[0].R==142,"Merged mean");
        var grouped=Analysis.Group(new[]{new[]{new Swatch{Color=Colors.Red,Share=.2},new Swatch{Color=Colors.Red,Share=.3},new Swatch{Color=Colors.Blue,Share=.5}},data},16,CancellationToken.None);
        Assert(grouped.Length==2&&grouped[0].Contacts[1]==2,"One vote per pair per image");
        Assert(Analysis.Compute(test,3,false,CancellationToken.None)[0].Share==.5,"Transparency");
        if(args.Length>=3){
            await app.Import(new[]{args[2],args[2]});
            Assert(app.items.Count==2,"Batch import");
            await app.SetBox(new Int32Rect(23,82,292,248));
            await app.Change(7);Assert(app.current.Palette.Length==7,"K");
            await app.Change(5);
            Assert(app.current.Palette.Length==5&&Math.Abs(app.current.Palette.Sum(s=>s.Share)-1)<1e-9,"Crop");
            Snapshot((FrameworkElement)app.W.Content,Path.Combine(dir,"crop.png"));
            await app.Batch(dir,true,true,s=>{},CancellationToken.None);
            var album=new ChartWindow(app,ChartKind.Network){WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,ShowActivated=false};
            album.Show();
            await album.Refresh(true);
            Assert(album.Plot.Images==2&&Math.Abs(album.Plot.Data.Sum(x=>x.Share)-1)<1e-8,"Group UI");
            Snapshot((FrameworkElement)album.Content,Path.Combine(dir,"album.png"));
            Reports.ChartBook(Path.Combine(dir,"album.xlsx"),album.Plot,16,app.current);
            album.Switch(ChartKind.Model);
            Snapshot((FrameworkElement)album.Content,Path.Combine(dir,"album-hsv.png"));
            CheckViews(album,dir,"group");
            await album.Refresh(false);
            Assert(album.Plot.Images==1&&album.Plot.Data.Length==5,"Return to one");
            album.Close();
        }else await app.Batch(dir,true,true,s=>{},CancellationToken.None);
        File.WriteAllText(Path.Combine(dir,"passed.txt"),"OK "+app.items.Count);
    }
    static void CheckViews(ChartWindow window,string dir,string prefix){
        var plot=window.Plot;
        foreach(var kind in new[]{ChartKind.Pie,ChartKind.Bars,ChartKind.Mosaic}){
            window.Switch(kind);
            Snapshot((FrameworkElement)window.Content,Path.Combine(dir,prefix+kind+".png"));
            Reports.Png(Path.Combine(dir,prefix+kind+"-report.png"),plot.Render());
            var simple=plot.Render(true);
            Reports.Png(Path.Combine(dir,prefix+kind+"-simple.png"),simple);
            if(kind==ChartKind.Pie)Assert(plot.Hit(new Point(311,220))==0,"Pie coordinates");
            if(kind==ChartKind.Mosaic){
                if(plot.Album) {
                    Assert(plot.Hit(new Point(82,530))==16,"Album hover");
                    Assert(plot.At(16)==plot.Sources[1].Palette[0],"Album source");
                }else {
                    var pixels=new int[simple.PixelWidth*simple.PixelHeight];
                    simple.CopyPixels(pixels,simple.PixelWidth*4,0);
                    var counts=pixels.GroupBy(c=>c&0xffffff).ToDictionary(g=>g.Key,g=>g.Count());
                    Assert(counts.Count==plot.Data.Length,"No extra colors in mosaic");
                    foreach(var swatch in plot.Data){
                        int rgb=swatch.R*65536+swatch.G*256+swatch.B;
                        Assert(Math.Abs(counts[rgb]/(double)pixels.Length-swatch.Share)<.002,"Rendered area");
                    }
                    var rects=Charts.Tiles(plot.Data,new Rect(0,0,1,1));
                    for(int i=0;i<rects.Length;i++){
                        Assert(Math.Abs(rects[i].Width*rects[i].Height-plot.Data[i].Share)<1e-10,"Mosaic area");
                        for(int j=0;j<i;j++){
                            var cross=Rect.Intersect(rects[i],rects[j]);
                            Assert(cross.IsEmpty||cross.Width*cross.Height<1e-10,"Mosaic overlap");
                        }
                    }
                }
            }
        }
    }
}
