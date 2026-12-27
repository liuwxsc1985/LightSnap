using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

internal static class TestsInk
{
    [DllImport("user32.dll")]
    private static extern int GetGuiResources(IntPtr process, int flags);
    private static int checks;

    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }

    private static Bitmap Grid()
    {
        Bitmap b = new Bitmap(96, 80);
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
                b.SetPixel(x, y, Color.FromArgb(255, (x * 29) % 256, (y * 37) % 256, ((x + y) * 19) % 256));
        return b;
    }

    private static void CheckCrop(Bitmap source, Rectangle selection, Bitmap actual)
    {
        Rectangle expected = Rectangle.Intersect(new Rectangle(0, 0, source.Width, source.Height), selection);
        Check(actual.Width == expected.Width && actual.Height == expected.Height, "Crop dimensions: " + selection);
        for (int y = 0; y < expected.Height; y++)
            for (int x = 0; x < expected.Width; x++)
                Check(actual.GetPixel(x, y).ToArgb() == source.GetPixel(x + expected.X, y + expected.Y).ToArgb(),
                    "Crop pixel mismatch at " + x + "," + y + " for " + selection);
    }

    private static int Differences(Bitmap a, Bitmap b)
    {
        int count = 0;
        for (int y = 0; y < a.Height; y++)
            for (int x = 0; x < a.Width; x++)
                if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb()) count++;
        return count;
    }

    private static void AddTool(Ink ink, int tool)
    {
        if (tool == 5) { ink.AddText(new Point(14, 12), "测试 Ink", Color.Red, 4); return; }
        ink.Begin(tool, new Point(20, 20), Color.Red, 4);
        ink.Move(new Point(70, 48));
        ink.End();
    }

    private static void RunChecks()
    {
        using (Bitmap grid = Grid())
        using (Ink ink = new Ink(grid))
        {
            Rectangle[] selections = { new Rectangle(0, 0, 96, 80), new Rectangle(7, 9, 32, 27),
                new Rectangle(-4, -3, 10, 9), new Rectangle(92, 77, 10, 10), new Rectangle(95, 79, 1, 1) };
            foreach (Rectangle selection in selections)
                using (Bitmap cropped = ink.Export(selection)) CheckCrop(grid, selection, cropped);
            Console.WriteLine("Grid export: 5 selections, all pixels checked including image edges");

            bool rejected = false;
            try { using (Bitmap unused = ink.Export(new Rectangle(100, 100, 2, 2))) { } }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "Empty selection was accepted");

            for (int tool = 1; tool <= 6; tool++)
            {
                AddTool(ink, tool);
                Check(ink.HasInk, "Tool " + tool + " did not create ink");
                using (Bitmap output = ink.Export(new Rectangle(0, 0, grid.Width, grid.Height)))
                {
                    int changed = Differences(grid, output);
                    Console.WriteLine("Tool {0}: {1} pixels changed", tool, changed);
                    Check(changed > 0, "Tool " + tool + " produced no visible pixels");
                }
                ink.Undo();
                Check(!ink.HasInk, "Undo failed for tool " + tool);
                using (Bitmap output = ink.Export(new Rectangle(0, 0, grid.Width, grid.Height)))
                    Check(Differences(grid, output) == 0, "Undo did not restore pixels for tool " + tool);
            }
            ink.Begin(4, new Point(10, 10), Color.Blue, 4);
            ink.Move(new Point(30, 30));
            Check(ink.HasInk, "Live stroke missing");
            ink.Cancel();
            Check(!ink.HasInk, "Cancel did not remove current stroke");
            AddTool(ink, 1);
            ink.Begin(4, new Point(10, 10), Color.Blue, 4);
            ink.Cancel();
            Check(ink.HasInk, "Cancel removed committed mark");
            ink.Undo();
            Check(!ink.HasInk, "Undo did not remove committed mark");
            Console.WriteLine("Undo and cancel: passed");
        }
    }

    private static void RunRepeated()
    {
        Process process = Process.GetCurrentProcess();
        int before = GetGuiResources(process.Handle, 0);
        Stopwatch watch = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++)
        {
            using (Bitmap grid = Grid())
            {
                using (Ink ink = new Ink(grid))
                {
                    for (int tool = 1; tool <= 6; tool++) AddTool(ink, tool);
                    using (Bitmap output = ink.Export(new Rectangle(7, 9, 70, 60)))
                        Check(output.Width == 70 && output.Height == 60, "Repeated export size");
                }
                Check(grid.GetPixel(0, 0).A == 255, "Ink disposed caller-owned background");
            }
        }
        watch.Stop();
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        int after = GetGuiResources(process.Handle, 0);
        Console.WriteLine("100 create/export/dispose cycles: {0} ms; GDI objects before={1}, after={2}, delta={3}",
            watch.ElapsedMilliseconds, before, after, after - before);
    }

    public static int Main()
    {
        try
        {
            RunChecks();
            RunRepeated();
            Console.WriteLine("PASS: {0} checks", checks);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
    }
}
