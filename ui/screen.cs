// Toneko의 Direct2D 화면 시험판. web\app.js의 그리기와 조작을 옮긴 것. 소리와 분석은 files\host.py가 돌리는 기존 엔진이 맡는다
using System; using System.Linq; using System.Net; using System.Threading; using System.Threading.Tasks; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
using System.Globalization; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;
[StructLayout(LayoutKind.Sequential)] struct F2 { public float x, y; public F2(double a, double b) { x = (float)a; y = (float)b; } }
[StructLayout(LayoutKind.Sequential)] struct F4 { public float a, b, c, d; public F4(double p, double q, double r, double s) { a = (float)p; b = (float)q; c = (float)r; d = (float)s; } }
[StructLayout(LayoutKind.Sequential)] struct M32 { public float a, b, c, d, e, f; public M32(double p, double q, double r, double s, double t, double u) { a = (float)p; b = (float)q; c = (float)r; d = (float)s; e = (float)t; f = (float)u; } }
[StructLayout(LayoutKind.Sequential)] struct RtProps { public int type, format, alpha; public float dx, dy; public int usage, level; }
[StructLayout(LayoutKind.Sequential)] struct HwndProps { public IntPtr hwnd; public int w, h, present; }
[StructLayout(LayoutKind.Sequential)] struct BmpProps { public int format, alpha; public float dx, dy; }
[StructLayout(LayoutKind.Sequential)] struct BrushProps { public int ex, ey, mode; }
[StructLayout(LayoutKind.Sequential)] struct Style { public int start, end, dash, join; public float miter; public int dashStyle; public float offset; }
[StructLayout(LayoutKind.Sequential)] struct Arc { public F2 to, size; public float angle; public int sweep, large; }
[StructLayout(LayoutKind.Sequential)] unsafe struct Run { public IntPtr face; public float size; public int count; public ushort* glyphs; public float* advances; public void* offsets; public int sideways, bidi; }

#if !SKIA   // 맥판은 mac\ui\skia.cs의 V를 쓴다
static unsafe class V {   // COM 함수를 표의 번호로 부른다
    static class Of<T> { public static readonly Dictionary<long, T> known = new Dictionary<long, T>(); public static long last; public static T fn; }   // 바로 앞에 부른 것은 표를 뒤지지 않는다
    public static T F<T>(IntPtr o, int n) where T : class {
        long p = (*(long**)o)[n]; if (Of<T>.last == p) return Of<T>.fn; T d;
        if (!Of<T>.known.TryGetValue(p, out d)) Of<T>.known[p] = d = Marshal.GetDelegateForFunctionPointer((IntPtr)p, typeof(T)) as T;
        Of<T>.fn = d; Of<T>.last = p; return d;
    }
    public static void Ok(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
}
#endif
delegate void Do0(IntPtr o); delegate int Hr0(IntPtr o); delegate int HrPP(IntPtr o, IntPtr a, out IntPtr r);
delegate void SetI(IntPtr o, int v); delegate void SetF(IntPtr o, float v); delegate void SetM(IntPtr o, ref M32 m); delegate void SetC(IntPtr o, ref F4 c);
delegate int MkHwnd(IntPtr o, ref RtProps a, ref HwndProps b, out IntPtr r); delegate int MkOut(IntPtr o, out IntPtr r);
unsafe delegate int MkStyle(IntPtr o, ref Style s, float* d, int n, out IntPtr r);
unsafe delegate int MkBmp(IntPtr o, long size, void* data, int pitch, ref BmpProps p, out IntPtr r);
unsafe delegate int MkBmpBrush(IntPtr o, IntPtr b, ref BrushProps p, void* q, out IntPtr r);
unsafe delegate int MkSolid(IntPtr o, ref F4 c, void* p, out IntPtr r);
unsafe delegate int MkCompat(IntPtr o, void* size, void* px, void* fmt, int opt, out IntPtr r);
delegate void DLine(IntPtr o, F2 a, F2 b, IntPtr br, float w, IntPtr st); delegate void DRect(IntPtr o, ref F4 r, IntPtr br, float w, IntPtr st); delegate void FRect(IntPtr o, ref F4 r, IntPtr br);
delegate void DGeo(IntPtr o, IntPtr geo, IntPtr br, float w, IntPtr st); delegate void FGeo(IntPtr o, IntPtr geo, IntPtr br, IntPtr op);
unsafe delegate void DBmp(IntPtr o, IntPtr b, ref F4 to, float a, int mode, F4* from);
delegate void DGlyphs(IntPtr o, F2 at, ref Run r, IntPtr br, int measuring); delegate void PushClip(IntPtr o, ref F4 r, int aa);
unsafe delegate int EndD(IntPtr o, void* a, void* b); delegate void Begin(IntPtr o, F2 p, int kind); delegate void AddL(IntPtr o, F2 p); delegate void AddA(IntPtr o, ref Arc a);
[UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)] unsafe delegate int MkFile(IntPtr o, string path, void* time, out IntPtr r);
delegate int MkFace(IntPtr o, int type, int n, ref IntPtr files, int index, int sim, out IntPtr r);
unsafe delegate int Glyphs(IntPtr o, uint* code, int n, ushort* g);

[StructLayout(LayoutKind.Sequential)] struct Stop { public float at; public F4 c; }
[StructLayout(LayoutKind.Sequential)] struct Two { public F2 a, b; }
[StructLayout(LayoutKind.Sequential)] struct GM_ { public int lsb; public uint adv; public int rsb, tsb; public uint h; public int bsb, vo; }
[StructLayout(LayoutKind.Sequential)] struct RR { public F4 r; public float x, y; }
unsafe delegate int MkStops(IntPtr o, Stop* s, int n, int gamma, int extend, out IntPtr r);
unsafe delegate int MkLinear(IntPtr o, ref Two p, void* b, IntPtr stops, out IntPtr r);
unsafe delegate int MkRadial(IntPtr o, void* p, void* b, IntPtr stops, out IntPtr r); unsafe delegate int OutlineOf(IntPtr o, float em, ushort* g, float* adv, F2* off, int n, int side, int rtl, IntPtr sink);
unsafe delegate void AddLs(IntPtr o, F2* p, int n);
unsafe delegate void GetFm(IntPtr o, ushort* m); unsafe delegate int GetGm(IntPtr o, ushort* g, int n, GM_* m, int side);
delegate void FRound(IntPtr o, ref RR r, IntPtr br); delegate int Resz(IntPtr o, ref Size s);
unsafe delegate int MkCompat2(IntPtr o, F2* size, void* px, void* fmt, int opt, out IntPtr r);
[StructLayout(LayoutKind.Sequential)] struct Script { public ushort id; public int shapes; }
[ComImport, Guid("688e1a58-5094-47c8-adc8-fbcea60ae92b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISource {
    [PreserveSig] int GetTextAt(int at, out IntPtr s, out int n); [PreserveSig] int GetTextBefore(int at, out IntPtr s, out int n); [PreserveSig] int GetDirection(); [PreserveSig] int GetLocale(int at, out int n, out IntPtr s); [PreserveSig] int GetNumber(int at, out int n, out IntPtr s); }
[ComImport, Guid("5810cd44-0ca0-4701-b3fa-bec5182ae4f6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISink {
    [PreserveSig] int SetScript(int at, int n, ref Script s); [PreserveSig] int SetBreaks(int at, int n, IntPtr p); [PreserveSig] int SetBidi(int at, int n, byte a, byte b); [PreserveSig] int SetNumber(int at, int n, IntPtr p); }
class Ask : ISource, ISink {   // 글자열의 문자 종류를 한 번 물어본다
    IntPtr text, locale = Marshal.StringToHGlobalUni("en-us"); int len; public List<KeyValuePair<int, Script>> runs = new List<KeyValuePair<int, Script>>(); public Ask(string s) { text = Marshal.StringToHGlobalUni(s); len = s.Length; } public void Free() { Marshal.FreeHGlobal(text); Marshal.FreeHGlobal(locale); }
    public int GetTextAt(int at, out IntPtr s, out int n) { bool ok = at < len; s = ok ? text + 2 * at : IntPtr.Zero; n = ok ? len - at : 0; return 0; } public int GetTextBefore(int at, out IntPtr s, out int n) { s = at > 0 ? text : IntPtr.Zero; n = at; return 0; } public int GetDirection() { return 0; }
    public int GetLocale(int at, out int n, out IntPtr s) { n = len - at; s = locale; return 0; } public int GetNumber(int at, out int n, out IntPtr s) { n = len - at; s = IntPtr.Zero; return 0; }
    public int SetScript(int at, int n, ref Script s) { runs.Add(new KeyValuePair<int, Script>(at, s)); return 0; } public int SetBreaks(int at, int n, IntPtr p) { return 0; } public int SetBidi(int at, int n, byte a, byte b) { return 0; } public int SetNumber(int at, int n, IntPtr p) { return 0; }
}
delegate int Analyze(IntPtr o, IntPtr src, int at, int n, IntPtr sink); delegate int GetColl(IntPtr o, out IntPtr r, int check); [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)] delegate int FindFam(IntPtr o, string name, out int i, out int ok); delegate int GetFam(IntPtr o, int i, out IntPtr r); delegate int Match(IntPtr o, int weight, int stretch, int style, out IntPtr r);
unsafe delegate int GetGlyphs_(IntPtr o, char* s, int n, IntPtr face, int side, int rtl, ref Script sc, char* locale, void* num, void* f, void* fl, int fr, int max, ushort* map, ushort* tp, ushort* g, ushort* gp, out int count);
unsafe delegate int GetPlaces(IntPtr o, char* s, ushort* map, ushort* tp, int n, ushort* g, ushort* gp, int gn, IntPtr face, float em, int side, int rtl, ref Script sc, char* locale, void* f, void* fl, int fr, float* adv, F2* off);
delegate void DRound(IntPtr o, ref RR r, IntPtr br, float w, IntPtr st);

unsafe partial class Full : Form {
#if SKIA
    static int D2D1CreateFactory(int type, ref Guid id, IntPtr opt, out IntPtr f) { return Sk.Factory(out f); } static int DWriteCreateFactory(int type, ref Guid id, out IntPtr f) { return Sk.Factory(out f); }
#else
    [DllImport("d2d1.dll")] static extern int D2D1CreateFactory(int type, ref Guid id, IntPtr opt, out IntPtr f);
    [DllImport("dwrite.dll")] static extern int DWriteCreateFactory(int type, ref Guid id, out IntPtr f);
#endif
#if !MAC
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, int f);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjectsEx(uint n, IntPtr h, uint ms, uint mask, uint flags);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int i);
#endif
    const int SB = 160, SFPS = 50, CHUNK = 1000, LOWS = 60, NB = 44, SEG = 36, STRIP = 32, END = 8192; const double CX = 334, CY = 500, PI = Math.PI, EDGE = 36, TOP = 37, GL = 64, GAP = 17, ROW = 24;
    static readonly CultureInfo inv = CultureInfo.InvariantCulture;
#if MAC
    const string SYS = "System", SYSUP = "SYSTEM";
#else
    const string SYS = "Windows", SYSUP = "WINDOWS";   // 소리가 나가는 기본 장치를 부르는 이름
#endif

    // ---------- 자료 ----------
    Dictionary<string, string> P = new Dictionary<string, string>(); string dir; int[] ramp = new int[256]; double T, PPS = 165, vuMin = -48; double[] userCols; bool dying;
    double dur { get { return D == null ? 0 : D.dur; } } float[] beats { get { return D.beats; } } byte[] wave { get { return D.wave; } } byte[] lr { get { return D.lr; } } byte[] dots { get { return D.dots; } } float[] kicks { get { return D.kicks; } } float[] lufsS { get { return D.s; } } float[] lufsM { get { return D.m; } }
    bool Ready { get { return D != null && !D.pending; } }
    string S(string k) { string v; return P.TryGetValue(k, out v) ? v : ""; }
    static double HZ(double i) { return 20 * Math.Pow(1000, (i + 0.5) / SB); }
    static readonly double[] HZS = Enumerable.Range(0, SB).Select(i => HZ(i)).ToArray(); static double BIN(double hz) { return SB * Math.Log(hz / 20) / Math.Log(1000); }
    static double Clamp(double v, double a, double b) { return Math.Max(a, Math.Min(b, v)); }
    static double[] Rgb(string h) { int v = Convert.ToInt32(h.Substring(1), 16); return new double[] { v >> 16, v >> 8 & 255, v & 255 }; }
    static double[] Mix(double[] a, double[] b, double t) { var r = new double[3]; for (int i = 0; i < 3; i++) r[i] = Math.Floor(a[i] + (b[i] - a[i]) * t + 0.5); return r; }
    static int Pack(double[] c, double al) { return (int)(al * 255 + .5) << 24 | (int)(c[0] * al + .5) << 16 | (int)(c[1] * al + .5) << 8 | (int)(c[2] * al + .5); }
    static string Fmt(double s) { return (int)(s / 60) + ":" + ((int)(s % 60)).ToString("00"); }

    Full(string home, string dir, int w, int h, string theme) {
        this.home = home; this.dir = dir; if (home != null && File.Exists(home + "/ui.txt")) foreach (var l in File.ReadAllLines(home + "/ui.txt")) { int i = l.IndexOf('='); if (i > 0) keepsake[l.Substring(0, i)] = l.Substring(i + 1); }
        double v; if (double.TryParse(Recall("volume"), NumberStyles.Float, inv, out v)) volume = Clamp(v, 0, 100); if (Array.IndexOf(MODES, Recall("mode")) >= 0) mode = Recall("mode"); view = Recall("view"); playing = Recall("playing"); this.theme = Known(theme ?? Recall("theme"));
        Text = "Toneko"; dp = DeviceDpi / 96.0; if (home == null) { ClientSize = new Size(w, h); StartPosition = FormStartPosition.Manual; Location = new Point(40, 40); } else { Size = new Size((int)(1440 * dp), (int)(850 * dp)); MinimumSize = new Size((int)(800 * dp), (int)(480 * dp)); Icon_(); } ImeMode = ImeMode.Disable; AllowDrop = home != null; if (home != null) StartPosition = FormStartPosition.CenterScreen;
        SetStyle(ControlStyles.Opaque | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true); seek.changed = Filter; Actions(); Colors(); Setup(); Sized(); modal = new System.Windows.Forms.Timer { Interval = 15 }; modal.Tick += (o, e) => { if (Ms() - drawnAt > 12) Frame_(); };
        SizeChanged += (o, e) => { if (WindowState == FormWindowState.Minimized) { if (!lost && frames > 0) Trim(0); return; } if (ClientSize.Width > 0) try { Sized(); } catch (COMException x) { if (!Gone(x.ErrorCode)) throw; lost = dirty = true; } };
        MouseMove += (o, e) => Moved(e); MouseLeave += (o, e) => { mx = my = px = py = -1; Hover(null); dirty = true; }; MouseDown += (o, e) => Down(e); MouseUp += (o, e) => Up(e); MouseDoubleClick += (o, e) => Twice(e); MouseWheel += (o, e) => Wheel_(e); KeyUp += (o, e) => { if (moving != null && moving.on) { moving.copy = (ModifierKeys & Keys.Control) != 0; TrackDrag(); } }; Deactivate += (o, e) => { if (home == null) return; EndDrag(); if (grip) { grip = false; dragging = null; slotDrag = -1; } CloseMenu(0); HideTip(); EndComp(); dirty = true; };
        DragEnter += (o, e) => Over(e); DragOver += (o, e) => Over(e); DragLeave += (o, e) => { dropAt = -1; dropping = false; dirty = true; }; DragDrop += (o, e) => Dropped(e);
        FormClosing += (o, e) => { dying = true; Unmark(); KeepPos(); Hide(); };
    }
#if MAC
    void Icon_() { } void Unmark() { }
