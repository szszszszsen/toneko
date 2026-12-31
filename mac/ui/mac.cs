// 맥판의 켜기와 끄기, 그리고 화면 코드가 Windows에 직접 묻던 것들의 맥 답
#if MAC
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Net.Http; using System.Text; using System.Threading; using System.Windows.Forms;

partial class Full {
    // ---------- 켜기 ----------
    static ProcessStartInfo Engine(string home) { return new ProcessStartInfo(HERE + "/toneko-engine", "\"" + home + "\""); }
    static readonly string HERE = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('/');
    static void Main(string[] a) {
        System.Windows.Forms.Later.Start();
        if (a.Length > 4 && a[0] == "shot") { if (Environment.GetEnvironmentVariable("TONEKO_GPU") != null) Mac.Start(true); else Mac.Off(); Shot(a); return; }
        string home = Environment.GetEnvironmentVariable("TONEKO_HOME") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "/Library/Application Support/Toneko"; Directory.CreateDirectory(home); var paths = a.Where(p => File.Exists(p) || Directory.Exists(p)).Select(Path.GetFullPath).ToArray();
        FileStream only; try { only = new FileStream(home + "/lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); } catch (IOException) { return; }   // 이미 켜져 있다. 파일을 여는 것은 macOS가 켜져 있는 쪽에 넘긴다
        Environment.CurrentDirectory = home; ThreadPool.SetMinThreads(8, 8); StartEngine(home); Mac.Start(false); var f = new Full(home, HERE + "/../Resources/files", 0, 0, null); f.given.AddRange(paths); f.splash = true; f.Show(); f.Frame_(); SynchronizationContext.SetSynchronizationContext(new Ui(f)); Mac.Ready(); Forget(f.Boot());
#if PROBE
        f.Probe_();
#endif
        while (!f.dying) Mac.Drained(() => {   // Windows판의 Main과 같은 규칙. 한 바퀴마다 비우지 않으면 Skia와 Metal이 그리며 만든 임시 객체가 끝없이 쌓인다
            double t = Ms(), due = f.Due(); bool seen = f.WindowState != FormWindowState.Minimized, busy = !f.paused || f.dirty || t < f.awake || t < f.settle || t >= due || f.moving != null || f.boxing != null; bool hid = busy && seen && !f.dirty && t >= f.awake && f.moving == null && f.boxing == null && Mac.Covered;
            if (busy && seen && (!hid || t - f.drawnAt >= 1000)) { f.Frame_(); Mac.Pump(0); for (int i = 0; i < Mac.Skip; i++) Mac.VSync(); } else Mac.Pump((hid ? 50 : seen ? Clamp(due - t, 1, 500) : 500) / 1000);
        });
        f.Leave(); GC.KeepAlive(only); Environment.Exit(0);
    }
    public override void Frame() { if (frames > 0) Frame_(); }
    public override void Rescaled() { dp = DeviceDpi / 96.0; dirty = true; }
    public override void Files_(string[] paths) { if (paths.Length == 0) return; if (booted == 0) given.AddRange(paths); else Forget(Given(paths)); }

    // ---------- 엔진과의 통신 ----------
    static readonly HttpClient web = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(60) };
    static byte[] Call(string u, string body, out int code) {
        using (var q = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, u)) { if (body != null) q.Content = new StringContent(body, Encoding.UTF8, "application/json"); using (var r = web.SendAsync(q).ConfigureAwait(false).GetAwaiter().GetResult()) { code = (int)r.StatusCode; return r.Content.ReadAsByteArrayAsync().ConfigureAwait(false).GetAwaiter().GetResult(); } }
    }

