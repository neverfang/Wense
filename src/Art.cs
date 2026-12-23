using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class Art {
    static SolidBrush Ink(string color)=>new SolidBrush(ColorTranslator.FromHtml(color));
    static void Set(Graphics g) {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    }
    static void Logo(){
        using(var icon=new BinaryWriter(File.Create("build/mark.ico"))){
            icon.Write((short)0);icon.Write((short)1);icon.Write((short)5);
            int offset=6+16*5;
            foreach(int size in new[]{256,128,64,32,16}){
                using(var bmp=new Bitmap(size,size))
                using(var g=Graphics.FromImage(bmp))
                using(var ms=new MemoryStream()){
                    Set(g);g.ScaleTransform(size/256f,size/256f);
                    g.TranslateTransform(128,128);
                    foreach(string color in new[]{"#11624F","#DF744B","#EAB354","#338877"}) {
                        using(var brush=Ink(color)){
                            var path=new GraphicsPath();
                            path.AddArc(6,-120,114,114,180,90);
                            path.AddLine(120,-120,120,-63);
                            path.AddArc(6,-120,114,114,0,90);
                            path.AddLine(6,-6,6,-63);
                            g.FillPath(brush,path);
                        }
                        g.RotateTransform(90);
                    }
                    bmp.Save(ms,ImageFormat.Png);byte[] data=ms.ToArray();
                    if(size==256) File.WriteAllBytes("build/mark.png",data);
                    icon.Write((byte)size);icon.Write((byte)size);icon.Write((short)0);icon.Write((short)1);icon.Write((short)32);
                    icon.Write(data.Length);icon.Write(offset);
                    var pos=icon.BaseStream.Position; icon.BaseStream.Position=offset;icon.Write(data);offset+=data.Length;icon.BaseStream.Position=pos;
                }
            }
        }
    }
    static void Diamond(Graphics g,Brush b,int d) => g.FillPolygon(b,new[]{new Point(0,-d),new Point(d,0),new Point(0,d),new Point(-d,0)});
    static void Pattern(){
        using(var bmp=new Bitmap(1360,1020))
        using(var g=Graphics.FromImage(bmp))
        using(var deep=Ink("#143E3B"))
        using(var jade=Ink("#448E7E"))
        using(var sand=Ink("#F6E6C2"))
        using(var coral=Ink("#D65F40"))
        using(var yellow=Ink("#EDAF47")){
            Set(g);g.Clear(deep.Color);
            for(int i=-3;i<=3;i++)for(int j=-2;j<=2;j++){
                var state=g.Save();
                g.TranslateTransform(680+i*340,510+j*340);
                bool a=(i+j)%2==0;
                var outer=a?coral:jade;var inner=a?yellow:coral;
                Diamond(g,sand,166);Diamond(g,outer,155);Diamond(g,deep,125);
                for(int m=0;m<4;m++){
                    var s=g.Save();
                    g.TranslateTransform(0,-141);Diamond(g,sand,11);g.Restore(s);
                    for(int z=1;z<5;z++){
                        s=g.Save();g.TranslateTransform(28*z,-142+28*z); Diamond(g,sand,8);g.Restore(s);
                    }
                    g.FillPolygon(sand,new[]{new Point(0,-107),new Point(27,-61),new Point(0,-8),new Point(-27,-61)});
                    g.FillPolygon(inner,new[]{new Point(0,-84),new Point(12,-61),new Point(0,-34),new Point(-12,-61)});
                    s=g.Save();g.TranslateTransform(48,-48);Diamond(g,outer,21);Diamond(g,sand,9);g.Restore(s);
                    s=g.Save();g.TranslateTransform(170,170);
                    Diamond(g,sand,154);Diamond(g,deep,144);
                    for(int t=0;t<4;t++) {
                        g.FillPolygon(jade,new[]{new Point(0,-130),new Point(21,-88),new Point(0,-62),new Point(-21,-88)});
                        g.FillPolygon(yellow,new[]{new Point(55,-55),new Point(51,-14),new Point(14,-14),new Point(14,-51)});
                        g.RotateTransform(90);
                    }
                    Diamond(g,coral,53);Diamond(g,sand,35);Diamond(g,deep,18);g.Restore(s);
                    g.RotateTransform(90);
                }
                Diamond(g,sand,31);Diamond(g,outer,22);Diamond(g,deep,10);
                g.Restore(state);
            }
            bmp.Save("build/sample.png",ImageFormat.Png);
        }
    }
    static void Main(){Logo();Pattern();}
}
