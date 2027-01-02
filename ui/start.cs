// 켜기와 끄기, 한 번만 실행하기, 미디어 키, 1.3까지 쓰던 기억 옮겨 오기
using System; using System.Linq; using System.Net; using System.Threading; using System.Threading.Tasks; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Imaging; using System.Globalization; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;
[assembly: AssemblyTitle("Toneko")] [assembly: AssemblyProduct("Toneko")] [assembly: AssemblyCompany("senjou")] [assembly: AssemblyVersion("2.0.0.0")] [assembly: AssemblyFileVersion("2.0.0.0")]
#if !MAC
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]
#endif
partial class Full {
    // ---------- 엔진 띄우기 ----------
    static int FreePort() { var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); l.Start(); int p = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return p; }
#if !MAC
    static ProcessStartInfo Engine(string home) {   // 설치본은 engine 폴더의 것, 개발 중에는 소스 폴더의 host.py
        string source = Environment.GetEnvironmentVariable("TONEKO_SOURCE"), exe = home + "\\engine\\Toneko Engine.exe"; return source == null ? new ProcessStartInfo(exe, "\"" + home + "\"") : new ProcessStartInfo(source + "\\.venv\\Scripts\\pythonw.exe", "-I \"" + source + "\\host.py\" \"" + home + "\"");
    }
#endif
    static int enginePort; static Task<Process> engine;   // 창을 만드는 동안 엔진도 함께 켜진다
    static void StartEngine(string home) {
        if (!int.TryParse(Environment.GetEnvironmentVariable("TONEKO_PORT"), out enginePort)) enginePort = FreePort(); var p = Engine(home); p.UseShellExecute = false; p.RedirectStandardInput = true; p.CreateNoWindow = true; p.WorkingDirectory = home; p.EnvironmentVariables["TONEKO_PORT"] = enginePort.ToString(); engine = Task.Run(() => Process.Start(p));
    }
    async Task Boot() {
        int port = enginePort; url = "http://127.0.0.1:" + port;
        try { host = await engine; } catch (Exception e) { Toast("Couldn't start the sound engine: " + e.Message, 1e9); EndSplash(); return; }
        bool up = false; for (int i = 0; i < 1300 && !up && !host.HasExited && !closing; i++) { up = await Task.Run(() => System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(l => l.Port == port)); if (!up) await Task.Delay(15); } if (closing) return; if (!up) { Toast("Couldn't start the sound engine. See log.txt.", 1e9); EndSplash(); return; }
        try { set = await Ask("/api/settings"); set.Remove("status"); } catch (Exception) { set = new J(); } Read(); SetVolume(volume); if (set.S("device") != "" && set.S("device").IndexOf(':') < 0) Setting("device", ""); await Refresh(false); Remember("view", view); EndSplash(); Forget(Watch()); Forget(Poll()); Forget(KeepLooking()); Forget(News());
        string last = Recall("song"); double at = 0; if (last == Recall("posId")) double.TryParse(Recall("pos"), NumberStyles.Float, inv, out at); if (set.B("restore") && last != null && lib.ContainsKey(last) && loading == null) Forget(Load(last, false, 1, at)); booted = Ms(); Keys_(); if (given.Count > 0) { var g = given.ToArray(); given.Clear(); Forget(Given(g)); }
        while (!closing) { await Task.Delay(5000); if (host.HasExited && !closing) { Toast("The sound engine stopped. Please restart Toneko. See log.txt.", 1e9); return; } if (!paused) KeepPos(); }
    }
    double booted; List<string> given = new List<string>(); async Task Given(string[] paths) { await Ask("/api/add", Obj("paths", paths, "play", true)); }
    void KeepPos() { if (D == null || songId == null || booted == 0) return; keepsake["posId"] = songId; Remember("pos", Cur.ToString("0.000", inv)); }
    bool asking; async Task LoadOutputs() { if (url == null || asking) return; asking = true; string u = url + "/api/devices"; var got = await Task.Run(() => { int c; try { return J.Parse(Encoding.UTF8.GetString(Call(u, null, out c))) as List<object>; } catch (Exception) { return null; } }); asking = false; outputs = got ?? outputs ?? new List<object>(); dirty = true; }
    void Leave() { closing = true; if (host == null) return; try { host.StandardInput.Close(); if (!host.WaitForExit(6000)) host.Kill(); } catch (Exception) { } }

    // ---------- 미디어 키 ----------
    object controls; string shownId, shownAs = "";
    void Keys_() { try { MakeKeys(); } catch (Exception e) { Console.Error.WriteLine(e); } }   // 이 기능이 없는 Windows. 재생에는 문제가 없다
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] void MakeKeys() { controls = new TonekoNative.Controls(Handle.ToInt64(), name => { try { BeginInvoke((Action)(() => Pressed(name))); } catch (InvalidOperationException) { } }); shownId = null; shownAs = ""; ShowKeys(); }
    void Pressed(string name) { string what = name == "Play" ? paused ? "toggle" : null : name == "Pause" ? paused ? null : "toggle" : name == "Stop" ? "stop" : name == "Next" ? "next" : name == "Previous" ? "prev" : null; if (what != null) { ACT[what].fn(); Wake(); } }
    void ShowKeys() { if (controls == null || key == 0) return; string now_ = paused + "|" + ended; if (now_ == shownAs && aId == shownId) return; try { TellKeys(now_); } catch (Exception e) { Console.Error.WriteLine(e); controls = null; } }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] void TellKeys(string now_) { var c = (TonekoNative.Controls)controls; c.State(!paused, ended); shownAs = now_; if (aId == shownId) return; shownId = aId; Song s; lib.TryGetValue(aId, out s); c.Title(s == null || s.title == "" ? "Toneko" : s.title, s == null ? "" : s.artist); }

    // ---------- 한 번만 실행하기. 두 번째로 켠 것은 받은 파일을 먼저 켠 것에 넘기고 끝난다 ----------
