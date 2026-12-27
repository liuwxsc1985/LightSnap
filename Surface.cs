using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed partial class Shot {
    int unit,hover=-1;
    readonly string[] names={"调整选区","矩形","椭圆","箭头","画笔","文字","马赛克","撤销  Ctrl+Z","贴图置顶","保存  Ctrl+S","取消  Esc","复制  Enter"};
    static readonly Color blue=Color.FromArgb(26,122,243),dark=Color.FromArgb(32,44,65);
    Rectangle Monitor(Point p){
        var r=Screen.FromPoint(new Point(p.X+desk.X,p.Y+desk.Y)).Bounds;
        r.Offset(-desk.X,-desk.Y);return Rectangle.Intersect(ClientRectangle,r);
    }
    Rectangle Bar(){
        Rectangle m=Monitor(new Point(sel.Right-1,sel.Bottom-1));
        int w=unit*12,h=(tool!=0?2:1)*unit;
        int y=sel.Bottom+12;
        if(y+2*unit>m.Bottom-5)y=sel.Top-2*unit-12;
        if(y<m.Top+5)y=m.Bottom-2*unit-16;
        return new Rectangle(Limit(sel.Right-w,m.Left+8,m.Right-w-8),y,w,h);
    }
    int Hit(Point p){
        if(!chosen||drag!=-1)return -1;
        var r=Bar();if(!r.Contains(p))return -1;
        int i=(p.X-r.Left)/unit;
        if(p.Y<r.Top+unit)return i;
        if(i<8)return 20+i;
        return i==8?19:30+i-9;
    }
    static void Round(Graphics g,Color c,Rectangle r,int d){
        using(var path=new GraphicsPath())using(var brush=new SolidBrush(c)){
            path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
            path.CloseFigure();g.FillPath(brush,path);
        }
    }
    static void Glyph(Graphics g,int i,Color c){
        using(var p=new Pen(c,1.85f)){
            p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            switch(i){
                case 0:g.DrawPolygon(p,new Point[]{new Point(4,3),new Point(20,11),new Point(13,13),new Point(10,20)});break;
                case 1:g.DrawRectangle(p,3,5,18,14);break;
                case 2:g.DrawEllipse(p,3,4,18,16);break;
                case 3:g.DrawLine(p,4,20,20,4);g.DrawLine(p,10,4,20,4);g.DrawLine(p,20,4,20,14);break;
                case 4:g.DrawPolygon(p,new Point[]{new Point(4,16),new Point(16,4),new Point(20,8),new Point(8,20),new Point(3,21)});g.DrawLine(p,13,7,17,11);break;
                case 5:g.DrawLine(p,4,5,20,5);g.DrawLine(p,12,5,12,20);g.DrawLine(p,8,20,16,20);break;
                case 6:using(var b=new SolidBrush(c))for(int n=0;n<9;n++)if(n%2==0)g.FillRectangle(b,4+n%3*6,4+n/3*6,5,5);break;
                case 7:g.DrawLine(p,4,9,14,9);g.DrawLine(p,4,9,9,4);g.DrawLine(p,4,9,9,14);g.DrawArc(p,9,9,11,11,-90,180);break;
                case 8:g.DrawPolygon(p,new Point[]{new Point(14,3),new Point(21,10),new Point(17,10),new Point(13,15),new Point(13,19),new Point(5,11),new Point(9,11),new Point(14,6)});g.DrawLine(p,9,15,3,21);break;
                case 9:g.DrawLine(p,12,3,12,15);g.DrawLine(p,6,10,12,16);g.DrawLine(p,18,10,12,16);g.DrawLine(p,4,20,20,20);break;
                case 10:g.DrawLine(p,5,5,19,19);g.DrawLine(p,5,19,19,5);break;
                case 11:p.Width=2.5f;g.DrawLine(p,4,12,10,18);g.DrawLine(p,10,18,21,6);break;
            }
        }
    }
    void Toolbar(Graphics g){
        Rectangle r=Bar(),shadow=r;shadow.Inflate(5,5);shadow.Offset(0,2);
        Round(g,Color.FromArgb(38,8,26,44),shadow,19);
        r.Inflate(4,4);Round(g,Color.White,r,16);r.Inflate(-4,-4);
        for(int i=0;i<12;i++){
            Rectangle cell=new Rectangle(r.X+i*unit+2,r.Y+2,unit-4,unit-4);
            bool on=i==tool||hover==i;
            if(i==11||on)Round(g,i==11?blue:Color.FromArgb(228,242,255),cell,10);
            var state=g.Save();
            float scale=unit/42f;g.TranslateTransform(r.X+(i+.5f)*unit-12*scale,r.Y+unit/2-12*scale);
            g.ScaleTransform(scale,scale);
            Glyph(g,i,i==11?Color.White:on?blue:i==10?Color.IndianRed:i==7&&!ink.HasInk?Color.Silver:dark);g.Restore(state);
            if(tool==0)continue;
            int x=r.X+i*unit+unit/2,y=r.Y+unit+unit/2;
            if(i==8){g.DrawLine(Pens.Gainsboro,x,y-8,x,y+8);continue;}
            int radius=i<8?unit/4:widths[i-9];
            if(i==color||i==weight+9)using(var p=new Pen(blue,2))g.DrawEllipse(p,x-unit/3,y-unit/3,unit/3*2,unit/3*2);
            using(var b=new SolidBrush(i<8?colors[i]:dark))g.FillEllipse(b,x-radius,y-radius,2*radius,2*radius);
            if(i==6)g.DrawEllipse(Pens.Gainsboro,x-radius,y-radius,2*radius,2*radius);
        }
    }
    void Magnify(Graphics g,Font f){
        Rectangle screen=Monitor(mouse);
        int w=unit*4,h=unit*3;
        int x=mouse.X+22,y=mouse.Y+26;
        if(x+w>screen.Right)x=mouse.X-w-22;
        if(y+h>screen.Bottom)y=mouse.Y-h-22;
        Round(g,dark,new Rectangle(x,y,w,h),12);
        var st=g.Save();g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(bg,new Rectangle(x+5,y+5,w-10,h-unit-5),mouse.X-15,mouse.Y-7,31,15,GraphicsUnit.Pixel);g.Restore(st);
        int cx=x+w/2,cy=y+(h-unit+5)/2;
        g.DrawRectangle(Pens.Black,cx-4,cy-4,8,8);g.DrawRectangle(Pens.White,cx-3,cy-3,6,6);
        using(var b=new SolidBrush(Pixel()))g.FillRectangle(b,x+12,y+h-unit/2-7,14,14);
        g.DrawString(Hex()+"   C",f,Brushes.White,x+32,y+h-unit/2-f.Height/2);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.DrawImageUnscaled(bg,0,0);
        var st=g.Save();g.ExcludeClip(sel);
        using(var shade=new SolidBrush(Color.FromArgb(122,4,14,30)))g.FillRectangle(shade,ClientRectangle);
        g.Restore(st);
        st=g.Save();g.SetClip(sel);ink.Draw(g);g.Restore(st);
        using(var border=new Pen(Color.FromArgb(45,159,255),2))g.DrawRectangle(border,sel);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if(chosen&&drag<0)for(int a=0;a<=2;a++)for(int b=0;b<=2;b++){
            if(a==1&&b==1)continue;
            int x=sel.X+sel.Width*a/2,y=sel.Y+sel.Height*b/2;
            g.FillEllipse(Brushes.White,x-4,y-4,8,8);g.DrawEllipse(Pens.DodgerBlue,x-4,y-4,8,8);
        }
        using(var f=new Font("Microsoft YaHei UI",unit*.34f,FontStyle.Regular,GraphicsUnit.Pixel)){
            string label=sel.Width+" × "+sel.Height;
            if(!chosen&&drag<0)label+="    拖动框选  ·  单击截窗  ·  Esc 退出";
            int w=(int)g.MeasureString(label,f).Width+20;
            var m=Monitor(sel.Location);
            int x=Limit(sel.Left,m.Left+4,m.Right-w-4),y=sel.Top-unit;
            if(y<m.Top)y=sel.Top+8;
            Round(g,dark,new Rectangle(x,y,w,f.Height+10),10);
            g.DrawString(label,f,Brushes.White,x+10,y+5);
            if(!chosen||drag==0||drag>0&&drag<16)Magnify(g,f);
        }
        if(chosen&&drag==-1)Toolbar(g);
    }
}
