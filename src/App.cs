using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
[assembly: AssemblyTitle("纹色")]
[assembly: AssemblyProduct("纹色 · 纹样取色")]
[assembly: AssemblyVersion("1.2.0.0")]
class Studio {
    public Window W;
    public List<Item> items=new List<Item>();
    public Item current;
    public BitmapSource image;
    public int k=5;
    bool white,cropping,busy,loading;
    Point? anchor;
    string mode="RGB";
    CancellationTokenSource job;
    int pasted;
    const string welcome="支持拖放多张图片或 Ctrl+V 粘贴   ·   Ctrl+S 导出";
    public T U<T>(string name) where T:class => (T)W.FindName(name);
    Button B(string name)=>U<Button>(name);
    TextBlock T(string name)=>U<TextBlock>(name);
    Grid Stage=>U<Grid>("Stage");
    StackPanel Panel(string name)=>U<StackPanel>(name);
    void Status(string text) {T("Info").Text=text; T("Info").ToolTip=text;}
    static Brush Ink(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    static Stream Asset(string name)=>typeof(Studio).Assembly.GetManifestResourceStream(name);
    public static BitmapSource Picture(string name) {
        using(var s=Asset(name)){
            var b=new BitmapImage();b.BeginInit();b.StreamSource=s;b.CacheOption=BitmapCacheOption.OnLoad;b.EndInit();b.Freeze();return b;
        }
    }
    public Studio() {
        using(var s=Asset("Main.xaml")) W=(Window)XamlReader.Load(s);
        W.Title="纹色 1.2  ·  纹样取色";
        var screen=SystemParameters.WorkArea;
        W.Height=Math.Min(W.Height,screen.Height-14);W.Width=Math.Min(W.Width,screen.Width-14);
        if(screen.Height<620||screen.Width<920) {W.MinHeight=420;W.MinWidth=680;W.WindowState=WindowState.Maximized;}
        U<Image>("Logo").Source=Picture("mark.png");
        foreach(string name in new[]{"Open","Pick","Add"}) B(name).Click+=async (s,e)=>await Open();
        B("Remove").Click+=async(s,e)=>await Remove();
        B("Less").Click+=async(s,e)=>await Change(k-1);
        B("More").Click+=async(s,e)=>await Change(k+1);
        B("Reset").Click+=async(s,e)=>await SetBox(Int32Rect.Empty);
        B("Crop").Click+=(s,e)=>Crop(!cropping);
        B("CopyAll").Click+=(s,e)=>Copy(string.Join(Environment.NewLine,current.Palette.Select(c=>c.Format(mode))));
        B("Export").Click+=(s,e)=>Export();
        foreach(ChartKind kind in Enum.GetValues(typeof(ChartKind)))
            B(kind.ToString()).Click+=(s,e)=>new ChartWindow(this,kind).ShowDialog();
        U<CheckBox>("Ignore").Click+=async(s,e)=>{white=U<CheckBox>("Ignore").IsChecked==true;await Calculate();};
        W.PreviewKeyDown+=async(s,e)=>{
            if(busy)return;
            if(e.Key==Key.Escape){Crop(false);Status(welcome);return;}
            if(Keyboard.Modifiers!=ModifierKeys.Control)return;
            if(e.Key==Key.O)await Open();
            if(e.Key==Key.V)await Paste();
            if(e.Key==Key.S && B("Export").IsEnabled)Export();
        };
        W.PreviewDragOver+=(s,e)=>{e.Effects=!busy&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
        W.Drop+=async(s,e)=>{if(!busy&&e.Data.GetData(DataFormats.FileDrop) is string[] paths)await Import(paths);};
        Stage.MouseLeftButtonDown+=(s,e)=>{
            if(!cropping||image==null)return;
            var p=e.GetPosition(Stage);if(!Fit().Contains(p))return;
            Stage.CaptureMouse();anchor=p;Draw(new Rect(p,p));
        };
        Stage.MouseMove+=(s,e)=>{if(anchor.HasValue)Draw(new Rect(anchor.Value,Bound(e.GetPosition(Stage))));};
        Stage.MouseLeftButtonUp+=async(s,e)=>{
            if(!anchor.HasValue)return;
            Rect r=new Rect(anchor.Value,Bound(e.GetPosition(Stage))),f=Fit();
            anchor=null;Stage.ReleaseMouseCapture();
            if(r.Width<3||r.Height<3){DrawBox();return;}
            int x=(int)((r.X-f.X)*image.PixelWidth/f.Width),y=(int)((r.Y-f.Y)*image.PixelHeight/f.Height);
            int right=Math.Min(image.PixelWidth,(int)Math.Ceiling((r.Right-f.X)*image.PixelWidth/f.Width));
            int bottom=Math.Min(image.PixelHeight,(int)Math.Ceiling((r.Bottom-f.Y)*image.PixelHeight/f.Height));
            await SetBox(new Int32Rect(x,y,right-x,bottom-y));
        };
        Stage.LostMouseCapture+=(s,e)=>{anchor=null;DrawBox();};
        Stage.SizeChanged+=(s,e)=>DrawBox();
        W.Closed+=(s,e)=>job?.Cancel();
        U<Grid>("Band").SizeChanged+=(s,e)=>U<Grid>("Band").Clip=new RectangleGeometry(new Rect(0,0,e.NewSize.Width,58),8,8);
        foreach(string key in new[]{"RGB","HEX","HSV","Lab"}){
            var b=new Button{Content=key,Style=(Style)W.Resources["Flat"],FontFamily=new FontFamily("Segoe UI Semibold")};
            b.Click+=(s,e)=>{mode=key;Display();};Panel("Modes").Children.Add(b);
        }
    }
    public async Task Sample() {
        var pic=Picture("sample.png");var demo=new Item{Name="示例 · 菱花织纹",Thumb=pic,Memory=pic};
        items.Add(demo);await Select(demo);
    }
    async Task Open() {
        if(busy)return;
        var d=new OpenFileDialog{Title="添加图片",Multiselect=true,Filter="图片|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*"};
        if(d.ShowDialog(W)==true)await Import(d.FileNames);
    }
    async Task Paste() {
        try {
            if(Clipboard.ContainsFileDropList()){await Import(Clipboard.GetFileDropList().Cast<string>().ToArray());return;}
            if(!Clipboard.ContainsImage()){Status("剪贴板里没有图片。");return;}
            BitmapSource pic=Clipboard.GetImage();
            if(pic.Format==PixelFormats.Bgra32) pic=new FormatConvertedBitmap(pic,PixelFormats.Bgr32,null,0);
            pic.Freeze();
            var it=new Item{Name="粘贴图片 "+(++pasted),Memory=pic,Thumb=pic};
            ClearDemo();items.Add(it);await Select(it);
        }catch(Exception e){Status("粘贴失败："+e.Message);}
    }
    void ClearDemo(){if(items.Count==1&&items[0].Name=="示例 · 菱花织纹"&&items[0].Memory!=null) items.Clear();}
    public async Task Import(string[] files) {
        if(busy||files.Length==0)return;
        busy=true;W.IsEnabled=false;job?.Cancel();
        var added=new List<Item>();string failure=null;
        try {
            Status("正在读取图片…");
            await Task.Run(()=>{
                foreach(var path in files)try {
                    added.Add(new Item{Name=Path.GetFileName(path),File=path,Thumb=Imaging.Read(path,144)});
                }catch(Exception ex){failure=Path.GetFileName(path)+"："+ex.Message;}
            });
        }finally{busy=false;W.IsEnabled=true;}
        if(added.Count>0){ClearDemo();items.AddRange(added);await Select(added[0]);}
        else await Select(current);
        if(failure!=null)MessageBox.Show(W,$"跳过了 {files.Length-added.Count} 个无法读取的文件。\n{failure}","导入图片");
    }
    async Task Remove() {
        if(current==null)return;
        int index=items.IndexOf(current);items.Remove(current);
        await Select(items.Count>0?items[Math.Min(index,items.Count-1)]:null);
    }
    public async Task Select(Item it) {
        job?.Cancel();job=new CancellationTokenSource();var token=job.Token;
        current=it;image=null;loading=it!=null;Crop(false);
        U<Image>("Photo").Source=null;
        U<StackPanel>("Empty").Visibility=it==null?Visibility.Visible:Visibility.Collapsed;
        B("Remove").IsEnabled=it!=null;
        T("FileName").Text=it?.Name??"尚未添加图片";T("FileName").ToolTip=it?.File;
        T("Size").Text="";Thumbs();Display();
        if(it==null){Status(welcome);return;}
        Status("正在打开图片…");
        try{
            var src=await Task.Run(()=>it.Load(),token);
            if(token.IsCancellationRequested)return;
            image=src;U<Image>("Photo").Source=src;DrawBox();
            await Calculate();
        }catch(OperationCanceledException){}catch(Exception ex){if(!token.IsCancellationRequested){loading=false;Display();Status("无法读取图片："+ex.Message);}}
    }
    void Thumbs() {
        var panel=Panel("Thumbs");panel.Children.Clear();
        foreach(var it in items){
            var pic=new Image{Source=it.Thumb,Stretch=Stretch.UniformToFill,Width=48,Height=48,Clip=new RectangleGeometry(new Rect(0,0,48,48),4,4)};
            RenderOptions.SetBitmapScalingMode(pic,BitmapScalingMode.HighQuality);
            var btn=new Button{Content=pic,ToolTip=it.Name,Padding=new Thickness(3),Margin=new Thickness(0,0,8,0),
                BorderBrush=Ink(it==current?"#12634F":"#DDE2DD"),Background=Ink(it==current?"#D6EDE2":"#FFFFFF")};
            btn.Click+=async(s,e)=>await Select(it);panel.Children.Add(btn);
            if(it==current) W.Dispatcher.BeginInvoke(new Action(()=>btn.BringIntoView()),DispatcherPriority.Loaded);
        }
    }
    public async Task Change(int n){k=Math.Max(1,Math.Min(16,n));await Calculate();}
    public async Task Calculate() {
        if(image==null){Display();return;}
        job?.Cancel();job=new CancellationTokenSource();var token=job.Token;
        var it=current;var src=image;int count=k;bool ignore=white;
        loading=true;Display();Status("正在分析颜色…");
        try {
            var result=await Task.Run(()=>it.Compute(src,count,ignore,token),token);
            if(token.IsCancellationRequested)return;
            it.Palette=result;it.K=count;it.Ignore=ignore;
            Status(result.Length<k?$"图片中识别到 {result.Length} 种主色。":welcome);
        }catch(OperationCanceledException){return;}
        catch(Exception ex){if(!token.IsCancellationRequested){it.Palette=null;Status(ex.Message);}}
        if(!token.IsCancellationRequested){loading=false;Display();}
    }
    void Copy(string text){try{Clipboard.SetText(text);Status("已复制  ·  "+text.Replace(Environment.NewLine,"   "));}catch{Status("剪贴板正忙，请重试。");}}
    void Display() {
        T("Count").Text=k.ToString();B("Less").IsEnabled=k>1;B("More").IsEnabled=k<16;
        B("Crop").IsEnabled=image!=null;
        T("ValueTitle").Text=mode=="Lab"?"Lab 色值  ·  D65":mode+" 色值";
        foreach(Button b in Panel("Modes").Children){
            bool active=(string)b.Content==mode;
            b.Background=Ink(active?"#DDEFE7":"#FFFFFF");b.Foreground=Ink(active?"#105742":"#65746F");
        }
        var band=U<Grid>("Band");band.Children.Clear();band.ColumnDefinitions.Clear();
        var list=Panel("Rows");list.Children.Clear();
        var data=loading||image==null?null:current.Palette;
        foreach(ChartKind kind in Enum.GetValues(typeof(ChartKind)))B(kind.ToString()).IsEnabled=data!=null;
        B("Export").IsEnabled=B("CopyAll").IsEnabled=data!=null;
        T("Hint").Text=loading?"正在分析…":data==null?"等待有效图片":"点击任意一行复制色值";
        if(data==null)return;
        int i=0;
        foreach(var s in data){
            var brush=new SolidColorBrush(s.Color);
            band.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(s.Share,GridUnitType.Star)});
            var tile=new Border{Background=brush,ToolTip=s.Hex+"   "+s.Share.ToString("0.0%"),Cursor=Cursors.Hand};
            tile.MouseLeftButtonUp+=(sender,e)=>Copy(s.Hex);
            Grid.SetColumn(tile,i++);band.Children.Add(tile);
            var row=new DockPanel();
            var pct=new TextBlock{Text=s.Share.ToString("0.0%"),Width=64,TextAlignment=TextAlignment.Right,FontSize=16,FontFamily=new FontFamily("Segoe UI Semibold"),VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(pct,Dock.Right);row.Children.Add(pct);
            row.Children.Add(new Border{Background=brush,CornerRadius=new CornerRadius(6),Width=49,Height=37,Margin=new Thickness(0,0,19,0),BorderThickness=new Thickness(1),BorderBrush=Ink("#18000000")});
            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            labels.Children.Add(new TextBlock{Text=s.Format(mode),FontFamily=new FontFamily("Consolas"),FontSize=16});
            labels.Children.Add(new TextBlock{Text=mode=="HEX"?s.Format("RGB"):s.Hex,Style=(Style)W.Resources["Note"],FontFamily=new FontFamily("Consolas"),Margin=new Thickness(0,3,0,0)});
            row.Children.Add(labels);
            var button=new Button{Content=row,Height=63,Padding=new Thickness(7,0,7,0),HorizontalContentAlignment=HorizontalAlignment.Stretch,BorderBrush=Brushes.Transparent,ToolTip="复制 "+s.Format(mode)};
            button.Click+=(sender,e)=>Copy(s.Format(mode));list.Children.Add(button);
        }
        band.Clip=new RectangleGeometry(new Rect(0,0,Math.Max(band.ActualWidth,1),58),8,8);
        U<ScrollViewer>("ListScroll").ScrollToTop();
    }
    Rect Fit() {
        if(image==null||Stage.ActualWidth<=0||Stage.ActualHeight<=0)return Rect.Empty;
        double z=Math.Min(Stage.ActualWidth/image.Width,Stage.ActualHeight/image.Height);
        double w=image.Width*z,h=image.Height*z;
        return new Rect((Stage.ActualWidth-w)/2,(Stage.ActualHeight-h)/2,w,h);
    }
    Point Bound(Point p) {
        var r=Fit();return new Point(Math.Max(r.Left,Math.Min(p.X,r.Right)),Math.Max(r.Top,Math.Min(p.Y,r.Bottom)));
    }
    void Draw(Rect rect) {
        var border=U<System.Windows.Shapes.Rectangle>("Region");
        var shade=U<System.Windows.Shapes.Path>("Shade");
        border.Visibility=rect.IsEmpty?Visibility.Collapsed:Visibility.Visible;
        if(rect.IsEmpty){shade.Data=null;return;}
        shade.Data=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(Fit()),new RectangleGeometry(rect));
        Canvas.SetLeft(border,rect.X);Canvas.SetTop(border,rect.Y);border.Width=rect.Width;border.Height=rect.Height;
    }
    void DrawBox(){
        var r=Fit();var b=current?.Box??Int32Rect.Empty;
        if(b.IsEmpty||r.IsEmpty){Draw(Rect.Empty);return;}
        double sx=r.Width/image.PixelWidth,sy=r.Height/image.PixelHeight;
        Draw(new Rect(r.X+b.X*sx,r.Y+b.Y*sy,b.Width*sx,b.Height*sy));
    }
    void Crop(bool on) {
        cropping=on;anchor=null;Stage.ReleaseMouseCapture();Stage.Cursor=on?Cursors.Cross:Cursors.Arrow;
        T("CropText").Text=on?"取消框选":"框选取色";
        B("Crop").Background=on?Ink("#DDEFE7"):Brushes.Transparent;
        B("Reset").Visibility=current!=null&&!current.Box.IsEmpty?Visibility.Visible:Visibility.Collapsed;
        if(image!=null)T("Size").Text=current.Box.IsEmpty?$"{image.PixelWidth} × {image.PixelHeight} px":$"选区 {current.Box.Width} × {current.Box.Height} px";
        DrawBox();Status(on?"在图片上拖动鼠标框选，松开后自动分析。按 Esc 取消。":welcome);
    }
    public async Task SetBox(Int32Rect box) {
        current.Box=box;current.Palette=null;Crop(false);await Calculate();
    }
    public async Task Batch(string dir,bool png,bool excel,Action<string> update,CancellationToken token) {
        int index=0;
        foreach(var it in items) {
            token.ThrowIfCancellationRequested();
            update($"分析中  {++index} / {items.Count}   ·   {it.Name}");
            try{
                var src=it==current?image:await Task.Run(()=>it.Load(),token);
                it.Palette=await Task.Run(()=>it.Compute(src,k,white,token),token);it.K=k;it.Ignore=white;
                if(png) {
                    var chart=Reports.Chart(it.Area(src),it.Palette);
                    string name=Path.GetFileNameWithoutExtension(it.Name);
                    if(name.Length>90)name=name.Substring(0,90);
                    await Task.Run(()=>Reports.Png(Path.Combine(dir,$"{index:D3}_{name}.png"),chart),token);
                }
            }catch(OperationCanceledException){throw;}
            catch(Exception e){throw new Exception(it.Name+"  "+e.Message);}
        }
        if(excel) await Task.Run(()=>Reports.Workbook(Path.Combine(dir,"主色分析.xlsx"),items),token);
    }
    void Export(){
        if(busy||loading||current?.Palette==null)return;
        try {
            var preview=Reports.Chart(current.Area(image),current.Palette);
            var d=new Window{Title="导出结果  ·  纹色",Owner=W,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=Math.Min(860,W.ActualWidth-40),Height=Math.Min(565,W.ActualHeight-30),ResizeMode=ResizeMode.NoResize,
                FontFamily=W.FontFamily,FontSize=14,Background=Ink("#F5F6F2"),Foreground=W.Foreground,ShowInTaskbar=false};
            d.Resources.MergedDictionaries.Add(W.Resources);
            var root=new DockPanel();
            d.Content=new Border{Background=d.Background,Padding=new Thickness(25),Child=root};
            var heading=new TextBlock{Text="三线表预览",Style=(Style)W.Resources["Head"],Margin=new Thickness(0,0,0,14)};
            DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
            var controls=new DockPanel{Margin=new Thickness(0,18,0,0)};
            DockPanel.SetDock(controls,Dock.Bottom);root.Children.Add(controls);
            var save=new Button{Content="保存到…",Style=(Style)W.Resources["Primary"],IsDefault=true};
            DockPanel.SetDock(save,Dock.Right);controls.Children.Add(save);
            var options=new StackPanel{Orientation=Orientation.Horizontal};
            controls.Children.Add(options);
            var png=new CheckBox{Content=" 高清 PNG",IsChecked=true,VerticalAlignment=VerticalAlignment.Center};
            var excel=new CheckBox{Content=" Excel 数据",Margin=new Thickness(20,0,20,0),VerticalAlignment=VerticalAlignment.Center};
            var all=new CheckBox{Content=$" 全部 {items.Count} 张",IsEnabled=items.Count>1,VerticalAlignment=VerticalAlignment.Center};
            options.Children.Add(png);options.Children.Add(excel);options.Children.Add(all);
            var note=new TextBlock{Text="PNG 含原图、色样、RGB 及占比。Excel 另含 HEX、HSV、Lab 和选区。",Style=(Style)W.Resources["Note"],Margin=new Thickness(0,12,0,0),TextWrapping=TextWrapping.Wrap};
            DockPanel.SetDock(note,Dock.Bottom);root.Children.Add(note);
            var pic=new Image{Source=preview,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(pic,BitmapScalingMode.HighQuality);
            root.Children.Add(new Border{Style=(Style)W.Resources["Card"],Padding=new Thickness(10),Child=pic});
            var cancel=new CancellationTokenSource();
            d.Closing+=(s,e)=>{if(busy){cancel.Cancel();note.Text="正在停止导出…";e.Cancel=true;}};
            save.Click+=async(s,e)=>{
                bool a=png.IsChecked==true,b=excel.IsChecked==true,multi=all.IsChecked==true;
                if(!a&&!b){note.Text="请至少选择一种格式。";return;}
                string output=null,folder=null;
                try {
                    if(multi||(a&&b)){
                        using(var fd=new Forms.FolderBrowserDialog{Description="选择保存位置，将在此处新建纹色结果文件夹"}){
                            if(fd.ShowDialog(new Owner(d))!=Forms.DialogResult.OK)return;
                            string path=Path.Combine(fd.SelectedPath,"纹色_"+DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                            folder=path;
                            for(int n=2;Directory.Exists(folder);n++)folder=path+"_"+n;
                            Directory.CreateDirectory(folder);output=folder;
                        }
                    }else{
                        var fd=new SaveFileDialog{Title="保存结果",FileName=Path.GetFileNameWithoutExtension(current.Name)+"_主色分析",
                            Filter=a?"PNG 图片|*.png":"Excel 工作簿|*.xlsx",AddExtension=true,OverwritePrompt=true};
                        if(fd.ShowDialog(d)!=true)return;
                        output=fd.FileName;
                    }
                    busy=true;controls.IsEnabled=false;note.Text="正在导出…";
                    if(multi)await Batch(folder,a,b,t=>note.Text=t,cancel.Token);
                    else await Task.Run(()=>{
                        if(a)Reports.Png(folder==null?output:Path.Combine(folder,"主色分析.png"),preview);
                        if(b)Reports.Workbook(folder==null?output:Path.Combine(folder,"主色分析.xlsx"),new[]{current});
                    });
                    busy=false;Status("已导出到  "+output);d.Close();
                }catch(OperationCanceledException){busy=false;Status("已取消，已完成的文件保存在 "+output);d.Close();}
                catch(Exception ex){busy=false;controls.IsEnabled=true;MessageBox.Show(d,"导出失败："+ex.Message+(folder==null?"":"\n已生成的文件位于 "+folder),"纹色");}
            };
            d.ShowDialog();
        }catch(Exception ex){MessageBox.Show(W,ex.Message,"无法打开导出预览");}
    }
    class Owner:Forms.IWin32Window{
        public IntPtr Handle{get;}
        public Owner(Window window){Handle=new System.Windows.Interop.WindowInteropHelper(window).Handle;}
    }
    [STAThread]
    static int Main(string[] args){
        Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        bool check=args.Length>=2&&args[0]=="--self-test";
        try{
            var app=new Application();
            var studio=new Studio();
            if(check){studio.W.ShowInTaskbar=false;studio.W.ShowActivated=false;studio.W.Left=-20000;studio.W.WindowStartupLocation=WindowStartupLocation.Manual;}
            studio.W.Loaded+=async(s,e)=>{
                try {
                    if(!check&&args.Length>0)await studio.Import(args);
                    else await studio.Sample();
                    if(check){await Checks.Run(studio,args);app.Shutdown(0);}
                }catch(Exception ex){
                    if(check)Console.Error.WriteLine(ex);
                    else MessageBox.Show(ex.Message,"纹色");
                    app.Shutdown(1);
                }
            };
            return app.Run(studio.W);
        }catch(Exception e){
            if(check)Console.Error.WriteLine(e);
            else MessageBox.Show(e.Message,"纹色启动失败");
            return 1;
        }
    }
}
