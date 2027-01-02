// 재생과 목록, 메뉴, 단축키. 소리와 분석은 따로 띄운 엔진(host.py)이 맡고, 여기서는 HTTP로 묻고 시킨다
using System; using System.Linq; using System.Net; using System.Threading; using System.Threading.Tasks; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Globalization; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;
// ---------- JSON ----------
class J : Dictionary<string, object> {
    public string S(string k) { object v; return TryGetValue(k, out v) && v != null ? v is double ? ((double)v).ToString("R", CultureInfo.InvariantCulture) : v.ToString() : ""; }
    public double N(string k, double or = 0) { object v; return TryGetValue(k, out v) && v is double ? (double)v : or; }
    public bool B(string k, bool or = false) { object v; return TryGetValue(k, out v) && v is bool ? (bool)v : or; }
    public J O(string k) { object v; return TryGetValue(k, out v) ? v as J : null; }
    public List<object> L(string k) { object v; return TryGetValue(k, out v) ? v as List<object> : null; }
    public static object Parse(string s) { int i = 0; return Value(s, ref i); }
    static void Skip(string s, ref int i) { while (i < s.Length && s[i] <= ' ') i++; }
    static object Value(string s, ref int i) {
        Skip(s, ref i); char c = s[i];
        if (c == '{') { var o = new J(); i++; Skip(s, ref i); while (s[i] != '}') { Skip(s, ref i); string k = Str(s, ref i); Skip(s, ref i); i++; o[k] = Value(s, ref i); Skip(s, ref i); if (s[i] == ',') i++; Skip(s, ref i); } i++; return o; }
        if (c == '[') { var a = new List<object>(); i++; Skip(s, ref i); while (s[i] != ']') { a.Add(Value(s, ref i)); Skip(s, ref i); if (s[i] == ',') i++; Skip(s, ref i); } i++; return a; }
        if (c == '"') return Str(s, ref i); if (c == 't') { i += 4; return true; } if (c == 'f') { i += 5; return false; } if (c == 'n') { i += 4; return null; }
        if (c == 'N' || c == 'I') { i += c == 'N' ? 3 : 8; return null; }
        int z = i; while (z < s.Length && ("+-.eE".IndexOf(s[z]) >= 0 || s[z] >= '0' && s[z] <= '9')) z++; if (z == i) throw new FormatException("bad json"); double d = double.Parse(s.Substring(i, z - i), NumberStyles.Float, CultureInfo.InvariantCulture); i = z; return d;
    }
    static string Str(string s, ref int i) {
        int z = ++i; while (s[z] != '"' && s[z] != '\\') z++; if (s[z] == '"') { string q = s.Substring(i, z - i); i = z + 1; return q; }
        var b = new StringBuilder(); while (s[i] != '"') { char c = s[i++]; if (c != '\\') { b.Append(c); continue; } c = s[i++]; if (c == 'u') { b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; } else b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c == 'r' ? '\r' : c == 'b' ? '\b' : c == 'f' ? '\f' : c); } i++; return b.ToString();
    }
    public static string Write(object v) {
        if (v == null) return "null"; if (v is bool) return (bool)v ? "true" : "false"; if (v is string) return Quote((string)v); if (v is double || v is int || v is float) return Convert.ToDouble(v).ToString("R", CultureInfo.InvariantCulture);
        var d = v as Dictionary<string, object>; if (d != null) return "{" + string.Join(",", d.Select(p => Quote(p.Key) + ":" + Write(p.Value))) + "}"; return "[" + string.Join(",", ((System.Collections.IEnumerable)v).Cast<object>().Select(Write)) + "]";
    }
    static string Quote(string s) { var b = new StringBuilder("\""); foreach (char c in s) if (c == '"' || c == '\\') b.Append('\\').Append(c); else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); return b.Append('"').ToString(); }
}
class Ui : SynchronizationContext {   // 뒤에서 하던 일의 다음 차례를 창의 스레드에서 이어 간다
    readonly Control on; public Ui(Control c) { on = c; }
    public override void Post(SendOrPostCallback d, object s) { try { on.BeginInvoke((Action)(() => d(s))); } catch (InvalidOperationException) { } }
    public override void Send(SendOrPostCallback d, object s) { on.Invoke((Action)(() => d(s))); }
    public override SynchronizationContext CreateCopy() { return this; }
}
#if !MAC
[ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPick {
    [PreserveSig] int Show(IntPtr w); void a(); void b(); void c(); void d(); void e(); void SetOptions(int o); void GetOptions(out int o); void f(); void g(); void h(); void i(); void j(); void j2(); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s); void k(); void l(); void GetResult([MarshalAs(UnmanagedType.IUnknown)] out object r); }
[ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IItem { void a(); void b(); void GetName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string s); }
#endif

// ---------- 재생과 목록. web\app.js와 같은 규칙이다 ----------
partial class Full {
    class Song { public string id = "", title = "", artist = "", album = "", albumArtist = "", track = "", disc = "", path = "", codec = "", profile = "", ext = "", rate = "", ch = ""; public double dur, kbps, bpm; public int key = -1; public bool lossless; public string Key { get { return key < 0 ? "—" : key < 12 ? KEYS[key] : RELMIN[key - 12] + "m"; } } public string Bpm { get { return bpm > 0 ? Math.Round(bpm).ToString(inv) : "—"; } } }
    class Track { public bool pending = true, isFix; public double dur, bpm, integ = double.NaN; public float[] beats = { 0, 1 }, m = { }, s = { }, kicks = { }; public byte[] wave = { }, lr = { }, lows = { }, highs = { }, dots = { }; public string key = "—", scale = "—", fix = ""; }
    class PlayList { public string id, name; public List<string> ids = new List<string>(); }
    class Job { public double pct; public bool bg, error, lost; }   // lost: 파일이 없어서 난 오류
    class Undo { public string list, list2; public List<string> ids, ids2; }

    static readonly Stopwatch clock = Stopwatch.StartNew(); static double Ms() { return clock.Elapsed.TotalMilliseconds; }
    static string Tracks(int k) { return k + (k == 1 ? " track" : " tracks"); }

    // ---------- 통신 ----------
    string url, home; Process host; bool closing;
#if !MAC
    static byte[] Call(string u, string body, out int code) {
        var r = (HttpWebRequest)WebRequest.Create(u); r.Proxy = null; r.ServicePoint.Expect100Continue = false; r.ServicePoint.UseNagleAlgorithm = false; r.Timeout = 60000;
        if (body != null) { r.Method = "POST"; r.ContentType = "application/json"; var b = Encoding.UTF8.GetBytes(body); r.ContentLength = b.Length; using (var q = r.GetRequestStream()) q.Write(b, 0, b.Length); }
        HttpWebResponse a; try { a = (HttpWebResponse)r.GetResponse(); } catch (WebException e) { a = e.Response as HttpWebResponse; if (a == null) throw; }
        using (a) using (var i = a.GetResponseStream()) { code = (int)a.StatusCode; var m = new MemoryStream(a.ContentLength > 0 ? (int)a.ContentLength : 0); i.CopyTo(m); return m.Length == m.Capacity ? m.GetBuffer() : m.ToArray(); }
    }
#endif
    Task<byte[]> Take(string path) { string u = url + path; return Task.Run(() => { int c; try { var b = Call(u, null, out c); return c == 200 ? b : null; } catch (Exception) { return null; } }); }   // 없는 파일이면 null
    Task<J> Ask(string path, J body = null) { string u = url + path, b = body == null ? null : J.Write(body); return Task.Run(() => { int c; var r = (J)J.Parse(Encoding.UTF8.GetString(Call(u, b, out c))); r["status"] = (double)c; return r; }); }
    static J Obj(params object[] kv) { var r = new J(); for (int i = 0; i < kv.Length; i += 2) r[(string)kv[i]] = kv[i + 1]; return r; }
    static async void Forget(Task t) { try { await t; } catch (Exception e) { Console.Error.WriteLine(e); } }

