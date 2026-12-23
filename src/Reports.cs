using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Security;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Reports {
    static void Label(DrawingContext dc,string text,double x,double y,bool chinese=false) {
        var t=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface(chinese?"SimSun":"Times New Roman"),29,Brushes.Black,1);
        dc.DrawText(t,new Point(x-t.Width/2,y-t.Height/2));
    }
    public static BitmapSource Chart(BitmapSource image,Swatch[] data) {
        const int width=1110;
        int height=80+52*data.Length;
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,width,height));
            double scale=Math.Min(294.0/image.PixelWidth,52.0*data.Length/image.PixelHeight);
            double w=image.PixelWidth*scale,h=image.PixelHeight*scale;
            dc.DrawImage(image,new Rect(168-w/2,59+26*data.Length-h/2,w,h));
            foreach(int y in new[]{14,57,height-18}) dc.DrawLine(new Pen(Brushes.Black,y==57?1:3.5),new Point(407,y),new Point(791,y));
            Label(dc,"R",452,35);Label(dc,"G",539,35);Label(dc,"B",625,35);Label(dc,"占比",730,35,true);
            for(int i=0;i<data.Length;i++){
                var s=data[i];var brush=new SolidColorBrush(s.Color);int y=85+52*i;
                var edge=new Pen(Brushes.LightGray,.6);
                dc.DrawRectangle(brush,edge,new Rect(333,y-24,48,48));
                dc.DrawRectangle(brush,edge,new Rect(820,y-19,265*s.Share/data[0].Share,38));
                Label(dc,s.R.ToString(),452,y);Label(dc,s.G.ToString(),539,y);Label(dc,s.B.ToString(),625,y);
                Label(dc,s.Share.ToString("0.0%"),730,y);
            }
        }
        var bmp=new RenderTargetBitmap(width*3,height*3,288,288,PixelFormats.Pbgra32);
        bmp.Render(visual);bmp.Freeze();return bmp;
    }
    public static void Save(string path,Action<Stream> write) {
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".part";
        try {
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)) write(file);
            if(File.Exists(path)) File.Replace(tmp,path,null);else File.Move(tmp,path);
        } finally {if(File.Exists(tmp)) File.Delete(tmp);}
    }
    public static void Png(string path, BitmapSource image) {
        Save(path,stream=>{
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));enc.Save(stream);
        });
    }
    const string main="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    const string rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    const string pkg="http://schemas.openxmlformats.org/package/2006/relationships";
    static void Entry(ZipArchive zip,string path,string xml) {
        using(var s=new StreamWriter(zip.CreateEntry(path).Open(),new UTF8Encoding(false))) s.Write(xml);
    }
    static string Cell(string text,int style=0)=>"<c t='inlineStr' s='"+style+"'><is><t>"+SecurityElement.Escape(text)+"</t></is></c>";
    static string Number(double value,int style=0)=>"<c s='"+style+"'><v>"+value.ToString("0.########",CultureInfo.InvariantCulture)+"</v></c>";
    public static void ChartBook(string path,Charts plot,int k,Item active) {
        var result=new Item{Name=plot.Images>1?plot.Scope:active.Name,Palette=plot.Data,K=k,Ignore=plot.Ignore,Box=active.Box};
        Workbook(path,new[]{result},plot);
    }
    public static void Workbook(string path,IEnumerable<Item> items,Charts plot=null) {
        Save(path,stream=>{
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true)) {
                Entry(zip,"[Content_Types].xml", @"<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'>
                <Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/>
                <Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/>
                <Override PartName='/xl/worksheets/sheet1.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/>
                <Override PartName='/xl/styles.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml'/></Types>");
                Entry(zip,"_rels/.rels",$"<Relationships xmlns='{pkg}'><Relationship Id='rId1' Type='{rel}/officeDocument' Target='xl/workbook.xml'/></Relationships>");
                Entry(zip,"xl/workbook.xml",$"<workbook xmlns='{main}' xmlns:r='{rel}'><sheets><sheet name='主色分析' sheetId='1' r:id='rId1'/></sheets></workbook>");
                Entry(zip,"xl/_rels/workbook.xml.rels",$"<Relationships xmlns='{pkg}'><Relationship Id='rId1' Type='{rel}/worksheet' Target='worksheets/sheet1.xml'/><Relationship Id='rId2' Type='{rel}/styles' Target='styles.xml'/></Relationships>");
                var body=new StringBuilder($"<worksheet xmlns='{main}'><sheetViews><sheetView workbookViewId='0'><pane ySplit='1' topLeftCell='A2' activePane='bottomLeft' state='frozen'/></sheetView></sheetViews><cols><col min='1' max='1' width='34' customWidth='1'/><col min='2' max='14' width='13' customWidth='1'/><col min='15' max='15' width='32' customWidth='1'/><col min='16' max='17' width='15' customWidth='1'/></cols><sheetData><row ht='24' customHeight='1'>");
                foreach(string title in new[]{"图片","色样","占比","HEX","R","G","B","H (°)","S (%)","V (%)","L*","a*","b*","排序","选区 x,y,宽,高","目标色数","忽略近白色"}) body.Append(Cell(title,1));
                if(plot!=null){
                    body.Append(Cell("关系指标",1));
                    for(int j=1;j<=plot.Data.Length;j++)body.Append(Cell($"色 {j:D2}",1));
                }
                body.Append("</row>");
                var fills=new StringBuilder();var formats=new StringBuilder();
                var styles=new Dictionary<string,int>();
                foreach(var item in items) {
                    int row=0;
                    foreach(var s in item.Palette) {
                        if(!styles.TryGetValue(s.Hex,out int style)) {
                            style=styles.Count+3;styles.Add(s.Hex,style);
                            fills.Append($"<fill><patternFill patternType='solid'><fgColor rgb='FF{s.Hex.Substring(1)}'/></patternFill></fill>");
                            formats.Append($"<xf numFmtId='0' fontId='0' fillId='{style}' borderId='0' xfId='0' applyFill='1'/>");
                        }
                        body.Append("<row ht='21' customHeight='1'>").Append(Cell(item.Name)).Append(Cell("",style)).Append(Number(s.Share,2)).Append(Cell(s.Hex));
                        body.Append(Number(s.R)).Append(Number(s.G)).Append(Number(s.B));
                        foreach(var t in s.HSV.Concat(s.Lab)) body.Append(Number(Math.Round(t,2)));
                        string region=plot!=null&&plot.Images>1?(plot.Cropped?"含选区":"全部整图"):(item.Box.IsEmpty?"整图":item.Box.ToString());
                        body.Append(Number(++row)).Append(Cell(region)).Append(Number(item.K)).Append(Cell(item.Ignore?"是":"否"));
                        if(plot!=null){
                            body.Append(Cell(plot.Metric));
                            foreach(int count in s.Contacts)body.Append(Number(count));
                        }
                        body.Append("</row>");
                    }
                }
                body.Append("</sheetData></worksheet>");
                Entry(zip,"xl/worksheets/sheet1.xml",body.ToString());
                Entry(zip,"xl/styles.xml",$@"<styleSheet xmlns='{main}'>
                <numFmts count='1'><numFmt numFmtId='164' formatCode='0.0%'/></numFmts>
                <fonts count='2'><font><sz val='11'/><name val='Microsoft YaHei'/></font><font><b/><color rgb='FFFFFFFF'/><sz val='11'/><name val='Microsoft YaHei'/></font></fonts>
                <fills count='{styles.Count+3}'><fill><patternFill patternType='none'/></fill><fill><patternFill patternType='gray125'/></fill><fill><patternFill patternType='solid'><fgColor rgb='FF12634F'/></patternFill></fill>{fills}</fills>
                <borders count='1'><border/></borders><cellStyleXfs count='1'><xf numFmtId='0' fontId='0' fillId='0' borderId='0'/></cellStyleXfs>
                <cellXfs count='{styles.Count+3}'><xf numFmtId='0' fontId='0' fillId='0' borderId='0' xfId='0'/><xf numFmtId='0' fontId='1' fillId='2' borderId='0' xfId='0' applyFill='1'/><xf numFmtId='164' fontId='0' fillId='0' borderId='0' xfId='0' applyNumberFormat='1'/>{formats}</cellXfs>
                <cellStyles count='1'><cellStyle name='Normal' xfId='0' builtinId='0'/></cellStyles></styleSheet>");
            }
        });
    }
}
