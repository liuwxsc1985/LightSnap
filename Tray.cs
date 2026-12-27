using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class Tray : ApplicationContext
{
    private const string SettingsPath = @"Software\LightSnap";
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const int HotkeyId = 0x1A51;
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly Action capture;
    private Mutex mutex;
    private EventWaitHandle wakeEvent;
    private Thread wakeThread;
    private volatile bool stopping;
    private HotkeyWindow window;
    private NotifyIcon notify;
    private ContextMenuStrip menu;
    private ToolStripMenuItem hotkeyItem;
    private ToolStripMenuItem startupItem;
    private System.Windows.Forms.Timer captureTimer;
    private uint modifiers = MOD_CONTROL | MOD_ALT;
    private Keys key = Keys.A;
    private bool registered;
    private bool ownsMutex;
    private bool testMode;
    internal bool TestRegistered { get { return registered; } }
    internal IntPtr TestHandle { get { return window.Handle; } }

    public Tray(Action capture, Icon icon) : this(capture, icon, false, 3, Keys.A) { }

    internal Tray(Action capture, Icon icon, bool testMode, uint testModifiers, Keys testKey)
    {
        this.testMode = testMode;
        if (capture == null) throw new ArgumentNullException("capture");
        this.capture = capture;
        bool created;
        mutex = new Mutex(true, (testMode ? @"Local\LightSnap.Test.Mutex." + System.Diagnostics.Process.GetCurrentProcess().Id : @"Local\LightSnap.SingleInstance.2026"), out created);
        ownsMutex = created;
        wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, (testMode ? @"Local\LightSnap.Test.Event." + System.Diagnostics.Process.GetCurrentProcess().Id : @"Local\LightSnap.Wake.2026"));
        if (!created)
        {
            wakeEvent.Set();
            System.Windows.Forms.Timer exitTimer = new System.Windows.Forms.Timer();
            exitTimer.Interval = 1;
            exitTimer.Tick += delegate { exitTimer.Stop(); exitTimer.Dispose(); ExitThread(); };
            exitTimer.Start();
            return;
        }

        window = new HotkeyWindow(this);
        IntPtr handle = window.Handle;
        menu = new ContextMenuStrip();
        menu.Font = new Font("Microsoft YaHei UI", 9F);
        menu.Items.Add("截图", null, delegate { ScheduleCapture(); });
        hotkeyItem = new ToolStripMenuItem();
        hotkeyItem.Click += delegate { ChangeHotkey(); };
        menu.Items.Add(hotkeyItem);
        menu.Items.Add(new ToolStripSeparator());
        startupItem = new ToolStripMenuItem("开机启动");
        startupItem.Click += delegate { ToggleStartup(); };
        menu.Items.Add(startupItem);
        menu.Items.Add("使用帮助", null, delegate { ShowHelp(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出", null, delegate { ExitThread(); });
        menu.Opening += delegate { RefreshMenu(); };

        notify = new NotifyIcon();
        notify.Icon = icon ?? SystemIcons.Application;
        notify.Text = "轻截 LightSnap";
        notify.ContextMenuStrip = menu;
        notify.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ScheduleCapture(); };
        notify.Visible = true;
        if (testMode) { modifiers = testModifiers; key = testKey; } else LoadHotkey();
        registered = RegisterHotKey(window.Handle, HotkeyId, modifiers | MOD_NOREPEAT, (uint)key);
        RefreshMenu();
        if (!registered && !testMode)
            notify.ShowBalloonTip(4000, "轻截 · 快捷键不可用", "快捷键被其他程序占用，请在托盘菜单中修改。", ToolTipIcon.Warning);
        wakeThread = new Thread(WaitForWake);
        wakeThread.IsBackground = true;
        wakeThread.Start();
    }

    private void WaitForWake()
    {
        while (!stopping)
        {
            try { wakeEvent.WaitOne(); }
            catch (ObjectDisposedException) { return; }
            if (stopping) return;
            try
            {
                window.BeginInvoke((MethodInvoker)delegate
                {
                    if (!stopping && notify != null)
                    {
                        ScheduleCapture();
                    }
                });
            }
            catch (InvalidOperationException) { return; }
        }
    }

    private void CaptureNow()
    {
        try { capture(); }
        catch (Exception ex) { MessageBox.Show("无法开始截图：\n" + ex.Message, "轻截", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void ScheduleCapture()
    {
        if (captureTimer != null) { captureTimer.Stop(); captureTimer.Dispose(); }
        captureTimer = new System.Windows.Forms.Timer();
        captureTimer.Interval = 220;
        captureTimer.Tick += delegate
        {
            captureTimer.Stop(); captureTimer.Dispose(); captureTimer = null;
            CaptureNow();
        };
        captureTimer.Start();
    }

    private void LoadHotkey()
    {
        try
        {
            using (RegistryKey settings = Registry.CurrentUser.OpenSubKey(SettingsPath))
            {
                if (settings == null) return;
                int m = Convert.ToInt32(settings.GetValue("HotkeyModifiers", 3));
                int k = Convert.ToInt32(settings.GetValue("HotkeyKey", (int)Keys.A));
                if (m > 0 && (m & ~15) == 0 && k > 0 && k <= 255) { modifiers = (uint)m; key = (Keys)k; }
            }
        }
        catch (Exception) { }
    }

    private void SaveHotkey()
    {
        using (RegistryKey settings = Registry.CurrentUser.CreateSubKey(SettingsPath))
        {
            settings.SetValue("HotkeyModifiers", (int)modifiers, RegistryValueKind.DWord);
            settings.SetValue("HotkeyKey", (int)key, RegistryValueKind.DWord);
        }
    }

    private void ChangeHotkey()
    {
        using (HotkeyDialog dialog = new HotkeyDialog(modifiers, key))
        {
            if (dialog.ShowDialog() != DialogResult.OK) return;
            uint oldModifiers = modifiers; Keys oldKey = key; bool wasRegistered = registered;
            if (wasRegistered) UnregisterHotKey(window.Handle, HotkeyId);
            if (!RegisterHotKey(window.Handle, HotkeyId, dialog.Modifiers | MOD_NOREPEAT, (uint)dialog.SelectedKey))
            {
                registered = wasRegistered && RegisterHotKey(window.Handle, HotkeyId, oldModifiers | MOD_NOREPEAT, (uint)oldKey);
                MessageBox.Show(registered || !wasRegistered ? "这个快捷键已被占用，请换一个组合。" : "这个快捷键已被占用，原快捷键也未能恢复，请重新设置。", "轻截 · 修改快捷键", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshMenu(); return;
            }
            modifiers = dialog.Modifiers; key = dialog.SelectedKey; registered = true;
            try { SaveHotkey(); }
            catch (Exception ex) { MessageBox.Show("快捷键已生效，但未能保存：\n" + ex.Message, "轻截", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            RefreshMenu();
        }
    }

    private bool IsStartupEnabled()
    {
        try { using (RegistryKey run = Registry.CurrentUser.OpenSubKey(RunPath)) return run != null && run.GetValue("LightSnap") != null; }
        catch (Exception) { return false; }
    }
    private void ToggleStartup()
    {
        try
        {
            using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunPath))
            {
                if (IsStartupEnabled()) run.DeleteValue("LightSnap", false);
                else run.SetValue("LightSnap", "\"" + Application.ExecutablePath + "\"", RegistryValueKind.String);
            }
        }
        catch (Exception ex) { MessageBox.Show("无法修改开机启动设置：\n" + ex.Message, "轻截", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        RefreshMenu();
    }
    private void RefreshMenu()
    {
        if (hotkeyItem != null) hotkeyItem.Text = "修改快捷键  ·  " + FormatHotkey(modifiers, key) + (registered ? "" : "（不可用）");
        if (startupItem != null) startupItem.Checked = !testMode && IsStartupEnabled();
    }
    private void ShowHelp()
    {
        MessageBox.Show("轻截 LightSnap\n\n单击托盘图标，或按 " + FormatHotkey(modifiers, key) + " 开始截图。\n选区内双击或 Enter 复制；Ctrl + S 保存；Ctrl + Z 撤销；C 取色；Esc 退出。\n贴图双击关闭。\n\n右键托盘图标可修改快捷键、设置开机启动或退出。开机启动默认关闭。", "轻截 · 使用帮助", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
    private static string FormatHotkey(uint m, Keys k)
    {
        string s = "";
        if ((m & MOD_CONTROL) != 0) s += "Ctrl + ";
        if ((m & MOD_ALT) != 0) s += "Alt + ";
        if ((m & MOD_SHIFT) != 0) s += "Shift + ";
        if ((m & MOD_WIN) != 0) s += "Win + ";
        return s + new KeysConverter().ConvertToString(k);
    }
    protected override void ExitThreadCore()
    {
        stopping = true;
        if (wakeEvent != null && ownsMutex) wakeEvent.Set();
        if (wakeThread != null) wakeThread.Join(500);
        if (captureTimer != null) { captureTimer.Stop(); captureTimer.Dispose(); captureTimer = null; }
        if (window != null && registered) UnregisterHotKey(window.Handle, HotkeyId);
        if (notify != null) { notify.Visible = false; notify.Dispose(); notify = null; }
        if (menu != null) menu.Dispose();
        if (window != null) window.Dispose();
        if (wakeEvent != null) { wakeEvent.Dispose(); wakeEvent = null; }
        if (mutex != null) { if (ownsMutex) mutex.ReleaseMutex(); mutex.Dispose(); mutex = null; }
        base.ExitThreadCore();
    }
    private sealed class HotkeyWindow : Control
    {
        private readonly Tray owner;
        public HotkeyWindow(Tray owner) { this.owner = owner; }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyId) owner.CaptureNow();
            base.WndProc(ref m);
        }
    }
    private sealed class HotkeyDialog : Form
    {
        private readonly Label value;
        private readonly Button save;
        public uint Modifiers { get; private set; }
        public Keys SelectedKey { get; private set; }
        public HotkeyDialog(uint initialModifiers, Keys initialKey)
        {
            Modifiers = initialModifiers; SelectedKey = initialKey;
            Text = "轻截 · 修改快捷键"; StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            SuspendLayout(); AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96F, 96F); Font = new Font("Microsoft YaHei UI", 9F); ClientSize = new Size(400, 180); KeyPreview = true;
            Label title = new Label(); title.Text = "按下想使用的快捷键组合"; title.AutoSize = true; title.Location = new Point(24, 20); Controls.Add(title);
            value = new Label(); value.Text = FormatHotkey(Modifiers, SelectedKey); value.AutoSize = false; value.BorderStyle = BorderStyle.FixedSingle;
            value.TextAlign = ContentAlignment.MiddleCenter; value.Location = new Point(24, 52); value.Size = new Size(352, 38); Controls.Add(value);
            Label hint = new Label(); hint.Text = "请包含 Ctrl、Alt 或 Shift；遇到占用可更换组合。"; hint.AutoSize = true; hint.ForeColor = SystemColors.GrayText; hint.Location = new Point(24, 100); Controls.Add(hint);
            save = new Button(); save.Text = "保存"; save.Location = new Point(220, 137); save.Size = new Size(75, 28); save.DialogResult = DialogResult.OK; Controls.Add(save);
            Button cancel = new Button(); cancel.Text = "取消"; cancel.Location = new Point(301, 137); cancel.Size = new Size(75, 28); cancel.DialogResult = DialogResult.Cancel; Controls.Add(cancel);
            CancelButton = cancel;
            KeyDown += CaptureKey; ResumeLayout(true);
        }
        private void CaptureKey(object sender, KeyEventArgs e)
        {
            Keys k = e.KeyCode;
            if (k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin) { e.SuppressKeyPress = true; return; }
            uint m = 0; if (e.Control) m |= MOD_CONTROL; if (e.Alt) m |= MOD_ALT; if (e.Shift) m |= MOD_SHIFT;
            if (m == 0) { e.SuppressKeyPress = true; return; }
            Modifiers = m; SelectedKey = k; value.Text = FormatHotkey(m, k); e.SuppressKeyPress = true;
        }
    }
}