    // ---------- 설정과 기억해 둘 것 ----------
    J set = new J(); Dictionary<string, string> keepsake = new Dictionary<string, string>(); Task saving = Task.FromResult(0);
    string Recall(string k) { string v; return keepsake.TryGetValue(k, out v) ? v : null; }
    void Remember(string k, string v) { if (Recall(k) == v) return; keepsake[k] = v; if (home == null) return; try { File.WriteAllLines(home + "/ui.txt", keepsake.Select(p => p.Key + "=" + p.Value)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    void Setting(string k, object v) { set[k] = v; Read(); Wake(); Forget(SaveSettings()); }
    async Task SaveSettings() { var before = saving; var done = new TaskCompletionSource<int>(); saving = done.Task; await before; bool ok = true; try { await Ask("/api/settings", set); } catch (Exception) { ok = false; } done.SetResult(0); if (!ok) Toast("Couldn't save settings."); }
    bool queued; void SaveSoon() { Wake(); if (!queued) { queued = true; Forget(SaveLast()); } } async Task SaveLast() { await saving; queued = false; await SaveSettings(); }   // 끄는 동안 잇달아 바뀌면 마지막 값만
    void Read() {
        PPS = set.N("specSpeed", 165); vuMin = set.N("vuMin", -48); beatTail = set.B("beatTail", true); pulse = Pulse_; if (pulse == "kick") Forget(LoadKicks()); beatGlow = set.B("beatGlow", true); follow = set.B("follow", true); prefetch = set.B("prefetch", true); if (TopMost != set.B("onTop")) TopMost = set.B("onTop"); string t = set.S("theme"); if (GONE.ContainsKey(t)) set["theme"] = t = Known(t); if (t != "" && t != theme && THEMES.ContainsKey(t)) Theme(t);
        var r = set.S("specRange").Split('-'); double lo = 0, hi = 0; bool fine = r.Length == 2 && double.TryParse(r[0], NumberStyles.Float, inv, out lo) && double.TryParse(r[1], NumberStyles.Float, inv, out hi) && lo >= 20 && hi <= 20000 && lo < hi; specLo = fine ? lo : 20; specHi = fine ? hi : 20000; var c = set.L("cols"); userCols = c != null && c.Count == 4 && c.All(v => v is double) ? c.Select(v => (double)v).ToArray() : null;
    }
    string pulse = "beat"; bool beatTail = true, beatGlow = true, follow = true, prefetch = true; double specLo = 20, specHi = 20000;

    // ---------- 소리. 엔진에 명령을 보내고, 돌아온 위치를 시계로 이어 지금 들리는 시점을 안다 ----------
    bool paused = true, ended, alive, started; double staysAt; /* ASIO 장치가 지금 도는 샘플레이트. 곡을 여기에 맞춘다 */ int key, seq = -1, busy; string aId, aError, aNote; double aPos, aAt; Task line = Task.FromResult(0); Dictionary<string, J> want = new Dictionary<string, J>();
    double Cur { get { return paused || !alive ? aPos : aPos + (Ms() - aAt) / 1000; } }
    void SetPos(double t) { aPos = t; aAt = Ms(); }
    async Task<J> Send(Func<J> body) {
        busy++; var before = line; var done = new TaskCompletionSource<int>(); line = done.Task; await before; J r = null;
        try { r = await Ask("/api/player", body()); } catch (Exception) { }
        busy--; if (r != null && busy == 0) Take(r); done.SetResult(0); return r;
    }
    Task<J> Last(string op, J body) {   // 끌고 있는 동안처럼 잇달아 오면 마지막 것만
        bool first = !want.ContainsKey(op); want[op] = body; if (!first) return Task.FromResult<J>(null); return Send(() => { var b = want[op]; want.Remove(op); b["op"] = op; return b; });
    }
    void Play_() { wanted = true; if (ended) SetPos(0); aAt = Ms(); paused = ended = alive = false; OnPlay(); Forget(Send(() => Obj("op", "resume"))); }
    void Pause_() { wanted = false; if (paused) return; SetPos(Cur); paused = true; OnPause(); Forget(Send(() => Obj("op", "pause"))); }
    void SeekTo(double t) { SetPos(t); ended = false; levAt = -1; Wake(); SyncTitle(); Forget(Last("seek", Obj("pos", t))); }
    void OnPlay() { started = true; if (levOver) LevReset(); SyncTitle(); Wake(); }
    void OnPause() { SyncTitle(); Wake(); settle = Ms() + 4000; }   // 미터가 내려앉을 때까지 움직이는 층만 그린다
    void Take(J st) {
        int k = (int)st.N("key"); bool moved = k != key, wasPaused = paused, wasEnded = ended; string wasError = aError; seq = (int)st.N("seq"); key = k; aId = st.S("id"); aError = st.S("error"); if (st.S("note") != "" && st.S("note") != aNote) Toast(st.S("note"), 8000); if (aNote != st.S("note") || staysAt != st.N("held")) Wake(); aNote = st.S("note"); staysAt = st.N("held"); if (k == 0) return; if (moved) HandOver();
        bool live_ = st.B("live"); double pos = st.N("pos"), off = pos - Cur; if (live_ && loading == null && aId == songId) dead.Clear(); if (live_ && broken.Count > 0) { Job o; if (!(jobs.TryGetValue(aId, out o) && o.error) && broken.Remove(aId)) dirty = true; } SetPos(moved || !live_ || !alive || paused || Math.Abs(off) > 0.05 ? pos : Cur + off * 0.2);
        paused = !st.B("playing"); alive = live_; ended = st.B("ended"); if (moved && st.B("auto")) Went(aId); if (wasPaused != paused) { if (paused) OnPause(); else OnPlay(); }
        if (ended && !wasEnded) { Hear(); SyncTitle(); Wake(); Next(true); } if (aError != "" && (aError != wasError || moved)) Broke(aError, aId, st.B("unreadable")); Hear(); Plan(); ShowKeys();
    }
    async Task Watch() { while (!closing) { J st = null; try { st = await Ask("/api/player?seq=" + seq); } catch (Exception) { } if (st == null) await Task.Delay(1000); else if (busy == 0 && st.N("seq") >= seq) Take(st); else await Task.Delay(20); } }
    double volume = 80, unmuted = 80;
    void SetVolume(double v) { volume = Clamp(Math.Floor(v + 0.5), 0, 100); Remember("volume", volume.ToString(inv)); Wake(); Forget(Last("volume", Obj("value", volume / 100 * volume / 100))); }
    void Mute() { if (volume > 0) { unmuted = volume; SetVolume(0); } else SetVolume(unmuted); }
    void Toggle() { if (D == null) { if (songs.Count > 0) PlayRow(cursor ?? songs[0].id); else Open("files"); return; } if (paused) Play_(); else Pause_(); }
    void Stop() { Pause_(); LevStop(); if (D != null) SeekTo(0); }
    void Seek(double t) { if (D != null) SeekTo(Clamp(t, 0, D.dur - 0.05)); }

    // 미터가 쓸 소리. 들리기 전에 미리 받아 두었다가, 지금 들리는 표본이 끝에 오게 꺼낸다. 음량 조절 전 신호다
    const int TAPE = 1 << 20; short[] tape = new short[TAPE * 2]; int tapeKey, tapeRate = 48000; long tapeFrom, tapeTo; bool pulling; double pullAt;
    // 리미터나 클리퍼가 줄인 양. DSP 화면의 LessRow가 보일 때만 부른다
    async Task TakeLess() { lessAsk = true; try { var b = await Take("/api/cut"); double v; if (b != null && double.TryParse(System.Text.Encoding.ASCII.GetString(b), System.Globalization.NumberStyles.Float, inv, out v)) { lessNow = Math.Max(lessNow, v); if (v >= lessTop) { lessTop = v; lessTopAt = Ms(); } } } finally { lessAsk = false; } }
    async Task Pull() {
        int k = key; pulling = true;
        try {
            var b = await Take("/api/wave?key=" + k + "&from=" + (tapeKey == k ? tapeTo : -1)); if (b == null) { pullAt = Ms() + 1000; return; } if (k != key) return; int len = (b.Length - 8) / 4; if (len <= 0) { pullAt = Ms() + 60; return; }
            int rate = BitConverter.ToInt32(b, 0); long at = BitConverter.ToInt32(b, 4); if (tapeKey != k || at != tapeTo) { tapeKey = k; tapeRate = rate; tapeFrom = at; } int skip = Math.Max(0, len - TAPE);
            for (int done = skip; done < len; ) { int to = (int)((at + done) % TAPE), part = Math.Min(len - done, TAPE - to); Buffer.BlockCopy(b, 8 + done * 4, tape, to * 4, part * 4); done += part; } tapeTo = at + len; tapeFrom = Math.Max(tapeFrom, tapeTo - TAPE);
        } finally { pulling = false; }
    }
    void Listen() {
        long at = (long)Math.Floor(T * tapeRate); bool mine = tapeKey == key; if (home != null && !paused && !pulling && Ms() > pullAt && (!mine || tapeTo - at < 0.8 * tapeRate)) Forget(Pull()); if (paused || !mine) { Array.Clear(bufL, 0, END); Array.Clear(bufR, 0, END); return; }
        long s = at - END; for (int i = 0; i < END; i++, s++) if (s >= tapeFrom && s < tapeTo) { int q = (int)(s % TAPE) * 2; bufL[i] = tape[q] / 32768f; bufR[i] = tape[q + 1] / 32768f; } else bufL[i] = bufR[i] = 0;
    }

    // ---------- 실제로 들은 부분의 최댓값 ----------
    float[] lev; bool levOver; double momentAt = -1;
    void LevReset() { momentAt = -1; tpMax = rmsMax = 0; levAt = -1; runs.Clear(); levOver = false; } void LevStop() { rmsMax = 0; levAt = -1; levOver = true; } void LevCut() { if (lev == null) { runs.Clear(); levAt = -1; } else if (levAt >= 0) runs.Add(new[] { levAt, levAt, 0 }); }
    void Hear() {
        if (home == null) return; if (levOver || paused && !ended) { levAt = -1; return; } double t = Math.Max(0, Cur); if (levAt >= 0 && t <= levAt && levAt - t < 0.2) return;
        if (levAt < 0 || t < levAt) runs.Add(new[] { levAt = t < 0.3 ? 0 : t - 0.05, t, 0 }); var run = runs[runs.Count - 1]; run[1] = t; if (lev != null) Fold(run, levAt); levAt = t;
    }
    // 박자 효과가 터지는 때: off, beat(박자마다), kick(킥마다). 1.5.0까지는 켜고 끄기만 했다
    string Pulse_ { get { string p = set.S("pulse"); return p == "off" || p == "beat" || p == "kick" ? p : set.B("beatPulse", true) ? "beat" : "off"; } }
    float[] hits_ = { }; string hitsOf; int hitTurn;   // 지금 곡의 킥: 시각(초), 세기(0~1)가 번갈아
    async Task LoadKicks() { string id = songId; if (id == null || hitsOf == id) return; int turn = ++hitTurn; hitsOf = id; hits_ = new float[0]; var b = await Take("/library/" + id + "/kicks.bin"); if (turn != hitTurn) return; if (b == null) { hitsOf = null; return; } var f = new float[b.Length / 8 * 2]; Buffer.BlockCopy(b, 0, f, 0, f.Length * 4); hits_ = f; MarkKicks(); Wake(); }
    void MarkKicks() {   // DOTS의 킥 표시: 가장 가까운 1/16박 칸
        if (D == null || D.pending || hitsOf != songId || D.beats.Length < 2) return; var b = D.beats; int most = D.lr.Length; D.kicks = Enumerable.Range(0, hits_.Length / 2).Select(i => hits_[2 * i]).Where(t => t > b[0] - 0.05 && t < b[b.Length - 1]).Select(t => (float)Math.Floor(4 * BeatIn(t, b) + 0.5)).Where(v => v < most).Distinct().ToArray(); Fresh();
    }
    int HitAt(double t) { int a = 0, b = hits_.Length / 2; while (a < b) { int c = (a + b) / 2; if (hits_[2 * c] <= t) a = c + 1; else b = c; } return a - 1; }   // t까지 울린 마지막 킥. 없으면 -1
    double Fade_ { get { return D != null && D.bpm > 0 ? Clamp(60 / D.bpm, 0.25, 0.6) : 0.4; } }   // 킥 하나가 퍼져 사라지는 시간. 한 박과 같다
    async Task LoadLevels(string id, int turn) { lev = null; LevReset(); var b = await Take("/library/" + id + "/levels.bin"); if (b == null || turn != loadTurn) return; var f = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, f, 0, f.Length * 4); lev = f; foreach (var r in runs) Fold(r, r[0]); Wake(); }

    // ---------- 서버와 목록 ----------
    List<PlayList> lists = new List<PlayList>(); Dictionary<string, Song> lib = new Dictionary<string, Song>(); Dictionary<string, Job> jobs = new Dictionary<string, Job>(); List<Song> songs = new List<Song>(); string view, playing, message = "", filter = ""; double total, toastAt, rev, tick = -1, scanSeq; bool scanBusy, choosing;
    void Toast(string m, double ms = 4000) { message = m; toastAt = Ms() + ms; Wake(); }
    PlayList ListOf(string id) { return lists.Find(l => l.id == id) ?? (lists.Count > 0 ? lists[0] : new PlayList { id = "", name = "" }); }
    List<Song> Known(IEnumerable<string> ids) { var r = new List<Song>(); Song s; foreach (var i in ids) if (lib.TryGetValue(i, out s)) r.Add(s); return r; } List<Song> Full_() { return Known(ListOf(view).ids); } List<Song> PlaySongs() { return Known(ListOf(playing).ids); }
    double MaxScroll { get { return Math.Max(0, songs.Count * ROW - LH); } }
    void ApplyView() { var words = filter.ToLowerInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries); songs = Full_(); if (words.Length > 0) songs = songs.FindAll(s => { string t = (s.title + "\n" + s.artist + "\n" + s.album + "\n" + s.path.Substring(s.path.LastIndexOf(Path.DirectorySeparatorChar) + 1)).ToLowerInvariant(); return words.All(w => t.Contains(w)); }); total = songs.Sum(s => s.dur); var ids = new HashSet<string>(songs.Select(s => s.id)); sel.IntersectWith(ids); if (cursor != null && !ids.Contains(cursor)) cursor = null; scroll = Clamp(scroll, 0, MaxScroll); Wake(); }
    static Song ToSong(J s) { return new Song { id = s.S("id"), title = s.S("title"), artist = s.S("artist"), album = s.S("album"), albumArtist = s.S("albumArtist"), track = s.S("track"), disc = s.S("disc"), path = s.S("path"), codec = s.S("codec"), profile = s.S("profile"), ext = s.S("ext"), rate = s.S("rate"), ch = s.S("channels"), dur = s.N("dur"), kbps = s.N("kbps"), bpm = s.N("bpm"), key = s.ContainsKey("key") ? (int)s.N("key") : -1, lossless = s.B("lossless") }; }
    const string LOST = "Internal server stopped. Please restart Toneko.";   // 다시 이어지면 지운다. 컴퓨터가 절전에서 깨어날 때 잠깐 끊길 수 있다
    double marks;   // 받아 둔 키와 BPM의 번호
    async Task<bool> Refresh(bool wait) {
        J j = null; try { j = await Ask("/api/state?rev=" + rev + "&marks=" + marks + (wait ? "&tick=" + tick : "")); } catch (Exception) { } if (closing) return false; if (j == null) { Toast(LOST, 1e9); return false; } if (message == LOST) { toastAt = 0; if (songId != null && D != null && D.pending) { if (coverData == null) coverOf = null; Forget(Show_(songId, 1)); } } if (j.N("tick") < tick) return true; if (j.N("tick") != tick) Wake();
        tick = j.N("tick"); var old = jobs; jobs = j.O("jobs").ToDictionary(p => p.Key, p => { var v = (J)p.Value; return new Job { pct = v.N("pct"), bg = v.B("bg"), error = v.S("error") != "", lost = v.S("error").StartsWith("Original file not found") }; });
        foreach (var p in jobs) { Job o; if (p.Value.error && !p.Value.lost && !(old.TryGetValue(p.Key, out o) && o.error)) Spoiled(p.Key); } foreach (var p in old) { Job o; if (p.Value.error && !p.Value.lost && !(jobs.TryGetValue(p.Key, out o) && o.error)) broken.Remove(p.Key); }
        if (j.L("songs") != null) {
            lib = j.L("songs").Select(s => ToSong((J)s)).ToDictionary(s => s.id); lists = j.L("lists").Select(l => new PlayList { id = ((J)l).S("id"), name = ((J)l).S("name"), ids = ((J)l).L("ids").Cast<string>().ToList() }).ToList(); rev = j.N("rev");
            view = ListOf(view).id; if (ListOf(playing).id != playing) { playing = ListOf(playing).id; seat = 0; } queue.RemoveAll(i => !lib.ContainsKey(i)); history.RemoveAll(i => !lib.ContainsKey(i)); planned = null; ApplyView();
        }
        marks = j.N("marks"); if (j.ContainsKey("tags")) foreach (var p in j.O("tags")) { Song s; var v = (List<object>)p.Value; if (lib.TryGetValue(p.Key, out s)) { s.key = (int)(double)v[0]; s.bpm = (double)v[1]; } }
        TakeRack(j.O("rack")); var scan = j.O("scan"); bool over = scan.N("seq") > scanSeq; scanSeq = scan.N("seq"); scanBusy = scan.B("busy"); int dup = (int)scan.N("dup"), failed = (int)scan.N("failed"), added = (int)scan.N("added");
        if (scanBusy) Toast("Reading " + scan.N("done") + " / " + scan.N("found"), 1500);
        else if (over) {
            string rest = (dup > 0 ? dup + " already in list" : "") + (dup > 0 && failed > 0 ? ", " : "") + (failed > 0 ? failed + " unreadable" : ""), first = scan.S("first"), into = scan.S("list"); Toast(scan.S("error") != "" ? "Couldn't add: " + scan.S("error") : added > 0 || rest != "" ? "Added " + Tracks(added) + (rest != "" ? " (" + rest + ")" : "") : "No music files found.", 6000);
            if (first != "") { if (into != "" && into != view && scan.B("play")) ShowList(into); if (added > 0 && into == view) Select(first); if (scan.B("play")) PlayRow(first); }
        }
        return true;
    }
    async Task Poll() { while (!closing) await Task.Delay(await Refresh(true) ? 60 : 3000); }
    async Task Add(string[] paths, string kind, int at = -1) {
        if (paths == null || paths.Length == 0) return; var before = Now(); var r = await Ask("/api/add", Obj("list", view, "paths", paths, "kind", kind, "play", kind == "replace", "at", at < 0 ? null : (object)at));
        if (r.N("count") > 0) { if (kind != "playlist") Push(before); else { await Refresh(false); ShowList(r.S("list")); } }
    }
    static readonly string MUSIC = "*.mp3;*.wav;*.flac;*.ogg;*.oga;*.opus;*.m4a;*.m4b;*.aac;*.aif;*.aiff;*.wma;*.ape;*.wv;*.tta;*.mp2;*.mka;*.m3u;*.m3u8;*.mp4";
#if !MAC
    string PickFolder() { var p = (IPick)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("dc1c5a9c-e88a-4dde-a5a1-60f82a20aef7"))); p.SetOptions(0x20 | 0x40); if (p.Show(Handle) != 0) return null; object r; string s; p.GetResult(out r); ((IItem)r).GetName(0x80058000, out s); return s; }
    static void Browse(string url) { Process.Start(url); } static void ShowFile(string path) { Process.Start("explorer.exe", "/select,\"" + path + "\"").Dispose(); } static string KeyName(string k) { return k; }