#else
    void Icon_() { using (var i = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico")) if (i != null) base.Icon = new System.Drawing.Icon(i); } void Unmark() { RemoveProp(Handle, MARK); }
#endif
    void Theme(string id) { theme = Known(id); Remember("theme", theme); Colors(); foreach (var t in tiles.Values) Marshal.Release(t); tiles.Clear(); DropStage(); Sized(); Wake(); }
    double awake, settle; protected override bool ShowWithoutActivation { get { return Environment.GetEnvironmentVariable("TONEKO_PORT") != null; } } void Wake(double ms = 0) { dirty = true; awake = Math.Max(awake, Ms() + ms); }

    // ---------- 배치 (app.js의 layout) ----------
    double scale, ox, oy, W, H, LW, LR, LB, rx, ry, rk, GM, MR, GR, GE, BW, BH, PT, R1, MT, RM, NX, NY, SY, SH, RANGEX, QX, QW, QT, QG, DX, DE, DT, DH, LX, LY, LWD, LH; double[] MID, SUB; string place; double mx = -1, my = -1, scroll; bool dirty = true;
    static readonly string[] MN = { "wide", "mid", "tall" }; static readonly double[][] MS = { new double[] { 1792, 1058 }, new double[] { 1792, 1272 }, new double[] { 1240, 1462 } };
    void Layout_() {
        Func<int, double> fit = m => Math.Min(W / (MS[m][0] + 2 * EDGE), H / (MS[m][1] - TOP + 2 * EDGE));
        int p = 0; for (int m = 1; m < 3; m++) if (fit(m) >= fit(p) - 1e-9) p = m; place = MN[p]; scale = fit(p);
        double w = MS[p][0], h = MS[p][1], EX = W / scale - w - 2 * EDGE, EY = H / scale - (h - TOP) - 2 * EDGE, end = h + EY; bool tall = p == 2;
        ox = (EDGE - GL) * scale; oy = (EDGE - TOP) * scale; LB = p == 0 ? EY : p == 1 ? -110 + EY * 0.6 : 80 + EY * 0.6;
        double most = (336 + LB / 2) / 274, lx = Math.Min(EX * (tall ? 0.45 : 0.28), 540 * (most - 1)), lend = p == 0 ? Math.Min(70, EY * 0.5) : 0; var c = Cuts();
        LW = 540 + lx + lend; double g0 = GL + LW + 60, right = tall ? g0 + 640 + EX - lx : GL + w + EX; if (p > 0) { LB += c[5] = Clamp(c[5], Math.Min(0, -220 - LB), Math.Max(0, end - 1342 - LB)); most = (336 + LB / 2) / 274; }
        LW += c[0] = Clamp(c[0], Math.Min(0, 480 - LW), Math.Max(0, right - (tall ? 560 : 986) - g0));
        LR = GL + LW; rx = GL + LW / 2; ry = 483 + LB / 2; rk = Math.Min(LW / 540, most); GM = LR + 60; double mx_ = (EX - lx) * 0.45, mid = 0, low = 0;
        if (tall) { GR = GM; GE = MR = right; } else { double m0 = g0 + 520 + mx_; GE = right; MR = m0 + (c[1] = Clamp(c[1], GM + 440 - m0, GE - 546 - m0)); low = m0 + (c[6] = Clamp(c[6], GM + 440 - m0, GE - 446 - m0)); mid = Math.Max(m0, GM + 520); GR = MR + 46; }
        MID = new double[5]; for (int i = 0; i < 5; i++) MID[i] = GM + i * (MR - GM) / 5; SPECX = tall ? MID[4] : GM + 4 * (mid - GM) / 5; BW = (GE - GR - 36 - 3 * GAP + 1) / 3; SUB = new double[3]; for (int i = 0; i < 3; i++) SUB[i] = GR + i * (BW + GAP);
        double more = end - (tall ? h : 1058); R1 = Math.Floor(more * (tall ? 0.3 : 0.4) / 24) * 24; RM = tall ? more * 0.2 : R1; PT = tall ? 44 : 0; MT = tall ? 444 + R1 : 0; NX = GR; NY = PT; SY = tall ? 924 + R1 + RM : 480 + R1;
        if (p != 1) { ry = (tall ? 80 + MT : SY) - 4.8; if (tall && c[5] < 0) ry = Math.Min(ry, 483 + LB / 2); rk = Math.Min(rk, (ry - 147) / 274); }
        double left = more - R1 - (tall ? RM : 0), R2 = left * 0.5; SH = 176 + R2; RANGEX = tall ? GE - 169 : mid + 46; DE = GE; DT = SY + 312 + R2;
        Func<double, double, double, double> rows = (v, lo, hi) => Clamp(Math.Round(v / 24) * 24, Math.Ceiling(lo / 24) * 24, Math.Floor(hi / 24) * 24);   // 목록에 줄이 잘려 보이지 않게 한 줄 높이씩
        if (tall) { c[2] = rows(c[2], -72 - R1, RM + 48); R1 += c[2]; RM -= c[2]; MT = 444 + R1; c[3] = Clamp(c[3], -48 - RM, SH - 120); RM += c[3]; SY += c[3]; SH -= c[3]; } else { c[2] = rows(c[2], -48 - R1, SH - 120); R1 += c[2]; RM = R1; SY += c[2]; SH -= c[2]; }
        c[4] = Clamp(c[4], 120 - SH, end - 226 - DT); SH += c[4]; DT += c[4]; BH = 150 + RM; DH = end - DT - 84; DX = p == 0 ? low + 46 : GM; FOOT = end + 17.5; cutNow = c;
        if (p == 0) { QX = GM; QW = low - GM; QT = DT; } else { QX = GL; QW = LW; QT = 1116 + LB; } QG = (end - QT - 66) / 5; LX = GM; LY = 120 + PT; LWD = MR - GM; LH = 240 + R1;
    }
    // ---------- 섹션 크기. 섹션 사이의 틈을 끌어 옮긴 만큼을 창 모양마다 따로 적어 둔다 ----------
    double SPECX, FOOT, cutFrom, cutWas; double[] cutNow; int cutting = -1; string cutOld; bool cutDirty;   // 0 왼쪽 열, 1 PLAYLIST|METER, 2 PLAYLIST 아래, 3 METER 아래(tall), 4 SPECTROGRAM 아래, 5 재생 버튼 아래, 6 METADATA|DOTS
    double[] Cuts() { var c = new double[7]; string s = Recall("cut_" + place); if (s != null) { var v = s.Split(','); double q; for (int i = 0; i < 7 && i < v.Length; i++) if (double.TryParse(v[i], NumberStyles.Float, inv, out q) && Math.Abs(q) < 1e5) c[i] = q; } return c; }
    bool Cut_ { get { return new[] { "wide", "mid", "tall" }.Any(p => !string.IsNullOrEmpty(Recall("cut_" + p))); } }
    void PutCut(int k, double v) { var c = Cuts(); c[k] = Math.Round(v * 10) / 10; keepsake["cut_" + place] = c.All(q => q == 0) ? "" : string.Join(",", c.Select(q => q.ToString(inv))); cutDirty = dirty = true; }
    void SaveCuts() { string k = "cut_" + place, v = Recall(k) ?? ""; keepsake[k] = null; Remember(k, v); }
    void Resize_() { try { Sized(); } catch (COMException x) { if (!Gone(x.ErrorCode)) throw; lost = dirty = true; } }
    void DragCut(int k, double at) { if (cutting < 0) { cutting = k; cutFrom = at; cutWas = cutNow[k]; cutOld = Recall("cut_" + place); } double v = cutWas + at - cutFrom; if (at == cutFrom && cutNow[k] == cutWas) return; double was = cutNow[k]; if (k == 2 && Math.Round(v / 24) * 24 == was) return; PutCut(k, v); }
    void EndCut(bool ok) { if (cutting < 0) return; int k = cutting; cutting = -1; if (cutDirty) { cutDirty = false; Resize_(); } if (!ok) { keepsake["cut_" + place] = cutOld ?? ""; Resize_(); } else if (Recall("cut_" + place) != cutOld) { PutCut(k, cutNow[k]); SaveCuts(); } if (light) cutDirty = true; tidy = dirty = true; }
    void ResetCuts() { foreach (var p in new[] { "wide", "mid", "tall" }) if (!string.IsNullOrEmpty(Recall("cut_" + p))) Remember("cut_" + p, ""); Resize_(); Wake(); }
    void DrawCuts() {
        bool tall = place == "tall", free = dragging == null && moving == null && boxing == null && menus.Count == 0 && !Asking; Action<int, bool, double, double, double> bar = (k, up, at, a, z) => {
            var h = up ? Hit_(at - 7, a, 14, z - a, (x, y) => DragCut(k, x), true) : Hit_(a, at - 7, z - a, 14, (x, y) => DragCut(k, y), true); h.cut = k; h.up = up; h.tip = "cut"; if (cutting >= 0 ? cutting != k : !free || Under(mx, my) != h) return;
            if (up) Line(at, a + 10, at, z - 10, Ink("sd"), 2); else Line(a + 10, at, z - 10, at, Ink("sd"), 2); };
        bar(0, true, LR + 30, 60, FOOT); if (!tall) bar(1, true, MR + 23, 60, 440 + R1); bar(2, false, 450 + PT + R1, GM - 18, GE + 18); if (tall) bar(3, false, SY - 30, GM - 18, GE + 18); bar(4, false, DT - 29, GM - 18, GE + 18); if (place == "wide") bar(6, true, DX - 23, DT - 20, FOOT); else bar(5, false, 1087 + LB, GL - 18, LR + 18);
    }
    double XL { get { return GM + 48; } } double Y0 { get { return SY + 18; } } double PX { get { return XL + (GE - XL) * 0.297; } } double YS { get { return Y0 + SH + 38; } }
    double Fy(double f) { double a = Math.Log10(specLo / 20) / 3, z = Math.Log10(specHi / 20) / 3; return Y0 + SH * (1 - (Math.Log10(f / 20) / 3 - a) / (z - a)); } bool Seen(double f) { return f > specLo * 1.1 && f < specHi * 0.95; }
    bool InList(double x, double y) { return x >= LX && x <= LX + LWD && y >= LY && y < LY + LH; }

    // ---------- 준비 ----------
    IntPtr fac, dw, win, rt, brush, round, joined, bevel, still, stillBmp, rimBrush, grooveBrush, tailBrush, inkBrush, coverBrush, fadeBrush; Dictionary<int, IntPtr> tiles = new Dictionary<int, IntPtr>();
    void Setup() {
        Guid g1 = new Guid("06152247-6f50-465a-9245-118bfd3b6007"), g2 = new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48"); V.Ok(D2D1CreateFactory(0, ref g1, IntPtr.Zero, out fac)); V.Ok(DWriteCreateFactory(0, ref g2, out dw)); round = Pen(2, 0); joined = Pen(2, 2); bevel = Pen(0, 1); Target();
    }
    void Target() {
        var a = new RtProps { format = 87, alpha = 3, dx = 96, dy = 96 }; var h = new HwndProps { hwnd = Handle, w = ClientSize.Width, h = ClientSize.Height, present = 2 }; V.Ok(V.F<MkHwnd>(fac, 14)(fac, ref a, ref h, out win)); rt = win;
        var c = new F4(0, 0, 0, 1); V.Ok(V.F<MkSolid>(rt, 8)(rt, ref c, null, out brush));
    }
    IntPtr Pen(int cap, int join) { var s = new Style { start = cap, end = cap, dash = cap, join = join, miter = 10 }; IntPtr r; V.Ok(V.F<MkStyle>(fac, 11)(fac, ref s, null, 0, out r)); return r; }
    // 그래픽 드라이버가 다시 시작되면 그때까지 만든 그림이 모두 무효가 된다. 화면을 새로 만들어 이어 간다
    bool lost; static bool Gone(int hr) { return hr == unchecked((int)0x8899000C) || hr == unchecked((int)0x88990011) || hr == unchecked((int)0x887A0005) || hr == unchecked((int)0x887A0006) || hr == unchecked((int)0x887A0007) || hr == unchecked((int)0x887A0020) || hr == unchecked((int)0x887A0026); }
    void Rebuild() { isStill = live = false; foreach (var q in tiles.Values) Marshal.Release(q); tiles.Clear(); Drop(ref context); Drop(ref brush); Drop(ref win); Target(); lightW = -1; Sized(); lost = false; }
    double trimAt = 1e18; delegate void GetDev(IntPtr o, out IntPtr d); delegate void ClearRes(IntPtr o, uint ms);
    void Trim(uint ms) { trimAt = 1e18; IntPtr c = Context(win), d; if (c == IntPtr.Zero) return; V.F<GetDev>(c, 73)(c, out d); if (d == IntPtr.Zero) return; V.F<ClearRes>(d, 7)(d, ms); Marshal.Release(d); }   // 크기나 테마가 바뀐 뒤 더는 쓰지 않는 그래픽 메모리를 돌려준다
    void Drop(ref IntPtr p) { if (p != IntPtr.Zero) Marshal.Release(p); p = IntPtr.Zero; }
    void Sized() {
        W = ClientSize.Width; H = ClientSize.Height; bool same = W == lightW && H == lightH; light = cutting >= 0 && same; hurry = !same && lightW > 0 && (modals > 0 || Ms() - sizedAt < 400); if (!same) sizedAt = Ms(); lightW = W; lightH = H; Layout_(); var z = new Size((int)W, (int)H); V.Ok(V.F<Resz>(win, 58)(win, ref z)); dirty = true; trimAt = Ms() + 1500;
        if (light) { DropStage(); Drop(ref fadeBrush); foreach (var k in kept.Values) { Marshal.Release(k.bmp); Marshal.Release(k.rt); } kept.Clear(); foreach (var k in grads.Values) Marshal.Release(k); grads.Clear(); FadeBrush(); return; }
        Drop(ref stillBmp); Drop(ref still); Drop(ref cloud); DropSofts(); Drop(ref rimBrush); Drop(ref grooveBrush); Drop(ref tailBrush); Drop(ref inkBrush); Drop(ref glowBrush); DropStage(); Drop(ref coverBrush); Drop(ref fadeBrush); foreach (var k in kept.Values) { Marshal.Release(k.bmp); Marshal.Release(k.rt); } kept.Clear(); foreach (var k in grads.Values) Marshal.Release(k); grads.Clear();
        V.Ok(V.F<MkCompat>(win, 12)(win, null, null, null, 0, out still)); V.Ok(V.F<MkOut>(still, 57)(still, out stillBmp));
        string line = S("c_line"), ink = S("c_ink"), gray = S("c_gray"); Func<string, string, double, double[]> tone = (p, q, v) => Mix(Rgb(p), Rgb(q), v);
        double[] lit = dark ? tone(line, ink, 0.7) : tone(line, "#ffffff", 0.85), low = tone(line, gray, dark ? 0.25 : 0.55), L = Rgb(line), p1 = Rgb(S("c_g1")), p2 = Rgb(S("c_g2")); Func<string, double[]> hue = q => Rgb(q[0] == '#' ? q : S("c_" + q));
        rimBrush = Conic(300, -1.15, new[] { 0, 0.05, 0.2, 0.36, 0.5, 0.62, 0.8, 0.95, 1 }, new[] { lit, lit, low, L, lit, L, low, lit, lit }, null); grooveBrush = Conic(480, -1.15, new[] { 0, 0.1, 0.4, 0.5, 0.6, 0.9, 1 }, new[] { p1, p2, p2, p1, p2, p2, p1 }, null);
        if (K == RESPECT) inkBrush = Conic(490, -PI / 2, new[] { 0, 0.25, 0.5, 0.75, 1 }, new[] { Rgb("#ffd21f"), Rgb("#ffa83a"), Rgb("#ff7f86"), Rgb("#ffa83a"), Rgb("#ffd21f") }, null);   // 노랑에서 분홍으로 물드는 고리
        else { if (K == DIVE) inkBrush = Conic(780, 0, RAINAT, RAIN, null); var at = new double[10]; var col = new double[10][]; var al = new double[10]; for (int i = 0; i <= 8; i++) { at[i] = 0.3 * i / 8; col[i] = Mix(hue(HALOK[K]), hue(BEATINK[K]), i / 8.0); al[i] = (i / 8.0) * (i / 8.0); } at[9] = 1; col[9] = col[8]; al[9] = 1; tailBrush = Conic(490, 0, at, col, al); }
        CoverBrush(); FadeBrush();
    }
    bool light, tidy; double lightW, lightH;   // 섹션 틈을 끄는 중. 창 크기는 그대로이므로 남겨 둔 것을 다시 쓴다
    bool hurry; double sizedAt = -1e9; const double SETTLE = 250; bool Rough { get { return light || hurry; } }   // hurry: 창 크기를 바꾸는 중. 그동안 배경과 그림자는 성기게 계산하고, 멈추면 제대로 다시 그린다
    void FadeBrush() {
        var bg = Rgb(S("c_bg")); var st = stackalloc Stop[2]; st[0] = new Stop { at = 0, c = new F4(bg[0] / 255, bg[1] / 255, bg[2] / 255, 0x9e / 255.0) }; st[1] = new Stop { at = 1, c = new F4(bg[0] / 255, bg[1] / 255, bg[2] / 255, 0) };
        IntPtr sc; V.Ok(V.F<MkStops>(win, 9)(win, st, 2, 0, 0, out sc)); double step = 5.95 * Clamp(DH / 182, 0.85, 1.4); var lp = new Two { a = new F2(DE - 4 - Math.Floor((DE - DX) / step) * step, 0), b = new F2(DE - 4, 0) }; V.Ok(V.F<MkLinear>(win, 10)(win, ref lp, null, sc, out fadeBrush)); Marshal.Release(sc);
    }
    void CoverBrush() {   // 화면 픽셀에 딱 맞춰 한 번만 줄인다
        Drop(ref coverBrush); if (coverData == null) return;
        double ck = scale * rk, cl = scale * (rx - 124.5 * rk) + ox, ct = scale * (ry - 124.5 * rk) + oy, fx = Math.Floor(cl), fy = Math.Floor(ct); int size = (int)Math.Ceiling(249 * ck) + 1;
        try {
            using (var ms = new MemoryStream(coverData)) using (var cover = new Bitmap(ms)) using (var bm = new Bitmap(size, size, PixelFormat.Format32bppPArgb)) {
                using (var g = Graphics.FromImage(bm)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); float l = (float)(cl - fx), t = (float)(ct - fy), z_ = (float)(249 * ck); g.DrawImage(cover, new[] { new PointF(l, t), new PointF(l + z_, t), new PointF(l, t + z_) }, new RectangleF(0, 0, cover.Width, cover.Height), GraphicsUnit.Pixel, ia); } }
                var d = bm.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); coverBrush = BmpBrush((void*)d.Scan0, size, d.Stride, 1 / ck, CX + (fx - ox - scale * rx) / ck, CY + (fy - oy - scale * ry) / ck); bm.UnlockBits(d);
            }
        } catch (ArgumentException) { coverData = null; }  // 읽을 수 없는 그림
    }
IntPtr Bmp(void* data, int w, int h, int pitch) { var p = new BmpProps { format = 87, alpha = 1, dx = 96, dy = 96 }; IntPtr b; V.Ok(V.F<MkBmp>(win, 4)(win, (long)h << 32 | (uint)w, data, pitch, ref p, out b)); return b; }
    IntPtr BmpBrush(void* data, int size, int pitch, double k, double x, double y) {
        IntPtr b = Bmp(data, size, size, pitch), r; var p = new BrushProps { mode = 1 }; V.Ok(V.F<MkBmpBrush>(win, 7)(win, b, ref p, null, out r)); Marshal.Release(b);
        var m = new M32(k, 0, 0, k, x, y); V.F<SetM>(r, 5)(r, ref m); return r;
    }
    // Direct2D에는 원뿔 그라데이션이 없어 한 번 계산한 그림을 붓으로 쓴다
    IntPtr Conic(int span, double start, double[] at, double[][] col, double[] al) {
        double k = scale * rk; int size = (int)Math.Ceiling(span * k);
#if SKIA
        var turn = Sk.Sweep(size / 2.0, start, at, col, al); var to = new M32(1 / k, 0, 0, 1 / k, CX - size / k / 2, CY - size / k / 2); V.F<SetM>(turn, 5)(turn, ref to); return turn;   // Skia는 그래픽 카드가 바로 칠한다. 그림을 들고 있지 않는다
#else
        var px = new int[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) {
            double v = (Math.Atan2(y + 0.5 - size / 2.0, x + 0.5 - size / 2.0) - start) / (2 * PI); v -= Math.Floor(v); int i = 1; while (i < at.Length - 1 && at[i] < v) i++;
            double t = (v - at[i - 1]) / (at[i] - at[i - 1]); var c = new double[3]; for (int q = 0; q < 3; q++) c[q] = col[i - 1][q] + (col[i][q] - col[i - 1][q]) * t;
            px[y * size + x] = Pack(c, al == null ? 1 : al[i - 1] + (al[i] - al[i - 1]) * t);
        }
        fixed (int* p = px) return BmpBrush(p, size, size * 4, 1 / k, CX - size / k / 2, CY - size / k / 2);
#endif
    }


void Ramp() {
        var at = new double[] { 0, 0.28, 0.5, 0.7, 0.86, 1 }; var c = S("ramp").Split(','); if (c.Length == 7) at = new[] { 0, 0.28, 0.5, 0.66, 0.75, 0.82, 0.93 }; if (K == NIHIL) at = new[] { 0, 0.42, 0.56, 0.66, 0.72, 0.78 };   // 센 소리는 음역과 상관없이 흰색
        for (int i = 0; i < 256; i++) { double v = Math.Min(i / 255.0, at[at.Length - 1]); int k = Math.Max(1, Array.FindIndex(at, p => p >= v)); ramp[i] = Pack(Mix(Rgb(c[k - 1]), Rgb(c[k]), (v - at[k - 1]) / (at[k] - at[k - 1])), 1); }
    }

