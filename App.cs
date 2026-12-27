using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;

internal static class App {
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    [DllImport("shcore")] static extern int SetProcessDpiAwareness(int value);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out RECT r);
    delegate bool Callback(IntPtr h,IntPtr arg);
    [DllImport("user32")] static extern bool EnumWindows(Callback f, IntPtr arg);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L,T,R,B; }
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out RECT r,int size);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
    public static List<Rectangle> Windows(Rectangle desk) {
        var list=new List<Rectangle>();
        EnumWindows(delegate(IntPtr h,IntPtr a) {
            int hidden; RECT r;
            if(!IsWindowVisible(h)||IsIconic(h)||(DwmGetWindowAttribute(h,14,out hidden,4)==0&&hidden!=0))return true;
            if(DwmGetWindowAttribute(h,9,out r,16)!=0&&!GetWindowRect(h,out r))return true;
            Rectangle box=Rectangle.Intersect(desk,Rectangle.FromLTRB(r.L,r.T,r.R,r.B));
            if(box.Width>=8&&box.Height>=8){box.Offset(-desk.X,-desk.Y);list.Add(box);}
            return true;
        },IntPtr.Zero);
        return list;
    }
    public static Bitmap Grab(Rectangle desk) {
        var b=new Bitmap(desk.Width,desk.Height,PixelFormat.Format32bppRgb);
        try {using(Graphics g=Graphics.FromImage(b))g.CopyFromScreen(desk.Location,Point.Empty,desk.Size,CopyPixelOperation.SourceCopy);}
        catch {b.Dispose();throw;}
        return b;
    }
    static bool busy;
    static void Capture() {
        if(busy)return;
        busy=true;
        try {
            var d=SystemInformation.VirtualScreen;
            using(var b=Grab(d))
            using(var f=new Shot(b,d,Windows(d))) { f.ShowDialog(); var p=f.TakePin(); if(p!=null)p.Show(); }
        } catch(Exception e){MessageBox.Show("无法截取屏幕。\n"+e.Message,"轻截");}
        finally{busy=false;}
    }
    public static void Dpi(){
        try{if(SetProcessDpiAwarenessContext(new IntPtr(-4)))return;}catch(EntryPointNotFoundException){}
        try{SetProcessDpiAwareness(2);}catch{SetProcessDPIAware();}
    }
    [STAThread] static void Main(){
        Dpi();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath))
        using(var tray=new Tray(Capture,icon))Application.Run(tray);
    }
}

// A modeless pin takes ownership of the rendered cutout.
internal sealed class Pin : Form {
    readonly Bitmap image;
    Point down,origin;
    double zoom=1;
    public Pin(Bitmap b,Point at){
        image=b; AutoScaleMode=AutoScaleMode.None; Text="轻截 · 贴图";
        FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.Manual;
        TopMost=true;ShowInTaskbar=false;DoubleBuffered=true;Bounds=new Rectangle(at,b.Size);
        var menu=new ContextMenuStrip();
        menu.Items.Add("复制图片",null,delegate{try{Clipboard.SetImage(image);}catch(Exception ex){MessageBox.Show(ex.Message);}});
        menu.Items.Add("原始大小",null,delegate{zoom=1;Size=image.Size;});
        menu.Items.Add("关闭贴图     Esc",null,delegate{Close();});
        ContextMenuStrip=menu;
    }
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.DrawImage(image,ClientRectangle);
        e.Graphics.DrawRectangle(Pens.DodgerBlue,0,0,Width-1,Height-1);
    }
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){down=Cursor.Position;origin=Location;Capture=true;}}
    protected override void OnMouseMove(MouseEventArgs e){
        if(Capture&&e.Button==MouseButtons.Left)Location=new Point(origin.X+Cursor.Position.X-down.X,origin.Y+Cursor.Position.Y-down.Y);
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        double z=Math.Max(.1,Math.Min(5,zoom*Math.Pow(1.12,e.Delta/120.0)));
        Bounds=new Rectangle(Left+e.X-(int)(e.X*z/zoom),Top+e.Y-(int)(e.Y*z/zoom),
            Math.Max(1,(int)(image.Width*z)),Math.Max(1,(int)(image.Height*z)));zoom=z;Invalidate();
    }
    protected override void OnDoubleClick(EventArgs e){Close();}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape)Close();}
    protected override void Dispose(bool disposing){if(disposing){image.Dispose();if(ContextMenuStrip!=null)ContextMenuStrip.Dispose();}base.Dispose(disposing);}
}