#endif
    void Open(string kind) {
        if (choosing) return; choosing = true; string[] got = null;
        try {
            Modal(() => {
                if (kind == "folder") { string s = PickFolder(); if (s != null) got = new[] { s }; return; }
                using (var d = new OpenFileDialog { Multiselect = kind != "playlist", Filter = kind == "playlist" ? "Playlist (*.m3u8;*.m3u)|*.m3u8;*.m3u" : "Music|" + MUSIC + "|All files (*.*)|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) got = d.FileNames;
            });
        } finally { choosing = false; }
        Forget(Add(got, kind));
    }

    // ---------- 창 제목 ----------
    System.Windows.Forms.Timer titleTimer;
    void SyncTitle() {
        if (home == null) return; if (titleTimer == null) { titleTimer = new System.Windows.Forms.Timer { Interval = 250 }; titleTimer.Tick += (o, e) => { titleTimer.Stop(); var s = Song_; bool on = s != null && started && !ended && (!paused || Cur > 0); Text = on ? (s.artist != "" ? s.artist + " - " : "") + s.title + " // Toneko" : "Toneko"; }; } titleTimer.Stop(); titleTimer.Start();
    }

    // ---------- 곡 불러오기 ----------
    Track D; string songId, loading; int loadTurn; bool wanted, back_; HashSet<string> dead = new HashSet<string>(); List<string> history = new List<string>(); byte[] raw; int n; float[][] env; byte[] coverData; string coverOf; double spinAt = -1e9; int spinDir;
    Song Song_ { get { Song s; return songId != null && lib.TryGetValue(songId, out s) ? s : null; } }
    void PlayRow(string id) { playing = view; Remember("playing", playing); Forget(Load(id, true, 0)); }
    async Task Load(string id, bool auto, int back, double pos = 0, bool again = false) {   // back: 1 이전 곡으로, 2 다음 곡으로. again: 틀 수 없는 곡을 건너뛰는 중
        int turn = ++loadTurn; loading = id; planned = null; wanted = auto; back_ = back == 1; if (!again) dead.Clear(); Wake(); var r = await Send(() => Obj("op", "open", "id", id, "pos", pos, "play", auto)); if (turn != loadTurn) return; loading = null;
        if (r == null || r.S("failed") != "") { if (!Broke(r == null ? "internal server error" : r.S("failed"), id, r != null)) Pause_(); return; } Forget(Show_(id, back));
    }
    // 틀 수 없는 곡. 파일이 없거나 깨졌으면 가던 쪽의 다음 곡으로 넘어간다. 목록을 다 돌아도 틀 곡이 없으면 멈춘다
    bool Broke(string why, string id, bool file) {
        Toast("Can't play: " + why, 8000); if (file) Spoiled(id); if (!file || !wanted || home == null) return wanted = false; if (stopAfter && id == songId) { stopAfter = false; return wanted = false; } dead.Add(id);
        if (!back_ && queue.Count > 0) { string k = queue[0]; queue.RemoveAt(0); Forget(Load(k, true, 2, 0, true)); } else Forget(Hop(id)); return true;
    }
    // 목록에서 파일이 없는 곡(MISSING)과 깨진 곡(ERROR). 보이는 줄만 몇 초에 한 번, 화면이 멈추지 않게 뒤에서 본다. 파일이 돌아오거나 바뀌면 표시도 사라진다
    readonly HashSet<string> absent = new HashSet<string>(); readonly Dictionary<string, string> broken = new Dictionary<string, string>();   // broken: 깨진 것을 안 때의 파일 크기와 고친 때
    bool looking; int seenFrom, seenTo; List<Song> seenIn;
    async void Spoiled(string id) { Song s; if (home == null || !lib.TryGetValue(id, out s)) return; string t = await Task.Run(() => Stamp(s.path)); if (t == "") Forget(Look()); else { broken[id] = t; Wake(); } }   // 파일이 아예 없으면 깨진 것이 아니다
    static string Stamp(string path) { try { var f = new FileInfo(path); return f.Exists ? f.Length + "|" + f.LastWriteTimeUtc.Ticks : ""; } catch (Exception) { return ""; } }
    async Task Look() {
        if (looking || home == null) return; looking = true;
        try {
            while (!closing && seenIn != null) {
                int a = seenFrom, b = seenTo; var all = seenIn; var see = all.Skip(a).Take(b - a).ToList(); string lib_ = home + "/library/"; var got = await Task.Run(() => see.Select(s => { string t = Stamp(s.path); return t == "" && File.Exists(lib_ + s.id + "/audio.wav") ? "kept" : t; }).ToList());
                for (int i = 0; i < see.Count; i++) { string id = see[i].id, was; if (got[i] == "" ? absent.Add(id) : absent.Remove(id)) Wake(); if (got[i] != "" && broken.TryGetValue(id, out was) && was != got[i]) { broken.Remove(id); Wake(); } }
                if (seenFrom == a && seenTo == b && seenIn == all) return;
            }
        } finally { looking = false; }
    }
    async Task KeepLooking() { while (!closing) { await Task.Delay(5000); if (WindowState != FormWindowState.Minimized) await Look(); } }
    async Task Hop(string from) {   // 파일이 있는 가장 가까운 곡으로. 목록이 길고 파일이 모두 없어도 화면이 멈추지 않게 뒤에서 찾는다
        int turn = ++loadTurn; loading = from; var s = PlaySongs(); bool any = mode == "random" || mode == "shuffle"; var way = new List<Song>(); int back = 0, at = Beside(s, from, 1);
        if (back_) { int b = Beside(s, from, -1); if (any && history.Count > 0) way.AddRange(Known(Enumerable.Reverse(history))); else for (int i = 0, z = mode == "repeat" ? s.Count : b + 1; i < z; i++) way.Add(s[((b - i) % s.Count + s.Count) % s.Count]); back = way.Count; }
        if (any) way.AddRange(s.OrderBy(v => (mode == "shuffle" && played.Contains(v.id) ? 1 : 0) + dice.NextDouble())); else for (int i = 0, z = mode == "repeat" ? s.Count : s.Count - at; i < z; i++) way.Add(s[(at + i) % s.Count]);
        var skip = new HashSet<string>(dead); string lib_ = home + "/library/"; int k = await Task.Run(() => way.FindIndex(v => !skip.Contains(v.id) && (File.Exists(v.path) || File.Exists(lib_ + v.id + "/audio.wav")))); if (turn != loadTurn) return; loading = null;
        if (k < 0) { dead.Clear(); Pause_(); return; } string id = way[k].id; if (k < back && any) { int h = history.LastIndexOf(id); if (h >= 0) history.RemoveRange(h, history.Count - h); } Forget(Load(id, true, k < back ? 1 : 2, 0, true));
    }
    void Went(string id) { if (loading != null) return; bool queued = queue.Count > 0 && queue[0] == id; if (queued) queue.RemoveAt(0); if (id == songId && mode == "track" && !queued) { levAt = -1; return; } Forget(Show_(id, 2)); }
    string told = "";
    void Plan() { if (home == null || songId == null || loading != null || aId != songId) return; string id = stopAfter ? null : mode == "track" && queue.Count == 0 ? songId : Follow(1), q = key + " " + id; if (q != told) { told = q; Forget(Send(() => Obj("op", "follow", "id", id))); } }
    void Fresh() { foreach (var k in kept.Values) k.key = null; }
    void DropSpec() { raw = null; n = 0; env = null; heardAt = -1; peak = bass = bright = 0; foreach (var t in tiles.Values) Marshal.Release(t); tiles.Clear(); }
    async Task Show_(string id, int back) {
        int turn = ++loadTurn; Func<bool> here = () => turn == loadTurn; if (songId != null && songId != id && back != 1) { history.Add(songId); if (history.Count > 200) history.RemoveAt(0); } int turned = songId == null ? 0 : back == 1 ? -1 : 1;
        HandOver(); D = new Track { dur = lib.ContainsKey(id) ? lib[id].dur : 0 }; songId = id; DropSpec(); Fresh(); Array.Clear(bars, 0, NB); Array.Clear(peaks, 0, NB); Wake(); SyncTitle(); played.Add(id); planned = null; Plan(); Forget(LoadLevels(id, turn)); hitTurn++; hitsOf = null; if (pulse == "kick") Forget(LoadKicks()); Forget(LoadCover(id, turned, turn)); Forget(Early(null, 400, here)); if (follow && view == playing && songs.Exists(v => v.id == id)) Select(id); Remember("song", id);
        var r = await Ask("/api/prepare", Obj("id", id, "start", true)); Func<bool> open = () => here() && !r.B("ready") && r.S("error") == "" && !r.B("cancelled"); while (open() && !r.B("playable")) r = await Ask("/api/prepare", Obj("id", id, "wait", "playable")); if (!here()) return;
        if (r.B("ready") || r.B("playable")) { D.dur = r.N("dur", D.dur); Forget(LoadSpec(id)); Wake(); } while (open()) r = await Ask("/api/prepare", Obj("id", id, "wait", "ready")); if (!here()) return;
        if (!r.B("ready")) { Toast("Analysis failed: " + (r.S("error") != "" ? r.S("error") : "cancelled"), 8000); return; } var d = await GetData(id); if (!here()) return; if (d == null) { Toast("Analysis failed: unreadable result", 8000); return; } D = d; Fresh(); Wake(); Forget(LoadKicks()); MarkKicks();
        if (!paused && prefetch) { string k = Follow(1); if (k != null && k != id) { Forget(Ask("/api/prepare", Obj("id", k, "start", true, "bg", true))); Forget(Take("/library/" + k + "/cover.jpg")); Forget(Take("/library/" + k + "/kicks.bin?ahead")); } }
    }
    async Task LoadSpec(string id) { var b = await Take("/library/" + id + "/spec.bin"); if (b == null) return; var e = await Task.Run(() => Envelopes(b, b.Length / SB)); if (id != songId) return; DropSpec(); raw = b; n = b.Length / SB; env = e; Wake(); }
    async Task LoadCover(string id, int dir, int turn) { if (coverOf == id) return; var b = await Take("/library/" + id + "/cover.jpg"); if (turn != loadTurn || coverOf == id) return; coverData = b != null && b.Length > 0 ? b : null; coverOf = id; CoverBrush(); spinAt = Ms(); spinDir = dir; Wake(600); }
    HashSet<string> early = new HashSet<string>();
    async Task Early(string id, int after, Func<bool> still) {   // 고른 곡이나 다음 곡의 커버를 미리 만들어 두게 한다. 처음 트는 곡도 커버가 바로 돈다. id가 없으면 다음 곡
        await Task.Delay(after); if (!still()) return; id = id ?? Follow(1); if (id != null && id != coverOf && early.Add(id)) await Take("/library/" + id + "/cover.jpg");
    }
    static float[] Fl(List<object> a, float or) { var r = new float[a.Count]; for (int i = 0; i < r.Length; i++) r[i] = a[i] is double ? (float)(double)a[i] : or; return r; }
    async Task<Track> GetData(string id) { var b = await Take("/library/" + id + "/data.json"); return b == null ? null : await Task.Run(() => Read(b)); }
    static readonly string[] KEYS = { "C", "D♭", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B♭", "B" }, RELMIN = { "A", "B♭", "B", "C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯" };
    static Track Read(byte[] b) {
        var j = (J)J.Parse(Encoding.UTF8.GetString(b)); var u = j.O("lufs"); object i; var d = new Track { pending = false, dur = j.N("dur"), bpm = j.N("bpm"), beats = Fl(j.L("beats"), 0), m = Fl(u.L("m"), -70), s = Fl(u.L("s"), -70), integ = u.TryGetValue("i", out i) && i is double ? (double)i : double.NaN };
        d.wave = Convert.FromBase64String(j.S("wave")); d.dots = Convert.FromBase64String(j.S("dots")); d.lr = Convert.FromBase64String(j.S("lr")); d.lows = Convert.FromBase64String(j.S("lows")); d.highs = Convert.FromBase64String(j.S("highs"));
        var f = j.L("fix"); if (f != null) { d.fix = f[0] + "," + f[1]; d.isFix = (double)f[0] != 0 || (double)f[1] != 0; }
        var keys = j.L("keys").Cast<List<object>>().ToList(); var sum = new double[12, 2]; Func<double, double> at = v => TimeAt(v, d.beats); for (int k = 0; k < keys.Count; k++) { object min = keys[k][2]; sum[(int)(double)keys[k][1], min is bool && (bool)min || min is double && (double)min != 0 ? 1 : 0] += at(k + 1 < keys.Count ? (double)keys[k + 1][0] : d.beats.Length - 1) - at((double)keys[k][0]); }
        int top = 0; for (int k = 1; k < 12; k++) if (sum[k, 0] + sum[k, 1] > sum[top, 0] + sum[top, 1]) top = k; bool minor = sum[top, 1] > sum[top, 0]; d.key = (minor ? RELMIN : KEYS)[top]; d.scale = minor ? "minor" : "major"; return d;
    }
    static double TimeAt(double v, float[] b) { int i = (int)Clamp(Math.Floor(v), 0, b.Length - 2); return b[i] + (b[i + 1] - b[i]) * (v - i); }

    // ---------- 박자 직접 고치기 ----------
    static readonly Dictionary<string, string> FIXED = new Dictionary<string, string> { { "later", "Downbeat moved 1 beat later" }, { "earlier", "Downbeat moved 1 beat earlier" }, { "later16", "Downbeat moved 1/16 bar later" }, { "earlier16", "Downbeat moved 1/16 bar earlier" }, { "half", "Tempo halved" }, { "double", "Tempo doubled" }, { "reset", "Automatic beats restored" } };
    Task fixing = Task.FromResult(0); int fixTurn;
    async Task FixBeats(string op) {
        var before = fixing; var done = new TaskCompletionSource<int>(); fixing = done.Task; await before;
        try {
            if (D == null || D.pending) { Toast(D != null ? "Please wait until the analysis is done." : "Play a track first."); return; } string id = songId; var r = await Ask("/api/beats", Obj("id", id, "op", op)); if (r.S("error") != "") { Toast(r.S("error")); return; }
            if (songId == id && !D.pending) { var f = r.L("fix"); D = Regrid(D, Fl(r.L("beats"), 0)); D.fix = f[0] + "," + f[1]; D.isFix = (double)f[0] != 0 || (double)f[1] != 0; D.bpm = r.N("bpm"); Fresh(); MarkKicks(); } Toast(FIXED[op] + " · " + r.N("bpm").ToString(inv) + " BPM · saved for this track"); int turn = ++fixTurn; Forget(Later(id, turn));
        } catch (WebException e) { Toast("Couldn't change beats: " + e.Message); } finally { done.SetResult(0); }
    }
    async Task Later(string id, int turn) {
        await Task.Delay(1200); if (turn != fixTurn) return;
        for (;;) {
            var r = await Ask("/api/prepare", Obj("id", id, "start", true, "bg", true)); while (!r.B("ready") && r.S("error") == "" && !r.B("cancelled")) r = await Ask("/api/prepare", Obj("id", id, "wait", "ready")); if (r.S("error") != "") { Toast("Analysis failed: " + r.S("error"), 8000); return; } if (songId != id || D.pending) return; if (r.B("cancelled")) continue;
            var d = await GetData(id); if (d != null && songId == id && !D.pending && d.fix == D.fix) { D = d; Fresh(); MarkKicks(); Wake(); } return;
        }
    }
    static double BeatIn(double t, float[] b) { int a = Array.BinarySearch(b, (float)t); if (a < 0) a = ~a - 1; a = (int)Clamp(a, 0, b.Length - 2); return a + Clamp((t - b[a]) / (b[a + 1] - b[a]), 0, 1); }
    static Track Regrid(Track d, float[] b) {   // 박 번호로 적힌 결과를 시각 기준으로 새 박자에 옮긴다
        var old = d.beats; int most = old.Length * 4 - 5, len = (b.Length - 1) * 4; var src = new int[len]; for (int j = 0; j < len; j++) src[j] = (int)Clamp(Math.Floor(4 * BeatIn(TimeAt((j + 0.5) / 4, b), old)), 0, most); Func<byte[], byte[]> pick = a => src.Select(i => i < a.Length ? a[i] : (byte)0).ToArray();
        var dots = new byte[len * 26]; for (int j = 0; j < len; j++) if (src[j] * 26 + 26 <= d.dots.Length) Array.Copy(d.dots, src[j] * 26, dots, j * 26, 26);
        return new Track { pending = false, dur = d.dur, integ = d.integ, m = d.m, s = d.s, wave = d.wave, key = d.key, scale = d.scale, beats = b, dots = dots, lr = pick(d.lr), lows = pick(d.lows), highs = pick(d.highs) };
    }

    // ---------- 재생 순서 ----------
    static readonly string[] MODES = { "default", "repeat", "track", "random", "shuffle" }, MODEN = { "Default", "Repeat playlist", "Repeat track", "Random", "Shuffle tracks" };
    string mode = "default", planned; bool stopAfter; int seat; string seatId; List<string> queue = new List<string>(); HashSet<string> played = new HashSet<string>(); Random dice = new Random();
    void SetMode(string m) { mode = m; Remember("mode", m); planned = null; played = new HashSet<string>(); if (songId != null) played.Add(songId); Wake(); }
    int Sit(List<Song> s, string id) { int i = s.FindIndex(v => v.id == id); if (i >= 0) { seat = i; seatId = id; } return i; }
    int Beside(List<Song> s, string id, int k) {   // id의 다음(1)이나 앞(-1) 자리. 목록에 없는 곡이면: 재생하다 뺀 곡은 있던 자리에서, 대기열로 튼 바깥 곡은 그 전에 튼 곡에서 잇는다
        int at = Sit(s, id); if (at >= 0) return at + k; int was = s.FindIndex(v => v.id == seatId); return was >= 0 ? (k > 0 ? was + 1 : was) : k > 0 ? seat : seat - 1;
    }
    string Follow(int k, string from = null) {
        from = from ?? loading ?? songId; if (queue.Count > 0) return queue[0]; var s = PlaySongs(); int at = Beside(s, from, k); if (s.Count == 0) return null;
        if (mode == "random" || mode == "shuffle") {
            if (planned != null && planned != from && s.Exists(v => v.id == planned)) return planned; var pool = s.FindAll(v => v.id != from && (mode == "random" || !played.Contains(v.id))); if (pool.Count == 0) { played = new HashSet<string>(); if (from != null) played.Add(from); pool = s.FindAll(v => v.id != from); }
            return planned = pool.Count > 0 ? pool[dice.Next(pool.Count)].id : from;
        }
        return at >= 0 && at < s.Count ? s[at].id : mode == "repeat" ? s[0].id : null;
    }
    void Next(bool auto) {
        if (auto && stopAfter) { stopAfter = false; Stop(); return; } if (auto && mode == "track" && queue.Count == 0) { Play_(); return; } string id = Follow(1); if (queue.Count > 0) queue.RemoveAt(0); if (id != null) Forget(Load(id, true, 2)); else if (auto) LevStop();
    }
    void Prev() { string id = Before(loading ?? songId); if (id != null) Forget(Load(id, true, 1)); }
    string Before(string from) {
        if ((mode == "random" || mode == "shuffle") && history.Count > 0) { string h = history[history.Count - 1]; history.RemoveAt(history.Count - 1); return h; }
        var s = PlaySongs(); int at = Beside(s, from, -1); return at >= 0 && at < s.Count ? s[at].id : mode == "repeat" && s.Count > 0 ? s[s.Count - 1].id : null;
    }

    // ---------- 목록 편집 ----------
    HashSet<string> sel = new HashSet<string>(); string cursor, anchor, sortKey; int sortDir = 1; List<Undo> undo = new List<Undo>(), redo = new List<Undo>(); List<string> copied = new List<string>();
    int At(string id) { return songs.FindIndex(s => s.id == id); }
    void ShowRow(string id) { int i = At(id); if (i >= 0) scroll = Clamp(scroll, (i + 1) * ROW - LH, i * ROW); }
    void Select(string id, bool shift = false, bool ctrl = false) {
        if (shift && anchor != null && At(anchor) >= 0) { int a = Math.Min(At(anchor), At(id)), z = Math.Max(At(anchor), At(id)); if (!ctrl) sel.Clear(); for (int i = a; i <= z; i++) sel.Add(songs[i].id); }
        else if (ctrl) { if (!sel.Remove(id)) sel.Add(id); anchor = id; } else { sel.Clear(); sel.Add(id); anchor = id; } cursor = id; ShowRow(id); Wake(); Forget(Early(id, 80, () => cursor == id));
    }
    Undo Now() { return new Undo { list = view, ids = Full_().Select(s => s.id).ToList() }; } void Push(Undo u) { undo.Add(u); if (undo.Count > 50) undo.RemoveAt(0); redo.Clear(); }
    async Task<bool> PutList(string list, IEnumerable<string> ids) { var r = await Ask("/api/order", Obj("list", list, "ids", ids.ToArray(), "rev", rev)); await Refresh(false); if (r.N("status") == 409) { Toast("The list was changing. Please try again."); return false; } return true; }
    async Task<bool> SetOrder(IEnumerable<Song> list, string label = "") { var before = Now(); if (!await PutList(view, list.Select(s => s.id))) return false; Push(before); if (label != "") Toast(label); return true; }
    async Task Travel(List<Undo> from, List<Undo> to, string label) {
        while (from.Count > 0 && !lists.Exists(l => l.id == from[from.Count - 1].list)) from.RemoveAt(from.Count - 1); if (from.Count == 0) return; var u = from[from.Count - 1]; from.RemoveAt(from.Count - 1); if (u.list != view) ShowList(u.list); var was = Now(); var other = u.list2 == null ? null : lists.Find(l => l.id == u.list2); if (other != null) { was.list2 = other.id; was.ids2 = other.ids.ToList(); }
        sortKey = null; if (await PutList(u.list, u.ids) && (other == null || await PutList(other.id, u.ids2))) { to.Add(was); Toast(label); } else from.Add(u);
    }
    async Task RemoveSongs(HashSet<string> ids) { if (ids.Count == 0) return; int i = songs.FindIndex(s => ids.Contains(s.id)); await SetOrder(Full_().Where(s => !ids.Contains(s.id)), "Removed " + Tracks(ids.Count) + (KeyOf("undo") != "" ? " · " + KeyOf("undo") + " to undo" : "")); if (songs.Count > 0 && sel.Count == 0) Select(songs[(int)Clamp(i, 0, songs.Count - 1)].id); }
#if !MAC
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
#endif
    class By : IComparer<Song> { public Comparison<Song> f; public int Compare(Song a, Song b) { return f(a, b); } }
    void SortBy(string k, int dir = 0) {
        if (dir == 0) dir = sortKey == k ? -sortDir : 1; Comparison<string> c = (a, b) => StrCmpLogicalW(a, b); Func<string, string> end = s => s == "" ? "\uffff" : s; Comparison<Song> f = null;
        if (k == "title") f = (a, b) => c(a.title, b.title); if (k == "artist") f = (a, b) => { int q = c(end(a.artist), end(b.artist)); if (q == 0) q = c(a.album, b.album); return q != 0 ? q : c(a.track, b.track); }; if (k == "album") f = (a, b) => { int q = c(end(a.album), end(b.album)); if (q == 0) q = c(a.disc, b.disc); return q != 0 ? q : c(a.track, b.track); };
        if (k == "dur") f = (a, b) => a.dur.CompareTo(b.dur); if (k == "ext") f = (a, b) => c(a.ext, b.ext); if (k == "kbps") f = (a, b) => a.kbps.CompareTo(b.kbps); if (k == "key" || k == "bpm") { Func<Song, double> v = s => k == "bpm" ? s.bpm : s.key < 0 ? 0 : 1 + s.key % 12 * 2 + s.key / 12; f = (a, b) => v(a) > 0 != v(b) > 0 ? (v(a) > 0 ? -dir : dir) : v(a).CompareTo(v(b)); }   // 아직 모르는 곡은 언제나 끝에
        if (k == "path") f = (a, b) => c(a.path, b.path); sortKey = k; sortDir = dir; Forget(SetOrder(Full_().OrderBy(s => s, new By { f = (a, b) => dir * f(a, b) })));
    }
    void ShuffleList() { sortKey = null; Forget(SetOrder(Full_().OrderBy(s => dice.Next()).ToList(), "List shuffled")); }
    void RemoveDuplicates() { var seen = new HashSet<string>(); var gone = new HashSet<string>(Full_().Where(s => !seen.Add((s.title + "\n" + s.artist + "\n" + Math.Round(s.dur)).ToLowerInvariant())).Select(s => s.id)); if (gone.Count > 0) Forget(RemoveSongs(gone)); else Toast("No duplicates found."); }
    async Task RemoveDead() { var r = await Ask("/api/dead", Obj("list", view)); var ids = new HashSet<string>(r.L("ids").Cast<string>()); if (ids.Count > 0) await RemoveSongs(ids); else Toast("No missing files."); }
    void ToQueue() { queue.AddRange(songs.Where(s => sel.Contains(s.id)).Select(s => s.id)); planned = null; Toast("Queue: " + Tracks(queue.Count)); }
    void Reveal(string id) { Song s; if (lib.TryGetValue(id, out s) && File.Exists(s.path)) ShowFile(s.path); else Toast("Original file not found."); }
    void CopyTracks(bool cut) { var p = Picked(); if (p.Count == 0) return; copied = p.Select(s => s.id).ToList(); try { Clipboard.SetText(string.Join("\r\n", p.Select(s => (s.artist != "" ? s.artist + " - " : "") + s.title))); } catch (ExternalException) { } if (cut) Forget(RemoveSongs(new HashSet<string>(copied))); else Toast("Copied " + Tracks(copied.Count)); }
    async Task PasteTracks() { if (copied.Count == 0) return; var was = ListOf(view).ids.ToList(); int i = cursor == null || filter != "" ? -1 : was.IndexOf(cursor); var out_ = new List<string>(); if (i < 0) i = was.Count - 1; out_.AddRange(was.Take(i + 1).Where(v => !copied.Contains(v))); out_.AddRange(copied); out_.AddRange(was.Skip(i + 1).Where(v => !copied.Contains(v))); string v_ = view; if (!await PutList(view, out_)) return; Push(new Undo { list = v_, ids = was }); sortKey = null; sel = new HashSet<string>(copied); Toast("Pasted " + Tracks(copied.Count)); }
    List<Song> Picked() { return songs.FindAll(s => sel.Contains(s.id)); }
    void Reorder(int at) { var p = Picked(); var out_ = songs.Take(at).Where(s => !sel.Contains(s.id)).Concat(p).Concat(songs.Skip(at).Where(s => !sel.Contains(s.id))).ToList(); if (!out_.SequenceEqual(songs)) { sortKey = null; Forget(SetOrder(out_, p.Count > 1 ? "Moved " + Tracks(p.Count) : "")); } }
    async Task SendTo(string list, List<Song> pick, bool copy) {   // 다른 재생목록으로 옮기거나 복사한다(Ctrl). list가 null이면 새 목록
        string from = view, name; var ids = pick.Select(s => s.id).ToList(); Undo also = null;
        if (list == null) { name = await AskBox("New playlist", "", "Playlist"); if (name == null) return; var r = await Ask("/api/lists", Obj("op", "new", "name", name, "ids", ids.ToArray())); await Refresh(false); name = ListOf(r.S("list")).name; }
        else { var l = ListOf(list); name = l.name; also = new Undo { list = l.id, ids = l.ids.ToList() }; if (!await PutList(l.id, l.ids.Concat(ids.Where(i => !l.ids.Contains(i))).ToList())) return; }
        var was = ListOf(from).ids.ToList(); if (!copy && !await PutList(from, was.Where(i => !ids.Contains(i)).ToList())) return; if (copy) { if (also != null) Push(also); } else Push(new Undo { list = from, ids = was, list2 = also == null ? null : also.list, ids2 = also == null ? null : also.ids }); Toast((copy ? "Copied " : "Moved ") + Tracks(ids.Count) + " to \"" + name + "\"");
    }
    async Task AddTo(PlayList l, List<string> ids) { if (await PutList(l.id, ListOf(l.id).ids.Concat(ids).ToList())) Toast("Added to \"" + l.name + "\""); }

    // ---------- 재생목록 여러 개 ----------
    void TurnList(int k) { ShowList(lists[(lists.FindIndex(l => l.id == view) + k + lists.Count) % lists.Count].id); }
    void ShowList(string id) { view = ListOf(id).id; Remember("view", view); sel.Clear(); cursor = null; sortKey = null; scroll = 0; CloseSearch(); ApplyView(); if (view == playing && songId != null) ShowRow(songId); }
    async Task NewList(List<string> ids) { string name = await AskBox("New playlist", "", "Playlist"); if (name == null) return; var r = await Ask("/api/lists", Obj("op", "new", "name", name, "ids", ids.ToArray())); await Refresh(false); ShowList(r.S("list")); }
    async Task RenameList() { string name = await AskBox("Rename playlist", "", ListOf(view).name); if (string.IsNullOrEmpty(name)) return; await Ask("/api/lists", Obj("op", "rename", "list", view, "name", name)); await Refresh(false); }
    async Task DeleteList() { if (lists.Count < 2) { Toast("The last playlist can't be removed."); return; } var l = ListOf(view); if (l.ids.Count > 0 && await AskBox("Delete playlist", "Delete \"" + l.name + "\" (" + Tracks(l.ids.Count) + ")? This can't be undone.\nYour music files will not be deleted.", null) == null) return; var r = await Ask("/api/lists", Obj("op", "delete", "list", l.id)); await Refresh(false); ShowList(r.S("list")); }
    void ExportList() {
        var l = ListOf(view); string f = null; Modal(() => { using (var d = new SaveFileDialog { FileName = string.Join("_", l.name.Split(Path.GetInvalidFileNameChars())) + ".m3u8", Filter = "Playlist (*.m3u8)|*.m3u8" }) if (d.ShowDialog(this) == DialogResult.OK) f = d.FileName; }); if (f == null) return; var s = Known(l.ids).FindAll(v => v.path != "");
        try { File.WriteAllText(f, "#EXTM3U\n" + string.Join("\n", s.Select(v => "#EXTINF:" + Math.Round(v.dur) + "," + (v.artist != "" ? v.artist + " - " : "") + v.title + "\n" + v.path)) + "\n", new UTF8Encoding(false)); Toast("Saved " + Tracks(s.Count) + " to " + Path.GetFileName(f)); } catch (Exception e) { Toast("Couldn't save: " + e.Message); }
    }

    // ---------- 동작과 단축키 ----------
    class Act { public string name, key; public Action fn; } Dictionary<string, Act> ACT = new Dictionary<string, Act>(); void A(string id, string name, string key, Action fn) { ACT[id] = new Act { name = name, key = key, fn = fn }; }
    string KeyOf(string id) { var k = set.O("keys"); object v; return k != null && k.TryGetValue(id, out v) && v is string ? (string)v : ACT[id].key; }
    static string ShowKey(string k) { return KeyName(k).Replace("{", "Shift+[").Replace("}", "Shift+]").Replace("ArrowLeft", "←").Replace("ArrowRight", "→").Replace("ArrowUp", "↑").Replace("ArrowDown", "↓").Replace("Delete", "Del").Replace("Num", "Num "); }
    static readonly HashSet<string> REPEAT = new HashSet<string> { "back", "forward", "back10", "forward10", "back60", "forward60", "volUp", "volDown", "undo", "redo" };
    void Actions() {
        A("open", "Open (replace list and play)", "Ctrl+O", () => Open("replace")); A("addFiles", "Add files", "", () => Open("files")); A("addFolder", "Add folder", "", () => Open("folder")); A("newList", "New playlist", "Ctrl+N", () => Forget(NewList(new List<string>()))); A("removeList", "Remove playlist", "Ctrl+W", () => Forget(DeleteList())); A("nextList", "Next playlist", "Ctrl+Tab", () => TurnList(1)); A("prevList", "Previous playlist", "Ctrl+Shift+Tab", () => TurnList(-1));
        A("loadList", "Load playlist", "", () => Open("playlist")); A("saveList", "Save playlist", "Ctrl+S", ExportList); A("prefs", "Settings", "Ctrl+P", () => OpenPrefs(null)); A("rack", "Effect rack", "Ctrl+E", OpenRack); A("undo", "Undo", "Ctrl+Z", () => Forget(Travel(undo, redo, "Undone"))); A("redo", "Redo", "Ctrl+Shift+Z", () => Forget(Travel(redo, undo, "Redone"))); A("cut", "Cut", "Ctrl+X", () => CopyTracks(true)); A("copy", "Copy", "Ctrl+C", () => CopyTracks(false)); A("paste", "Paste", "Ctrl+V", () => Forget(PasteTracks()));
        A("selectAll", "Select all", "Ctrl+A", () => { sel = new HashSet<string>(songs.Select(s => s.id)); }); A("search", "Search", "Ctrl+F", OpenSearch); A("remove", "Remove selected", "Delete", () => Forget(RemoveSongs(new HashSet<string>(sel)))); A("play", "Play selected", "Enter", () => { if (cursor != null) PlayRow(cursor); }); A("queue", "Add to queue", "", ToQueue);
        A("toggle", "Play / Pause", "Space", Toggle); A("stop", "Stop", "Z", Stop); A("pause", "Pause", "X", () => { if (D != null && (!paused || Cur > 0)) Toggle(); }); A("restart", "Play", "C", () => { if (D != null && !paused) SeekTo(0); else Toggle(); }); A("prev", "Previous", "Shift+V", Prev); A("next", "Next", "V", () => Next(false));
        A("back", "Back 5 s", "ArrowLeft", () => Seek(Cur - 5)); A("forward", "Forward 5 s", "ArrowRight", () => Seek(Cur + 5)); A("back10", "Back 10 s", "Num4", () => Seek(Cur - 10)); A("forward10", "Forward 10 s", "Num6", () => Seek(Cur + 10)); A("back60", "Back 1 min", "Ctrl+Num4", () => Seek(Cur - 60)); A("forward60", "Forward 1 min", "Ctrl+Num6", () => Seek(Cur + 60)); A("volUp", "Volume up", "+", () => SetVolume(volume + 5)); A("volDown", "Volume down", "-", () => SetVolume(volume - 5));
        A("stopAfter", "Stop after current", "", () => { stopAfter = !stopAfter; Toast(stopAfter ? "Will stop after this track" : "Playback will continue"); }); A("beatEarlier", "Downbeat 1 beat earlier", "[", () => Forget(FixBeats("earlier"))); A("beatLater", "Downbeat 1 beat later", "]", () => Forget(FixBeats("later"))); A("fineEarlier", "Downbeat 1/16 bar earlier", "{", () => Forget(FixBeats("earlier16"))); A("fineLater", "Downbeat 1/16 bar later", "}", () => Forget(FixBeats("later16")));
        A("tempoHalf", "Tempo /2", "", () => Forget(FixBeats("half"))); A("tempoDouble", "Tempo ×2", "", () => Forget(FixBeats("double"))); A("beatReset", "Reset to automatic", "", () => Forget(FixBeats("reset"))); A("fullscreen", "Full screen", "F11", FullScreen); A("onTop", "Always on top", "Alt+A", () => Setting("onTop", !set.B("onTop")));
    }
#if !MAC
    bool wasMax; void FullScreen() { bool on = FormBorderStyle != FormBorderStyle.None; if (on) wasMax = WindowState == FormWindowState.Maximized; WindowState = FormWindowState.Normal; FormBorderStyle = on ? FormBorderStyle.None : FormBorderStyle.Sizable; if (on || wasMax) WindowState = FormWindowState.Maximized; }
#else
    void FullScreen() { Mac.FullScreen(); }
#endif
#if !MAC
    [DllImport("user32.dll")] static extern int ToUnicode(uint vk, uint scan, byte[] state, [Out, MarshalAs(UnmanagedType.LPArray)] char[] to, int n, uint how);
    static string Sign(Keys c, bool shift) { var state = new byte[256]; if (shift) state[16] = 128; var to = new char[8]; int n = ToUnicode((uint)c, 0, state, to, 8, 4); return n > 0 && to[0] > ' ' ? new string(to, 0, n) : ""; }
#endif
    static string Combo(Keys k, bool wide = true) {   // wide: 숫자판이 아닌 화살표와 Delete
        Keys c = k & Keys.KeyCode; bool shift = (k & Keys.Shift) != 0; string s;
        if (!wide && (c == Keys.Left || c == Keys.Right)) s = c == Keys.Left ? "Num4" : "Num6"; else if (c >= Keys.A && c <= Keys.Z) s = c.ToString(); else if (c >= Keys.D0 && c <= Keys.D9 && !shift) s = ((int)c - 48).ToString(); else if (c >= Keys.F1 && c <= Keys.F24) s = c.ToString();
        else switch (c) { case Keys.Space: s = "Space"; break; case Keys.Enter: s = "Enter"; break; case Keys.Escape: s = "Escape"; break; case Keys.Tab: s = "Tab"; break; case Keys.Delete: case Keys.Decimal: s = "Delete"; break; case Keys.Left: s = "ArrowLeft"; break; case Keys.Right: s = "ArrowRight"; break; case Keys.Up: s = "ArrowUp"; break; case Keys.Down: s = "ArrowDown"; break; case Keys.Home: s = "Home"; break; case Keys.End: s = "End"; break; case Keys.Prior: s = "PageUp"; break; case Keys.Next: s = "PageDown"; break; case Keys.NumPad4: s = "Num4"; break; case Keys.NumPad6: s = "Num6"; break; case Keys.Add: case Keys.Oemplus: s = "+"; break; case Keys.Subtract: case Keys.OemMinus: s = shift && c == Keys.OemMinus ? "_" : "-"; break; case Keys.Back: s = "Backspace"; break; case Keys.Insert: s = "Insert"; break; case Keys.Apps: s = "ContextMenu"; break; case Keys.Pause: s = "Pause"; break; case Keys.ControlKey: case Keys.ShiftKey: case Keys.Menu: case Keys.LWin: case Keys.RWin: case Keys.ProcessKey: case Keys.CapsLock: case Keys.HangulMode: case Keys.HanjaMode: return ""; default: s = Sign(c, shift); if (s == "") return ""; break; }
        return ((k & Keys.Control) != 0 ? "Ctrl+" : "") + ((k & Keys.Alt) != 0 ? "Alt+" : "") + (shift && (s.Length > 1 || s[0] >= 'A' && s[0] <= 'Z') ? "Shift+" : "") + s;
    }
    void MoveCursor(double k, bool shift) { if (songs.Count == 0) return; int i = cursor == null ? -1 : At(cursor); Select(songs[(int)Clamp(i < 0 ? 0 : i + k, 0, songs.Count - 1)].id, shift); }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        if (moving != null && moving.on && (k & Keys.KeyCode) == Keys.ControlKey) { moving.copy = true; TrackDrag(); return true; } string c = Combo(k, ((long)m.LParam & 1L << 24) != 0); if (c == "") return false; bool again = ((long)m.LParam & 1L << 30) != 0, shift = (k & Keys.Shift) != 0; lastKey = true; HideTip(); Wake();
        if (cutting >= 0 && c == "Escape") { dragging = null; EndCut(false); return true; } if (sizing >= 0 && c == "Escape") { dragging = null; EndSizing(false); return true; } if (moving != null && moving.on || boxing != null && boxing.on) { if (c == "Escape") { if (boxing != null) sel = new HashSet<string>(boxing.keep); EndDrag(); } return true; } if (c == "Alt+F4") return base.ProcessCmdKey(ref m, k);
        if (waiting == null && menus.Count > 0) return MenuKey(c); if (dlg != null) { if (again && c != "Tab" && c != "Shift+Tab" && Typing == null && !c.Contains("Arrow")) return true; return DlgKey(c, k); }
        if (seekOn) { if (SeekKey(c, k)) return true; if (!c.StartsWith("Ctrl+")) return BarKey(c); } else if (barOn >= 0 && BarKey(c)) return true; double page = Math.Floor(LH / ROW);
        string id = ACT.Keys.Where(a => KeyOf(a) == c).OrderBy(a => ACT[a].key == c ? 1 : 0).FirstOrDefault() ?? (c == "Ctrl+Y" ? "redo" : c == "Ctrl+F4" ? "removeList" : null); if (id != null) { if (again && !REPEAT.Contains(id)) return true; if (press.ContainsKey(id)) press[id] = 1; ACT[id].fn(); return true; }
        switch (c.Replace("Shift+", "")) { case "ArrowUp": MoveCursor(-1, shift); return true; case "ArrowDown": MoveCursor(1, shift); return true; case "PageUp": MoveCursor(-page, shift); return true; case "PageDown": MoveCursor(page, shift); return true; case "Home": MoveCursor(-1e9, shift); return true; case "End": MoveCursor(1e9, shift); return true; case "Escape": if (filter != "") CloseSearch(); else if (sel.Count > 0 || floats.Count == 0) sel.Clear(); else { FocusOn(floats[floats.Count - 1]); CloseDlg(null); } return true; } if (BarKey(c)) return true; return base.ProcessCmdKey(ref m, k);
    }

    // ---------- 메뉴 ----------
    class MI { public string label, key = ""; public Action fn; public bool check, off, sep, head; public Func<List<MI>> sub; public string drop; }
    MI M(string id, bool off = false, bool check = false) { return new MI { label = ACT[id].name, key = ShowKey(KeyOf(id)), fn = ACT[id].fn, off = off, check = check }; } static MI M(string label, Action fn, bool off = false, bool check = false, Func<List<MI>> sub = null) { return new MI { label = label, fn = fn, off = off, check = check, sub = sub }; } static readonly MI SEP = new MI { sep = true };
    static readonly string[] HEADS = { "File", "Edit", "View", "Playback", "Settings", "Help" };
    List<MI> SortItems() { var r = new List<MI>(); foreach (var p in new[] { "Title|title", "Artist|artist", "Album|album", "Length|dur", "Key|key", "BPM|bpm", "Extension|ext", "Bitrate|kbps", "Folder / file path|path" }) { var q = p.Split('|'); r.Add(M(q[0], () => SortBy(q[1], 1))); } r.Add(SEP); r.Add(M("Reverse", () => { sortKey = null; var f = Full_(); f.Reverse(); Forget(SetOrder(f)); })); r.Add(M("Randomize", ShuffleList)); return r; }
    bool FileCols { get { return set.S("listCols") == "file"; } } List<MI> ColumnItems() { return new List<MI> { M("Key · BPM", () => Setting("listCols", "key"), false, !FileCols), M("Extension · Bitrate", () => Setting("listCols", "file"), false, FileCols) }; }
    List<MI> BeatItems() { bool o = D == null || D.pending; return new List<MI> { M("beatEarlier", o), M("beatLater", o), M("fineEarlier", o), M("fineLater", o), SEP, M("tempoHalf", o), M("tempoDouble", o), SEP, M("beatReset", o || !D.isFix) }; }
    List<MI> ListMenu() { var r = lists.Select(l => M(l.name + "  (" + l.ids.Count + ")", () => ShowList(l.id), false, l.id == view)).ToList(); r.Add(SEP); r.Add(M("newList")); r.Add(M("Rename", () => Forget(RenameList()))); r.Add(M("removeList", lists.Count < 2)); return r; }
    List<MI> MenuOf(string name) {
        bool none = Full_().Count == 0;
        switch (name) {
            case "File": return new List<MI> { M("open"), SEP, M("addFiles"), M("addFolder"), SEP, M("newList"), M("loadList"), M("saveList", none), SEP, M("Exit", Close) };
            case "Edit": return new List<MI> { M("undo", undo.Count == 0), M("redo", redo.Count == 0), SEP, M("cut", sel.Count == 0), M("copy", sel.Count == 0), M("paste", copied.Count == 0), M("remove", sel.Count == 0), M("Clear", () => Forget(RemoveSongs(new HashSet<string>(Full_().Select(s => s.id)))), none), M("selectAll", none), M("Sort", null, none, false, SortItems), M("search"), SEP, M("Remove duplicates", RemoveDuplicates, none), M("Remove dead items", () => Forget(RemoveDead()), none) };
            case "View": return new List<MI> { M("Theme", null, false, false, () => new[] { "Basic", "Special" }.Select((n, i) => M(n, null, false, i == 0 == (K == 0), () => THEMES.Where(p => (p.Value.Split('|')[1] == "") == (i == 0)).Select(p => M(p.Value.Split('|')[0], () => Setting("theme", p.Key), false, p.Key == theme)).ToList())).ToList()), SEP, M("Reset section sizes", ResetCuts, !Cut_), SEP, M("fullscreen"), M("onTop", false, set.B("onTop")) };
            case "Playback": return new List<MI> { M("toggle"), M("stop", D == null), M("prev"), M("next"), SEP, M("Order", null, false, false, () => MODES.Select((m, i) => M(MODEN[i], () => SetMode(m), false, m == mode)).ToList()), M("stopAfter", false, stopAfter), M("Cursor follows playback", () => Setting("follow", !follow), false, follow), SEP, M("Beat correction", null, false, D != null && D.isFix, BeatItems), SEP, M("queue", sel.Count == 0), M("Clear queue (" + queue.Count + ")", () => { queue.Clear(); planned = null; }, queue.Count == 0) };
            case "Settings": var tabs = TABS.Select(t => M(t[1], () => OpenPrefs(t[0]))).ToList(); tabs.Add(SEP); tabs.Add(M("rack")); return tabs;
            default: var help = new List<MI> { M("Controls and shortcuts", () => OpenPrefs("keys")), M("About", About) }; if (Newer != null) { help.Insert(0, M("Download " + Newer, () => Answer(true))); help.Insert(1, SEP); } return help;
        }
    }
    List<MI> RowMenu(Song r) {
        var t = new List<MI>(); var ids = songs.Where(s => sel.Contains(s.id)).Select(s => s.id).ToList();
        if (r != null) {
            t.Add(M("play")); t.Add(M("queue")); t.Add(SEP); t.Add(M("remove")); t.Add(M("Keep only selected", () => { var on = new HashSet<string>(ids); Forget(RemoveSongs(new HashSet<string>(Full_().Where(s => !on.Contains(s.id)).Select(s => s.id)))); }));
            t.Add(M("Add to playlist", null, false, false, () => { var o = lists.FindAll(l => l.id != view); var s = o.Select(l => M(l.name, () => Forget(AddTo(l, ids)))).ToList(); if (o.Count > 0) s.Add(SEP); s.Add(M("New playlist…", () => Forget(NewList(ids)))); return s; })); t.Add(M("Open file location", () => Reveal(r.id))); t.Add(SEP);
        }
        t.Add(M("addFiles")); t.Add(M("addFolder")); t.Add(M("Sort", null, Full_().Count == 0, false, SortItems)); return t;
    }


}