static readonly double[][] ARCS = { new double[] { 152, 35, 230, 0.31 }, new double[] { 180, 230, 2400, -0.22 }, new double[] { 208, 2400, 16000, 0.16 } };
    static float[][] Envelopes(byte[] raw, int n) {
        var env = new float[3][];
        for (int k = 0; k < 3; k++) {
            int a = (int)Math.Round(BIN(ARCS[k][1])), z = (int)Math.Round(BIN(ARCS[k][2])); float[] e = new float[n], soft = new float[n]; var loud = new List<float>(); double fall = Math.Exp(-1.0 / SFPS / 0.13), slow = Math.Exp(-1.0 / SFPS / 0.2), late = 0;
            for (int f = 0; f < n; f++) { double v = 0; for (int i = a; i < z; i++) v += raw[f * SB + i]; e[f] = (float)(v / (z - a) / 255); if (e[f] > 0.1) loud.Add(e[f]); }
            loud.Sort(); double l = loud.Count > 0 ? loud[(int)(loud.Count * 0.1)] : 0, h = loud.Count > 0 ? loud[(int)(loud.Count * 0.98)] : 1, last = 0;
            for (int f = 0; f < n; f++) { double v = e[f] > 0.1 ? Clamp(0.12 + 0.88 * (e[f] - l) / (h - l + 1e-6), 0.04, 1) : 0.4 * e[f]; e[f] = (float)(last = Math.Max(v, last * fall)); soft[f] = (float)(late = Math.Max(v, late * slow)); }
            e = Punch(e); soft = Blur(soft, 0.55); for (int f = 0; f < n; f++) e[f] = (e[f] + soft[f]) / 2; env[k] = e;   // 타격감은 부드러운 움직임과 반씩
        }
        return env;
    }
    static float[] Blur(float[] x, double s) {
        int m = (int)Math.Ceiling(3 * s), n = x.Length; var w = new double[2 * m + 1]; double sum = 0; for (int i = -m; i <= m; i++) sum += w[i + m] = Math.Exp(-0.5 * i * i / (s * s)); var r = new float[n];
        for (int f = 0; f < n; f++) { double v = 0; for (int i = -m; i <= m; i++) v += w[i + m] * x[Math.Max(0, Math.Min(n - 1, f + i))]; r[f] = (float)(v / sum); } return r;
    }
    // 큰 타격은 빨리 늘고 빨리 줄어 앞뒤 차이가 크게, 작은 떨림은 고르게. 다음 소리를 미리 보고 두 칸 전부터 늘어나서 소리보다 늦지 않는다
    static float[] Punch(float[] e) {
        int n = e.Length; if (n == 0) return e; var body = Blur(e, 9); var lp = Blur(e, 4); var w = new float[n]; var x = new float[n]; var r = new float[n]; Func<int, double> big = i => Clamp((Math.Abs(e[Math.Max(0, Math.Min(n - 1, i))] - lp[Math.Max(0, Math.Min(n - 1, i))]) - 0.03) / 0.09, 0, 1);
        for (int f = 0; f < n; f++) w[f] = (float)Math.Max(big(f), Math.Max(big(f - 1), big(f + 1))); w = Blur(w, 1);
        for (int f = 0; f < n; f++) { double v = lp[f] + (e[f] - lp[f]) * w[f] * w[f] * (3 - 2 * w[f]); v = Math.Max(0, body[f] * 0.92 + 1.35 * (v - body[f])); x[f] = (float)(v > 0.8 ? 0.8 + 0.25 * Math.Tanh((v - 0.8) / 0.25) : v); }
        for (int f = 0; f < n; f++) { double a = x[f], b = x[Math.Min(n - 1, f + 1)], c = x[Math.Min(n - 1, f + 2)]; r[f] = (float)Math.Max(a, Math.Max(a + (b - a) * 0.55, a + (c - a) * 0.12)); } return Blur(r, 0.55);
    }

    // ---------- 그리기 도구 ----------
    M32 now; bool isStill, live; double alpha = 1;
    void Set(M32 m) { now = m; V.F<SetM>(rt, 30)(rt, ref m); }
    void Base() { Set(new M32(scale, 0, 0, scale, ox, oy)); }
    void Ring() { double k = scale * rk; Set(new M32(k, 0, 0, k, scale * (rx - CX * rk) + ox, scale * (ry - CY * rk) + oy)); }
    void At(double x, double y, Action draw) { Set(new M32(scale, 0, 0, scale, ox + x * scale, oy + y * scale)); draw(); Base(); }
    Dictionary<string, double[]> inks = new Dictionary<string, double[]>();
    IntPtr Rgba(double[] v, double a) { var f = new F4(v[0] / 255, v[1] / 255, v[2] / 255, a * alpha); V.F<SetC>(brush, 8)(brush, ref f); return brush; }
    IntPtr Ink(string c, double a = 1) { double[] v; if (!inks.TryGetValue(c, out v)) { string h = c[0] == '#' ? c : S("c_" + c); var q = Rgb(h.Substring(0, 7)); inks[c] = v = new[] { q[0], q[1], q[2], h.Length > 7 ? Convert.ToInt32(h.Substring(7), 16) / 255.0 : 1 }; } return Rgba(v, a * v[3]); }
    void Clear(string c) { var v = Rgb(S("c_" + c)); var f = new F4(v[0] / 255, v[1] / 255, v[2] / 255, 1); V.F<SetC>(rt, 47)(rt, ref f); V.F<SetI>(rt, 34)(rt, 1); }
    void Line(double a, double b, double c, double d, IntPtr br, double w = 1) { V.F<DLine>(rt, 15)(rt, new F2(a, b), new F2(c, d), br, (float)w, IntPtr.Zero); }
    void Rect(double x, double y, double w, double h, IntPtr br) { var r = new F4(x, y, x + w, y + h); V.F<FRect>(rt, 17)(rt, ref r, br); }
    void Frame(double x, double y, double w, double h, IntPtr br, double lw) { var r = new F4(x, y, x + w, y + h); V.F<DRect>(rt, 16)(rt, ref r, br, (float)lw, IntPtr.Zero); }
    void Circle(double r, IntPtr br, double w) { Ellipse(CX, CY, r, br, w); }
    void Ellipse(double x, double y, double r, IntPtr br, double w) { var e = new F4(x, y, r, r); V.F<DRect>(rt, 20)(rt, ref e, br, (float)w, IntPtr.Zero); }
    void Dot(double x, double y, double r, IntPtr br) { var e = new F4(x, y, r, r); V.F<FRect>(rt, 21)(rt, ref e, br); }
    void Clip(double x, double y, double w, double h, Action draw) { var b = new F4(x, y, x + w, y + h); V.F<PushClip>(rt, 45)(rt, ref b, 0); draw(); V.F<Do0>(rt, 46)(rt); }
    static F2 Polar(double a, double r) { return new F2(CX + Math.Cos(a) * r, CY + Math.Sin(a) * r); }
    class Way {   // 캔버스와 같은 이름의 선 그리기
        public IntPtr s; public bool open, fill; public double x, y; public int n; public double[] arc;   // arc: 호 하나만 그렸으면 그 호
        public void M(double a, double b) { End(false); V.F<Begin>(s, 5)(s, new F2(a, b), fill ? 0 : 1); open = true; x = a; y = b; }
        public void L(double a, double b) { n++; if (!open) { M(a, b); return; } V.F<AddL>(s, 10)(s, new F2(a, b)); x = a; y = b; }
        public void Ls(F2[] p, int k) { M(p[0].x, p[0].y); n += k; fixed (F2* q = p) V.F<AddLs>(s, 6)(s, q + 1, k - 1); }
        public void Arc(double cx, double cy, double r, double a, double z) { arc = n == 0 && !open && z > a ? new[] { cx, cy, r, a, z } : null; L(cx + Math.Cos(a) * r, cy + Math.Sin(a) * r); To(cx + Math.Cos(z) * r, cy + Math.Sin(z) * r, r, true, Math.Abs(z - a) > PI); }
        public void Back(double cx, double cy, double r, double a, double z) { L(cx + Math.Cos(a) * r, cy + Math.Sin(a) * r); To(cx + Math.Cos(z) * r, cy + Math.Sin(z) * r, r, false, Math.Abs(z - a) > PI); }
        public void Oval(double cx, double cy, double rx, double ry, double a, double z) { M(cx + Math.Cos(a) * rx, cy + Math.Sin(a) * ry); double m = (a + z) / 2; foreach (double q in new[] { m, z }) { x = cx + Math.Cos(q) * rx; y = cy + Math.Sin(q) * ry; var v = new Arc { to = new F2(x, y), size = new F2(rx, ry), sweep = 1 }; V.F<AddA>(s, 14)(s, ref v); } }
        public void To(double a, double b, double r, bool cw, bool large) { n++; var v = new Arc { to = new F2(a, b), size = new F2(r, r), sweep = cw ? 1 : 0, large = large ? 1 : 0 }; V.F<AddA>(s, 14)(s, ref v); x = a; y = b; }
        public void Turn(double x1, double y1, double x2, double y2, double r) {   // arcTo
            double ax = x - x1, ay = y - y1, bx = x2 - x1, by = y2 - y1, la = Math.Sqrt(ax * ax + ay * ay), lb = Math.Sqrt(bx * bx + by * by); ax /= la; ay /= la; bx /= lb; by /= lb;
            double d = r / Math.Tan(Math.Acos(ax * bx + ay * by) / 2); L(x1 + ax * d, y1 + ay * d); To(x1 + bx * d, y1 + by * d, r, ax * by - ay * bx < 0, false);
        }
        public void End(bool close) { if (open) V.F<SetI>(s, 8)(s, close ? 1 : 0); open = false; }
    }
    double[] lone; IntPtr Shape(Action<Way> draw, bool fill) { IntPtr g, s; V.Ok(V.F<MkOut>(fac, 10)(fac, out g)); V.Ok(V.F<MkOut>(g, 17)(g, out s)); V.F<SetI>(s, 3)(s, 1); var w = new Way { s = s, fill = fill }; draw(w); lone = w.n == 2 ? w.arc : null; w.End(fill); V.Ok(V.F<Hr0>(s, 9)(s)); Marshal.Release(s); return g; }
#if SKIA   // Skia는 호를 경로로 받으면 CPU로 칠해서 올리고, 호로 받으면 그래픽 카드가 그린다
    void Stroke(Action<Way> draw, IntPtr br, double w, IntPtr style) { IntPtr g = Shape(draw, false); if (lone == null || !Sk.Arc(rt, lone, br, (float)w, style)) V.F<DGeo>(rt, 22)(rt, g, br, (float)w, style); Marshal.Release(g); }
#else
    void Stroke(Action<Way> draw, IntPtr br, double w, IntPtr style) { IntPtr g = Shape(draw, false); V.F<DGeo>(rt, 22)(rt, g, br, (float)w, style); Marshal.Release(g); }
