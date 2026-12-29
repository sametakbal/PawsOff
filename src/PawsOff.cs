// PawsOff - blocks keyboard and mouse until the password is typed.
// SPDX-License-Identifier: MIT
//
// Builds with the csc.exe that ships with Windows, so keep this file C# 5 compatible.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

static class Settings
{
    // A photo is taken if the correct password is not entered this long after the first touch.
    public const int AttemptGraceMs = 8000;
    // Minimum time between photos triggered by touching without entering a password.
    public const int AttemptCooldownMs = 20000;
    public const int MaxWrong = 5;
    public const int PenaltySeconds = 30;

    public static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PawsOff");
    public static readonly string PasswordFile = Path.Combine(DataDir, "password.dat");
    public static readonly string PhotoDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "PawsOff");
}

// UI text: Turkish when the Windows display language or region is Turkish, English otherwise.
static class L
{
    static readonly bool Turkish = IsTurkish(CultureInfo.CurrentUICulture) || IsTurkish(CultureInfo.CurrentCulture);

    static bool IsTurkish(CultureInfo c) { return c.TwoLetterISOLanguageName == "tr"; }

    public static string T(string english, string turkish) { return Turkish ? turkish : english; }
}

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Length > 0 && args[0] == "/camera") { TestCamera(); return; }

        bool first;
        using (var mutex = new Mutex(true, "PawsOff_SingleInstance", out first))
        {
            if (!first) return;

            bool change = args.Length > 0 && args[0] == "/password";
            if (change || !Password.Exists())
            {
                using (var f = new SetupForm())
                    if (f.ShowDialog() != DialogResult.OK) return;
                if (change) return;
            }

            var locker = new Locker();
            locker.Run();
        }
    }

    static void TestCamera()
    {
        try
        {
            string file = Task.Run(() => Camera.Capture("test")).Result;
            Process.Start("explorer.exe", "/select," + (char)34 + file + (char)34);
        }
        catch (Exception ex)
        {
            Exception e = ex;
            while (e.InnerException != null) e = e.InnerException;
            MessageBox.Show(L.T("The camera did not work:", "Kamera çalışmadı:") + Environment.NewLine + Environment.NewLine + e.Message +
                Environment.NewLine + Environment.NewLine + L.T(
                    "Check that desktop apps are allowed under Settings > Privacy > Camera.",
                    "Ayarlar > Gizlilik > Kamera altında masaüstü uygulamalarına izin verildiğini kontrol et."),
                "PawsOff", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

static class Password
{
    const int Iterations = 100000;

    public static bool Exists() { return File.Exists(Settings.PasswordFile); }

    // Stores a salted PBKDF2 hash, never the password itself.
    public static void Save(string password)
    {
        var salt = new byte[16];
        using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(salt);
        Directory.CreateDirectory(Settings.DataDir);
        File.WriteAllText(Settings.PasswordFile,
            Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(Hash(password, salt)));
    }

    public static Func<string, bool> LoadVerifier()
    {
        string[] parts = File.ReadAllText(Settings.PasswordFile).Trim().Split(':');
        byte[] salt = Convert.FromBase64String(parts[0]);
        byte[] expected = Convert.FromBase64String(parts[1]);
        return delegate(string candidate)
        {
            byte[] actual = Hash(candidate, salt);
            int diff = actual.Length ^ expected.Length;
            for (int i = 0; i < actual.Length && i < expected.Length; i++) diff |= actual[i] ^ expected[i];
            return diff == 0;
        };
    }

    static byte[] Hash(string password, byte[] salt)
    {
        using (var k = new Rfc2898DeriveBytes(password, salt, Iterations)) return k.GetBytes(32);
    }
}

class SetupForm : Form
{
    readonly TextBox a = new TextBox(), b = new TextBox();

    public SetupForm()
    {
        Text = L.T("PawsOff - set password", "PawsOff - şifre belirle");
        Font = new Font("Segoe UI", 10);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(16) };
        a.Width = b.Width = 320;
        a.UseSystemPasswordChar = b.UseSystemPasswordChar = true;
        var ok = new Button { Text = L.T("Save", "Kaydet"), AutoSize = true, Margin = new Padding(3, 12, 3, 3) };
        ok.Click += delegate { Save(); };
        p.Controls.Add(new Label { Text = L.T("New password (at least 4 characters)", "Yeni şifre (en az 4 karakter)"), AutoSize = true });
        p.Controls.Add(a);
        p.Controls.Add(new Label { Text = L.T("Repeat password", "Şifre tekrar"), AutoSize = true });
        p.Controls.Add(b);
        p.Controls.Add(ok);
        Controls.Add(p);
        AcceptButton = ok;
    }

    void Save()
    {
        if (a.Text.Length < 4) { MessageBox.Show(this, L.T("The password must be at least 4 characters.", "Şifre en az 4 karakter olmalı.")); return; }
        if (a.Text != b.Text) { MessageBox.Show(this, L.T("The passwords do not match.", "Şifreler aynı değil.")); return; }
        Password.Save(a.Text);
        DialogResult = DialogResult.OK;
    }
}

class LockForm : Form
{
    public string Message = "", Dots = "", Hint = "";

    public LockForm(Rectangle bounds)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Bounds = bounds;
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(16, 18, 24);
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        float u = ClientSize.Height / 100f;
        int mid = ClientSize.Height / 2;
        Line(e.Graphics, "Paws off!", 5f * u, Color.White, mid - 16 * u);
        Line(e.Graphics, Dots.Length == 0 ? L.T("Type the password and press Enter", "Şifreyi yazıp Enter'a bas") : Dots, 3.2f * u,
            Color.FromArgb(190, 198, 214), mid - 3 * u);
        Line(e.Graphics, Message, 2.4f * u, Color.FromArgb(255, 138, 120), mid + 6 * u);
        Line(e.Graphics, Hint, 1.8f * u, Color.FromArgb(140, 150, 170), mid + 13 * u);
        Line(e.Graphics, L.T("Say cheese! The camera photographs unauthorized attempts",
            "Say cheese! İzinsiz denemelerde kamera fotoğraf çeker"), 1.8f * u,
            Color.FromArgb(140, 150, 170), ClientSize.Height - 8 * u);
    }

    void Line(Graphics g, string text, float px, Color color, float top)
    {
        if (text.Length == 0) return;
        using (var f = new Font("Segoe UI", px, GraphicsUnit.Pixel))
            TextRenderer.DrawText(g, text, f,
                new Rectangle(0, (int)top, ClientSize.Width, (int)(px * 1.8f)), color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    // Ignore Alt+F4 and similar; only Locker may close this window.
    public bool AllowClose;
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!AllowClose && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        base.OnFormClosing(e);
    }
}

class Locker
{
    const int VK_BACK = 8, VK_RETURN = 13, VK_CAPITAL = 0x14, VK_ESCAPE = 0x1B;
    const int VK_LSHIFT = 0xA0, VK_RSHIFT = 0xA1, VK_LCONTROL = 0xA2, VK_RCONTROL = 0xA3, VK_LMENU = 0xA4, VK_RMENU = 0xA5;

    readonly List<LockForm> forms = new List<LockForm>();
    readonly StringBuilder typed = new StringBuilder();
    readonly HashSet<int> down = new HashSet<int>();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Func<string, bool> verify = Password.LoadVerifier();

    // Keep the delegates in fields, otherwise the GC collects them and the hooks crash.
    readonly Native.HookProc keyProc, mouseProc;
    IntPtr keyHook, mouseHook;

    bool caps, checking, unlocked, sessionLocked, lockRequested;
    string message = "";
    int wrong, attempts, photoBusy, ticks;
    DateTime penaltyUntil = DateTime.MinValue, attemptStart = DateTime.MinValue, lastAttemptPhoto = DateTime.MinValue;

    public Locker()
    {
        keyProc = OnKey;
        mouseProc = OnMouse;
    }

    public void Run()
    {
        caps = (Native.GetKeyState(VK_CAPITAL) & 1) != 0;
        CoverScreens();
        InstallHooks();
        if (keyHook == IntPtr.Zero || mouseHook == IntPtr.Zero)
        {
            RemoveHooks();
            MessageBox.Show(L.T(
                "Could not block the keyboard and mouse. The computer is NOT locked; use Win+L.",
                "Klavye/fare engellenemedi. Bilgisayar KİLİTLENMEDİ; Win+L kullan."), "PawsOff");
            return;
        }
        Cursor.Hide();
        // Keep downloads, builds and other running work going; the display may still turn off.
        Native.SetThreadExecutionState(Native.ES_CONTINUOUS | Native.ES_SYSTEM_REQUIRED);

        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        timer.Interval = 250;
        timer.Tick += delegate { Tick(); };
        timer.Start();
        Refresh();
        try { Application.Run(); }
        finally
        {
            timer.Stop();
            RemoveHooks();
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            Native.SetThreadExecutionState(Native.ES_CONTINUOUS);
            Cursor.Show();
        }
        CloseForms();
        ShowSummary();
    }

    // ---- Screens ----

    void CoverScreens()
    {
        CloseForms();
        foreach (Screen s in Screen.AllScreens)
        {
            var f = new LockForm(s.Bounds);
            forms.Add(f);
            f.Show();
        }
        forms[0].Activate();
    }

    void CloseForms()
    {
        foreach (LockForm f in forms) { f.AllowClose = true; f.Close(); f.Dispose(); }
        forms.Clear();
    }

    void Refresh()
    {
        string dots = checking ? L.T("Checking...", "Kontrol ediliyor...") : new string((char)0x25CF, typed.Length);
        string hint = L.T("Keyboard: ", "Klavye: ") + InputLanguage.CurrentInputLanguage.Culture.TwoLetterISOLanguageName.ToUpperInvariant()
            + (caps ? L.T("   |   Caps Lock is on", "   |   Caps Lock açık") : "");
        foreach (LockForm f in forms)
        {
            if (f.Dots == dots && f.Message == message && f.Hint == hint) continue;
            f.Dots = dots; f.Message = message; f.Hint = hint;
            f.Invalidate();
        }
    }

    void OnDisplayChanged(object s, EventArgs e)
    {
        if (unlocked) return;
        CoverScreens();
        Refresh();
    }

    // ---- Input blocking ----

    void InstallHooks()
    {
        IntPtr m = Native.GetModuleHandle(null);
        keyHook = Native.SetWindowsHookEx(13, keyProc, m, 0);
        mouseHook = Native.SetWindowsHookEx(14, mouseProc, m, 0);
    }

    void RemoveHooks()
    {
        if (keyHook != IntPtr.Zero) Native.UnhookWindowsHookEx(keyHook);
        if (mouseHook != IntPtr.Zero) Native.UnhookWindowsHookEx(mouseHook);
        keyHook = mouseHook = IntPtr.Zero;
    }

    IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0) return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        int msg = wParam.ToInt32();
        bool up = msg == 0x202 || msg == 0x205 || msg == 0x208 || msg == 0x20C;
        if (msg != 0x200 && !up) Touched();   // 0x200: movement only, not an attempt
        // Let releases through so a button or key held before locking does not get stuck.
        return up ? Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam) : (IntPtr)1;
    }

    IntPtr OnKey(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0) return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        var k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
        int vk = (int)k.vkCode;
        bool up = (k.flags & 0x80) != 0;
        if (up)
        {
            down.Remove(vk);
            return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }
        bool repeat = !down.Add(vk);
        HandleKeyDown(vk, k.scanCode, repeat);
        return (IntPtr)1;
    }

    void HandleKeyDown(int vk, uint scan, bool repeat)
    {
        Touched();
        if (vk == VK_CAPITAL) { if (!repeat) caps = !caps; Refresh(); return; }
        if (checking || DateTime.UtcNow < penaltyUntil) return;

        if (vk == VK_RETURN) { if (!repeat && typed.Length > 0) Submit(); return; }
        if (vk == VK_ESCAPE) typed.Length = 0;
        else if (vk == VK_BACK) { if (typed.Length > 0) typed.Length--; }
        else
        {
            string text = Translate(vk, scan);
            if (text.Length > 0 && typed.Length < 64) { typed.Append(text); message = ""; }
        }
        Refresh();
    }

    string Translate(int vk, uint scan)
    {
        bool altGr = down.Contains(VK_RMENU);
        bool ctrl = down.Contains(VK_LCONTROL) || down.Contains(VK_RCONTROL);
        if (!altGr && (ctrl || down.Contains(VK_LMENU))) return "";

        var state = new byte[256];
        if (down.Contains(VK_LSHIFT) || down.Contains(VK_RSHIFT)) state[0x10] = 0x80;
        if (altGr) { state[0x11] = 0x80; state[0x12] = 0x80; }
        if (caps) state[VK_CAPITAL] = 1;
        if (vk >= 0x60 && vk <= 0x6F) state[0x90] = 1;

        var buf = new StringBuilder(8);
        int n = Native.ToUnicodeEx((uint)vk, scan, state, buf, buf.Capacity, 4, Native.GetKeyboardLayout(0));
        if (n <= 0) return "";
        string s = buf.ToString();
        if (s.Length > n) s = s.Substring(0, n);
        return s.Length > 0 && !char.IsControl(s[0]) ? s : "";
    }

    // ---- Password ----

    // Never hash inside the hook: Windows removes hooks that respond slowly.
    void Submit()
    {
        string candidate = typed.ToString();
        typed.Length = 0;
        checking = true;
        Refresh();
        TaskScheduler scheduler = TaskScheduler.FromCurrentSynchronizationContext();
        Task.Run(() => verify(candidate)).ContinueWith(t =>
        {
            checking = false;
            if (t.Status == TaskStatus.RanToCompletion && t.Result) { Unlock(); return; }
            wrong++;
            attempts++;
            message = "Nice try, buddy";
            if (wrong % Settings.MaxWrong == 0) penaltyUntil = DateTime.UtcNow.AddSeconds(Settings.PenaltySeconds);
            attemptStart = DateTime.MinValue;
            lastAttemptPhoto = DateTime.UtcNow;
            TakePhoto("wrong-password");
            Refresh();
        }, scheduler);
    }

    void Unlock()
    {
        if (unlocked) return;
        unlocked = true;
        Application.ExitThread();
    }

    // ---- Attempts and watchdog ----

    void Touched()
    {
        if (attemptStart == DateTime.MinValue) attemptStart = DateTime.UtcNow;
    }

    void Tick()
    {
        if (unlocked) return;
        DateTime now = DateTime.UtcNow;

        if (attemptStart != DateTime.MinValue && !checking
            && (now - attemptStart).TotalMilliseconds > Settings.AttemptGraceMs)
        {
            attemptStart = DateTime.MinValue;
            if ((now - lastAttemptPhoto).TotalMilliseconds > Settings.AttemptCooldownMs)
            {
                lastAttemptPhoto = now;
                attempts++;
                TakePhoto("tampering");
            }
        }

        if (now < penaltyUntil)
        {
            int left = (int)Math.Ceiling((penaltyUntil - now).TotalSeconds);
            message = L.T("Too many wrong attempts. Wait " + left + " s",
                "Çok fazla hatalı deneme. " + left + " sn bekle");
        }
        else if (penaltyUntil != DateTime.MinValue) { penaltyUntil = DateTime.MinValue; message = ""; }

        if (sessionLocked) return;

        // Ctrl+Alt+Del cannot be blocked. When it is pressed, switch to the real Windows lock so
        // Task Manager stays out of reach. A request can be lost, so repeat it on every tick until
        // Windows is really locked, even if the user has already left that screen.
        bool secure = OnSecureDesktop();
        if (secure && !lockRequested)
        {
            lockRequested = true;
            attempts++;
            TakePhoto("ctrl-alt-del");
        }
        if (lockRequested) Native.LockWorkStation();
        if (secure) return;

        uint pid;
        Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
        if (pid != (uint)Process.GetCurrentProcess().Id)
        {
            foreach (LockForm f in forms) { f.TopMost = false; f.TopMost = true; }
            Native.SetForegroundWindow(forms[0].Handle);
        }

        // Windows may have silently dropped the hooks; reinstall them periodically.
        if (++ticks % 40 == 0) { RemoveHooks(); InstallHooks(); }
        Refresh();
    }

    static bool OnSecureDesktop()
    {
        IntPtr d = Native.OpenInputDesktop(0, false, 0x0100);
        if (d == IntPtr.Zero) return true;
        Native.CloseDesktop(d);
        return false;
    }

    // Signing in to Windows proves it is the owner. This is also the way out of a forgotten password.
    void OnSessionSwitch(object s, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock) sessionLocked = true;
        else if (e.Reason == SessionSwitchReason.SessionUnlock) Unlock();
    }

    // ---- Photos ----

    void TakePhoto(string reason)
    {
        if (Interlocked.Exchange(ref photoBusy, 1) == 1) return;
        Task.Run(() =>
        {
            try { Log(reason, Camera.Capture(reason)); }
            catch (Exception ex)
            {
                Exception e = ex;
                while (e.InnerException != null) e = e.InnerException;
                Log(reason, "no photo: " + e.Message);
            }
            finally { Interlocked.Exchange(ref photoBusy, 0); }
        });
    }

    static void Log(string reason, string detail)
    {
        try
        {
            Directory.CreateDirectory(Settings.PhotoDir);
            File.AppendAllText(Path.Combine(Settings.PhotoDir, "attempts.txt"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + (char)9 + reason + (char)9 + detail + Environment.NewLine,
                Encoding.UTF8);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    void ShowSummary()
    {
        if (attempts == 0) return;
        if (MessageBox.Show(L.T(
            "Attempts while you were away: " + attempts + ". Open the folder?",
            "Sen yokken " + attempts + " deneme oldu. Klasör açılsın mı?"), "PawsOff",
            MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
        Directory.CreateDirectory(Settings.PhotoDir);
        Process.Start("explorer.exe", (char)34 + Settings.PhotoDir + (char)34);
    }
}

// Windows 10/11 camera API (WinRT MediaCapture), called through reflection
// so that building does not need the Windows SDK.
static class Camera
{
    static Type Rt(string name, string assembly)
    {
        return Type.GetType(name + ", " + assembly + ", ContentType=WindowsRuntime", true);
    }

    public static string Capture(string reason)
    {
        Directory.CreateDirectory(Settings.PhotoDir);
        Type captureType = Rt("Windows.Media.Capture.MediaCapture", "Windows.Media");
        Type settingsType = Rt("Windows.Media.Capture.MediaCaptureInitializationSettings", "Windows.Media");
        Type encodingType = Rt("Windows.Media.MediaProperties.ImageEncodingProperties", "Windows.Media");
        Type folderType = Rt("Windows.Storage.StorageFolder", "Windows.Storage");
        Type fileType = Rt("Windows.Storage.StorageFile", "Windows.Storage");

        object settings = Activator.CreateInstance(settingsType);
        PropertyInfo mode = settingsType.GetProperty("StreamingCaptureMode");
        mode.SetValue(settings, Enum.Parse(mode.PropertyType, "Video"), null);

        object folder = Wait(folderType.GetMethod("GetFolderFromPathAsync")
            .Invoke(null, new object[] { Settings.PhotoDir }), folderType);
        object jpeg = encodingType.GetMethod("CreateJpeg").Invoke(null, null);
        MethodInfo createFile = folderType.GetMethod("CreateFileAsync", new[] { typeof(string) });
        MethodInfo init = captureType.GetMethod("InitializeAsync", new[] { settingsType });
        MethodInfo shoot = captureType.GetMethod("CapturePhotoToStorageFileAsync");

        object capture = Activator.CreateInstance(captureType);
        string last = null;
        try
        {
            Wait(init.Invoke(capture, new[] { settings }), null);
            // The first frame can come out dark, so take two.
            for (int i = 1; i <= 2; i++)
            {
                string name = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "_" + reason + "_" + i + ".jpg";
                object file = Wait(createFile.Invoke(folder, new object[] { name }), fileType);
                Wait(shoot.Invoke(capture, new[] { jpeg, file }), null);
                last = Path.Combine(Settings.PhotoDir, name);
                Thread.Sleep(400);
            }
        }
        finally
        {
            var d = capture as IDisposable;
            if (d != null) d.Dispose();
        }
        return last;
    }

    // A null resultType means IAsyncAction, otherwise IAsyncOperation<resultType>.
    static object Wait(object operation, Type resultType)
    {
        Type ext = Type.GetType("System.WindowsRuntimeSystemExtensions, System.Runtime.WindowsRuntime, " +
            "Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089", true);
        string wanted = resultType == null ? "IAsyncAction" : "IAsyncOperation`1";
        foreach (MethodInfo m in ext.GetMethods())
        {
            ParameterInfo[] p = m.GetParameters();
            if (m.Name != "AsTask" || p.Length != 1 || p[0].ParameterType.Name != wanted) continue;
            MethodInfo call = resultType == null ? m : m.MakeGenericMethod(resultType);
            var task = (Task)call.Invoke(null, new[] { operation });
            if (!task.Wait(10000)) throw new TimeoutException(L.T("The camera did not respond within 10 seconds.", "Kamera 10 saniyede yanıt vermedi."));
            return resultType == null ? null : task.GetType().GetProperty("Result").GetValue(task, null);
        }
        throw new MissingMethodException("AsTask not found.");
    }
}

static class Native
{
    public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }

    public const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x00000001;
    [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
    [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder buf, int size, uint flags, IntPtr layout);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("user32.dll")] public static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] public static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
}
