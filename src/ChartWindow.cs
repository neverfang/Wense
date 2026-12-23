using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

class ChartWindow:Window {
    readonly Studio app;
    public readonly Charts Plot;
    readonly Image view=new Image{Stretch=Stretch.Fill,Width=Charts.Width,Height=Charts.Height};
    readonly TextBlock status=new TextBlock{VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    readonly StackPanel tools=new StackPanel{Orientation=Orientation.Horizontal};
    readonly System.Collections.Generic.Dictionary<ChartKind,Button> tabsByKind=new System.Collections.Generic.Dictionary<ChartKind,Button>();
    readonly Button one,all,minus,plus,png,book,reset;
    readonly CheckBox simple=new CheckBox{Content=" 仅导出图形",VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,14,0),FontSize=13,ToolTip="保存 PNG 时去掉标题、说明和右侧图例"};
    readonly TextBlock count;
    CancellationTokenSource work;
    bool group,waiting,closed;
    int target=16;
    Point? drag;
    static SolidColorBrush Ink(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    Button ActionButton(string title,StackPanel host,Action action,bool main=false){
        var b=new Button{Content=title,Padding=new Thickness(11,7,11,7),Style=(Style)app.W.Resources[main?"Primary":"Flat"],
            Margin=new Thickness(2,0,2,0),FontSize=14,VerticalAlignment=VerticalAlignment.Center};
        b.Click+=(s,e)=>action();host.Children.Add(b);return b;
    }
    static void Select(Button b,bool on){
        b.Background=Ink(on?"#12634F":"#F1F4F0");b.Foreground=on?Brushes.White:Ink("#245146");
    }
    public ChartWindow(Studio studio,ChartKind kind) {
        app=studio;Owner=studio.W;
        Plot=new Charts{Kind=kind,Sources=studio.items.ToArray(),Data=studio.current.Palette,Ignore=studio.current.Ignore,Cropped=!studio.current.Box.IsEmpty};
        Title="色彩分析  ·  纹色 1.2";
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        FontFamily=Owner.FontFamily;Foreground=Owner.Foreground;FontSize=14;
        Width=Math.Min(1120,SystemParameters.WorkArea.Width-20);Height=Math.Min(835,SystemParameters.WorkArea.Height-22);
        MinWidth=Math.Min(850,Width);MinHeight=Math.Min(540,Height);
        var root=new DockPanel{Background=Ink("#F5F6F2")};Content=root;
        var bar=new WrapPanel{Margin=new Thickness(17,15,17,14)};
        DockPanel.SetDock(bar,Dock.Top);root.Children.Add(bar);
        var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,25,0)};
        bar.Children.Add(tabs);
        foreach(ChartKind id in Enum.GetValues(typeof(ChartKind))){
            var title=id switch {ChartKind.Pie=>"饼图",ChartKind.Bars=>"柱状图",ChartKind.Mosaic=>"主色拼接图",ChartKind.Model=>"HSV 模型",_=>"占比网图"};
            tabsByKind[id]=ActionButton(title,tabs,()=>Switch(id));
        }
        var scopes=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,18,0)};
        bar.Children.Add(scopes);
        one=ActionButton("当前图片",scopes,()=>{_ = Refresh(false);});
        all=ActionButton($"全部 {app.items.Count} 张",scopes,()=>{_ = Refresh(true);});
        all.IsEnabled=app.items.Count>1;
        all.ToolTip="对每张图的主色做二次聚类，各图权重相同";
        bar.Children.Add(tools);
        tools.Children.Add(new TextBlock{Text="二次聚类色数  ",VerticalAlignment=VerticalAlignment.Center,FontSize=13});
        minus=ActionButton("−",tools,()=>{target--;_ = Refresh(true);});
        count=new TextBlock{Width=32,TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center};tools.Children.Add(count);
        plus=ActionButton("＋",tools,()=>{target++;_ = Refresh(true);});
        var foot=new DockPanel{Margin=new Thickness(22,12,18,15)};
        DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal};
        DockPanel.SetDock(buttons,Dock.Right);foot.Children.Add(buttons);
        buttons.Children.Add(simple);
        reset=ActionButton("重置视角",buttons,()=>{Plot.Angle=-28;Plot.Tilt=22;Paint();});
        book=ActionButton("导出 Excel",buttons,()=>Save(false));
        png=ActionButton("导出 PNG",buttons,()=>Save(true),true);
        status.FontSize=13;status.Foreground=Ink("#506A60");foot.Children.Add(status);
        var board=new Viewbox{Child=view,Stretch=Stretch.Uniform};
        root.Children.Add(new Border{Margin=new Thickness(18,0,18,0),Background=Brushes.White,CornerRadius=new CornerRadius(10),Child=board});
        view.MouseLeftButtonDown+=(s,e)=>{
            if(waiting||!Plot.Model)return;
            drag=e.GetPosition(view);view.CaptureMouse();Plot.Focus=-1;
        };
        view.MouseMove+=(s,e)=>{
            if(waiting)return;
            var p=e.GetPosition(view);
            if(drag.HasValue){
                Vector d=p-drag.Value;
                Plot.Angle=(Plot.Angle-d.X*.45)%360;
                Plot.Tilt=Math.Max(12,Math.Min(38,Plot.Tilt+d.Y*.25));
                drag=p;Paint();return;
            }
            int i=Plot.Hit(p);
            if(i!=Plot.Focus){Plot.Focus=i;Paint();}
        };
        view.MouseLeftButtonUp+=(s,e)=>view.ReleaseMouseCapture();
        view.LostMouseCapture+=(s,e)=>drag=null;
        view.MouseLeave+=(s,e)=>{if(Plot.Focus>=0){Plot.Focus=-1;Paint();}};
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)Close();};
        Closed+=(s,e)=>{closed=true;work?.Cancel();};
        Paint();
    }
    public void Switch(ChartKind kind){Plot.Kind=kind;Plot.Focus=-1;Paint();}
    void Paint(){
        foreach(var pair in tabsByKind)Select(pair.Value,Plot.Kind==pair.Key);
        Select(all,group);Select(one,!group);
        all.ToolTip=Plot.Kind==ChartKind.Mosaic?"每张图片的主色占一行":"对每张图的主色做二次聚类，各图权重相同";
        count.Text=target.ToString();
        tools.Visibility=group&&Plot.Kind!=ChartKind.Mosaic?Visibility.Visible:Visibility.Collapsed;
        minus.IsEnabled=target>1&&!waiting;plus.IsEnabled=target<16&&!waiting;
        png.IsEnabled=book.IsEnabled=!waiting;
        reset.Visibility=Plot.Model?Visibility.Visible:Visibility.Collapsed;
        simple.Visibility=Plot.Model||Plot.Network?Visibility.Collapsed:Visibility.Visible;
        view.Cursor=Plot.Model?Cursors.Hand:Cursors.Arrow;
        view.Opacity=waiting?.18:1;
        if(waiting)return;
        view.Source=new DrawingImage(Plot.Draw());
        if(Plot.Focus<0) status.Text=Plot.Network?"悬停色号或节点，查看关联颜色和具体次数。":Plot.Model?"拖动圆柱旋转视角，悬停色号查看 HSV 数值。":Plot.Album?"悬停色块查看图片名称、色值和占比。":"悬停图形或图例，查看色值和占比。";
        else {
            var s=Plot.At(Plot.Focus);
            status.Text=Plot.Album?$"{Plot.SourceRow(Plot.Focus)+1:D2}   {s.Hex}   {s.Share:0.00%}   {Plot.Sources[Plot.SourceRow(Plot.Focus)].Name}":
                $"{Plot.Focus+1:D2}   {s.Hex}    HSV  {s.Format("HSV")}    占比 {s.Share:0.00%}";
        }
        status.ToolTip=status.Text;
    }
    public async Task Refresh(bool pooled){
        work?.Cancel();work=new CancellationTokenSource();var token=work.Token;
        group=pooled;Plot.Focus=-1;
        if(!group){
            waiting=false;Plot.Images=1;Plot.Data=app.current.Palette;Plot.Cropped=!app.current.Box.IsEmpty;Paint();return;
        }
        waiting=true;Paint();
        string file="";
        try{
            int i=0;bool ignore=app.current.Ignore;
            foreach(var it in app.items){
                token.ThrowIfCancellationRequested();
                file=it.Name;
                status.Text=$"正在分析 {++i} / {app.items.Count}    {file}";
                if(it.Palette!=null&&it.K==app.k&&it.Ignore==ignore)continue;
                int k=app.k;
                var palette=await Task.Run(()=>it.Compute(it.Load(),k,ignore,token),token);
                token.ThrowIfCancellationRequested();
                it.K=k;it.Ignore=ignore;it.Palette=palette;
            }
            var input=app.items.Select(t=>t.Palette).ToArray();
            int k2=target;
            status.Text="正在汇总主色…";
            var data=await Task.Run(()=>Analysis.Group(input,k2,token),token);
            token.ThrowIfCancellationRequested();
            Plot.Data=data;Plot.Images=input.Length;Plot.Cropped=app.items.Any(t=>!t.Box.IsEmpty);
            waiting=false;Paint();
            if(data.Length<target&&!Plot.Album)status.Text=$"共识别到 {data.Length} 种主色，已按实际色数显示。";
        }catch(OperationCanceledException){}
        catch(Exception ex){
            if(closed||token.IsCancellationRequested)return;
            await Refresh(false);
            MessageBox.Show(this,file+"\n"+ex.Message,"图库分析失败，已返回当前图片");
        }
    }
    void Save(bool image){
        var dialog=new SaveFileDialog{FileName=(group?"图库":System.IO.Path.GetFileNameWithoutExtension(app.current.Name))+"_"+Plot.Title,
          Filter=image?"PNG 图片|*.png":"Excel 工作簿|*.xlsx",OverwritePrompt=true,AddExtension=true};
        if(dialog.ShowDialog(this)!=true)return;
        try{
            if(image)Reports.Png(dialog.FileName,Plot.Render(simple.IsVisible&&simple.IsChecked==true));
            else if(Plot.Album)Reports.Workbook(dialog.FileName,Plot.Sources);
            else Reports.ChartBook(dialog.FileName,Plot,group?target:app.k,app.current);
            status.Text="已保存到  "+dialog.FileName;status.ToolTip=dialog.FileName;
        }catch(Exception e){MessageBox.Show(this,e.Message,"导出失败");}
    }
}
