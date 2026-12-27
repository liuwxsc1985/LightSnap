using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal sealed class Ink : IDisposable
{
    private sealed class Mark
    {
        public int Tool;
        public Color Color;
        public int Width;
        public readonly List<Point> Points = new List<Point>();
        public string Text;
    }

    private readonly Bitmap background;
    private readonly List<Mark> marks = new List<Mark>();
    private readonly Dictionary<int, Bitmap> mosaics = new Dictionary<int, Bitmap>();
    private Mark current;
    private bool disposed;

    public Ink(Bitmap background)
    {
        if (background == null) throw new ArgumentNullException("background");
        this.background = background;
    }

    public void Begin(int tool, Point p, Color color, int width)
    {
        ThrowIfDisposed();
        current = null;
        if (tool != 1 && tool != 2 && tool != 3 && tool != 4 && tool != 6) return;
        current = new Mark { Tool = tool, Color = color, Width = Math.Max(1, width) };
        current.Points.Add(p);
    }

    public void Move(Point p)
    {
        ThrowIfDisposed();
        if (current == null) return;
        if (current.Tool == 4 || current.Tool == 6)
        {
            if (current.Points[current.Points.Count - 1] != p) current.Points.Add(p);
        }
        else if (current.Points.Count == 1) current.Points.Add(p);
        else current.Points[1] = p;
    }

    public void End()
    {
        ThrowIfDisposed();
        if (current != null) { marks.Add(current); current = null; }
    }

    public void Cancel() { ThrowIfDisposed(); current = null; }

    public void AddText(Point p, string text, Color color, int width)
    {
        ThrowIfDisposed();
        if (String.IsNullOrWhiteSpace(text)) return;
        Mark mark = new Mark { Tool = 5, Color = color, Width = Math.Max(1, width), Text = text };
        mark.Points.Add(p);
        marks.Add(mark);
    }

    public void Undo()
    {
        ThrowIfDisposed();
        if (current != null) { current = null; return; }
        if (marks.Count != 0) marks.RemoveAt(marks.Count - 1);
    }

    public bool HasInk { get { ThrowIfDisposed(); return marks.Count != 0 || current != null; } }

    public void Draw(Graphics g)
    {
        ThrowIfDisposed();
        if (g == null) throw new ArgumentNullException("g");
        GraphicsState state = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            foreach (Mark mark in marks) DrawMark(g, mark);
            if (current != null) DrawMark(g, current);
        }
        finally { g.Restore(state); }
    }

    private void DrawMark(Graphics g, Mark mark)
    {
        Point first = mark.Points[0];
        Point last = mark.Points[mark.Points.Count - 1];
        if (mark.Tool == 5)
        {
            using (Font font = new Font("Microsoft YaHei", 16f + mark.Width * 2f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Brush brush = new SolidBrush(mark.Color))
            using (StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone())
                g.DrawString(mark.Text, font, brush, first, format);
            return;
        }
        if (mark.Tool == 6)
        {
            float size = Math.Max(28, mark.Width * 12);
            using (GraphicsPath path = new GraphicsPath())
            using (Pen stroke = new Pen(Color.Black, size))
            {
                stroke.StartCap = LineCap.Round;
                stroke.EndCap = LineCap.Round;
                stroke.LineJoin = LineJoin.Round;
                if (mark.Points.Count == 1)
                    path.AddEllipse(first.X - size / 2, first.Y - size / 2, size, size);
                else
                {
                    path.AddLines(mark.Points.ToArray());
                    path.Widen(stroke);
                }
                GraphicsState state = g.Save();
                try
                {
                    g.SetClip(path, CombineMode.Intersect);
                    g.DrawImageUnscaled(GetMosaic(mark.Width), 0, 0);
                }
                finally { g.Restore(state); }
            }
            return;
        }
        using (Pen pen = new Pen(mark.Color, mark.Width))
        {
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            Rectangle rect = Rectangle.FromLTRB(Math.Min(first.X, last.X), Math.Min(first.Y, last.Y), Math.Max(first.X, last.X), Math.Max(first.Y, last.Y));
            switch (mark.Tool)
            {
                case 1: if (rect.Width > 0 && rect.Height > 0) g.DrawRectangle(pen, rect); break;
                case 2: if (rect.Width > 0 && rect.Height > 0) g.DrawEllipse(pen, rect); break;
                case 3:
                    if (first != last)
                    {
                        using (AdjustableArrowCap cap = new AdjustableArrowCap(3.5f, 5f, true))
                        { pen.CustomEndCap = cap; g.DrawLine(pen, first, last); }
                    }
                    break;
                case 4:
                    if (mark.Points.Count > 1) g.DrawLines(pen, mark.Points.ToArray());
                    else using (Brush brush = new SolidBrush(mark.Color)) g.FillEllipse(brush, first.X - mark.Width / 2f, first.Y - mark.Width / 2f, mark.Width, mark.Width);
                    break;
            }
        }
    }

    private Bitmap GetMosaic(int width)
    {
        Bitmap result;
        if (mosaics.TryGetValue(width, out result)) return result;
        int block = Math.Max(10, width * 4);
        int w = Math.Max(1, (background.Width + block - 1) / block);
        int h = Math.Max(1, (background.Height + block - 1) / block);
        using (Bitmap small = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(background, new Rectangle(0, 0, w, h), 0, 0, background.Width, background.Height, GraphicsUnit.Pixel);
            }
            result = new Bitmap(background.Width, background.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(small, new Rectangle(0, 0, result.Width, result.Height), 0, 0, w, h, GraphicsUnit.Pixel);
            }
        }
        mosaics.Add(width, result);
        return result;
    }

    public Bitmap Export(Rectangle selection)
    {
        ThrowIfDisposed();
        Rectangle bounds = Rectangle.Intersect(new Rectangle(0, 0, background.Width, background.Height), selection);
        if (bounds.Width <= 0 || bounds.Height <= 0) throw new ArgumentException("Selection must intersect the image.", "selection");
        Bitmap result = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
        try
        {
            using (Graphics g = Graphics.FromImage(result))
            {
                g.DrawImage(background, new Rectangle(0, 0, bounds.Width, bounds.Height), bounds, GraphicsUnit.Pixel);
                g.TranslateTransform(-bounds.X, -bounds.Y);
                Draw(g);
            }
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    private void ThrowIfDisposed() { if (disposed) throw new ObjectDisposedException("Ink"); }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (Bitmap bitmap in mosaics.Values) bitmap.Dispose();
        mosaics.Clear();
        marks.Clear();
        current = null;
    }
}
