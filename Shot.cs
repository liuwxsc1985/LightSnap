using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;

internal sealed partial class Shot:Form {
    readonly Bitmap bg;
    readonly Ink ink;
    readonly List<Rectangle> windows;
    readonly Rectangle desk;
    Rectangle sel,initial;
    Point mouse,start;
    // -1 idle, 0 new selection, 1..15 resize edges, 16 move, 17 draw.
    int drag=-1,tool,weight=0,color=0;
    bool chosen;
    TextBox editor;
    Point textAt;
    Bitmap pin;
    readonly ToolTip tips=new ToolTip();
    static readonly int[] widths={2,4,7};
    static readonly Color[] colors={Color.FromArgb(245,66,75),Color.Orange,Color.Gold,Color.FromArgb(13,191,127),Color.DodgerBlue,Color.MediumPurple,Color.White,Color.FromArgb(31,40,55)};
    static int Limit(int n,int lo,int hi){return Math.Min(Math.Max(n,lo),Math.Max(hi,lo));}
    public Shot(Bitmap b,Rectangle bounds,List<Rectangle> boxes){
        bg=b;desk=bounds;windows=boxes;ink=new Ink(b);
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;Bounds=bounds;TopMost=true;ShowInTaskbar=false;
        Text="轻截 · 框选";KeyPreview=true;DoubleBuffered=true;
        SetStyle(ControlStyles.Opaque|ControlStyles.ResizeRedraw,true);
        mouse=PointToClient(Cursor.Position); HoverWindow();Cursor=Cursors.Cross;
        using(var g=CreateGraphics())unit=Math.Max(32,(int)(34*g.DpiX/96));
        SetStyle(ControlStyles.StandardDoubleClick,true);
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);Bounds=desk;Activate();Focus();}
    protected override void Dispose(bool disposing){
        if(disposing){ink.Dispose();tips.Dispose();if(pin!=null)pin.Dispose();}
        base.Dispose(disposing);
    }
    void HoverWindow(){
        sel=ClientRectangle;
        foreach(Rectangle r in windows)if(r.Contains(mouse)){sel=r;break;}
    }
    int Edge(Point p){
        Rectangle outer=sel;outer.Inflate(5,5);
        if(!outer.Contains(p))return 0;
        int h=Math.Abs(p.X-sel.Left)<=5?1:Math.Abs(p.X-sel.Right)<=5?2:0;
        int v=Math.Abs(p.Y-sel.Top)<=5?4:Math.Abs(p.Y-sel.Bottom)<=5?8:0;
        if(h+v>0)return h+v;
        return sel.Contains(p)?16:0;
    }
    Cursor Shape(int edge){
        if(edge==16)return Cursors.SizeAll;
        if(edge==1||edge==2)return Cursors.SizeWE;
        if(edge==4||edge==8)return Cursors.SizeNS;
        if(edge==5||edge==10)return Cursors.SizeNWSE;
        if(edge==6||edge==9)return Cursors.SizeNESW;
        return Cursors.Cross;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        mouse=e.Location;
        if(drag>=0)UpdateDrag(mouse);
        else if(!chosen)HoverWindow();
        int hit=Hit(mouse);
        if(hit!=hover){
            hover=hit;tips.SetToolTip(this,hit>=0&&hit<names.Length?names[hit]:null);
        }
        Cursor=hit>=0?Cursors.Hand:!chosen?Cursors.Cross:tool==0?Shape(Edge(mouse)):tool==5?Cursors.IBeam:Cursors.Cross;
        Invalidate();
    }
    void UpdateDrag(Point p){
        int x=Limit(p.X,0,bg.Width),y=Limit(p.Y,0,bg.Height);
        if(drag==17){ink.Move(new Point(Limit(x,sel.Left,sel.Right-1),Limit(y,sel.Top,sel.Bottom-1)));return;}
        if(drag==0){
            if(Math.Abs(x-start.X)<3&&Math.Abs(y-start.Y)<3)return;
            sel=Rectangle.FromLTRB(Math.Min(start.X,x),Math.Min(start.Y,y),Math.Max(start.X,x),Math.Max(start.Y,y));return;
        }
        if(drag==16){
            sel.Location=new Point(Limit(initial.X+x-start.X,0,bg.Width-sel.Width),Limit(initial.Y+y-start.Y,0,bg.Height-sel.Height));return;
        }
        sel=Rectangle.FromLTRB((drag&1)!=0?Math.Min(x,initial.Right-2):initial.Left,
            (drag&4)!=0?Math.Min(y,initial.Bottom-2):initial.Top,
            (drag&2)!=0?Math.Max(x,initial.Left+2):initial.Right,
            (drag&8)!=0?Math.Max(y,initial.Top+2):initial.Bottom);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e); mouse=e.Location;
        if(e.Button==MouseButtons.Right){Back();return;}
        if(e.Button!=MouseButtons.Left)return;
        int hit=Hit(mouse);
        if(editor!=null){FinishText(true);if(hit<0)return;}
        if(hit>=0){Act(hit);return;}
        if(chosen&&e.Clicks>=2&&sel.Contains(mouse)){Output(11);return;}
        start=mouse;initial=sel;
        if(!chosen){HoverWindow();drag=0;}
        else if(tool!=0&&sel.Contains(mouse)){
            if(tool==5){EditText();return;}
            ink.Begin(tool,mouse,colors[color],widths[weight]);drag=17;
        } else {
            drag=Edge(mouse);
            if(drag==0){drag=-1;return;}
        }
        Capture=true;tips.SetToolTip(this,null);hover=-1;Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left||drag<0)return;
        mouse=e.Location;UpdateDrag(mouse);
        if(drag==17)ink.End();
        if(sel.Width<2||sel.Height<2)HoverWindow();
        chosen=true;drag=-1;Capture=false;Invalidate();
    }
    void EditText(){
        textAt=mouse;
        editor=new TextBox{BorderStyle=BorderStyle.FixedSingle,Multiline=false,BackColor=Color.FromArgb(34,40,51),
            ForeColor=colors[color].GetBrightness()<.2?Color.White:colors[color],Font=new Font("Microsoft YaHei UI",16+widths[weight]*2,FontStyle.Regular,GraphicsUnit.Pixel)};
        editor.Width=Math.Min(360,Width);
        editor.Location=new Point(Limit(mouse.X,0,Width-editor.Width),Limit(mouse.Y,0,Height-editor.PreferredHeight));
        Controls.Add(editor);editor.Focus();
    }
    void FinishText(bool apply){
        if(editor==null)return;
        if(apply&&!String.IsNullOrWhiteSpace(editor.Text))ink.AddText(textAt,editor.Text,colors[color],widths[weight]);
        Font f=editor.Font;editor.Dispose();editor=null;f.Dispose();Focus();Invalidate();
    }
    void Back(){
        if(editor!=null){FinishText(false);return;}
        if(drag>=0){if(drag==17)ink.Cancel();sel=initial;drag=-1;Capture=false;}
        else if(tool!=0)tool=0;
        else if(ink.HasInk)ink.Undo();
        else if(chosen){chosen=false;HoverWindow();}
        else Close();
        Invalidate();
    }
    void Act(int n){
        if(n==19)return;
        if(n<=6)tool=tool==n?0:n;
        else if(n==7)ink.Undo();
        else if(n==10)Close();
        else if(n>=20&&n<28)color=n-20;
        else if(n>=30)weight=n-30;
        else if(n==8||n==9||n==11)Output(n);
        Invalidate();
    }
    void Output(int n){
        if(!chosen||drag>=0)return;
        FinishText(true);
        try{
            if(n==8){pin=ink.Export(sel);Close();return;}
            using(Bitmap b=ink.Export(sel)){
                if(n==9){
                    using(var dialog=new SaveFileDialog{FileName="轻截_"+DateTime.Now.ToString("yyyyMMdd_HHmmss"),Filter="PNG 图片|*.png",DefaultExt="png"}){
                        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                        b.Save(dialog.FileName,ImageFormat.Png);
                    }
                } else Clipboard.SetImage(b);
            }
            Close();
        }catch(Exception ex){MessageBox.Show(this,"操作失败，选区已保留。\n"+ex.Message,"轻截");}
    }
    public Pin TakePin(){
        if(pin==null)return null;
        var form=new Pin(pin,new Point(sel.X+desk.X,sel.Y+desk.Y));pin=null;return form;
    }
    Color Pixel(){return bg.GetPixel(Limit(mouse.X,0,bg.Width-1),Limit(mouse.Y,0,bg.Height-1));}
    string Hex(){return "#"+(Pixel().ToArgb()&0xffffff).ToString("X6");}
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(editor!=null){
            if(k==Keys.Enter||k==Keys.Escape){FinishText(k==Keys.Enter);return true;}
            return base.ProcessCmdKey(ref m,k);
        }
        if(k==Keys.Escape){Close();return true;}
        if(drag>=0)return true;
        if(k==Keys.C){
            try{Clipboard.SetText(Hex());Close();}catch(Exception ex){MessageBox.Show(this,ex.Message);}
            return true;
        }
        if(chosen){
            if(k==(Keys.Control|Keys.Z)){Act(7);return true;}
            if(k==(Keys.Control|Keys.S)){Output(9);return true;}
            if(k==Keys.Enter||k==(Keys.Control|Keys.C)){Output(11);return true;}
        }
        return base.ProcessCmdKey(ref m,k);
    }
}
