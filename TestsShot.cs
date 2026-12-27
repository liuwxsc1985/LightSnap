using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;

internal sealed partial class Shot {
    void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
    void Drag(int x,int y,int u,int v){
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,u,v,0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,u,v,0));
    }
    void Button(int n){
        var r=Bar();int x=r.Left+(n%12)*unit+unit/2,y=r.Top+unit/2;
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
    }
    void Preview(string name){
        using(Bitmap b=new Bitmap(Width,Height))
        using(Graphics g=Graphics.FromImage(b)){OnPaint(new PaintEventArgs(g,ClientRectangle));if(name!=null)b.Save(name,ImageFormat.Png);}
    }
    void Verify(){
        Preview(null);
        Drag(200,150,200,150);
        Check(sel==windows[0],"window click"); Back();
        Drag(920,660,120,60);
        Check(sel==new Rectangle(120,60,800,600),"reverse drag 800x600");
        Drag(120,60,100,40);Check(sel.Size==new Size(820,620),"corner resize");
        Drag(100,40,120,60);Drag(200,200,220,215);Check(sel.Location==new Point(140,75),"move");
        using(var b=ink.Export(sel))Check(b.GetPixel(0,0).ToArgb()==bg.GetPixel(140,75).ToArgb()&&b.Size==sel.Size,"crop");
        Button(1);Drag(205,195,548,300);Button(3);Drag(671,350,558,260);
        Button(5);Drag(650,310,650,310);editor.Text="核对金额";FinishText(true);
        Button(6);Drag(226,405,429,405);
        Check(ink.HasInk&&tool==6,"toolbar + text + mosaic");
        Preview("Preview.png");
        using(var png=new MemoryStream())
        using(var output=ink.Export(sel)){
            output.Save(png,ImageFormat.Png);png.Position=0;
            using(var read=new Bitmap(png))Check(read.Size==sel.Size&&read.GetPixel(65,120).R>190,"PNG roundtrip");
            var data=new DataObject();data.SetImage(output);
            using(var saved=data.GetImage())Check(saved.Size==sel.Size,"clipboard image data object");
        }
        Check(Hex()=="#FFFFFF","HEX sample"); Button(7);Button(7);Button(7);Button(7);
        Check(!ink.HasInk,"undo x4");Button(0);
        var before=GetGuiResources(Process.GetCurrentProcess().Handle,0);
        var sw=Stopwatch.StartNew();
        for(int i=0;i<100;i++){Back();Drag(140,75,940,675);Preview(null);}
        Console.WriteLine("100 select/paint/cancel: "+sw.ElapsedMilliseconds+" ms GDI "+before+" -> "+GetGuiResources(Process.GetCurrentProcess().Handle,0));
        Button(8);
    }
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr h,int flag);
    [STAThread] public static int Main(){try{return Run();}catch(Exception ex){Console.WriteLine(ex.GetType().Name+" "+ex.Message);Console.WriteLine(ex.StackTrace);return 1;}}
    static int Run(){
        App.Dpi(); Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var d=SystemInformation.VirtualScreen;
        Console.WriteLine(d);
        for(int i=0;i<3;i++){
            var sw=Stopwatch.StartNew();
            using(var b=App.Grab(d))
            using(var f=new Shot(b,d,App.Windows(d))){
                using(var canvas=new Bitmap(d.Width,d.Height))
                using(var g=Graphics.FromImage(canvas))f.OnPaint(new PaintEventArgs(g,f.ClientRectangle));
                Console.WriteLine("grab+construct+offscreen paint "+sw.ElapsedMilliseconds+"ms "+f.Size+" windows "+f.windows.Count);
            }
        }
        using(var b=new Bitmap(1080,840)){
            using(var g=Graphics.FromImage(b))using(var font=new Font("Microsoft YaHei UI",15)){
                g.Clear(Color.WhiteSmoke);
                g.FillRectangle(Brushes.White,170,115,740,522);
                g.DrawString("项目费用明细",font,Brushes.DarkSlateGray,208,140);
                for(int i=0;i<6;i++){
                    int y=212+60*i;
                    g.DrawLine(Pens.Gainsboro,205,y+41,865,y+41);
                    g.DrawString("测试项目   0"+(i+1)+"        ¥ "+(6250+i*210)+".00",font,Brushes.SlateGray,220,y);
                }
            }
            using(var f=new Shot(b,new Rectangle(0,0,b.Width,b.Height),new List<Rectangle>{new Rectangle(170,115,740,522)})){
                f.Shown+=delegate{f.BeginInvoke((MethodInvoker)delegate{f.Verify();});};
                f.ShowDialog();
                using(var p=f.TakePin()){p.Show();Application.DoEvents();f.Check(p.TopMost&&p.Size==new Size(800,600),"pin");p.Close();}
            }
        }
        return 0;
    }
}