#if !MAC
    delegate bool EachWin(IntPtr h, IntPtr p); [DllImport("user32.dll")] static extern bool EnumWindows(EachWin f, IntPtr p); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string s); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string s, IntPtr v); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string s);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid); [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid); [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int how); [StructLayout(LayoutKind.Sequential)] struct CopyData { public IntPtr kind; public int n; public IntPtr p; } [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, ref CopyData l, int flags, int ms, out IntPtr r);
    static readonly string MARK = "Toneko" + Environment.GetEnvironmentVariable("TONEKO_PORT"); static Mutex single;
    static bool First(string[] paths) {
        single = new Mutex(false, "Local\\" + MARK); double until = Ms() + 30000;
        for (;;) {
            try { if (single.WaitOne(0)) return true; } catch (AbandonedMutexException) { return true; }
            IntPtr found = IntPtr.Zero; EnumWindows((h, p) => { if (GetProp(h, MARK) == IntPtr.Zero) return true; found = h; return false; }, IntPtr.Zero);
            if (found != IntPtr.Zero) { int pid; GetWindowThreadProcessId(found, out pid); AllowSetForegroundWindow(pid); string s = string.Join("\n", paths); IntPtr t = Marshal.StringToHGlobalUni(s), r; var d = new CopyData { kind = (IntPtr)0x746e6b, n = s.Length * 2, p = t }; bool ok = SendMessageTimeout(found, 0x4a, IntPtr.Zero, ref d, 2, 5000, out r) != IntPtr.Zero && r != IntPtr.Zero; Marshal.FreeHGlobal(t); if (ok) return false; }
            if (Ms() > until) { MessageBox.Show("The previous Toneko is still closing. Please try again in a moment.", "Toneko", MessageBoxButtons.OK, MessageBoxIcon.Information); return false; } Thread.Sleep(200);
        }
    }
    bool Handed(ref Message m) {
        if (dying || closing) return false; var d = (CopyData)Marshal.PtrToStructure(m.LParam, typeof(CopyData)); if (d.kind != (IntPtr)0x746e6b) return false; string s = d.n > 0 ? Marshal.PtrToStringUni(d.p, d.n / 2) : ""; m.Result = (IntPtr)1;
        BeginInvoke((Action)(() => { if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, 9); TopMost = true; TopMost = set.B("onTop"); SetForegroundWindow(Handle); if (s == "") return; if (booted == 0) given.AddRange(s.Split('\n')); else Forget(Given(s.Split('\n'))); })); return true;
    }

    // ---------- 1.3까지는 브라우저 엔진이 음량과 마지막 곡을 기억했다. 처음 켤 때 한 번 읽어 온다 ----------
    static void Bring(string home) {
        if (File.Exists(home + "\\ui.txt")) return; string at = home + "\\cache\\webview"; if (!Directory.Exists(at)) return; var got = new Dictionary<string, string>(); var seen = new Dictionary<string, long>();
        try { foreach (var dir in Directory.GetDirectories(at, "leveldb", SearchOption.AllDirectories).Where(d => d.Contains("Local Storage"))) foreach (var f in Directory.GetFiles(dir)) try { byte[] b; using (var q = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { b = new byte[q.Length]; int n = 0, r; while (n < b.Length && (r = q.Read(b, n, b.Length - n)) > 0) n += r; } if (f.EndsWith(".log")) FromLog(b, got, seen); else if (f.EndsWith(".ldb")) FromTable(b, got, seen); } catch (Exception) { } } catch (Exception) { }
        if (got.Count > 0) try { File.WriteAllLines(home + "\\ui.txt", got.Select(p => p.Key + "=" + p.Value)); } catch (IOException) { }
    }
    static readonly string[] KEPT = { "volume", "mode", "view", "playing", "song", "pos", "posId" };
#endif
#if !MAC
    static void Learn(byte[] b, int k, int kn, int v, int vn, long order, bool gone, Dictionary<string, string> got, Dictionary<string, long> seen) {
        string name = Encoding.GetEncoding(28591).GetString(b, k, kn); if (!name.StartsWith("_http://127.0.0.1:8765\0\x01")) return; name = name.Substring(24); if (Array.IndexOf(KEPT, name) < 0) return; long was; if (seen.TryGetValue(name, out was) && was > order) return; seen[name] = order; if (gone || vn < 1) { got.Remove(name); return; } string s = b[v] == 1 ? Encoding.GetEncoding(28591).GetString(b, v + 1, vn - 1) : Encoding.Unicode.GetString(b, v + 1, vn - 1); if (s.IndexOfAny(new[] { '\r', '\n' }) < 0) got[name] = s;
    }
    static int Var(byte[] b, ref int i) { int r = 0, s = 0; for (;;) { int c = b[i++]; r |= (c & 127) << s; if (c < 128) return r; s += 7; } }
    static void FromLog(byte[] b, Dictionary<string, string> got, Dictionary<string, long> seen) {
        var one = new List<byte>(); for (int i = 0; i + 7 <= b.Length; ) {
            if (32768 - i % 32768 < 7) { i += 32768 - i % 32768; continue; } int n = b[i + 4] | b[i + 5] << 8, type = b[i + 6]; i += 7; if (type == 0 || i + n > b.Length) break; if (type < 3) one.Clear(); one.AddRange(new ArraySegment<byte>(b, i, n)); i += n; if (type != 1 && type != 4) continue; var r = one.ToArray(); if (r.Length < 12) continue;
            long order = BitConverter.ToInt64(r, 0); int count = BitConverter.ToInt32(r, 8), at = 12; for (int k = 0; k < count && at < r.Length; k++, order++) { bool put = r[at++] == 1; int kn = Var(r, ref at), ks = at; at += kn; int vn = 0, vs = 0; if (put) { vn = Var(r, ref at); vs = at; at += vn; } Learn(r, ks, kn, vs, vn, order, !put, got, seen); }
        }
    }
    static byte[] Unpack(byte[] b, int at, int n) {   // snappy
        if (b[at + n] == 0) return new ArraySegment<byte>(b, at, n).ToArray(); int i = at, end = at + n, o = 0; var r = new byte[Var(b, ref i)]; while (i < end) { int t = b[i++], len, off; if ((t & 3) == 0) { len = t >> 2; if (len > 59) { int e = len - 59; len = 0; for (int q = 0; q < e; q++) len |= b[i++] << 8 * q; } len++; Buffer.BlockCopy(b, i, r, o, len); i += len; o += len; continue; } if ((t & 3) == 1) { len = (t >> 2 & 7) + 4; off = t >> 5 << 8 | b[i++]; } else if ((t & 3) == 2) { len = (t >> 2) + 1; off = b[i] | b[i + 1] << 8; i += 2; } else { len = (t >> 2) + 1; off = BitConverter.ToInt32(b, i); i += 4; } for (int q = 0; q < len; q++, o++) r[o] = r[o - off]; } return r;
    }
    static void Each(byte[] b, Action<byte[], byte[], int, int> f) { int end = b.Length - 4 - 4 * BitConverter.ToInt32(b, b.Length - 4), i = 0; var key = new byte[0]; while (i < end) { int same = Var(b, ref i), more = Var(b, ref i), vn = Var(b, ref i); var k = new byte[same + more]; Buffer.BlockCopy(key, 0, k, 0, same); Buffer.BlockCopy(b, i, k, same, more); i += more; f(key = k, b, i, vn); i += vn; } }
    static void FromTable(byte[] b, Dictionary<string, string> got, Dictionary<string, long> seen) {
        int i = b.Length - 48; Var(b, ref i); Var(b, ref i); int at = Var(b, ref i), n = Var(b, ref i); Each(Unpack(b, at, n), (k, d, v, vn) => { int p = v, a = Var(d, ref p), z = Var(d, ref p); Each(Unpack(b, a, z), (key, e, w, wn) => { int kn = key.Length - 8; long tag = BitConverter.ToInt64(key, kn); var all = new byte[kn + wn]; Buffer.BlockCopy(key, 0, all, 0, kn); Buffer.BlockCopy(e, w, all, kn, wn); Learn(all, 0, kn, kn, wn, tag >> 8, (tag & 255) == 0, got, seen); }); });
    }

    // ---------- 시작 ----------
#endif
#if !MAC
    [STAThread] static void Main(string[] a) {
        SetProcessDPIAware(); string here = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); if (a.Length > 4 && a[0] == "shot") { Shot(a); return; }
        ServicePointManager.DefaultConnectionLimit = 24; Environment.CurrentDirectory = Environment.SystemDirectory; var paths = a.Where(p => File.Exists(p) || Directory.Exists(p)).Select(Path.GetFullPath).ToArray(); if (!First(paths)) return;
        Bring(here); StartEngine(here); ThreadPool.SetMinThreads(8, 8); var f = new Full(here, here + "\\files", 0, 0, null); f.given.AddRange(paths); WindowsFormsSynchronizationContext.AutoInstall = false; f.splash = true; SetProp(f.Handle, MARK, (IntPtr)1); f.Show(); f.Frame_(); SynchronizationContext.SetSynchronizationContext(new Ui(f)); int hz; using (var q = f.CreateGraphics()) { IntPtr dc = q.GetHdc(); hz = GetDeviceCaps(dc, 116); q.ReleaseHdc(dc); } int skip = Math.Max(1, (int)Math.Floor(hz / 60.0 + 0.05)); Forget(f.Boot());
        while (!f.dying) {
            double t = Ms(), due = f.Due(); bool seen = f.WindowState != FormWindowState.Minimized, busy = !f.paused || f.dirty || t < f.awake || t < f.settle || t >= due || f.moving != null || f.boxing != null;
            bool hid = busy && seen && !f.dirty && t >= f.awake && f.moving == null && f.boxing == null && f.Hidden_(t);   // 가려진 동안에는 바뀐 것이 있을 때와 1초에 한 번만 그린다 (작업 표시줄의 미리 보기용)
            if (busy && seen && (!hid || t - f.drawnAt >= 1000)) { f.Frame_(); Application.DoEvents(); for (int i = 0; i < skip; i++) DwmFlush(); } else { MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, hid ? 50 : seen ? (uint)Clamp(due - t, 1, 500) : 500, 0x4ff, 4); Application.DoEvents(); }
        }
        f.Leave(); GC.KeepAlive(single); Environment.Exit(0);
    }
    // 그림 비교용: 저장해 둔 한 순간을 그대로 놓는다. 여섯째 인자는 열어 둘 것