#endif
    void Fill(Action<Way> draw, IntPtr br) { IntPtr g = Shape(draw, true); V.F<FGeo>(rt, 23)(rt, g, br, IntPtr.Zero); Marshal.Release(g); }
    void ArcLine(double r, double a, double z, string c, double w, double al, bool cap) { if (al <= 0 || z <= a) return; if (z - a >= 2 * PI - 1e-4) { Circle(r, Ink(c, al), w); return; }
#if SKIA
        if (Sk.Arc(rt, new[] { CX, CY, r, a, z }, Ink(c, al), (float)w, cap ? round : IntPtr.Zero)) return;
#endif
        Stroke(p => p.Arc(CX, CY, r, a, z), Ink(c, al), w, cap ? round : IntPtr.Zero); }
    static readonly double[][] HALO = { new[] { 22, 0.07 }, new[] { 15, 0.1 }, new[] { 9, 0.16 }, new[] { 4, 0.26 } };
    void Glow(double r, double a, double z, string c, double w, double al) { if (!beatGlow) return; foreach (var h in HALO) ArcLine(r, a, z, c, w + h[0], h[1] * 0.1 * al, true); }

    // ---------- 글자: 글꼴에 없는 글자는 다음 글꼴에서 찾는다 ----------
    // 글꼴 번호: 0 DejaVu, 1 DejaVu 굵게, 2·3·4 Bahnschrift 400·600·700, 5·6 Segoe UI 400·600
    struct Glyph { public IntPtr face; public ushort id; public double adv; }
    class Part { public double z = 1; public IntPtr face; public ushort[] id; public float[] adv; public F2[] off; } class Shaped { public List<Part> parts = new List<Part>(); public double w; public int n; }
    Dictionary<int, Glyph> glyphs = new Dictionary<int, Glyph>(); Dictionary<string, IntPtr> faces = new Dictionary<string, IntPtr>(); Dictionary<string, Shaped>[] shaped = new Dictionary<string, Shaped>[64];
    static string First(int font) { return FONTS[font][0]; }
    IntPtr Face(string name) {
        IntPtr f, file; if (faces.TryGetValue(name, out f)) return f;
#if MAC
        string near; if (MACFONT.TryGetValue(name, out near)) { f = Face(near); if (f != IntPtr.Zero) return faces[name] = f; }
#endif
        if (name[0] == '@') {
            var q = name.Substring(1).Split('|'); IntPtr all, fam, font; int i, ok; V.Ok(V.F<GetColl>(dw, 3)(dw, out all, 0)); V.Ok(V.F<FindFam>(all, 5)(all, q[0], out i, out ok)); if (ok == 0) { Marshal.Release(all); return faces[name] = IntPtr.Zero; }
            V.Ok(V.F<GetFam>(all, 4)(all, i, out fam)); V.Ok(V.F<Match>(fam, 7)(fam, int.Parse(q[1]), q.Length > 2 ? int.Parse(q[2]) : 5, 0, out font)); V.Ok(V.F<MkOut>(font, 13)(font, out f)); Marshal.Release(font); Marshal.Release(fam); Marshal.Release(all); return faces[name] = f;
        }
        int face = 0, no = name.IndexOf('#'); if (no > 0) face = int.Parse(name.Substring(no + 1)); string file_ = no > 0 ? name.Substring(0, no) : name; bool ttc = file_.EndsWith(".ttc"); string path = name[0] == '*' ? Path.GetFullPath(dir + "/" + name.Substring(1)) : Environment.GetFolderPath(Environment.SpecialFolder.Fonts) + "\\" + file_;
        if (!ttc) path += ".ttf"; if (!File.Exists(path)) return faces[name] = IntPtr.Zero;
        V.Ok(V.F<MkFile>(dw, 7)(dw, path, null, out file)); V.Ok(V.F<MkFace>(dw, 9)(dw, ttc ? 2 : 1, 1, ref file, face, 0, out f)); Marshal.Release(file); return faces[name] = f;
    }
    IntPtr Base_(int font) { foreach (var name in FONTS[font]) { IntPtr f = Face(name); if (f != IntPtr.Zero) return f; } return Face(font == 0 || !HEAVY_.Contains(font) ? "segoeui" : "segoeuib"); }   // 그 글꼴이 없는 컴퓨터에서는 다음 것
    Glyph Find(int code, int font) {
        int key = code | font << 24; Glyph g; if (glyphs.TryGetValue(key, out g)) return g; uint u = (uint)code; ushort id = 0; bool bold = HEAVY_.Contains(font); IntPtr f = IntPtr.Zero;
        foreach (var name in FONTS[font]) { f = Face(name); if (f == IntPtr.Zero) continue; V.Ok(V.F<Glyphs>(f, 11)(f, &u, 1, &id)); if (id != 0) break; }
        if (id == 0 && code == 0x2212) { f = Face(bold ? "@Cambria Math|700" : "@Cambria Math|400"); if (f != IntPtr.Zero) V.Ok(V.F<Glyphs>(f, 11)(f, &u, 1, &id)); }  // 빼기 기호
        if (id == 0) foreach (var name in bold ? MOREB : MORE) { f = Face(name); if (f == IntPtr.Zero) continue; V.Ok(V.F<Glyphs>(f, 11)(f, &u, 1, &id)); if (id != 0) break; }
        if (id == 0 || f == IntPtr.Zero) f = Base_(font); ushort* fm = stackalloc ushort[16]; V.F<GetFm>(f, 8)(f, fm); GM_ m; V.Ok(V.F<GetGm>(f, 10)(f, &id, 1, &m, 0));
        return glyphs[key] = new Glyph { face = f, id = id, adv = (double)m.adv / fm[0] };
    }
    static int Code(string s, ref int i) { if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) return char.ConvertToUtf32(s[i], s[++i]); return s[i]; }
    // 한 번 놓아 본 글자열은 기억해 둔다. 크기 1 기준이라 어느 크기에서나 쓴다. 고정폭이 아닌 글꼴은 글자 쌍의 간격까지 Windows가 정한다
    Shaped Shape(string s, int font, bool loose = false) {   // loose: 글자 사이를 띄운 글. 붙여 쓰는 글자(ligature)를 쓰지 않는다
        int slot = font + (loose ? 32 : 0); var known = shaped[slot] ?? (shaped[slot] = new Dictionary<string, Shaped>()); Shaped r; if (known.TryGetValue(s, out r)) return r; if (known.Count > 3000) known.Clear(); r = new Shaped(); int at = 0;
        while (at < s.Length) {
            int i = at; var ids = new List<ushort>(); var adv = new List<float>(); IntPtr face = IntPtr.Zero;
            while (i < s.Length) { int j = i; Glyph q = Find(Code(s, ref j), font); if (ids.Count > 0 && (q.face != face || font >= 22 && (s[i] == ' ' || s[i - 1] == ' '))) break; face = q.face; ids.Add(q.id); adv.Add((float)q.adv); i = j + 1; }
            var p = new Part { face = face, id = ids.ToArray(), adv = adv.ToArray() }; if (font > 1 && face != Face("*DejaVuSansMono") && face != Face("*DejaVuSansMono-Bold") && face != Face("malgun") && face != Face("malgunbd")) Place(s.Substring(at, i - at), face, p, loose); double z = ZOOM[font]; if (z != 1 && face == Base_(font)) { p.z = z; for (int k = 0; k < p.adv.Length; k++) p.adv[k] *= (float)z; if (p.off != null) for (int k = 0; k < p.off.Length; k++) { p.off[k].x *= (float)z; p.off[k].y *= (float)z; } } r.parts.Add(p); r.n += p.id.Length; foreach (var v in p.adv) r.w += v; at = i;
        }
        return known[s] = r;
    }
    IntPtr analyzer;
    void Place(string s, IntPtr face, Part p, bool loose) {
        if (analyzer == IntPtr.Zero) V.Ok(V.F<MkOut>(dw, 21)(dw, out analyzer)); var ask = new Ask(s); IntPtr src = Marshal.GetComInterfaceForObject(ask, typeof(ISource)), sink = Marshal.GetComInterfaceForObject(ask, typeof(ISink)); V.Ok(V.F<Analyze>(analyzer, 3)(analyzer, src, 0, s.Length, sink)); Marshal.Release(src); Marshal.Release(sink); ask.Free();
        var ids = new List<ushort>(); var advs = new List<float>(); var offs = new List<F2>(); uint* tag = stackalloc uint[4]; tag[0] = 0x6167696c; tag[1] = 0; tag[2] = 0x67696c63; tag[3] = 0; void** feat = stackalloc void*[2]; feat[0] = tag; feat[1] = (void*)2;   // liga와 clig 끄기
        for (int k = 0; k < ask.runs.Count; k++) {
            int from = ask.runs[k].Key, len = (k + 1 < ask.runs.Count ? ask.runs[k + 1].Key : s.Length) - from, max = len * 2 + 16, n; var sc = ask.runs[k].Value; var map = new ushort[len]; var tp = new ushort[len]; var g = new ushort[max]; var gp = new ushort[max]; void* fp = feat; uint fl = (uint)len;
            fixed (char* t0 = s) fixed (ushort* m = map, q = tp, id = g, r = gp) {
                char* t = t0 + from; V.Ok(V.F<GetGlyphs_>(analyzer, 7)(analyzer, t, len, face, 0, 0, ref sc, null, null, loose ? &fp : null, loose ? &fl : null, loose ? 1 : 0, max, m, q, id, r, out n)); var a = new float[n]; var o = new F2[n];
                fixed (float* pa = a) fixed (F2* po = o) V.Ok(V.F<GetPlaces>(analyzer, 8)(analyzer, t, m, q, len, id, r, n, face, 1, 0, 0, ref sc, null, null, null, 0, pa, po)); for (int i = 0; i < n; i++) ids.Add(g[i]); advs.AddRange(a); offs.AddRange(o);
            }
        }
        p.id = ids.ToArray(); p.adv = advs.ToArray(); p.off = offs.ToArray();
    }
    double Wide(string s, double px, bool bold = false, double sp = 0, int font = -1) { var r = Shape(s, font < 0 ? Font_(bold, sp) : font, sp != 0); return r.w * px + r.n * sp; }
    double Wide0(string s, double px, bool bold = false) { return Wide(s, px, false, 0, bold ? 1 : 0); }   // 기본 테마에서의 폭. 글 뒤에 오는 것의 자리를 모든 테마에서 같게 한다
    string Fit(string s, double w, double px, bool bold = false) { return Fit(s, w, px, Font_(bold, 0)); } string Fit(string s, double w, double px, int font) { if (Wide(s, px, false, 0, font) <= w) return s; int lo = 0, hi = s.Length; while (lo < hi) { int m = (lo + hi + 1) >> 1; if (Wide(s.Substring(0, m) + "…", px, false, 0, font) <= w) lo = m; else hi = m - 1; } return s.Substring(0, lo) + "…"; }
    // kx: 가로로 늘이는 배율, max: 이 폭을 넘으면 가로로 좁힌다
    void Txt(string s, double x, double y, double px, IntPtr br, bool bold = false, double sp = 0, int align = 0, int font = -1, double kx = 1, double max = 0) {
        if (s.Length == 0) return; if (font < 0) font = Font_(bold && !(K == ARCADE && sp <= 0 && Hangul(s)), sp); var t = Shape(s, font, sp != 0); double wide = t.w * px + t.n * sp; if (max > 0 && wide * kx > max) kx = max / wide;
        if (kx != 1) { var was = now; Set(new M32(now.a * kx, 0, 0, now.d, now.e + x * now.a, now.f + y * now.d)); Run_(t, align == 0 ? 0 : -wide * (align == 1 ? 0.5 : 1), 0, px, br, sp); Set(was); return; } Run_(t, align == 0 ? x : x - wide * (align == 1 ? 0.5 : 1), y, px, br, sp);
    }
    void Run_(Shaped t, double x, double y, double px, IntPtr br, double sp) {
        var draw = V.F<DGlyphs>(rt, 29); y = (Math.Floor(y * now.d + now.f + 0.5) - now.f) / now.d;   // 글자의 밑줄 자리를 화면 픽셀에 맞춘다
        foreach (var p in t.parts) {
            int n = p.id.Length; float* adv = stackalloc float[n]; F2* off = stackalloc F2[n]; double w = 0; for (int i = 0; i < n; i++) { adv[i] = (float)(p.adv[i] * px + sp); w += adv[i]; if (p.off != null) { off[i].x = p.off[i].x * (float)px; off[i].y = p.off[i].y * (float)px; } }
            fixed (ushort* id = p.id) { var r = new Run { face = p.face, size = (float)(px * p.z), count = n, glyphs = id, advances = adv, offsets = p.off == null ? null : off }; draw(rt, new F2(x, y), ref r, br, 0); } x += w;
        }
    }
    void Outline(string s, double x, double y, double px, double sp, int font, string c, double w) {   // 글자의 테두리만
        foreach (var p in Shape(s, font, sp != 0).parts) {
            int n = p.id.Length; float* adv = stackalloc float[n]; double all = 0; for (int i = 0; i < n; i++) all += adv[i] = (float)(p.adv[i] * px + sp); IntPtr g, k; V.Ok(V.F<MkOut>(fac, 10)(fac, out g)); V.Ok(V.F<MkOut>(g, 17)(g, out k)); fixed (ushort* id = p.id) V.Ok(V.F<OutlineOf>(p.face, 14)(p.face, (float)(px * p.z), id, adv, null, n, 0, 0, k)); V.Ok(V.F<Hr0>(k, 9)(k)); Marshal.Release(k);
            var was = now; Set(new M32(now.a, 0, 0, now.d, now.e + x * now.a, now.f + y * now.d)); V.F<DGeo>(rt, 22)(rt, g, Ink(c), (float)w, joined); Set(was); Marshal.Release(g); x += all;
        }
    }

    // ---------- Time Traveler ----------
    Dictionary<string, IntPtr> grads = new Dictionary<string, IntPtr>();
    IntPtr Grad(bool down, double a, double b, params string[] c) { return down ? GradAt(0, a, 0, b, c) : GradAt(a, 0, b, 0, c); }
    IntPtr Stops_(double[] at, string[] c) { var st = stackalloc Stop[c.Length]; for (int i = 0; i < c.Length; i++) { var v = Rgba4(c[i]); st[i] = new Stop { at = at == null ? i / (c.Length - 1f) : (float)at[i], c = new F4(v[0] / 255, v[1] / 255, v[2] / 255, v[3]) }; } IntPtr sc; V.Ok(V.F<MkStops>(win, 9)(win, st, c.Length, 0, 0, out sc)); return sc; }
    IntPtr GradAt(double x0, double y0, double x1, double y1, string[] c) {   // 색을 고르게 늘어놓은 그라데이션
        string key = x0 + "|" + y0 + "|" + x1 + "|" + y1 + "|" + string.Join(",", c); IntPtr r; if (grads.TryGetValue(key, out r)) return r; IntPtr sc = Stops_(null, c); var p = new Two { a = new F2(x0, y0), b = new F2(x1, y1) }; V.Ok(V.F<MkLinear>(win, 10)(win, ref p, null, sc, out r)); Marshal.Release(sc); return grads[key] = r;
    }
    IntPtr Radial(double x, double y, double rad, double[] at, params string[] c) { IntPtr sc = Stops_(at, c), r; float* p = stackalloc float[6]; p[0] = (float)x; p[1] = (float)y; p[2] = p[3] = 0; p[4] = p[5] = (float)rad; V.Ok(V.F<MkRadial>(win, 11)(win, p, null, sc, out r)); Marshal.Release(sc); return r; }
    void Facet(string c, params double[] p) { Fill(w => { for (int i = 0; i < p.Length; i += 2) w.L(p[i], p[i + 1]); }, Ink(c)); }
    double Gap { get { return GR == GM ? 18 : 15; } }
    void Head(string no, string name, double x, double y) { if (!isStill) return; if (K > 0) { HeadK(no, name, x, y); return; } Txt(no, x, y, 14, Ink("mark"), true, 1); Txt(name, x + 36, y, 14, Ink("ink"), true, 1.5); }
    void Stats(double a, double z, double y, params string[] v) { int k = v.Length / 2; double sum = 0; for (int i = 0; i < k - 1; i++) sum += v[2 * i].Length * 9.327 - 1.5; double space = (z - a - sum) / (k - 1); for (int i = 0; i < k; i++) { Stat(v[2 * i], v[2 * i + 1], a, y); a += v[2 * i].Length * 9.327 - 1.5 + space; } }
    class Kept { public IntPtr rt, bmp; public string key; public double w, h; } Dictionary<string, Kept> kept = new Dictionary<string, Kept>();
    Kept Keep(string name, string key, double w, double h, Action draw) {
        Kept k; if (!kept.TryGetValue(name, out k)) { k = new Kept(); kept[name] = k; } if (k.key == key) return k; double cw = Math.Ceiling(w * scale), ch = Math.Ceiling(h * scale);
        if (k.w != cw || k.h != ch) { Drop(ref k.bmp); Drop(ref k.rt); var z = new F2(cw, ch); V.Ok(V.F<MkCompat2>(win, 12)(win, &z, null, null, 0, out k.rt)); V.Ok(V.F<MkOut>(k.rt, 57)(k.rt, out k.bmp)); k.w = cw; k.h = ch; }
        IntPtr main = rt; M32 was = now; double al = alpha; alpha = 1; rt = k.rt; V.F<Do0>(rt, 48)(rt); var none = new F4(0, 0, 0, 0); V.F<SetC>(rt, 47)(rt, ref none); Set(new M32(scale, 0, 0, scale, 0, 0)); draw(); V.Ok(V.F<EndD>(rt, 49)(rt, null, null)); rt = main; now = was; alpha = al; k.key = key; return k;
    }
    void Image_(IntPtr bmp, F4 to, F4 from) { V.F<DBmp>(rt, 26)(rt, bmp, ref to, 1, 1, &from); }

    // ---------- 06 BEAT ----------
    const double LEAD = 0.03;
    void Pulse(double age, double life, double power) {   // 커버에서 퍼지는 고리. 울리기 조금 전(age가 음수)에 커버 가장자리에서 배어 나와, 울리는 순간 출발해 life초 뒤에 사라진다
        if (age <= -LEAD || age >= life) return; double left = 1 - Math.Max(0, age) / life, r = 129.5 + (1 - Math.Pow(left, 1.9)) * 106, w = 1 + 4 * left * power, a = Ease((age + LEAD) / (LEAD + 0.015)) * left * power * lines; string c = K == DIVE ? "#ffffff" : K == UMBRA ? "#b8dff7" : K == FUTURE ? "#ffc4de" : theme == "bayleef" ? "#3c8c12" : theme == "coral" ? "mark" : "pink"; Glow(r, 0, 7, c, w, 0.6 * a); ArcLine(r, 0, 7, c, w, 0.5 * a, false);
    }
    double BeatAt(double t) { return BeatIn(t, beats); }
    double lines = 1, dt;
    // 세 줄로 쌓은 이름. 커버가 없는 곡에서 쓴다
    void Logo(Way w, bool pink) {
        if (pink) { double l = 10, t = -91, r = 74, b = -41, q = 25; w.M(l + q, t); w.L(r - q, t); w.Turn(r, t, r, t + q, q - 0.01); w.Turn(r, b, r - q, b, q - 0.01); w.L(l + q, b); w.Turn(l, b, l, b - q, q - 0.01); w.Turn(l, t, l + q, t, q - 0.01); w.End(true); w.M(35, 41); w.L(49, 41); w.Turn(74, 41, 74, 66, 24.99); w.Turn(74, 91, 49, 91, 24.99); w.L(35, 91); w.Turn(10, 91, 10, 66, 24.99); w.Turn(10, 41, 35, 41, 24.99); w.End(true); return; }
        w.M(-74, -91); w.L(-10, -91); w.M(-42, -91); w.L(-42, -41); w.M(-98, 25); w.Turn(-98, -25, -10, 25, 4); w.Turn(-10, 25, -10, -25, 4); w.L(-10, -25); w.M(98, -25); w.Turn(10, -25, 10, 25, 14); w.Turn(10, 25, 98, 25, 14); w.L(98, 25); w.M(10, 0); w.L(84, 0);
        w.M(-74, 41); w.L(-74, 91); w.M(-10, 41); w.L(-74, 66); w.L(-10, 91);
    }
    void Spun(double a, double z, bool zero) { double k = scale * rk, c = Math.Cos(a) * k * z, s = Math.Sin(a) * k * z, X = scale * rx + ox, Y = scale * ry + oy; Set(zero ? new M32(c, s, -s, c, X, Y) : new M32(c, s, -s, c, X - (c * CX - s * CY), Y - (s * CX + c * CY))); }
    void DrawCover() {
        double left = Math.Exp((spinAt - Ms()) / 70), turn = left > 0.0005 && left <= 1 ? -spinDir * PI * left : 0; if (turn != 0) Spun(turn, 1, false);
        if (coverBrush != IntPtr.Zero) Dot(CX, CY, 124.5, coverBrush); else { if (K != FOREST && K != UMBRA && K != FUTURE) Circle(3.2, Ink("line"), 1.6); Spun(turn, 0.78, true); if (K == NIHIL) SilverLogo(true); else if (K == FOREST) Name_("#1f241c", "", 0.84); else if (K == UMBRA) Name_("#f4f8fb", "#6fb6e4", 0.66); else if (K == FUTURE) LabelFuture(); else { Stroke(w => Logo(w, false), Ink("ink"), 4.5 / 0.78, joined); Stroke(w => Logo(w, true), Ink("pink"), 4.5 / 0.78, joined); } }
        Ring(); Circle(126.5, rimBrush, 5); Circle(129.4, Ink("line"), 1.2);
    }
    void DrawBeat(double beat) {
        bool on = Ready; string name = on ? D.key : "—", mm = on ? D.scale : "—"; Head("06", "BEAT", 64, 80); int b = (int)beat;
        if (isStill) { string k = "KEY " + name; KeyMark(); double kw = Wide0(k, 20, true); Txt(k, 96, 122, KEYPX[K], Ink(K == 0 || K == UMBRA ? "ink" : K == DIVE ? "#17151c" : K == FUTURE ? "#601986" : Lamp("KEY")), false, 0, 0, KEYF[K], K == ARCADE ? 1.15 : 1, K > 0 ? kw : 0); if (on) Txt(mm, 96 + kw + 12, 122, 14, Ink(K == DIVE ? "#5c5866" : K == UMBRA ? "#2d3a45" : "gray")); }
        Ring();
        if (isStill) {
            Glow(236, 0, 7, "pink", 1.2, 0.35); Circle(236, Ink("line"), 1.2); Platter(); Glow(126.5, 0, 7, "gray", 5, 0.5); DrawCover(); RingK(); Job j = null; bool has = songId != null && jobs.TryGetValue(songId, out j);
            if (D != null && D.pending && !(has && j.error)) Txt("ANALYZING " + (has ? j.pct : 0) + "%", CX, CY + 184, 14, Ink(K == BALLERS || K == UMBRA || K == FUTURE ? K == FUTURE ? "#ffffff" : "#d3dade" : K == DIVE ? "#ffffff" : "gray"), false, 1, 1);
        }
        if (live) {
            lines = Clamp(lines + (paused ? -dt : dt) / 0.2, 0, 1);
            Flow(beat, on);
            if (lines > 0 && on && !over) {
                if (pulse == "beat") { double len = beats[b + 1] - beats[b], at = beat % 1 * len; Pulse(at, len, 1); Pulse(at - len, len, 1); } else if (pulse == "kick") for (int k = HitAt(T + LEAD); k >= 0 && T - hits_[2 * k] < Fade_; k--) Pulse(T - hits_[2 * k], Fade_, 0.75 + (hits_[2 * k + 1] - 0.4) / 0.6 * 0.25);   // 킥 세기는 0.4~1. 약한 킥도 잘 보이게 0.75~1로 그린다
            }
            if (lines > 0 && (on || over)) {
                double whole = lines; if (K == DIVE) Lane(whole); else foreach (var s in sweeps) { lines = whole * s.al * s.past; if (lines > 0.004) Past_(s.end); lines = whole * s.al; Sweep_(s.from, s.end, s.tail); } lines = whole * stay;
                if (lines > 0) for (int k = 0; k < 3; k++) { double a = PI / 2 + k * PI * 2 / 3 + flow * ARCS[k][3], h = reach[k]; lines = whole * stay * Ease(h / 0.05); if (lines < 0.004) continue; if (K == NIHIL) { Sumi(ARCS[k][0], a - h, a + h, 0.86, 0.7, ARCK[K][k], lines, ARCS[k][3] > 0); continue; } Glow(ARCS[k][0], a - h, a + h, ARCK[K][k], 4.5, lines); ArcLine(ARCS[k][0], a - h, a + h, ARCK[K][k], 4.5, lines, true); }
                lines = whole;
            }
            if (K == BALLERS) Deck();
            for (int i = 0; i < 4; i++) { double a = i * PI / 2 - PI / 2; F2 p = Polar(a, 230), z = Polar(a, 243); Line(p.x, p.y, z.x, z.y, Ink(K == DIVE || K == UMBRA || K == FUTURE ? "#ffffff" : "ink"), 2); string d = (i + 1).ToString(); double nx = i == 1 ? CX + 262 : i == 3 ? CX - 262 : CX, ny = i == 0 ? CY - 255 : i == 2 ? CY + 269 : CY + 7; lit_[i] = on && !paused && i == b % 4 ? 1 : Math.Max(0, lit_[i] - dt / 0.22);   // 지나간 박자의 숫자는 짧게 옅어진다
                for (int k = lit_[i] < 1 ? 0 : 1; k < (lit_[i] > 0 ? 2 : 1); k++) { IntPtr c = k == 0 ? Ink(K == UMBRA ? "#2d3a45" : K == FUTURE && i % 2 == 1 ? "#ffffff" : "gray") : Ink(K == FUTURE && i % 2 == 1 ? "#f7ee13" : LIT[K], Ease(lit_[i])); if (K == NIHIL) Pen(d, nx - PenWide(d, 15, 0) / 2, ny, 15, c, 0); else Txt(d, nx, ny, 20, c, false, 0, 1); } }
        }
        Base(); string bar = "—", tempo = "—"; if (on) { int m = Math.Max(0, b - 4), e = Math.Min(beats.Length - 1, b + 4); bar = (b / 4 + 1) + "." + (b % 4 + 1); tempo = (60.0 * (e - m) / (beats[e] - beats[m])).ToString("0.0", inv); } Stats(GL, GL + LW * 0.737, 900 + LB, "KEY", name, "SCALE", mm, "BAR", bar, "TEMPO", tempo);
    }
    double[] lit_ = new double[4];
    void Past_(double end) {   // 마디가 바뀐 뒤 제자리에서 옅어지는 지난 마디의 원
        double z = 1.5 * PI; if (K == NIHIL) { Sumi(236, -PI / 2, z, 1, 0.55, "#ffffff", (beatTail ? 0.42 : 0.95) * lines, false); return; } if (z - end < 0.004) return; Glow(236, end, z, HALOK[K], 5, lines);
        if (K == RESPECT) { V.F<SetF>(inkBrush, 4)(inkBrush, (float)lines); Stroke(p => p.Arc(CX, CY, 236, end, z), inkBrush, 5, IntPtr.Zero); } else ArcLine(236, end, z, beatTail ? HALOK[K] : BEATINK[K], 5, (beatTail ? 0.45 : 1) * lines, false);
    }
    void Sweep_(double top, double end, double tail) {
        if (K == NIHIL) { Enso(top, end, tail); return; } string ink = BEATINK[K], halo = HALOK[K]; Glow(236, top, end, halo, 5, lines);
        if (K == RESPECT) { if (end > top) { V.F<SetF>(inkBrush, 4)(inkBrush, (float)lines); Stroke(p => p.Arc(CX, CY, 236, top, end), inkBrush, 5, round); } } else if (beatTail) { ArcLine(236, top, end, halo, 5, 0.45 * lines, true); Tail(tail, end); } else ArcLine(236, top, end, ink, 5, lines, true);
        if (beatTail) { var tip = Polar(end, 236); Note_(tip.x, tip.y); }
    }

    // 곡이 바뀔 때 선을 잇는다. 안쪽 세 선은 멈추지 않고 계속 돌며 길이만 바뀌고, 박자 선은 옛것이 가던 쪽으로 흘러 나가면서 새것이 위에서 자라난다
    class Swp { public double from, end, tail, al = 1, past, end0, tail0, pace, al0, past0, age; }
    const double LEAVE = 0.45, GROW = 0.5, HOLD = 0.6; bool over; double flow, flowOff, pace = 2, wait, born = 99, calm = 99, stay = 1; double[] reach = { 0, 0, 0 }; List<Swp> gone = new List<Swp>(), sweeps = new List<Swp>(); Swp newest;
    double wasT, wasBeat, flowMs, skew, tailSkew, movedAge = 9, passed = 1; long bar_;
    static double Ease(double q) { q = Clamp(q, 0, 1); return q * q * (3 - 2 * q); }
    void HandOver() {   // 소리가 다른 곡으로 넘어갔다. 새 곡의 박자가 올 때까지 옛 움직임을 잇는다
        if (over) return; over = true; wait = 0; if (newest == null) { stay = 0; return; } if (lines > 0) gone.Add(new Swp { end0 = newest.end + PI / 2, tail0 = newest.tail, al0 = newest.al, past0 = newest.past, pace = pace * PI / 2 }); newest = null;
    }
    void Flow(double beat, bool on) {
        // 재생 위치를 옮겼으면 선이 있던 자리에서 새 자리로 이어 간다
        double top = -PI / 2, ms = Ms(), real = (ms - flowMs) / 1000, most = PI * (K == DIVE ? 0.5 : 0.6); flowMs = ms; bool moved = newest != null && on && !over && (Math.Abs(T - wasT - (paused || !alive ? 0 : real)) > 0.12 || Math.Abs(beat - wasBeat) > 0.3 + real * 6); wasT = T; wasBeat = beat;
        if (moved) { flowOff = flow - beat; calm = 0; skew = newest.end - top - beat % 4 * PI / 2; tailSkew = newest.tail - Math.Min(beat * PI / 2, most); movedAge = 0; } else movedAge += dt;
        if (over && on && loading == null && (aId == songId || busy == 0) && (alive || paused || wait > 1)) { over = false; born = calm = 0; flow += dt * pace; flowOff = flow - beat; }
        else if (over) { wait += dt; flow += dt * pace; }
        else if (on) { int b = (int)beat; pace = Clamp(1 / Math.Max(0.01, beats[b + 1] - beats[b]), 0.5, 6); if (!paused && T < beats[0]) { flow += dt * pace; flowOff = flow - beat; } else flow = beat + flowOff; born += dt; }   // 첫 박 전에도 멈춰 서지 않는다
        bool full = on && !over && n > 1; calm = full ? calm + dt : 0; if (!over || wait > HOLD) stay = Clamp(stay + (full ? dt / 0.25 : -dt / 0.3), 0, 1);
        double f = full ? Clamp(T * SFPS, 0, n - 1.001) : 0, slow = 0.12 * (1 - Ease(calm / 0.6)), near = slow > 0.001 ? 1 - Math.Exp(-dt / slow) : 1; int fi = (int)f;
        // 길이는 그 음역의 소리 크기이고 0부터 시작한다. VU 미터가 비면 세 선도 0이고, 미터가 12dB 차오르는 동안 제 길이가 된다
        double low = VuLow, heard = Clamp((10 * Math.Log10(Math.Max(vms[0], vms[1]) + 1e-9) - low) / 12, 0, 1); for (int k = 0; k < 3; k++) { double v = full ? env[k][fi] + (env[k][fi + 1] - env[k][fi]) * (f - fi) : 0, to = 1.4 * v * heard; reach[k] = near < 1 ? reach[k] + (to - reach[k]) * near : to; }
        sweeps.Clear(); for (int i = gone.Count - 1; i >= 0; i--) { var g = gone[i]; g.age += dt; if (g.age >= LEAVE) { gone.RemoveAt(i); continue; } double q = Ease(g.age / LEAVE), tip = g.end0 + g.pace * g.age; g.end = top + tip; g.from = top + tip * q; g.tail = g.tail0 * (1 - q); g.al = g.al0 * (1 - Ease(g.age / LEAVE * 2 - 1)); g.past = g.past0 * (1 - Ease(g.age / 0.25)); sweeps.Add(g); }
        if (!on || over) return; double grow = Ease(born / GROW), rest = 1 - Ease(movedAge / 0.4); if (newest == null) { newest = new Swp(); bar_ = (long)(beat / 4); passed = 1; skew = tailSkew = rest = 0; }
        double at = beat * PI / 2 + skew * rest; long bar = (long)Math.Floor(at / (2 * PI) + 1e-9); if (!moved && bar > bar_ && beat >= 4) passed = 0; else if (!paused) passed = Math.Min(1, movedAge < 1 ? passed + dt / 0.6 : Math.Max(passed, (at * 2 / PI - bar * 4) / 3.9)); bar_ = bar;   // 마디가 바뀌면 지난 원은 한 마디 내내 제자리에서 옅어진다
        newest.from = top; newest.end = top + Math.Max(0, at - bar * 2 * PI) * grow; newest.tail = Math.Max(0, Math.Min(beat * PI / 2, most) + tailSkew * rest) * grow; newest.al = Ease(born / 0.25); newest.past = (1 - Ease(passed)) * (1 - 0.55 * Ease(passed * 3.9 / 0.8)); sweeps.Add(newest);   // 첫 박에 먼저 연해져 새 선과 구별된다
    }
    void Tail(double len, double end) {
        double start = end - len; if (len <= 0.01) return; double k = scale * rk; int size = (int)Math.Ceiling(490 * k);
        double c = Math.Cos(start) / k, s = Math.Sin(start) / k, h = size / 2.0; var m = new M32(c, s, -s, c, CX - c * h + s * h, CY - s * h - c * h); V.F<SetM>(tailBrush, 5)(tailBrush, ref m); V.F<SetF>(tailBrush, 4)(tailBrush, (float)lines);
        Fill(p => { for (int side = 1; side >= -1; side -= 2) for (int j = 0; j <= 24; j++) { int i = side > 0 ? j : 24 - j; var v = Polar(start + len * i / 24, 236 + side * (2.5 + 2.5 * i * i / 576.0)); p.L(v.x, v.y); } }, tailBrush);
    }

    // ---------- 01 PLAYLIST ----------
    static readonly double[] LEAST = { 110, 62, 50, 46, 58 };
    void PushEdges(double[] b, int k) { double lo = GM, hi = MR; for (int i = 0; i <= k; i++) lo += LEAST[i]; for (int i = k + 1; i < 5; i++) hi -= LEAST[i]; b[k] = Clamp(b[k], lo, hi); for (int i = k - 1; i >= 0; i--) b[i] = Math.Min(b[i], b[i + 1] - LEAST[i + 1]); for (int i = k + 1; i < 4; i++) b[i] = Math.Max(b[i], b[i - 1] + LEAST[i]); }
    double[] Edges() { if (userCols == null) return new[] { MID[2] - 7, MR - 194, MR - 136, MR - 80 }; var b = new[] { GM + userCols[0] * (MR - GM), MR - userCols[1], MR - userCols[2], MR - userCols[3] }; PushEdges(b, 3); PushEdges(b, 0); return b; }
    int sizing = -1; double sizeX; double[] sizeFrom, sizeWas;
    void DragEdge(int k, double x) { if (sizing < 0) { sizing = k; sizeX = x; sizeFrom = Edges(); sizeWas = userCols; } if (x == sizeX && userCols == sizeWas) return; var b = (double[])sizeFrom.Clone(); b[k] += x - sizeX; PushEdges(b, k); userCols = new[] { (b[0] - GM) / (MR - GM), MR - b[1], MR - b[2], MR - b[3] }.Select(v => Math.Round(v * 1e4) / 1e4).ToArray(); }
    void EndSizing(bool ok) { if (sizing < 0) return; sizing = -1; dirty = true; if (!ok) userCols = sizeWas; else if (userCols != sizeWas) Setting("cols", userCols.Cast<object>().ToList()); }
    void DrawPlaylist() {
        if (isStill) DrawList(); int i = view == playing && songId != null ? At(songId) : -1;
        Stats(GM, MID[4], 398 + PT + R1, "TRACK", songs.Count > 0 ? (i < 0 ? "—" : (i + 1).ToString()) + "/" + songs.Count : "—", "TOTAL", total >= 3600 ? (int)(total / 3600) + ":" + Fmt(total % 3600).PadLeft(5, '0') : Fmt(total), "TIME", Fmt(T), "REMAIN", D != null ? "−" + Fmt(dur - T) : "—", "QUEUE", queue.Count > 0 ? queue.Count.ToString() : "—");
    }
    double nameX, nameW;
    void DrawList() {
        Head("01", "PLAYLIST", GM, 80 + PT);
        if (lists.Count > 0) { string name = Fit(ListOf(view).name, 150, 13) + " ▾"; double nw = Wide(name, 13); Txt(name, MR, 80 + PT, 13, Ink("gray"), false, 0, 2); if (view != playing && songId != null) Dot(MR - Wide0(name, 13) - 10, 76 + PT, 3, Ink("teal")); nameX = MR - 4 - nw; nameW = nw + 10; Hit_(nameX, 62 + PT, nameW, 26, (a, b) => ShowMenu(ux, uy, ListMenu(), 0, 0)); }
        double[] E = Edges(), cols = { E[2] - 14, E[3] - 14, MR - 12 }; double x = LX, y = LY, w = LWD, h = LH, AX = E[0] + 7, AR = E[1], hy = 108 + PT; bool files = FileCols;
        if (K == ARCADE) { string[] tabs = { "title", "artist", "dur", files ? "ext" : "key", files ? "kbps" : "bpm" }; double[] b = { x, E[0], E[1], E[2], E[3], MR }; for (int i = 0; i < 5; i++) Tab_(b[i] + (i > 0 ? 1.5 : 0), 94 + PT, b[i + 1] - (i < 4 ? 1.5 : 0), sortKey == tabs[i]); }
        Action<string, string, double, int, double, double> head = (t, k, tx, align, hx, hw) => { bool on = sortKey == k; Txt(t + (on ? sortDir > 0 ? " ▴" : " ▾" : ""), tx, hy, 11, Ink(K == ARCADE ? on ? "#04222a" : "#d2eaf6" : on ? "mark" : "gray"), false, 1, align); if (songs.Count > 1) Hit_(hx, 94 + PT, hw, 22, (a, b) => SortBy(k)); };
        head("TITLE", "title", x + 30, 0, x + 24, 58); head("ARTIST", "artist", AX, 0, AX - 6, Math.Min(80, AR - AX)); head("TIME", "dur", cols[0], 2, cols[0] - 50, 56); head(files ? "EXT" : "KEY", files ? "ext" : "key", cols[1], 2, cols[1] - 46, 52); head(files ? "KBPS" : "BPM", files ? "kbps" : "bpm", cols[2], 2, cols[2] - 66, 72);
        for (int i = 0; i < 4; i++) { int k = i; double ex = E[i]; bool on = sizing >= 0 ? sizing == i : dragging == null && moving == null && boxing == null && mx >= ex - 6 && mx <= ex + 6 && my >= 92 + PT && my <= 116 + PT; Hit_(ex - 6, 92 + PT, 12, 24, (a, b) => DragEdge(k, a), true).edge = true; if (on) Line(ex, 97 + PT, ex, sizing >= 0 ? y + h : 112 + PT, Ink("sd"), 1.4); }
        Line(x, y - 4, x + w, y - 4, Ink("line"), 1.4); double m = MaxScroll; scroll = Clamp(scroll, 0, m);
        Clip(x - 1, y, w + 2, h, () => {
            int first = (int)(scroll / ROW), last = Math.Min(songs.Count, first + (int)Math.Ceiling(h / ROW) + 1); if (seenFrom != first || seenTo != last || seenIn != songs) { seenFrom = first; seenTo = last; seenIn = songs; Forget(Look()); } int over = moving == null && boxing == null && menus.Count == 0 && InList(mx, my) ? (int)Math.Floor((my - y + scroll) / ROW) : -1;
            for (int i = first; i < last; i++) {
                var r = songs[i]; double ry_ = y + i * ROW - scroll, ty = ry_ + 16.5; bool on = r.id == songId && view == playing, picked = sel.Contains(r.id); Job j; jobs.TryGetValue(r.id, out j);
                if (K == DIVE) RowDive(x, ry_, w, ROW - 1, AX, AR, on, picked, over == i); else if (on) RowK(x, ry_, w, ROW - 1); else if (picked || over == i) Rect(x, ry_, w, ROW - 1, Ink(picked ? "node" : "plot"));
                if (on && picked) Rect(x, ry_, 4, ROW - 1, Ink("ink")); if (r.id == cursor && !on) Frame(x + 0.5, ry_ + 0.5, w - 1, ROW - 2, Ink("sd"), 1);
                string top_ = K == RESPECT ? "#ffffff" : "on"; string ink = on ? top_ : "ink", dim = on ? top_ : "gray", name_ = ink, by_ = dim, mark = on ? top_ : "mark", num = "gray"; if (K == DIVE) { name_ = on ? top_ : "#17151c"; by_ = on ? "#ffffff" : "#4b4954"; ink = "#17151c"; dim = "#3a3842"; mark = "#d10069"; num = "#ffffff"; } string wrong = absent.Contains(r.id) ? "MISSING" : broken.ContainsKey(r.id) ? "ERROR" : null; double lit = wrong == null ? 1 : 0.5; int q = queue.IndexOf(r.id); if (q >= 0) Txt("Q" + (q + 1), x + 7, ty, 11, Ink(on ? top_ : "teal"), true); else if (on) Txt(paused ? "❚❚" : "▶", x + 9, ty - 0.5, 10, Ink(top_)); else Txt((i + 1).ToString("00"), x + 6, ty, i > 98 ? 9.5 : 11, Ink(num));
                Txt(Fit(r.title, (r.artist != "" ? AX - 14 : AR) - x - 30, 13, on), x + 30, ty, 13, Ink(name_, lit), on); if (r.artist != "") Txt(Fit(r.artist, AR - AX, 12), AX, ty, 12, Ink(by_, lit)); Txt(r.dur > 0 ? Fmt(r.dur) : "—", cols[0], ty, 12, Ink(ink, lit), false, 0, 2);
                if (wrong != null) Txt(wrong, cols[2], ty, 12, Ink(mark), false, 0, 2);
                else if (j != null && !j.bg && !j.error) { double bx = E[2] + 14, bw = MR - 48 - bx; Rect(bx, ry_ + 10, bw, 3, on ? Ink(top_, 0.4) : Ink("faint")); Rect(bx, ry_ + 10, bw * j.pct / 100, 3, Ink(on ? top_ : "teal")); Txt(j.pct + "%", cols[2], ty, 11, Ink(dim), false, 0, 2); }
                else { Txt(files ? r.ext : r.Key, cols[1], ty, 12, Ink(dim), false, 0, 2); Txt(!files ? r.Bpm : r.kbps > 0 ? r.kbps.ToString(inv) : "—", cols[2], ty, 12, Ink(dim), false, 0, 2); }
            }
            if (boxing != null && boxing.on) { double a = Clamp(boxing.y - scroll, y, y + h), z = Clamp(boxing.to - scroll, y, y + h), l = Clamp(Math.Min(boxing.x, mx), x, x + w), q = Clamp(Math.Max(boxing.x, mx), x, x + w); Rect(l, Math.Min(a, z), q - l, Math.Abs(z - a), Ink("teal", 0.18)); Frame(l + 0.5, Math.Min(a, z) + 0.5, Math.Max(0, q - l - 1), Math.Max(0, Math.Abs(z - a) - 1), Ink("teal"), 1); }
            int gap = moving != null ? moving.at : dropAt; if (gap >= 0) Rect(x, Clamp(y + gap * ROW - scroll - 1.5, y, y + h - 3), w, 3, Ink("teal"));
        });
        if (songs.Count == 0 && filter != "") Txt("No results", x + w / 2, y + 112, 14, Ink("gray"), false, 0, 1); else if (songs.Count == 0 && lists.Count > 0) { Txt("Drop music files or folders here", x + w / 2, y + 112, 14, Ink("gray"), false, 0, 1); Txt("Subfolders are included", x + w / 2, y + 136, 12, Ink("gray"), false, 0, 1); }
        if (m > 0) { double th = Math.Max(24, h * h / (h + m)); Rect(x + w + 6, y, 3, h, Ink("faint")); Rect(x + w + 6, y + (h - th) * scroll / m, 3, th, Ink("gray")); Hit_(x + w + 1, y, 13, h, (a, b) => { scroll = Clamp((b - y - th / 2) / (h - th) * m, 0, m); }, true); }
    }

    // ---------- 02 METER ----------
    float[] bufL = new float[END], bufR = new float[END]; double[] bars = new double[NB], peaks = new double[NB]; static int BarAt(int i) { return (int)Math.Floor(BIN(30 * Math.Pow(16000 / 30.0, i / (double)NB)) + 0.5); } static readonly int[] BARAT = Enumerable.Range(0, NB + 1).Select(BarAt).ToArray();
    double[] vms = new double[2], vpk = { -90, -90 }, vhold = new double[2]; double tpMax, rmsMax, levAt = -1; List<double[]> runs = new List<double[]>();
    void Fold(double[] run, double from) {
        int k = lev.Length / 2; for (int i = (int)(from * 50), z = Math.Min(k - 1, (int)(run[1] * 50)); i <= z; i++) if (lev[2 * i] > tpMax) tpMax = lev[2 * i];
        for (int s; (s = (int)Math.Floor(run[0] * 50 + 0.5) + 5 * (int)run[2]) + 15 <= Math.Min(k, run[1] * 50 + 0.01); run[2]++) { double ms = 0; for (int i = s; i < s + 15; i++) ms += lev[2 * i + 1]; if (ms / 15 > rmsMax) rmsMax = ms / 15; }
    }
    static string Neg(double v) { return v.ToString("0.0", inv).Replace("-", "−"); }
    void DrawMeter() { if (K != ENDLESS && K != DIVE) { DrawMeter_(); return; } inks["pink"] = pinkMeter; try { DrawMeter_(); } finally { inks["pink"] = pinkWas; } }   // 그래프는 모두 초록, 분홍은 강조에만 쓴다
    F2[] scope = new F2[0];
    void DrawMeter_() {
        Head("02", "METER", GR, 80 + MT); double WW = SUB[2] + BW - GR, X = GR + 4, XW = WW - 8, by = 188 + MT; bool on = D != null;
        if (live && on) {
            if (K == DIVE) inks["pink"] = pinkWas; double at = dur > 0 ? XW * T / dur : 0; Kept one = Wave(true, XW), two = Wave(false, XW); double k = one.w / XW, cut = Clamp(Math.Floor(at * k + 0.5), 0, one.w), wh = one.h / k;
            if (cut > 0) Image_(one.bmp, new F4(X, by - 55, X + cut / k, by - 55 + wh), new F4(0, 0, cut, one.h)); if (cut < two.w) Image_(two.bmp, new F4(X + cut / k, by - 55, X + two.w / k, by - 55 + wh), new F4(cut, 0, two.w, two.h));
            Line(X + at, 98 + MT, X + at, 193 + MT, Ink("pink"), 2); if (K == DIVE) inks["pink"] = pinkMeter;
        }
        double Y = 210 + MT, cy = Y + 11 + BH / 2, amp = BH * 0.36, step = Math.Min(6, 2400 / BW), R = Math.Min(BW / 2 - 40, BH / 2 - 25), vx = SUB[2] + BW / 2, d = R * 0.6;
        if (isStill) {
            Box(GR, 98 + MT, WW, 95, "WAVEFORM"); Txt("LOUDNESS S", GR + 108, 121 + MT, 13, Ink(K == DIVE ? "#fd0285" : K > 0 ? "pink" : "mark"), false, 1.5); string[] names = { "SCOPE", "SPECTRUM", "VECTOR" };
            for (int i = 0; i < 3; i++) { double x = SUB[i]; if (i < 2) for (int k = 1; k < 4; k++) { Line(x + k * BW / 4, Y, x + k * BW / 4, Y + BH, Ink("faint")); Line(x, Y + k * BH / 4, x + BW, Y + k * BH / 4, Ink("faint")); } Box(x, Y, BW, BH, names[i]); }
            Ellipse(vx, cy, R, Ink("line"), 1.2); Ellipse(vx, cy, R / 2, Ink("line"), 1.2); Line(vx - R, cy, vx + R, cy, Ink("line")); Line(vx, cy - R, vx, cy + R, Ink("line")); Line(vx - d, cy - d, vx + d, cy + d, Ink("ink"), 1.2); Line(vx - d, cy + d, vx + d, cy - d, Ink("ink"), 1.2);
            if (on) { Hit_(GR, 98 + MT, WW, 95, (a, b) => Seek((a - X) / XW * dur), true); double w = Math.Min(BW, 130), y = 384 + MT + RM; Hit_(SUB[0] - 4, y, w, 48, (a, b) => { momentAt = T; }).tip = "resetMoment"; Hit_(SUB[2] - 4, y, w, 48, (a, b) => { rmsMax = 0; LevCut(); }).tip = "resetRms"; Hit_(GE - 38, 93 + MT, 40, 20, (a, b) => { tpMax = 0; if (lev == null) LevCut(); }).tip = "resetPeak"; }
        }
        if (live && on) Listen();
        if (live && started && on) {
            int span = (int)Math.Ceiling((BW - 2) * step) + 1, o = END - span; for (int i = o; i > Math.Max(1, o - 1400); i--) if (bufL[i - 1] < 0 && bufL[i] >= 0) { o = i; break; }
            Clip(SUB[0] + 1, Y + 1, BW - 2, BH - 2, () => { for (int c = 1; c >= 0; c--) { var b = c == 1 ? bufR : bufL; int many = (int)(BW - 2) + 1; if (scope.Length < many) scope = new F2[many]; double sx = SUB[0] + 1; for (int i = 0; i < many; i++) scope[i] = new F2(sx + i, cy - Clamp(b[Math.Min(END - 1, o + (int)Math.Floor(i * step + 0.5))], -1, 1) * amp); Stroke(p => p.Ls(scope, many), Ink(c == 1 ? "gray" : "pink"), c == 1 ? 1.3 : 2.4, bevel); } });
            Cloud(vx, cy, R);
        }
        if (live && on) {
            double f = paused || n < 2 ? -1 : Clamp(T * SFPS, 0, n - 1.001), fall = Math.Exp(-dt / 0.15); int fi = (int)Math.Floor(f), top = 0;
            for (int i = 0; i < NB; i++) {
                if (f < 0) bars[i] = bars[i] < 0.002 ? 0 : bars[i] * fall;
                else { int a = BARAT[i], z = Math.Max(a + 1, BARAT[i + 1]); double m = 0; for (int b = a; b < z; b++) { double u = raw[fi * SB + b]; m = Math.Max(m, u + (raw[(fi + 1) * SB + b] - u) * (f - fi)); } bars[i] = Clamp((m / 255 * 75 - 3) / 72, 0, 1); }
                if (bars[i] > bars[top]) top = i; peaks[i] = Math.Max(bars[i], peaks[i] - 1.3 * dt);
            }
            if (started) { double bs = Y + BH - 6, sx = SUB[1] + 11, sw = (BW - 21) / NB, bw = sw * 0.58, sh = BH - 44; if (bars[top] <= 0.05) top = -1; var br = Ink("ink"); for (int i = 0; i < NB; i++) if (i != top) Rect(sx + i * sw, bs - bars[i] * sh, bw, bars[i] * sh, br); br = Ink("pink"); if (top >= 0) Rect(sx + top * sw, bs - bars[top] * sh, bw, bars[top] * sh, br); for (int i = 0; i < NB; i++) Rect(sx + i * sw, bs - 3 - peaks[i] * sh, bw, 2.1, br); }
        }
        DrawVU(); string mom = "—"; if (momentAt >= 0 && (T < momentAt - 0.05 || T >= momentAt + 0.4)) momentAt = -1;
        if (Ready && lufsM.Length > 0) { double xx = T * 10; int j = (int)Clamp(Math.Floor(xx), 0, lufsM.Length - 1); double v0 = lufsM[j], l = v0 + ((j + 1 < lufsM.Length ? lufsM[j + 1] : v0) - v0) * (xx - j); mom = (l <= -70 || momentAt >= 0 ? "−∞" : Neg(l)) + " LUFS"; }
        Stat("MOMENTARY", mom, SUB[0], 398 + MT + RM); Stat("INTEGRATED", !on || double.IsNaN(D.integ) ? "—" : Neg(D.integ) + " LUFS", SUB[1], 398 + MT + RM); Stat("RMS MAX", !on ? "—" : (rmsMax > 1e-10 ? Neg(10 * Math.Log10(rmsMax) + 3.0103) : "−∞") + " dB", SUB[2], 398 + MT + RM);
    }
    // 점 820개를 하나씩 그리면 한 장 그리는 시간의 절반이 든다. 픽셀마다 덮인 넓이를 세어 그림 한 장으로 그린다
    IntPtr cloud; int cloudW, cloudH, cloudL, cloudT, cloudR, cloudB; float[] cover_ = new float[0]; int[] cloudPx = new int[0];
    void Cloud(double vx, double cy, double R) {
        double l = (vx - R) * scale + ox, t = (cy - R) * scale + oy, r = l + 2 * R * scale, b = t + 2 * R * scale; int x0 = (int)Math.Floor(l), y0 = (int)Math.Floor(t), w = (int)Math.Ceiling(r) - x0, h = (int)Math.Ceiling(b) - y0; if (w < 1 || h < 1) return;
        if (cloud == IntPtr.Zero || w != cloudW || h != cloudH) { Drop(ref cloud); cloudW = w; cloudH = h; cover_ = new float[w * h]; cloudPx = new int[w * h]; fixed (int* p = cloudPx) cloud = Bmp(p, w, h, w * 4); } else for (int y = cloudT; y < cloudB; y++) Array.Clear(cover_, y * w + cloudL, cloudR - cloudL);
        int L = w, U = h, Q = 0, D_ = 0;   // 점이 놓인 자리만 지우고, 칠하고, 올린다
        double k = R * 0.7 * scale, mx0 = vx * scale + ox - x0 - scale, my0 = cy * scale + oy - y0 - scale, side = 2.2 * scale; l -= x0; r -= x0; t -= y0; b -= y0;
        double* wx = stackalloc double[(int)side + 3]; fixed (float* a = cover_) for (int i = END - 4096; i < END; i += 5) {
            double p = mx0 + (bufR[i] - bufL[i]) * k, q = my0 - (bufL[i] + bufR[i]) * k, p1 = Math.Min(p + side, r), q1 = Math.Min(q + side, b); if (p < l) p = l; if (q < t) q = t; if (p1 <= p || q1 <= q) continue; if ((int)p < L) L = (int)p; if ((int)q < U) U = (int)q; if (p1 > Q) Q = (int)Math.Ceiling(p1); if (q1 > D_) D_ = (int)Math.Ceiling(q1);
            int xa = (int)p, xn = 0; for (int x = xa; x < p1; x++) wx[xn++] = Math.Min(x + 1, p1) - Math.Max(x, p); for (int y = (int)q; y < q1; y++) { double v = Math.Min(y + 1, q1) - Math.Max(y, q); float* c = a + y * w + xa; for (int x = 0; x < xn; x++, c++) *c += (float)(v * wx[x]) * (1 - *c); }
        }
        cloudL = L; cloudT = U; cloudR = Q; cloudB = D_; if (Q <= L) { cloudT = cloudB = 0; return; } Ink("pink"); var ink = inks["pink"]; for (int y = U; y < D_; y++) for (int i = y * w + L, z = y * w + Q; i < z; i++) cloudPx[i] = cover_[i] == 0 ? 0 : Pack(ink, cover_[i] * ink[3]);
        int* area = stackalloc int[4]; area[0] = L; area[1] = U; area[2] = Q; area[3] = D_; fixed (int* p = cloudPx) V.Ok(V.F<CopyMem>(cloud, 10)(cloud, area, p + U * w + L, w * 4)); Set(new M32(1, 0, 0, 1, 0, 0)); Image_(cloud, new F4(x0 + L, y0 + U, x0 + Q, y0 + D_), new F4(L, U, Q, D_)); Base();
    }
    unsafe delegate int CopyMem(IntPtr o, void* area, void* px, int pitch);
    Kept Wave(bool played, double XW) {
        return Keep(played ? "played" : "ahead", "1", XW, 56, () => {
            for (int i = 0; i < wave.Length; i++) { double h = Math.Max(1, wave[i] / 255.0 * 54); Rect(i * XW / 310, 55 - h, XW / 476, h, Ink(played ? "ink" : "wave")); }
            if (played && Ready) Stroke(p => { for (int x = 0; x < XW; x += 2) { int i = (int)(x / XW * dur * 10); p.L(x, 55 - Clamp(((i < lufsS.Length ? lufsS[i] : -60) + 40) / 40, 0, 1) * 54); } }, Ink("pink"), 1.8, IntPtr.Zero);
        });
    }
    double VuLow { get { return vuMin * (SEG - 0.5) / SEG; } }   // VU 미터의 맨 아래 칸이 켜지는 크기
    Kept VuAll(bool lit, double x0, double y0, double h, double px, double py) {
        double sh = h / SEG; return Keep(lit ? "vuOn" : "vuOff", theme + vuMin + "|" + x0 + "|" + y0 + "|" + h, 24 + 2 / scale, h + 2 / scale, () => { Set(new M32(scale, 0, 0, scale, ox - px, oy - py)); for (int c = 0; c < 2; c++) for (int i = 0; i < SEG; i++) { double d = vuMin * (i + 0.5) / SEG; Rect(x0 + c * 13, y0 + i * sh + 1, 11, sh - 2, lit ? VuInk(i, d) : Ink("faint")); } });
    }
    void DrawVU() {
        double x0 = GE - 36, y0 = 123 + MT, h = 231 + RM, sh = h / SEG; if (isStill) Box(x0, 117 + MT, GE - x0, 243 + RM, null); if (!live) return; Hear();
        double v = Math.Round(20 * Math.Log10(tpMax > 0 ? tpMax : 1e-12), 2); string s = v < -200 ? "−∞" : (v > 0 ? "+" : v < 0 ? "−" : "") + Math.Abs(v).ToString("0.00", inv); Txt(s, GE - 18, 107.5 + MT, s.Length > 5 ? 10 : 12, Ink(v > 0 ? "mark" : "ink"), true, 0, 1);
        double px = Math.Floor((x0 + 6) * scale + ox), py = Math.Floor(y0 * scale + oy); Kept lit = VuAll(true, x0 + 6, y0, h, px, py), off = VuAll(false, x0 + 6, y0, h, px, py);
        for (int c = 0; c < 2; c++) {
            var buf = c == 1 ? bufR : bufL; double sum = 0, pk = 0; if (started && D != null) for (int i = END - 1024; i < END; i++) { double a = buf[i]; sum += a * a; if (Math.Abs(a) > pk) pk = Math.Abs(a); } sum /= 1024; vms[c] += (sum - vms[c]) * (sum > vms[c] ? 1 : 1 - Math.Exp(-dt / 0.13));
            double p = 20 * Math.Log10(pk + 1e-6), db = 10 * Math.Log10(vms[c] + 1e-9), x = x0 + 6 + c * 13; if (p >= vpk[c]) { vpk[c] = p; vhold[c] = 1; } else if ((vhold[c] -= dt) < 0) vpk[c] -= 24 * dt;
            int on = 0; while (on < SEG && db < vuMin * (on + 0.5) / SEG) on++; double cut = Math.Floor((y0 + on * sh) * scale + oy + 0.5) - py, half = Math.Floor((x0 + 18) * scale + ox + 0.5) - px, l = c * half, r = c == 0 ? half : off.w; Set(new M32(1, 0, 0, 1, 0, 0));
            if (on > 0) { double b = on == SEG ? off.h : cut; Image_(off.bmp, new F4(px + l, py, px + r, py + b), new F4(l, 0, r, b)); } if (on < SEG) { double t = on == 0 ? 0 : cut; Image_(lit.bmp, new F4(px + l, py + t, px + r, py + lit.h), new F4(l, t, r, lit.h)); } Base();
            if (vpk[c] > vuMin) Rect(x, Clamp(y0 + h * vpk[c] / vuMin, y0, y0 + h - 2), 11, 2, Ink(vpk[c] > -0.1 ? "pink" : "ink"));
        }
    }

    // ---------- 03 SPECTROGRAM ----------
    IntPtr Tile(int k) {
        IntPtr t; if (tiles.TryGetValue(k, out t)) return t; int c = Math.Min(CHUNK, n - k * CHUNK); var px = new int[c * SB]; for (int x = 0; x < c; x++) for (int i = 0; i < SB; i++) px[(SB - 1 - i) * c + x] = ramp[raw[(k * CHUNK + x) * SB + i]];
        foreach (var i in new List<int>(tiles.Keys)) if (Math.Abs(i - k) > 3) { Marshal.Release(tiles[i]); tiles.Remove(i); } fixed (int* p = px) return tiles[k] = Bmp(p, c, SB, c * 4);
    }
    int heardAt = -1; double bass, bright, peak;
    static string Hz_(double f) { return f >= 1000 ? (f / 1000).ToString(inv) + " kHz" : f.ToString(inv) + " Hz"; }
    void DrawSpec() {
        Head("03", "SPECTROGRAM", GM, SY); double t = T; bool on = D != null;
        if (isStill) { foreach (var f in new[] { 50, 100, 300, 1000, 3000, 10000 }) if (Seen(f)) Txt(f < 1000 ? f.ToString() : f / 1000 + "k", XL - 9, Fy(f) + 4, 11, Ink("gray"), false, 0, 2); if (on) Hit_(XL, Y0, GE - XL, SH, (a, b) => Seek(T + (a - PX) / PPS)); }
        if (live) {
            Func<double, double> tx = v => PX + (v - t) * PPS; double cw = (double)CHUNK / SFPS, sa = Math.Log10(specLo / 20) / 3, sz = Math.Log10(specHi / 20) / 3; if (n == 0) peak = 0;
            if (on) Clip(XL, Y0, GE - XL, SH, () => {
                if (n > 0) {
                    int first = Math.Max(0, (int)Math.Floor((t - (PX - XL) / PPS) / cw)), last = Math.Min((n + CHUNK - 1) / CHUNK - 1, (int)Math.Floor((t + (GE - PX) / PPS) / cw));
                    for (int k = first; k <= last; k++) { IntPtr c = Tile(k); int cn = Math.Min(CHUNK, n - k * CHUNK); double w = cn / (double)SFPS * PPS + 0.5; Image_(c, new F4(tx(k * cw), Y0, tx(k * cw) + w, Y0 + SH), new F4(0, (1 - sz) * SB, cn, (1 - sa) * SB)); }
                    int f = Math.Min((int)Math.Floor(t * SFPS + 0.5), n - 1); if (f != heardAt) { heardAt = f; int bi = 0; for (int i = 1; i < SB; i++) if (raw[f * SB + i] > raw[f * SB + bi]) bi = i; peak = 0; if (raw[f * SB + bi] > 60) { peak = HZ(bi); bass = BassAt(f); bright = BrightAt(f); } }
                } else Txt("Preparing spectrogram", PX + 20, Y0 + SH / 2, 13, Ink("gray"));
                Rect(PX, Y0, GE - PX, SH, Ink("bg", 0x6b / 255.0));
                if (Ready) for (int b = Math.Max(0, (int)Math.Floor(BeatAt(Math.Max(0, t - (PX - XL) / PPS)))); b < beats.Length; b++) { double x = tx(beats[b]); if (x > GE) break; bool bar = b % 4 == 0; Line(x, bar ? Y0 : Y0 + SH - 7, x, Y0 + SH, Ink("ink", (bar ? 0x38 : 0x66) / 255.0), bar ? 1.4 : 1); if (bar) Txt((b / 4 + 1).ToString(), x + 6, Y0 + 17, 13, Ink("ink"), true); }
            });
            foreach (var v in new[] { 100, 1000, 10000 }) if (Seen(v)) { Line(XL, Fy(v), GE, Fy(v), Ink("ink", 0x1a / 255.0)); Line(XL - 5, Fy(v), XL, Fy(v), Ink("gray")); }
            Frame(GM, Y0, GE - GM, SH, Ink("line"), 1.5); Line(XL, Y0, XL, Y0 + SH, Ink("line"), 1.5); Line(PX, Y0 - 12, PX, Y0 + SH + 12, Ink("ink"), 2.4);
            if (on && peak > 0 && Seen(peak)) { double y = Fy(peak); Fill(p => { p.M(XL, y); p.L(XL - 7, y - 4.5); p.L(XL - 7, y + 4.5); }, Ink("teal")); Dot(PX, y, 4.5, Ink("teal")); }
        }
        bool pk = on && peak > 0; string range = Hz_(specLo) + " – " + Hz_(specHi); string[] row = { "BASS", pk && bass > 0 ? Note(bass) : "—", "BRIGHT", pk ? Freq(bright) : "—", "LOUDEST", pk ? Freq(peak) : "—", "PITCH", pk ? Note(peak) : "—" };
        if (place == "tall") { var all = new List<string>(row); all.Add("RANGE"); all.Add(range); Stats(GM, RANGEX, YS, all.ToArray()); } else { Stats(GM, SPECX, YS, row); Stat("RANGE", range, RANGEX, YS); }
    }
    static readonly string[] PITCH = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
    static string Note(double f) { int m = (int)Math.Floor(69 + 12 * Math.Log(f / 440, 2) + 0.5); return PITCH[m % 12] + (m / 12 - 1); }
    static string Freq(double f) { return f >= 1000 ? (f / 1000).ToString("0.0", inv) + " kHz" : Math.Floor(f + 0.5) + " Hz"; }
    static readonly double[] TILT = Enumerable.Range(0, SB).Select(i => 3 * Math.Log(HZ(i) / 1000, 2)).ToArray(); static double Db(double v, int i) { return v / 255 * 75 - 85 - TILT[i]; }
    double[][] shapes; double[] shapeF, shapeL;
    void Shapes() {
        double df = 44100.0 / 8192; Func<double, double> lobe = d => (d = Math.Abs(d)) < 1e-4 ? 1 : Math.Abs(d - 1) < 1e-4 ? 0.5 : Math.Abs(Math.Sin(PI * d) / (PI * d * (1 - d * d))); shapes = new double[305][]; shapeF = new double[305]; shapeL = new double[305];
        for (int k = 0; k < 305; k++) {
            double f = shapeF[k] = 28 * Math.Pow(2, k / 96.0); shapeL[k] = Math.Log(f, 2); var db = shapes[k] = new double[LOWS]; Func<double, double> at = j => lobe(j - f / df);
            for (int i = 0; i < LOWS; i++) { int a = (int)Math.Ceiling(20 * Math.Pow(1000, i / (double)SB) / df), b = (int)Math.Ceiling(20 * Math.Pow(1000, (i + 1) / (double)SB) / df); double p = HZ(i) / df, v = 0; int c = (int)p; if (b > a) for (int j = a; j < b; j++) v = Math.Max(v, at(j)); else v = at(c) * (1 - p + c) + at(c + 1) * (p - c); db[i] = 20 * Math.Log10(Math.Max(v, 1e-3)); }
        }
    }
    double BassAt(int f) {
        int a = Math.Max(0, f - 2), z = Math.Min(n - 1, f + 2), bi = 0; double loud = 0; var db = new double[LOWS];
        for (int i = 0; i < LOWS; i++) { double v = 0; for (int j = a; j <= z; j++) v += raw[j * SB + i]; v /= z - a + 1; db[i] = Db(v, i); if (HZ(i) > 28 && HZ(i) < 250 && (bi == 0 || db[i] > db[bi])) { bi = i; loud = v; } }
        if (loud < 90) return 0; if (shapes == null) Shapes(); double best = 0, least = double.MaxValue, at = Math.Log(HZ(bi), 2); int lo = Math.Max(0, bi - 3), hi = Math.Min(LOWS - 1, bi + 3); var us = new double[LOWS]; for (int i = lo; i <= hi; i++) us[i] = Math.Pow(10, (db[i] - db[bi]) / 20);
        for (int k = 0; k < shapes.Length; k++) {
            if (Math.Abs(shapeL[k] - at) > 1 / 6.0) continue; double w = 0, m = 0, q = 0;
            for (int i = lo; i <= hi; i++) { double u = us[i], d = db[i] - shapes[k][i]; w += u; m += u * d; q += u * d * d; }
            double err = q / w - (m / w) * (m / w); if (err < least) { least = err; best = shapeF[k]; }
        }
        return best;
    }
    double[] even, loudAt, share;   // loudAt: 스펙트로그램 값 하나의 소리 크기, share: 그 음역의 몫. 값이 바뀔 때마다 거듭제곱 1,760번을 하지 않는다
    double BrightAt(int f) {
        if (even == null) { even = new double[SB]; for (int i = 0; i < SB; i++) { int w = HZ(i) < 300 ? 4 : HZ(i) < 1500 ? 2 : 1; double k = 0.0432 * HZ(i) / (21.5 / w) / 1.5; even[i] = Math.Max(1, Math.Sqrt(2 * (Math.Log(Math.Max(k, 1)) + 0.577)) / 1.253) / Math.Sqrt(w); } loudAt = new double[256]; share = new double[SB]; for (int v = 0; v < 256; v++) loudAt[v] = Math.Pow(10, (v / 255.0 * 75 - 85) / 20); for (int i = 0; i < SB; i++) share[i] = Math.Pow(10, -TILT[i] / 20) * HZ(i) / even[i]; }
        double sum = 0, all = 0; int first = Math.Max(0, f - 5) * SB, last = (Math.Min(n - 1, f + 5) + 1) * SB; for (int i = 0; i < SB; i++) { double u = 0; for (int j = first + i; j < last; j += SB) { int v = raw[j]; if (v > 0) u += loudAt[v]; } u *= share[i]; all += u; sum += u * HZS[i]; }
        return all > 0 ? sum / all : 0;
    }


    // ---------- 04 METADATA ----------
    void DrawMeta() {
        Head("04", "METADATA", QX, QT); var m = Song_ ?? new Song(); double x2 = QX + QW * 0.6; string ch = m.ch == "1" ? "mono" : m.ch == "2" ? "stereo" : m.ch;
        Meta("TRACK", QX, x2 - QX - 20, 84, "TITLE", m.title, "ARTIST", m.artist, "ALBUM", m.album, "ALB.ART", m.albumArtist, "NUMBER", m.track, "LENGTH", m.dur > 0 ? Fmt(m.dur) + "." + ((int)(m.dur % 1 * 1000)).ToString("000") : "");
        Meta("FILE", x2, QX + QW - x2, 92, "CODEC", m.codec, "PROFILE", m.profile, "BITRATE", m.kbps > 0 ? m.kbps.ToString(inv) + " kbps" : "", "SAMPLE", m.rate == "" || m.rate == "0" ? "" : m.rate + " Hz", "CHANNELS", ch, "ENCODING", m.codec == "" ? "" : m.lossless ? "lossless" : "lossy"); if (m.codec != "") Dot(x2 + 92 + Wide0("lossless", 14) + 12, QT + 61 + 5 * QG, 4, Ink(m.lossless ? "good" : "pink"));
    }
    void Meta(string title, double x, double w, double lx, params string[] v) {
        Txt(title, x, QT + 30, 12, Ink(SUBINK[K]), true, 1.5); Line(x, QT + 40, x + w, QT + 40, Ink("line"), 1.4);
        for (int i = 0; i < 6; i++) { double y = QT + 66 + i * QG; string s = v[2 * i + 1]; Txt(v[2 * i], x, y, 12, Ink(K == RESPECT ? METAR[i] : METAK[K]), false, 1); double un = y + (K > 0 ? (QG - 10) / 2 : QG - 26); Txt(Fit(s == "" ? "—" : s, w - lx, 14), x + lx, y, 14, Ink(s == "" ? "line" : "ink")); if (i < 5) Line(x, un, x + w, un, Ink(RULE[K])); }
    }

    // ---------- 05 DOTS ----------
    void DrawDots(double beat) {
        double top = DT, tall = DH, cy = top + 18 + tall / 2, sy = tall / 182, big = Clamp(sy, 0.85, 1.4), step = 5.95 * big, y1 = top + tall + 56, right = DE - 4; bool on = Ready && lr.Length > 0; int NS = (int)Math.Floor((DE - DX) / step), i = on ? Math.Min((int)(beat * 4), lr.Length - 1) : 0; Head("05", "DOTS", DX, top);
        if (live) {
            double pad = 6, w = STRIP * step; int first = Math.Max(0, i - NS) / STRIP, last = i / STRIP;
            if (on) Clip(DX, top + 10, DE - DX, tall + 16, () => {
                for (int k = first; k <= last; k++) { int q = k; var c = Keep("dots" + k % 16, k.ToString(), w + 2 * pad, tall + 16, () => Strip(q, pad, step, big, sy, 8 + tall / 2)); double x = right - (beat * 4 - k * STRIP) * step - pad; Image_(c.bmp, new F4(x, top + 10, x + c.w / scale, top + 10 + c.h / scale), new F4(0, 0, c.w, c.h)); }
                Rect(DX, top + 10, right + 0.5 - DX, cy - 2 - top - 10, fadeBrush); Rect(DX, cy + 2, right + 0.5 - DX, top + tall + 26 - cy - 2, fadeBrush);
            });
            Frame(DE - 8, top + 18, 8, tall, Ink("ink"), 1.8);
        }
        Stats(DX, DX + 0.847 * (DE - DX), y1, "GRID", "1/16", "L · R", on ? lr[i] + " · " + (100 - lr[i]) : "—", "LOWS", on ? D.lows[i] + " %" : "—", "HIGHS", on ? D.highs[i] + " %" : "—");
    }
    // 저역 분홍, 중역 노랑, 고역 파랑. 노랑과 파랑은 바로 섞으면 탁한 초록이 되어 흰색을 거친다
    static readonly string[] DIVEDOT = { "#fd0285", "#fd0285", "#ff3a66", "#ff7a3c", "#ffb014", "#ffd400", "#ffd400", "#ffe46a", "#fff8dc", "#a8e2ff", "#4fc4ff", "#1fb4ff", "#1fb4ff" };
    static readonly string[] NIHILDOT = { "#ffffff", "#ffffff", "#ffffff", "#ffffff", "#c8c8c8", "#9a9a9a", "#868686", "#7a7a7a", "#707070", "#686868", "#626262", "#5e5e5e", "#5a5a5a" };   // 저역은 흰색, 나머지는 물러난 회색
    void Strip(int k, double pad, double step, double big, double sy, double cy) {
        double[] a = Rgb(K == ENDLESS ? "#0b5a4a" : K == TRAVELER ? "#ffb52e" : K == QUANTUM ? "#ffffff" : S("c_pink")), b = Rgb(K == ENDLESS ? "#0fa588" : K == TRAVELER ? "#19d69a" : K == QUANTUM ? "#2fd6ff" : S("c_mid")), c = Rgb(K == ENDLESS ? "#7fcfbd" : K == TRAVELER ? "#0f8f7c" : K == QUANTUM ? "#0f63b8" : S("c_teal"));
        for (int r = 0; r < 13; r++) { var br = K == DIVE ? Ink(DIVEDOT[r]) : K == NIHIL ? Ink(NIHILDOT[r]) : Rgba(r < 7 ? Mix(a, b, r / 6.0) : Mix(b, c, Math.Min(1, (r - 6) / 4.0)), 1); for (int q = 0; q < STRIP && k * STRIP + q < lr.Length; q++) for (int side = 0; side < 2; side++) { double v = dots[((k * STRIP + q) * 2 + side) * 13 + r] / 255.0; if (v >= 0.04) Dot(pad + q * step, cy + (side == 1 ? 1 : -1) * (8 + r * 6.35) * sy, big * (0.4 + 2.5 * v * v * (r > 9 ? 0.75 : 1)), br); } }
        foreach (var s in kicks) if (s >= k * STRIP && s < (k + 1) * STRIP) Rect(pad + (s - k * STRIP) * step - 2, cy - 1, 4, 2, Ink("ink"));
    }

    // ---------- 버튼과 나머지 ----------
    void Way_(string c, Action<Way> draw) { Stroke(draw, Ink(c), 1.8, joined); }
    void Solid(string c, params double[] p) { Action<Way> d = w => { for (int i = 0; i < p.Length; i += 2) w.L(p[i], p[i + 1]); }; Fill(d, Ink(c)); Way_(c, w => { d(w); w.End(true); }); }
    void Plus(string c, double x, double y) { Way_(c, w => { w.M(x - 3, y); w.L(x + 3, y); w.M(x, y - 3); w.L(x, y + 3); }); }
    new void Icon(string id, string c) {
        switch (id) {
            case "play": Solid(c, -4, -7, 7.5, 0, -4, 7); break;
            case "pause": Rect(-7, -8, 5, 16, Ink(c)); Rect(2, -8, 5, 16, Ink(c)); break;
            case "stop": Solid(c, -5.5, -5.5, 5.5, -5.5, 5.5, 5.5, -5.5, 5.5); break;
            case "prev": Solid(c, 7, -6, -2.5, 0, 7, 6); Rect(-8, -7, 3, 14, Ink(c)); break;
            case "next": Solid(c, -7, -6, 2.5, 0, -7, 6); Rect(5, -7, 3, 14, Ink(c)); break;
            case "addFiles": Way_(c, w => { w.M(-7, -9); w.L(2, -9); w.L(7, -4); w.L(7, 9); w.L(-7, 9); w.End(true); }); Way_(c, w => { w.M(2, -9); w.L(2, -4); w.L(7, -4); }); Plus(c, 0, 3); break;
            case "addFolder": Way_(c, w => { w.M(-10, -7); w.L(-3.5, -7); w.L(-1, -4); w.L(10, -4); w.L(10, 8); w.L(-10, 8); w.End(true); }); Plus(c, 0, 2.2); break;
            case "beatEarlier": Way_(c, w => { w.M(8, -8); w.L(8, 8); w.M(3, 0); w.L(-8, 0); w.M(-3.5, -4.5); w.L(-8, 0); w.L(-3.5, 4.5); }); break;
            case "beatLater": Way_(c, w => { w.M(-8, -8); w.L(-8, 8); w.M(-3, 0); w.L(8, 0); w.M(3.5, -4.5); w.L(8, 0); w.L(3.5, 4.5); }); break;
            case "fineEarlier": Way_(c, w => { w.M(2.5, -5.5); w.L(-3, 0); w.L(2.5, 5.5); }); break;
            case "fineLater": Way_(c, w => { w.M(-2.5, -5.5); w.L(3, 0); w.L(-2.5, 5.5); }); break;
            case "tempoHalf": Txt("/2", 0, 5.5, 16, Ink(c), true, 0, 1); break;
            case "tempoDouble": Txt("×2", 0, 5.5, 16, Ink(c), true, 0, 1); break;
            case "beatReset": Way_(c, w => w.Arc(0, 0.5, 7.5, -2.3, 2.6)); Way_(c, w => { w.M(-5.5, -9.5); w.L(-5, -5); w.L(-0.5, -5.5); }); break;
            case "orderDefault": Way_(c, w => { w.M(-9, 0); w.L(9, 0); w.M(4, -5); w.L(9, 0); w.L(4, 5); }); break;
            case "orderRepeat": Way_(c, w => { for (int d = 1; d >= -1; d -= 2) { w.M(-9 * d, -d); w.Turn(-9 * d, -6 * d, -6 * d, -6 * d, 3); w.L(9 * d, -6 * d); w.M(6 * d, -9 * d); w.L(9 * d, -6 * d); w.L(6 * d, -3 * d); } }); break;
            case "orderTrack": Icon("orderRepeat", c); Txt("1", 0, 3.6, 10, Ink(c), true, 0, 1); break;
            case "orderShuffle": Way_(c, w => { for (int d = 1; d >= -1; d -= 2) { w.M(-9, -5 * d); w.L(-4, -5 * d); w.L(3, 5 * d); w.L(9, 5 * d); w.M(6, 5 * d - 3); w.L(9, 5 * d); w.L(6, 5 * d + 3); } }); break;
            case "mute": Solid(c, -9, -3, -5.5, -3, -1, -7, -1, 7, -5.5, 3, -9, 3); Way_(c, w => { if (volume <= 0) { w.M(3.5, -3.5); w.L(10, 3.5); w.M(10, -3.5); w.L(3.5, 3.5); } else { w.Arc(0, 0, 5.5, -0.8, 0.8); if (volume > 50) { w.End(false); w.Arc(0, 0, 9.5, -0.8, 0.8); } } }); break;
        }
    }
    class Hit { public double x, y, w, h; public Action<double, double> fn; public bool drag, off, edge, up; public int cut = -1; public string id, tip; } List<Hit> hits = new List<Hit>();
    Hit Hit_(double x, double y, double w, double h, Action<double, double> fn, bool drag = false) { var t = new Hit { x = x, y = y, w = w, h = h, fn = fn, drag = drag }; if (isStill) hits.Add(t); return t; }
    Hit Under(double x, double y) { return hits.FindLast(h => x >= h.x && x <= h.x + h.w && y >= h.y && y <= h.y + h.h); }
    Dictionary<string, double> press = new Dictionary<string, double>(); string held;   // 버튼별 눌린 정도. 누르면 바로 들어가고 떼면 부드럽게 돌아온다
    void Button(string id, double cx, double cy, Action fn, string c = "ink", bool off = false, double half = 20, bool main = false, string icon = null) {
        bool over = !off && menus.Count == 0 && Math.Abs(mx - cx) <= half && Math.Abs(my - cy) <= 20; double p; press.TryGetValue(id, out p); p = press[id] = held == id && over ? 1 : p < 0.02 ? 0 : p * Math.Exp(-dt / 0.05); if (p > 0) awake = Math.Max(awake, Ms() + 30);
        var hit = Hit_(cx - half - 1, cy - 20, 2 * half + 2, 40, (a, b) => { if (!off) fn(); }); hit.id = hit.tip = id; hit.off = off; double z = scale * (1 - 0.16 * p); Set(new M32(z, 0, 0, z, ox + cx * scale, oy + (cy + 2 * p) * scale));
        if (K > 0) {
            bool top = id.StartsWith("order"); string cap = Keycap(id, half, main, top && c == "mark", over, off, p > 0); Icon(icon ?? id, off ? "line" : cap ?? (main ? "on" : c));
        } else {
            double[] acc = Rgb(S("c_fill")), none = new double[3], node = Rgb(S("c_node")); if (main) Dot(0, 0, 20, over || p > 0 ? Rgba(Mix(Mix(acc, none, over ? 0.08 : 0), Mix(acc, none, 0.26), p), 1) : Ink("fill")); else if (over || p > 0) { var r = new RR { r = new F4(-half, -18, half, 18), x = 9, y = 9 }; V.F<FRound>(rt, 19)(rt, ref r, p > 0 ? Rgba(Mix(node, Mix(node, acc, 0.4), p), 1) : Ink("node")); } Icon(icon ?? id, off ? "line" : main ? "on" : c);
        }
        Base();
    }
    void DrawBeatFix() {
        double cy = 846 + LB, gap = (LW - 138 - 75 - 60 - 62 - 16) / 4, x = GL + 138 + gap; bool off = !Ready; Action<double> bar = v => Line(v - gap / 2, cy - 11, v - gap / 2, cy + 11, Ink("line"), 1.4); Action<string, double, double> key = (id, cx, half) => Button(id, cx, cy, ACT[id].fn, "ink", off, half); Txt("BEAT CORRECTION", GL, cy + 5, 13, Ink(LABEL[K]), false, 1.5);
        key("fineEarlier", x + 4, 13); Txt("1/16", x + 37.5, cy + 5.5, 16, Ink(off ? "line" : "ink"), true, 0, 1, SIGNB[K]); key("fineLater", x + 71, 13);
        bar(x += 75 + gap); key("beatEarlier", x + 9, 20); key("beatLater", x + 51, 20); bar(x += 60 + gap); key("tempoHalf", x + 10, 20); key("tempoDouble", x + 52, 20); bar(x += 62 + gap); Button("beatReset", x + 7.5, cy, ACT["beatReset"].fn, "mark", off || !D.isFix);
    }
    void DrawNext() {
        double X = NX, y = 37 + NY, R = GE - 218, more = R - X - 408; Txt("NEXT", X, y, 13, Ink("gray"), false, 1.5); string note = null, from = loading ?? songId; Song s = null;
        if (stopAfter && songId != null) note = "Stops after this track"; else { string id = mode == "track" && queue.Count == 0 && from != null ? from : Follow(1, from); if (id == null || !lib.TryGetValue(id, out s)) note = PlaySongs().Count > 0 ? "End of playlist" : "—"; }
        if (note != null) Txt(note, X + 56, y, 14, Ink("gray"));
        else { string title = Fit(s.title, s.artist != "" ? 210 + more * 0.6 : 290 + more, 14, 0); double tw = Wide0(title, 14), x = X + 56 + tw + 14; Txt(title, X + 56, y, 14, Ink("ink"), false, 0, 0, -1, 1, K > 0 ? tw : 0); if (s.artist != "" && R - 56 - x > 40) Txt(Fit(s.artist, R - 56 - x, 13), x, y, 13, Ink("gray")); Txt(s.dur > 0 ? Fmt(s.dur) : "—", R, y, 13, Ink("gray"), false, 0, 2); }
        Line(GE - 190, y - 16, GE - 190, y + 6, Ink("line"), 1.4); string[] ids = { "orderDefault", "orderRepeat", "orderTrack", "orderShuffle" }, modes = { "default", "repeat", "track", "shuffle" }; for (int i = 0; i < 4; i++) { string m = modes[i]; Button(ids[i], GE - 152 + 46 * i, 32 + NY, () => SetMode(m), mode == m || m == "shuffle" && mode == "random" ? "mark" : "ink"); }
    }
    void DrawTransport() {
        double cy = 977 + LB, by = 1054 + LB, vw = LW - 386;
        if (live) { if (D != null && dur > 0) DrawSpot(by); if (message == "" && D != null) Txt(Fmt(T) + " / " + Fmt(dur), LR, 1024 + LB, 14, Ink("gray"), false, 0, 2); }
        if (!isStill) return; Action<string, double> key = (id, cx) => Button(id, cx, cy, ACT[id].fn);
        Button("toggle", 84, cy, Toggle, "ink", false, 20, true, paused ? "play" : "pause"); key("stop", 136); key("prev", 182); key("next", 228); if (K == 0) Line(262, 966 + LB, 262, 988 + LB, Ink("line"), 1.4); key("addFiles", 296); key("addFolder", 342); if (K == 0) Line(376, 966 + LB, 376, 988 + LB, Ink("line"), 1.4); Button("mute", 410, cy, Mute);
        double vx = 445 + volume * vw / 100; Line(440, cy, LR, cy, Ink("line"), 2); Line(440, cy, vx, cy, Ink(K > 0 ? "pink" : "ink"), 3); Fader(vx, cy); Hit_(436, 960 + LB, vw + 18, 34, (a, b) => SetVolume((a - 445) / vw * 100), true).tip = "volume"; if (D != null) Hit_(60, 1040 + LB, LW + 8, 28, (a, b) => Seek((a - GL) / LW * dur), true);
        var s = Song_; if (message != "") Txt(Fit(message, LW, 14), GL, 1024 + LB, 14, Ink("mark"));
        else if (s != null) {
            double wide = LW - 150; if (!string.IsNullOrEmpty(aNote)) { const string OTHER = SYSUP + " OUTPUT"; double r = LR - Math.Max(100, Wide(Fmt(dur) + " / " + Fmt(dur), 14)) - 14, w = Wide(OTHER, 12, false, 1); Txt(OTHER, r, 1024 + LB, 12, Ink("mark"), false, 1, 2); wide = r - w - 16 - GL; }   // 고른 장치 대신 Windows 기본 출력으로 나가는 중
            string title = Fit(s.title, wide, 14, 0), by_ = ""; double tw = Wide0(title, 14), room = wide - tw, dash = Wide0(" - ", 14), at = GL, y = 1024 + LB; if (s.artist != "" && room > 60) { by_ = Fit(s.artist, room - dash, 14, 0); double bw = Wide0(by_, 14); at += bw + dash; if (K == 0) Txt(by_ + " - ", GL, y, 14, Ink("ink")); else { Txt(by_, GL, y, 14, Ink("ink"), false, 0, 0, -1, 1, bw); Txt("-", (GL + Math.Min(bw, Wide(by_, 14)) + at) / 2, y, 14, Ink("ink"), false, 0, 1); } } Txt(title, at, y, 14, Ink("ink"), false, 0, 0, -1, 1, K > 0 ? tw : 0); }
        else if (lib.Count == 0 && booted > 0) Txt("Drop music files or folders into this window", GL, 1024 + LB, 14, Ink("mark")); Line(GL, by, LR, by, Ink("line"), 2);
    }
    bool OnSeek { get { return D != null && dur > 0 && menus.Count == 0 && (dragging != null ? downHit != null && downHit.y == 1040 + LB && downHit.x == 60 : moving == null && boxing == null && mx >= 60 && mx <= 68 + LW && my >= 1040 + LB && my <= 1068 + LB); } }
    void DrawSpot(double y) {   // 지난 만큼과 손잡이. 손잡이는 볼륨과 같다. 올리거나 끌면 옮겨 갈 자리에 눈금과 시간을 보인다
        double x = GL + LW * Clamp(T / dur, 0, 1), to = Clamp(mx, GL, LR); Line(GL, y, x, y, Bar(), 3); bool on = OnSeek; if (on && dragging == null) Line(to, y - 6, to, y + 6, Ink("mark"), 2); Fader(x, y);
        if (on) { string s = Fmt((to - GL) / LW * dur); double w = Wide(s, 13) / 2; Txt(s, Clamp(to, GL + w, LR - w), y - 12, 13, Ink("mark"), false, 0, 1); }
    }
    double[] headX = new double[7]; double headY, headH; int headOn = -1;
    void DrawTop() {   // 메뉴와 검색 칸
        string c = seekOn ? "pink" : "gray"; Ellipse(GM + 7, 30, 5.5, Ink(c), 2); Stroke(w => { w.M(GM + 11.5, 34.5); w.L(GM + 16, 39); }, Ink(c), 2, round);
        if (filter != "") { Stroke(w => { w.M(MR - 17, 27); w.L(MR - 7, 37); w.M(MR - 7, 27); w.L(MR - 17, 37); }, Ink("ink"), 2, round); Hit_(MR - 26, 16, 28, 31, (a, b) => CloseSearch()); }
        if (K == 0) Line(GM, 48, MR, 48, Ink(seekOn ? "pink" : "line"), seekOn ? 2 : 1.4); else if (seekOn) Line(GM, 44, MR, 44, Ink("pink"), 2);
        Flat(); double k = scale / dp, X = ox / dp, Y = oy / dp; int f = BARF[K]; double high, gap, fs = Math.Max(11, 15 * k), x = X + 64 * k, asc = Rise(0, fs, out high, out gap), y; headY = Math.Max(2, Y + 18 * k); headH = high + gap + 0.7 * fs; y = Math.Floor(headY + 0.35 * fs + gap / 2 + 0.5) + asc; int hover = HeadAt(ux, uy);
        for (int i = 0; i < 6; i++) { double w = Wide(HEADS[i], fs, false, 0.04 * fs, f), w0 = Wide(HEADS[i], fs, false, 0.04 * fs, 0); headX[i] = x - 0.6 * fs; if (i == headOn || i == hover) Round_(headX[i], headY, w + 1.2 * fs, headH, 4, Ink("node")); Txt(HEADS[i], x, y, fs, Ink("ink"), false, 0.04 * fs, 0, f); if (i == barOn) RoundEdge(headX[i], headY, w + 1.2 * fs, headH, 4, Ink("sd"), 2); x += w0 + 1.5 * fs; } headX[6] = x - 0.6 * fs;
        if (!seekOn) DrawSeek(); Unflat();
    }
    void DrawSeek() { double k = scale / dp; DrawEdit(seek, ox / dp + (GM + 28) * k, oy / dp + 16 * k, (MR - GM - 56) * k, 31 * k, Math.Max(10, 14 * k), SEEK[K], seekOn); }
    int HeadAt(double x, double y) { if (y < headY || y > headY + headH || DlgHere != null) return -1; for (int i = 0; i < 6; i++) if (x >= headX[i] && x < headX[i + 1]) return i; return -1; }
    void Round_(double x, double y, double w, double h, double r, IntPtr br) { var q = new RR { r = new F4(x, y, x + w, y + h), x = (float)r, y = (float)r }; V.F<FRound>(rt, 19)(rt, ref q, br); }

    // ---------- 마우스 ----------
    double px = -1, py = -1; Action<double, double> dragging; Hit downHit; int dropAt = -1; bool dropping, outside, menuDown; double twiceAt = -1e9;
    class Moving { public double x, y; public string id, to, toName; public bool plain, on, copy, over; public int at = -1; } class Boxing { public double x, y, to; public bool on; public HashSet<string> keep; } Moving moving; Boxing boxing;
    void Point_(MouseEventArgs e) { px = e.X; py = e.Y; bool off = DlgHere != null || OnNews && dragging == null && dragged == null && moving == null && boxing == null; mx = off ? -1 : (e.X - ox) / scale; my = off ? -1 : (e.Y - oy) / scale; dirty = true; }
    int RowAt(double y) { return (int)Math.Floor((y - LY + scroll) / ROW); } int GapAt(double y) { return (int)Clamp(Math.Floor((y - LY + scroll) / ROW + 0.5), 0, songs.Count); }
    void Down(MouseEventArgs e) {
        bool late = e.Clicks == 2 && Ms() - newsGone < SystemInformation.DoubleClickTime; Point_(e); newsHeld = null; if (late) { menuDown = true; return; } lastKey = false; HideTip(); bool had = menus.Count > 0; menuDown = MenuAt(ux, uy) >= 0; if (menuDown) return; int head = HeadAt(ux, uy); if (e.Clicks == 2) twiceAt = Ms();
        var to = Asking ? dlg : FloatAt(ux, uy); FocusOn(to); if (dlg != null) { CloseMenu(0); SyncIme(); if (had || e.Button != MouseButtons.Left) return; grip = true; DlgDown(e, (ModifierKeys & Keys.Shift) != 0); ManyClicks(e, dlg == null ? null : dlg.field); return; }
        if (OnNews) { BlurSearch(); barOn = -1; CloseMenu(0); if (had || e.Button != MouseButtons.Left) return; var w = WidAt(ux, uy); newsHeld = w == null ? "" : w.id; return; }
        if (head < 0) { barOn = -1; if (e.Button == MouseButtons.Left && InSeek(mx, my)) { CloseMenu(0); if (!seekOn) { seekOn = true; SyncIme(); PressEdit(seek, false); } else PressEdit(seek, (ModifierKeys & Keys.Shift) != 0); ManyClicks(e, seek); return; } BlurSearch(); }
        if (head >= 0) { if (e.Button == MouseButtons.Left) { if (headOn == head) CloseMenu(0); else OpenHead(head); } menuDown = true; return; } CloseMenu(0); bool shift = (ModifierKeys & Keys.Shift) != 0, ctrl = (ModifierKeys & Keys.Control) != 0;
        if (InList(mx, my)) {
            int i = RowAt(my); var r = i >= 0 && i < songs.Count ? songs[i] : null; if (e.Button == MouseButtons.Right) { if (r != null && (shift || ctrl)) Select(r.id, shift, ctrl); else if (r == null) sel.Clear(); else if (!sel.Contains(r.id)) Select(r.id); return; } if (e.Button != MouseButtons.Left) return;
            if (r == null) { if (!ctrl && !shift) sel.Clear(); boxing = new Boxing { x = mx, y = my + scroll, keep = new HashSet<string>(sel) }; return; } bool plain = !ctrl && !shift; if (plain && sel.Contains(r.id)) cursor = r.id; else Select(r.id, shift, ctrl); moving = new Moving { x = mx, y = my, id = r.id, plain = plain, copy = ctrl }; return;
        }
        if (e.Button != MouseButtons.Left) return; var h = Under(mx, my); downHit = h; held = h == null ? null : h.id; if (held != null) press[held] = 1; if (h != null && h.drag) { dragging = h.fn; h.fn(mx, my); }
    }
    void ManyClicks(MouseEventArgs e, Edit d) { if (d == null || dragged != d) return; if (e.Clicks == 2) WordEdit(d); else if (Ms() - twiceAt < SystemInformation.DoubleClickTime) { d.mark = 0; d.caret = d.text.Length; dragWord = true; } }   // 두 번 누르면 낱말, 세 번 누르면 모두
    void Moved(MouseEventArgs e) {
        if (e.X == px && e.Y == py) return; Point_(e); if (dragged != null) { if (!dragWord) dragged.Go(CaretAt(dragged, ux), true); return; } if (dragging != null) dragging(mx, my);
        if (moving != null) { moving.copy = (ModifierKeys & Keys.Control) != 0; if (!moving.on && Math.Sqrt((mx - moving.x) * (mx - moving.x) + (my - moving.y) * (my - moving.y)) > 5) moving.on = true; if (moving.on) { TrackDrag(); return; } }
        if (boxing != null && (boxing.on || Math.Abs(mx - boxing.x) + Math.Abs(my + scroll - boxing.y) > 4)) { boxing.on = true; boxing.to = my + scroll; BoxPick(); }
        if (menus.Count > 0) { int l = MenuAt(ux, uy); if (l >= 0) { int i = ItemAt(menus[l], ux, uy); if (i != menus[l].on || menus.Count == l + 1 && i >= 0 && menus[l].items[i].sub != null) { menus[l].on = i; OpenSub(l); } } int hd = HeadAt(ux, uy); if (headOn >= 0 && hd >= 0 && hd != headOn) OpenHead(hd); }
        var on = DlgHere; if (on != null) { Hover(null); var w = menus.Count > 0 || dragging != null ? null : WidIn(on, ux, uy); Cursor = MenuAt(ux, uy) >= 0 || w != null && (w.kind == 'b' || w.kind == 'l') ? Cursors.Hand : w != null && w.kind == 'i' ? Cursors.IBeam : Cursors.Default; return; }
        if (OnNews && dragging == null && moving == null && boxing == null) { Hover(null); Cursor = menus.Count == 0 && WidAt(ux, uy) != null ? Cursors.Hand : Cursors.Default; return; }
        var h = menus.Count > 0 || InList(mx, my) ? null : Under(mx, my); Cursor = cutting >= 0 && dragging != null ? cutting == 0 || cutting == 1 || cutting == 6 ? Cursors.SizeWE : Cursors.SizeNS : h != null && h.cut >= 0 && dragging == null ? h.up ? Cursors.SizeWE : Cursors.SizeNS : sizing >= 0 || h != null && h.edge ? Cursors.SizeWE : h != null && !h.off || MenuAt(ux, uy) >= 0 || HeadAt(ux, uy) >= 0 ? Cursors.Hand : InSeek(mx, my) ? Cursors.IBeam : Cursors.Default; Hover(dragging != null || moving != null || boxing != null || h == null ? null : h.tip);
    }
    void Up(MouseEventArgs e) {
        Point_(e); if (dragged != null) { dragged = null; return; } if (menuDown) { menuDown = false; int l = MenuAt(ux, uy); if (l >= 0 && e.Button == MouseButtons.Left) { menus[l].on = ItemAt(menus[l], ux, uy); if (menus[l].on >= 0) Choose(l); } return; }
        if (newsHeld != null) { if (e.Button == MouseButtons.Left) NewsUp_(); return; } if (grip || Asking) { if (e.Button == MouseButtons.Left) grip = false; if (dlg == null) { dragging = null; slotDrag = -1; } DlgUp(e); return; } if (e.Button == MouseButtons.Right) { if (InList(mx, my) && (ModifierKeys & (Keys.Shift | Keys.Control)) == 0) { int i = RowAt(my); ShowMenu(ux, uy, RowMenu(i >= 0 && i < songs.Count ? songs[i] : null), 0, 0); } else if (mx >= LX && mx <= LX + LWD && my >= 92 + PT && my <= 116 + PT) ShowMenu(ux, uy, ColumnItems(), 0, 0); return; } if (e.Button != MouseButtons.Left) return;
        dragging = null; held = null; EndSizing(true); EndCut(true); var m = moving; bool box = boxing != null; EndDrag(); var d = downHit; downHit = null; if (d != null && !d.drag) { var h = Under(mx, my); if (h != null && !h.drag && h.id == d.id && h.x == d.x) h.fn(mx, my); Wake(); return; }
        if (m == null) return; if (!m.on) { if (m.plain) Select(m.id); return; } if (m.to != null) { string to = m.to == "" ? null : m.to; var p = Picked(); BeginInvoke((Action)(() => Forget(SendTo(to, p, m.copy)))); return; } if (m.at >= 0) Reorder(m.at);
    }
    void Twice(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; Point_(e); if (menuDown || DlgHere != null) return; if (!InList(mx, my)) { var h = Under(mx, my); if (h != null && h.cut >= 0) { dragging = null; cutting = -1; PutCut(h.cut, 0); SaveCuts(); Wake(); return; } if (h != null && h.edge) { dragging = null; sizing = -1; Setting("cols", null); } return; } int i = RowAt(my); if (i >= 0 && i < songs.Count && (ModifierKeys & (Keys.Shift | Keys.Control)) == 0) PlayRow(songs[i].id); }
    void Wheel_(MouseEventArgs e) { Point_(e); double d = -e.Delta / 120.0; HideTip(); int l = MenuAt(ux, uy); if (l >= 0) { var q = menus[l]; q.scroll = Clamp(q.scroll + d * 100, 0, Math.Max(0, q.all - InMenu(q))); return; } var on = DlgHere; if (on != null) { if (menus.Count == 0 && dragging == null) on.scroll += d * 100; return; } if (InList(Math.Min(mx, LX + LWD), my) && mx > LX && mx < LX + LWD + 14) { scroll = Clamp(scroll + d * ROW * 3, 0, MaxScroll); if (boxing != null && boxing.on) { boxing.to = my + scroll; BoxPick(); } } else if (my > 950 + LB && my < 1000 + LB && mx > 385 && mx < LR + 12) SetVolume(volume - Math.Sign(d) * 4); }
    void BoxPick() { double a = Math.Min(boxing.y, boxing.to) - LY, z = Math.Max(boxing.y, boxing.to) - LY; sel = new HashSet<string>(boxing.keep); string first = null, last = null; for (int i = 0; i < songs.Count; i++) if ((i + 1) * ROW > a && i * ROW < z) { sel.Add(songs[i].id); first = first ?? songs[i].id; last = songs[i].id; } if (first != null) cursor = anchor = boxing.to < boxing.y ? first : last; }
    void TrackDrag() {   // 지금 커서 자리에 놓으면 어떻게 되는지 정한다
        var m = moving; if (px < 0 || py < 0 || px >= W || py >= H) { DragOut(); return; } int l = MenuAt(ux, uy); bool cover = FloatAt(ux, uy) != null, name = !cover && mx >= nameX && mx <= nameX + nameW && my >= 62 + PT && my <= 88 + PT, listed = menus.Count > 0 && menus[0].items.Exists(v => v.drop != null); m.to = m.toName = null; m.at = -1;
        if (l < 0 && name) { if (!listed) { var o = lists.FindAll(v => v.id != view).Select(v => new MI { label = v.name + "  (" + v.ids.Count + ")", drop = v.id }).ToList(); if (o.Count > 0) o.Add(SEP); o.Add(new MI { label = "New playlist…", drop = "" }); ShowMenu((ox + nameX * scale) / dp, (oy + (88 + PT) * scale) / dp, o, 0, 0); } }
        else if (l < 0 && listed) { var q = menus[0]; if (ux < q.x - 24 || ux > q.x + q.w + 24 || uy < q.y - 40 || uy > q.y + q.h + 24) CloseMenu(0); }
        if (l >= 0) { int i = menus[l].on = ItemAt(menus[l], ux, uy); if (i >= 0) { m.to = menus[l].items[i].drop; m.toName = m.to == "" ? "new playlist" : m.to == null ? null : ListOf(m.to).name; } } else { if (menus.Count > 0) menus[0].on = -1; m.over = !name && !cover && mx >= LX - 20 && mx <= LX + LWD + 20 && my >= LY - 24 && my <= LY + LH + 40; if (m.over && filter == "") m.at = GapAt(Clamp(my, LY, LY + LH - 1)); } Cursor = m.at < 0 && m.to == null ? Cursors.No : m.copy && m.to != null ? CopyHand : Fist;
    }
