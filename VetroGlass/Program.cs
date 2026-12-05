// Finestra di vetro che resta incollata sotto una skin di Rainmeter.
// Stesso principio della mod "Windows 11 Start Menu Styler": sfondo sfocato fornito da Windows
// (HostBackdropBrush) + una tinta leggera sopra. Le skin Rainmeter non possono averlo da sole
// perche' sono finestre "layered", quindi lo disegniamo in una finestra separata dietro.
//
// Uso: VetroGlass.exe "<percorso .ini della skin>" [tinta AARRGGBB, es. 15000000] [opacita' del vetro 0-100] [config Rainmeter, per il trascinamento]
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length < 1) return;
        string skin = args[0];
        uint argb = args.Length > 1 ? Convert.ToUInt32(args[1], 16) : 0x15000000;
        float opacita = args.Length > 2 ? Math.Clamp(float.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture) / 100f, 0f, 1f) : 1f;

        // una sola copia: quella nuova (es. dopo "Aggiorna skin") sostituisce la vecchia
        var me = Process.GetCurrentProcess();
        foreach (var p in Process.GetProcessesByName(me.ProcessName))
            if (p.Id != me.Id) try { p.Kill(); p.WaitForExit(2000); } catch { }

        string config = args.Length > 3 ? args[3] : null;

        Application.Run(new Vetro(skin, argb, opacita, config));
    }
}

class Vetro : Form
{
    readonly string _skin;
    readonly uint _argb;
    readonly float _opacita;
    readonly Timer _timer = new Timer { Interval = 30 };
    object _queueController;          // tiene vivo il DispatcherQueue richiesto da Composition
    Compositor _compositor;
    DesktopWindowTarget _target;
    IntPtr _skinHwnd;
    RECT _last;
    int _missing;
    readonly Rilascio _rilascio;   // null se manca il nome della config

    public Vetro(string skin, uint argb, float opacita, string config)
    {
        _skin = skin; _argb = argb; _opacita = opacita;
        if (config != null) _rilascio = new Rilascio(skin, config);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = new System.Drawing.Rectangle(-32000, -32000, 10, 10);
        _timer.Tick += (s, e) => Segui();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00200000 /* WS_EX_NOREDIRECTIONBITMAP: solo Composition, niente GDI */
                        | 0x00000080 /* WS_EX_TOOLWINDOW: non compare in Alt+Tab */
                        | 0x08000000 /* WS_EX_NOACTIVATE */;
            return cp;
        }
    }

    // i clic finiscono sulla skin che sta sopra; qui non deve mai arrivare nulla
    protected override void WndProc(ref Message m)
    {
        const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
        if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
        base.WndProc(ref m);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1, round = 2;
        DwmSetWindowAttribute(Handle, 17 /* DWMWA_USE_HOSTBACKDROPBRUSH */, ref on, 4);
        DwmSetWindowAttribute(Handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, 4); // DWMWCP_ROUND

        var opt = new DispatcherQueueOptions { dwSize = Marshal.SizeOf<DispatcherQueueOptions>(), threadType = 2, apartmentType = 2 };
        CreateDispatcherQueueController(opt, out _queueController);

        _compositor = new Compositor();
        var interop = (ICompositorDesktopInterop)Marshal.GetObjectForIUnknown(((WinRT.IWinRTObject)_compositor).NativeObject.ThisPtr);
        interop.CreateDesktopWindowTarget(Handle, false, out IntPtr targetPtr);
        _target = DesktopWindowTarget.FromAbi(targetPtr);

        var root = _compositor.CreateContainerVisual();
        root.RelativeSizeAdjustment = System.Numerics.Vector2.One;

        var sfocato = _compositor.CreateSpriteVisual();
        sfocato.RelativeSizeAdjustment = System.Numerics.Vector2.One;
        sfocato.Brush = _compositor.CreateHostBackdropBrush();
        // la sfocatura di Windows non si puo' ridurre: sotto il 100% lascia passare lo sfondo nitido
        sfocato.Opacity = _opacita;

        var tinta = _compositor.CreateSpriteVisual();
        tinta.RelativeSizeAdjustment = System.Numerics.Vector2.One;
        tinta.Brush = _compositor.CreateColorBrush(Windows.UI.Color.FromArgb(
            (byte)(_argb >> 24), (byte)(_argb >> 16), (byte)(_argb >> 8), (byte)_argb));

        root.Children.InsertAtTop(sfocato);
        root.Children.InsertAtTop(tinta);
        _target.Root = root;

        _timer.Start();
    }

    // segue posizione, dimensione e visibilita' della skin e resta subito sotto di lei
    void Segui()
    {
        if (_skinHwnd == IntPtr.Zero || !IsWindow(_skinHwnd))
            _skinHwnd = FindWindow("RainmeterMeterWindow", _skin);

        if (_skinHwnd == IntPtr.Zero || !IsWindowVisible(_skinHwnd))
        {
            if (Visible) Hide();
            if (++_missing > 100) Close(); // circa 3 secondi senza skin: Rainmeter chiuso o skin scaricata
            return;
        }
        _missing = 0;

        GetWindowRect(_skinHwnd, out RECT r);
        _rilascio?.Aggiorna(r.Left, r.Top, r.Right, r.Bottom);
        bool cambiato = !r.Equals(_last) || !Visible;
        _last = r;
        if (!Visible) Show();

        // la skin puo' essere "sempre in primo piano" o "sul desktop": ci mettiamo comunque subito dietro
        SetWindowPos(Handle, _skinHwnd, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top,
            0x0010u /* SWP_NOACTIVATE */ | (cambiato ? 0u : 0x0001u | 0x0002u) /* altrimenti solo z-order */);
    }

    #region Win32
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct DispatcherQueueOptions { public int dwSize, threadType, apartmentType; }

    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICompositorDesktopInterop
    {
        void CreateDesktopWindowTarget(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool isTopmost, out IntPtr target);
    }

    [DllImport("CoreMessaging.dll")]
    static extern int CreateDispatcherQueueController(DispatcherQueueOptions options, [MarshalAs(UnmanagedType.IUnknown)] out object controller);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    #endregion
}