    // ---------- 글을 쓰는 칸 ----------
    static int GetCaretBlinkTime() { return 530; }
    void SyncIme() { bool on = Typing != null; if (on != imeOn) { imeOn = on; if (!on) Mac.StopWriting(); } }
    void EndComp() { var e = Typing; if (e == null || e.comp == "") return; string s = e.comp; e.comp = ""; Mac.StopWriting(); e.Put(s, true); }
    public override bool Writing { get { return Typing != null; } }
    public override void Typed_(string s) { var e = Typing; if (e == null) return; e.comp = ""; e.Put(s ?? "", true); Wake(); }
    public override void Composing_(string s) { var e = Typing; if (e == null) return; if (e.From != e.To) e.Put(""); e.comp = s; e.blink = Ms(); if (e.changed != null) e.changed(); Wake(); }
    public override void CaretBox_(out double x, out double y, out double h) { x = y = h = 0; var e = Typing; if (e == null) return; x = (e.x - e.off + Wide(e.text.Substring(0, e.caret), e.fs, false, 0, e.font)) * dp; y = e.y * dp; h = e.h * dp; }

    // ---------- 그 밖에 Windows에 묻던 것 ----------
    static int StrCmpLogicalW(string a, string b) { return Mac.Compare(a, b); }
    static short GetAsyncKeyState(int k) { return Mac.ButtonDown ? short.MinValue : (short)0; }
    static bool AllowSetForegroundWindow(int pid) { Mac.Yield(pid); return true; }
    static string Sign(Keys c, bool shift) { return Mac.Sign(shift); }
    static string KeyName(string k) { return k.Contains("Tab") ? k : k.Replace("Ctrl+", "Cmd+").Replace("Alt+", "Option+"); }   // ⌘과 ⌃ 모두 듣는다. ⌘Tab은 macOS의 것이라 Ctrl로 적는다
    static Cursor Fist { get { return Cursors.Fist; } } static Cursor CopyHand { get { return Cursors.Copy; } }
    string PickFolder() { var g = Mac.PickFiles(true, false, null); return g == null || g.Length == 0 ? null : g[0]; }
    static void Browse(string url) { Mac.Open(url); } static void ShowFile(string path) { Mac.Reveal(path); }

    // Windows에만 있는 글꼴의 자리에 쓰는 맥 글꼴
    static readonly Dictionary<string, string> MACFONT = new Dictionary<string, string> {
        { "segoeui", "@Helvetica Neue|400" }, { "seguisb", "@Helvetica Neue|500" }, { "segoeuib", "@Helvetica Neue|700" }, { "seguibl", "@Arial Black|900" }, { "ariblk", "@Arial Black|900" }, { "@Bahnschrift|400", "@DIN Alternate|700" }, { "@Bahnschrift|600", "@DIN Alternate|700" }, { "@Bahnschrift|700", "@DIN Alternate|700" }, { "@Bahnschrift|700|3", "@DIN Condensed|700" },
        { "trebuc", "@Trebuchet MS|400" }, { "trebucbd", "@Trebuchet MS|700" }, { "GOTHIC", "@Futura|500" }, { "GOTHICB", "@Futura|700" }, { "times", "@Times New Roman|400" }, { "timesbd", "@Times New Roman|700" }, { "Gabriola", "@Apple Chancery|400" }, { "cambria.ttc", "@Palatino|400" }, { "cambriab", "@Palatino|700" }, { "@Cambria Math|400", "@Helvetica Neue|400" }, { "@Cambria Math|700", "@Helvetica Neue|700" },
        { "malgun", "@Apple SD Gothic Neo|400" }, { "malgunbd", "@Apple SD Gothic Neo|700" }, { "gulim.ttc#1", "@Apple SD Gothic Neo|400" }, { "batang.ttc", "@AppleMyungjo|400" }, { "YuGothM.ttc", "@Hiragino Sans|400" }, { "YuGothB.ttc", "@Hiragino Sans|700" }, { "msyh.ttc", "@PingFang SC|400" }, { "msyhbd.ttc", "@PingFang SC|600" }, { "seguisym", "@Apple Symbols|400" }, { "simsun.ttc", "@Songti SC|400" } };
}
#endif