#endif
    static void Shot(string[] a) {
        var g = new Full(null, a[5], int.Parse(a[2]), int.Parse(a[3]), a[4]); g.Files(a[5]); g.Show(); g.Frame_(); g.State_(a.Length > 6 ? a[6] : ""); for (int i = 0; i < 3; i++) { g.dt = 0; g.Paint_(); Application.DoEvents(); Wait_(); }
#if !MAC
        using (var b = new Bitmap((int)g.W, (int)g.H, PixelFormat.Format32bppRgb)) { using (var q = Graphics.FromImage(b)) { IntPtr dc = q.GetHdc(); PrintWindow(g.Handle, dc, 3); q.ReleaseHdc(dc); } b.Save(a[1], ImageFormat.Png); }
#else
        Sk.Save(g.win, a[1]);
#endif
    }
#if MAC
    static void Wait_() { }
#else
    static void Wait_() { DwmFlush(); }
#endif
    bool tagged; void State_(string s) {
        set["keys"] = new J(); set["theme"] = theme; booted = 1; lastKey = true; Action<string, bool> tip = (id, low) => { tipId = id; tipOn = 0; };
        switch (s) {
            case "menu": OpenHead(2); menus[0].on = 0; OpenSub(0); menus[1].on = 0; OpenSub(1); break; case "edit": OpenHead(1); break; case "view": OpenPrefs("view"); break; case "keys": OpenPrefs("keys"); break; case "play": OpenPrefs("play"); break; case "anal": OpenPrefs("analysis"); break; case "dsp": OpenPrefs("dsp"); break; case "plug": OpenPrefs("plug"); break; case "rack": case "both": case "pick": set["rack"] = new List<object> { Obj("key", 1.0, "kind", "VST3", "name", "Room Reverb", "vendor", "Maker", "on", true), Obj("key", 2.0, "kind", "VST", "name", "Tape Warmth", "vendor", "Maker", "on", false) }; set["rackOn"] = true; if (s == "both") OpenPrefs("plug"); OpenRack(); if (s == "pick") OpenPick(2); break; case "bad": absent.Add(songs[RowAt(LY + 2 * ROW)].id); broken[songs[RowAt(LY + 4 * ROW)].id] = ""; break; case "set": OpenHead(4); break;
            case "ask": Forget(AskBox("New playlist", "", "Playlist")); break; case "del": Forget(AskBox("Delete playlist", "Delete \"" + lists[0].name + "\" (" + Tracks(lists[0].ids.Count) + ")? This can't be undone.\nYour music files will not be deleted.", null)); break; case "about": About(); break; case "tip": tip("beatReset", true); break; case "tip2": tip("orderShuffle", false); break;
            case "find": OpenSearch(); seek.Put("feat"); break; case "findoff": OpenSearch(); seek.Put("feat"); BlurSearch(); break; case "drag": tagged = true; break; case "splash": splash = true; break; case "news": offer = "1.9.1"; break; case "drop": dropping = true; break;
        }
    }
}