#if !MAC
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string f, IntPtr z, int how); [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr m, IntPtr id); [StructLayout(LayoutKind.Sequential)] struct IconInfo { public int icon, x, y; public IntPtr mask, color; } [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out IconInfo i); [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref IconInfo i);
    Cursor copyHand, fist; Cursor CopyHand { get { if (copyHand == null) { IntPtr h = LoadCursor(LoadLibraryEx("ole32.dll", IntPtr.Zero, 0x802), (IntPtr)3); copyHand = h == IntPtr.Zero ? Cursors.Default : new Cursor(h); } return copyHand; } }
    Cursor Fist { get { if (fist == null) fist = MakeFist(); return fist; } }
    static Cursor MakeFist() {   // 움켜쥔 손
        using (var b = new Bitmap(32, 32, PixelFormat.Format32bppArgb)) {
            using (var g = Graphics.FromImage(b)) using (var p = new GraphicsPath()) using (var pen = new Pen(Color.Black, 1.2f)) { g.SmoothingMode = SmoothingMode.AntiAlias; p.AddArc(9, 9, 4, 5, 180, 160); p.AddArc(12.2f, 8, 4, 5, 200, 140); p.AddArc(15.4f, 8, 4, 5, 200, 140); p.AddArc(18.6f, 9, 4, 5, 200, 160); p.AddLine(22.6f, 17, 20.5f, 21); p.AddLine(20.5f, 23.5f, 11.5f, 23.5f); p.AddLine(11.5f, 21, 7.5f, 17); p.AddArc(6.5f, 13, 4, 4, 160, 140); p.CloseFigure(); g.FillPath(Brushes.White, p); g.DrawPath(pen, p); foreach (var x in new[] { 12.8f, 16f, 19.2f }) g.DrawLine(pen, x, 11.5f, x, 14.5f); }
            IconInfo i; IntPtr h = b.GetHicon(); GetIconInfo(h, out i); i.icon = 0; i.x = 15; i.y = 15; IntPtr c = CreateIconIndirect(ref i); DeleteObject(i.mask); DeleteObject(i.color); DestroyIcon(h); return new Cursor(c);
        }
    }
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h); [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
#endif
    void DragScroll() {   // 가장자리에 대고 있으면 커서를 움직이지 않아도 계속 밀린다. 멀수록 빠르다
        bool mv = moving != null && moving.on; if (!mv && !(boxing != null && boxing.on)) return; double y = my, over = y < LY + 14 ? y - LY - 14 : y > LY + LH - 14 ? y - LY - LH + 14 : 0, was = scroll; if (over == 0 || mv && moving.at < 0) return; scroll = Clamp(scroll + Math.Sign(over) * Math.Min(900, 120 + Math.Abs(over) * 14) * dt, 0, MaxScroll); if (scroll == was) return; dirty = true; if (mv) TrackDrag(); else { boxing.to = my + scroll; BoxPick(); }
    }
    void EndDrag() { bool on = moving != null && moving.on; moving = null; boxing = null; if (on && menus.Count > 0 && menus[0].items.Exists(v => v.drop != null)) CloseMenu(0); Cursor = Cursors.Default; dirty = true; }
    void DragOut() {   // 창 밖으로 나가면 Windows의 파일 끌기로 넘긴다. 복사만 허용한다. 다시 돌아와 목록에 놓으면 순서 바꾸기다
        if ((GetAsyncKeyState(1) & 0x8000) == 0) { EndDrag(); return; }  // 그 사이 단추를 놓았으면 그 자리에 바로 떨어지므로 시작하지 않는다
        var files = Picked().Where(s => File.Exists(s.path)).Select(s => s.path).ToArray(); EndDrag(); if (files.Length == 0) { Toast("Original file not found."); return; } var data = new DataObject(); var c = new System.Collections.Specialized.StringCollection(); c.AddRange(files); data.SetFileDropList(c);
        outside = true; back = false; DragDropEffects r = DragDropEffects.None; try { Modal(() => { r = DoDragDrop(data, DragDropEffects.Copy); }); } finally { outside = false; dropping = false; dropAt = -1; } if (r == DragDropEffects.Copy && !back) Toast("Copied " + Tracks(files.Length) + " out of Toneko");
    }
    bool back;
    void Over(DragEventArgs e) { if (!e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effect = DragDropEffects.None; return; } var p = PointToClient(new Point(e.X, e.Y)); mx = (p.X - ox) / scale; my = (p.Y - oy) / scale; dropAt = InList(mx, my) && filter == "" ? GapAt(my) : -1; dropping = !outside; e.Effect = outside && dropAt < 0 ? DragDropEffects.None : DragDropEffects.Copy; dirty = true; }
    void Dropped(DragEventArgs e) { int at = dropAt; dropAt = -1; dropping = false; dirty = true; if (outside) { back = true; if (at >= 0) Reorder(at); return; } var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) Forget(Add(f, "files", at)); }

    // ---------- 한 장 ----------
    void Panels(double beat) { DrawBeat(beat); DrawPlaylist(); DrawMeter(); DrawSpec(); DrawDots(beat); DrawTransport(); }
    void Tint() { Set(new M32(1, 0, 0, 1, 0, 0)); Rect(0, 0, W, H, GradAt(0, 0, W, H, new[] { "#fbe63a11", "#eef07a09", "#4fc4a007", "#007c8611" })); Rect(0, 0, W, H, Canvas()); Base(); }   // Unattended의 색 필터: 왼쪽 위의 노란 빛에서 오른쪽 아래의 깊은 청록으로, 모든 것 위에 옅게
    void Paint_() {
        double t = Ms(); if (message != "" && t > toastAt) { message = ""; dirty = true; } if (t < awake) dirty = true; T = D == null ? 0 : Clamp(Cur, 0, dur); double beat = Ready ? Math.Min(BeatAt(T), beats.Length - 1.001) : 0; DragScroll();
        if (dirty) { dirty = false; hits.Clear(); isStill = true; live = false; rt = still; V.F<Do0>(rt, 48)(rt); Clear("bg"); if (K > 0) Stage(); Base(); Panels(beat); DrawTop(); DrawNext(); DrawMeta(); DrawBeatFix(); DrawCuts(); V.Ok(V.F<EndD>(rt, 49)(rt, null, null)); rt = win; isStill = false; Plan(); }
        isStill = false; live = true; V.F<Do0>(rt, 48)(rt); Clear("bg"); Set(new M32(1, 0, 0, 1, 0, 0)); var all = new F4(0, 0, W, H); V.F<DBmp>(rt, 26)(rt, stillBmp, ref all, 1, 0, null); Base(); if (K > 0 && Ready && !paused) { if (pulse == "beat") BeatLight(Math.Floor(beat), beat % 1, 1); else if (pulse == "kick") { int k = HitAt(T); if (k >= 0) BeatLight(Math.Floor(BeatAt(hits_[2 * k]) + 0.25), (T - hits_[2 * k]) / Fade_, hits_[2 * k + 1]); } } Panels(beat); Over_(); if (K == FOREST) Tint(); V.Ok(V.F<EndD>(rt, 49)(rt, null, null)); live = false;
    }
    System.Windows.Forms.Timer modal; double drawnAt; bool drawing; int modals;
    void Modal(Action f) { modals++; modal.Start(); try { f(); } finally { if (--modals == 0) modal.Stop(); dirty = true; } }   // 다른 창이 떠 있거나 창을 끄는 동안에도 화면은 움직인다
    void Frame_() { if (drawing || dying || WindowState == FormWindowState.Minimized) return; drawing = true; try { double t = Ms(); dt = Math.Min(0.1, (t - drawnAt) / 1000); drawnAt = t; if (lost) Rebuild(); if (cutDirty || hurry && t - sizedAt >= SETTLE) { cutDirty = false; Sized(); } Paint_(); if (t >= trimAt) { Trim(1000); if (tidy) { tidy = false; GC.Collect(); } } double d = Ms() - t; frames++; spent += d; worst = Math.Max(worst, d); } catch (COMException x) { if (!Gone(x.ErrorCode)) throw; lost = dirty = true; Thread.Sleep(50); } finally { drawing = false; } }
    int frames; double spent, worst;
