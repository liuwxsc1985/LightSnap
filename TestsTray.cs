using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class TestsTray
{
    [DllImport("user32.dll", SetLastError=true)] static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll", SetLastError=true)] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    private sealed class Holder : NativeWindow, IDisposable
    {
        public Holder() { CreateHandle(new CreateParams()); }
        public void Dispose() { DestroyHandle(); }
    }
    [STAThread]
    public static int Main()
    {
        uint key = 0; const uint modifiers = 7 | 0x4000; int callbacks = 0;
        using (Holder holder = new Holder())
        {
            for (uint k = (uint)Keys.F13; k <= (uint)Keys.F24; k++)
                if (RegisterHotKey(holder.Handle, 123, modifiers, k)) { key = k; break; }
            if (key == 0) { Console.Error.WriteLine("SKIP: no free test hotkey"); return 2; }
            Tray conflict = new Tray(delegate { callbacks++; }, null, true, 7, (Keys)key);
            if (conflict.TestRegistered) { Console.Error.WriteLine("FAIL: conflict not detected"); conflict.ExitThread(); return 1; }
            Console.WriteLine("PASS: conflict degrades without dialog");
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 50;
            t.Tick += delegate { t.Stop(); t.Dispose(); conflict.ExitThread(); };
            t.Start(); Application.Run(conflict);
            UnregisterHotKey(holder.Handle, 123);
            Tray normal = new Tray(delegate { callbacks++; }, null, true, 7, (Keys)key);
            if (!normal.TestRegistered) { Console.Error.WriteLine("FAIL: registration"); normal.ExitThread(); return 1; }
            System.Windows.Forms.Timer check = new System.Windows.Forms.Timer(); check.Interval = 50;
            check.Tick += delegate { check.Stop(); check.Dispose(); SendMessage(normal.TestHandle, 0x0312, (IntPtr)0x1A51, IntPtr.Zero); normal.ExitThread(); };
            check.Start(); Application.Run(normal);
            if (callbacks != 1) { Console.Error.WriteLine("FAIL: callback count " + callbacks); return 1; }
            Console.WriteLine("PASS: WM_HOTKEY invokes callback once");
            if (!RegisterHotKey(holder.Handle, 123, modifiers, key)) { Console.Error.WriteLine("FAIL: hotkey not released"); return 1; }
            UnregisterHotKey(holder.Handle, 123);
            Console.WriteLine("PASS: registration and release across application lifecycle");
        }
        return 0;
    }
}