#if !MAC
    protected override void WndProc(ref Message m) {
        if (ImeMessage(ref m) || m.Msg == 0x4a && Handed(ref m)) return; if (m.Msg == 0x112 && ((int)m.WParam & 0xfff0) == 0xF100 && m.LParam == IntPtr.Zero) return;   // Alt나 F10만 누르면 창이 멈춘 채 메뉴를 기다리게 된다
        if (m.Msg == 0x14 && frames == 0) { var v = Rgb(S("c_bg")); using (var g = Graphics.FromHdc(m.WParam)) g.Clear(Color.FromArgb((int)v[0], (int)v[1], (int)v[2])); m.Result = (IntPtr)1; return; } if (m.Msg == 0x231) { modals++; modal.Start(); } base.WndProc(ref m); if (m.Msg == 0x232 && modals > 0 && --modals == 0) modal.Stop(); if (m.Msg == 0x0f) dirty = true; if (m.Msg == 7 || m.Msg == 0x281) ImmAssociateContextEx(Handle, IntPtr.Zero, imeOn ? 0x10 : 0); }
#endif

    // 그림 비교용: 저장해 둔 한 순간을 그대로 놓는다
    void Files(string d) {
        var q = new Dictionary<string, string>(); foreach (var l in File.ReadAllLines(d + "/app.txt")) { int i = l.IndexOf('='); if (i > 0) q[l.Substring(0, i)] = l.Substring(i + 1); } Func<string, double> num = k => double.Parse(q[k], NumberStyles.Float, inv); Func<string, float[]> fl = f => { var b = File.ReadAllBytes(d + "/" + f); var r = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, r, 0, b.Length); return r; };
        int at = 0; foreach (var l in File.ReadAllLines(d + "/songs.txt")) { var v = l.Split('\t'); double t, k; double.TryParse(v[2], NumberStyles.Float, inv, out t); double.TryParse(v[4], NumberStyles.Float, inv, out k); var s = new Song { id = "s" + at++, title = v[0], artist = v[1], dur = t, ext = v[3], kbps = k }; lib[s.id] = s; } lists.Add(new PlayList { id = "l", name = q["list"], ids = lib.Keys.ToList() }); view = playing = "l"; int row = (int)num("row"); songId = aId = "s" + row; Song m = lib[songId]; m.title = q["title"]; m.artist = q["artist"]; m.album = q["album"]; m.albumArtist = q["albumArtist"]; m.track = q["track"]; m.dur = num("mdur"); m.codec = q["codec"]; m.profile = q["profile"]; m.kbps = num("kbps"); m.rate = q["sample"]; m.ch = q["channels"]; m.lossless = q["lossless"] == "True"; ApplyView();
        D = new Track { pending = false, dur = num("dur"), integ = num("integrated"), key = q["key"], scale = q["scaleName"], beats = fl("beats.bin"), s = fl("lufss.bin"), m = fl("lufsm.bin"), kicks = fl("kicks.bin"), wave = File.ReadAllBytes(d + "/wave.bin"), lr = File.ReadAllBytes(d + "/lr.bin"), lows = File.ReadAllBytes(d + "/lows.bin"), highs = File.ReadAllBytes(d + "/highs.bin"), dots = File.ReadAllBytes(d + "/dots.bin") };
        raw = File.ReadAllBytes(d + "/spec.bin"); n = raw.Length / SB; env = Envelopes(raw, n); coverData = File.ReadAllBytes(d + "/cover.jpg"); userCols = Array.ConvertAll(q["cols"].Split(','), v => double.Parse(v, inv)); scroll = (row - 5) * ROW; cursor = "s" + (row + 2); sel.Add(cursor); aPos = T = num("T"); paused = false; started = true; tapeRate = (int)num("rate"); lev = fl("levels.bin"); runs.Add(new[] { 0, T, 0 }); Fold(runs[0], 0);
        long z = (long)Math.Floor(T * tapeRate); var pcm = new byte[END * 4]; using (var f = File.OpenRead(d + "/pcm.bin")) { f.Position = (z - END) * 4; f.Read(pcm, 0, pcm.Length); } for (int i = 0; i < END; i++) for (int c = 0; c < 2; c++) tape[(int)((z - END + i) % TAPE) * 2 + c] = BitConverter.ToInt16(pcm, i * 4 + c * 2); tapeFrom = z - END; tapeTo = z; Sized();
    }
}
