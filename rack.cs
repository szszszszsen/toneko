// 이펙트 랙의 소리 길. 이퀄라이저와 좌우 처리까지 지난 소리를 플러그인 프로그램(vst.cs)에 보내고, 돌아온 소리를 피크 처리에 넘긴다.
// 출력부가 필요로 하기 전에 앞을 미리 읽어 처리해 두므로, 플러그인에 지연이 있어도 화면과 소리가 어긋나지 않는다.
// 플러그인 프로그램이 늦거나 죽으면 플러그인을 거치지 않은 소리로 이어 간다. 랙을 쓰지 않으면 이 파일의 것은 아무것도 돌지 않는다.
using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;

namespace TonekoNative {

public unsafe class Rack {   // 플러그인 프로그램과 잇는 끈. 한 번에 하나
    [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern IntPtr AvSetMmThreadCharacteristics(string task, ref int index); internal static void Urgent() { int i = 0; AvSetMmThreadCharacteristics("Pro Audio", ref i); }
    public const int BLOCK = 512; const int KIND = 0, FRAMES = 1, RATE = 2, LATENCY = 3, VERSION = 4, WANT = 5, ACTIVE = 6, INAUDIO = 7, INMAIN = 8, HEAD = 4096;   // 공유 메모리 머리의 자리 (vst.cs와 같다)
    public static volatile Rack Now;
    readonly MemoryMappedFile map; readonly MemoryMappedViewAccessor view; readonly int* head; int users = 1; readonly EventWaitHandle go, done; WaitHandle[] ends; Process host; internal readonly float* In, Out; internal volatile bool Ready; volatile bool dead; bool owed; long since;
    internal int rate; internal Rack Self { get { return this; } }
    Rack(string name) { map = MemoryMappedFile.CreateNew(name, HEAD + BLOCK * 16); byte* p = null; view = map.CreateViewAccessor(); view.SafeMemoryMappedViewHandle.AcquirePointer(ref p); head = (int*)p; In = (float*)(p + HEAD); Out = In + 2 * BLOCK; go = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-go"); done = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-done"); ends = new WaitHandle[] { done }; }
    // 아래 다섯은 rack.py가 부른다
    public static void Open(string name) { Now = new Rack(name); }
    public static void Arm(int pid) { var r = Now; if (r == null) return; try { r.host = Process.GetProcessById(pid); r.ends = new WaitHandle[] { r.done, new Ending(r.host.Handle) }; r.Ready = true; } catch (ArgumentException) { } }
    public static void Close() { var r = Now; Now = null; if (r != null) r.Drop(); }
    class Ending : WaitHandle { public Ending(IntPtr h) { SafeWaitHandle = new Microsoft.Win32.SafeHandles.SafeWaitHandle(h, false); } }
    // 마지막으로 쓰던 쪽이 놓을 때 공유 메모리와 핸들을 치운다
    internal bool Hold() { lock (done) { if (users == 0) return false; users++; return true; } }
    internal void Drop() { lock (done) if (--users > 0) return; view.SafeMemoryMappedViewHandle.ReleasePointer(); view.Dispose(); map.Dispose(); go.Dispose(); done.Dispose(); if (host != null) host.Dispose(); }
    public static int Culprit() { var r = Now; return r == null ? 0 : r.head[INMAIN] != 0 ? r.head[INMAIN] : r.head[INAUDIO]; }   // 죽을 때 부르던 플러그인
    public static bool Hung() { var r = Now; return r != null && !r.Free() && !r.dead && (Stopwatch.GetTimestamp() - r.since) / Stopwatch.Frequency >= (r.head[INAUDIO] == 0 && r.head[INMAIN] != 0 ? 40 : 6); }   // 플러그인 하나가 소리를 붙들고 놓지 않는다. 다른 플러그인을 여느라 바쁜 동안에는 더 기다린다

    internal int Latency { get { return head[LATENCY]; } } internal int Version { get { return head[VERSION]; } } internal bool Want { get { return head[WANT] != 0; } } internal bool Active { get { return head[ACTIVE] > 0; } }
    // 답을 기다린다. 늦으면 false이고, 늦게 온 답은 Free에서 치운다
    bool Send(int kind, int n, int ms) {
        head[KIND] = kind; head[FRAMES] = n; go.Set(); int i = WaitHandle.WaitAny(ends, ms); if (i == 0) return true; if (i == 1) dead = true; else lock (go) { since = Stopwatch.GetTimestamp(); owed = true; } return false;
    }
    internal bool Free() { if (dead) return false; lock (go) { if (owed && done.WaitOne(0)) owed = false; return !owed; } }
    internal bool Process_(int n, int ms) { return Send(1, n, ms); } internal bool Apply(int r, int ms) { head[RATE] = r; rate = r; return Send(2, 0, ms); }
}

unsafe partial class Output {
    // pre: 이퀄라이저와 좌우 처리를 지난 소리, wet: 랙까지 지난 소리. 통(ring)과 같은 번호의 프레임이 같은 순간이다. from부터 to 앞까지 쓸 수 있다
    class Line { public float[] pre, wet; public int size; public Dsp a, c; public long from, to; public bool on = true; public int seen; }
    Line line; double blend; int turn; readonly AutoResetEvent nudge = new AutoResetEvent(false);   // blend: 0 랙을 거치지 않는 길, 1 랙을 거친 길. turn: 통을 비운 횟수
    int lookAt; int lookCross; double lookPre, lookWidth = 1; double[] lookGains = new double[Eq.N]; int lookMode; bool lookTrue = true; double lookHard;

    void Look(int mode, double pre, double[] gains, int cross, double width, bool truth, double hard) { lookMode = mode; lookTrue = truth; lookHard = hard; lookPre = pre; lookGains = gains; lookCross = cross; lookWidth = width; lookAt++; if (line != null) { line.c.Set(mode, 0, new double[Eq.N], 0, 1, truth, hard); if (!began) line.c.Snap(); } }
    void Join() {   // 랙이 켜졌으면 앞서 처리하는 스레드를 띄운다
        if (line != null || Rack.Now == null) return; var l = new Line(); l.size = 2 * Rate; l.pre = new float[l.size * 2]; l.wet = new float[l.size * 2]; l.a = new Dsp(Rate); l.c = new Dsp(Rate); l.c.Set(lookMode, 0, new double[Eq.N], 0, 1, lookTrue, lookHard); l.c.Snap(); l.from = l.to = rd; line = l;
        var t = new Thread(() => { try { Ahead(l); } catch (Exception e) { Console.Error.WriteLine(e); } lock (gate) if (line == l) { line = null; blend = 0; } }); t.IsBackground = true; t.Priority = ThreadPriority.Highest; t.Start();
    }
    // 통의 at번째 프레임이 장치로 나갈 때의 값. 랙의 소리가 아직 없으면 false
    bool Sound(long at, out float l, out float r) {
        var q = line; bool can = q != null && at >= q.from && (at + q.c.Ahead < q.to || q.to >= wr && at < q.to); l = r = 0;
        if (q != null) { if (!began && q.on) { if (!can) return false; blend = 1; } double to = can && q.on ? 1 : 0; if (!can) blend = 0; else if (blend != to) { double s = 50.0 / Rate; blend = Math.Abs(to - blend) <= s ? to : blend + (to > blend ? s : -s); } }
        if (blend < 1) { int k = (int)(at % cap) * 2; l = ring[k]; r = ring[k + 1]; if (dsp.On) dsp.Next(ring, cap, at, wr, out l, out r); }
        if (blend > 0) { int k = (int)(at % q.size) * 2; float a = q.wet[k], b = q.wet[k + 1]; if (q.c.On) q.c.Next(q.wet, q.size, at, q.to, out a, out b); if (blend == 1) { l = a; r = b; } else { l += (float)((a - l) * blend); r += (float)((b - r) * blend); } }
        return true;
    }

    void Ahead(Line q) {
        Rack.Urgent(); const int N = Rack.BLOCK; int size = q.size, lead = Rate * 6 / 100, gone = -1, look = -1, version = 0, late = 0; long tick = Stopwatch.Frequency / 1000;
        long p = 0, a = 0, first = 0, f = 0, o = 0, thin = -1, was = -1, grew = 0, began0 = 0; bool joined = false, live; double mix = 0; Rack link = null;   // p: 다 된 자리, a: pre를 채운 자리, f: 플러그인에 넣은 자리, o: 플러그인이 내놓은 자리(지연을 뺀 것), thin: 소리가 모자라 무음을 넣기 시작한 자리
        try { while (!quit) {
            long r, w, now = Stopwatch.GetTimestamp(); bool rest; Rack got = Rack.Now;
            lock (gate) {
                q.on = got != null; if (!q.on && (blend == 0 || paused && fade <= 0)) return;
                if (look != lookAt) { look = lookAt; q.a.Set(0, lookPre, lookGains, lookCross, lookWidth, true, 0); if (!began) q.a.Snap(); }
                if (gone != turn || thin >= 0 && wr > thin || p < rd) { gone = turn; p = a = first = q.to = rd; q.from = began ? rd + Rate / 20 : rd; thin = -1; joined = false; mix = 0; began0 = now; q.a.Snap(); f = o = long.MinValue; }
                r = rd; w = wr; live = began; rest = paused;
            }
            if (got != null && got != link) { if (!got.Hold()) continue; if (link != null) link.Drop(); link = got; joined = false; f = long.MinValue; began0 = now; } if (link == null) { nudge.WaitOne(5); continue; }
            if (w != was) { was = w; grew = now; } bool up = got != null && link.Ready && link.Free();
            int spare = live ? (int)Math.Max(4, (p - r) * 1000 / Rate - 12) : 1500;   // 이만큼(ms)까지는 기다려도 소리가 끊기지 않는다
            if (up && (link.rate != Rate || link.Want) && mix == 0) { up = link.Apply(Rate, spare); joined = false; f = long.MinValue; }
            bool fx = up && link.Active && link.rate == Rate; int wait = fx ? Math.Min(link.Latency, Rate * 7 / 10) : 0; if (!fx) { joined = false; mix = 0; }
            if (fx && f == long.MinValue) { version = link.Version; f = Math.Max(first, p - Rate / 10); o = f - wait; }
            // 이퀄라이저와 좌우 처리
            long need = Math.Max(p, fx ? f : p) + N; if (fx && !joined) need = Math.Max(need, p + wait); long to = Math.Min(r + lead + wait + 3 * N, w - q.a.Ahead); if (to < need && now - grew > (live ? 10 : 60) * tick) { to = need; if (to > w - q.a.Ahead && thin < 0) thin = w; }
            for (; a < to; a++) { float x, y; if (q.a.On) q.a.Next(ring, cap, a, w, out x, out y); else if (a < w) { int k = (int)(a % cap) * 2; x = ring[k]; y = ring[k + 1]; } else x = y = 0; int j = (int)(a % size) * 2; q.pre[j] = x; q.pre[j + 1] = y; }

            bool hold = !live && !fx && got != null && !(up && !link.Active && !link.Want) && now - began0 < 2500 * tick;   // 아직 소리가 나기 전이면, 플러그인이 준비되기를 잠깐 기다린다
            bool room = p < r + lead && !(p >= w && thin >= 0); int n = N;
            if (fx && !joined) {   // 지나간 소리를 먼저 흘려 넣어 지금 자리까지 따라붙는다
                if (o == p) { joined = true; continue; }
                if (o < p && !(live && room && p - r < lead / 2)) { n = (int)Math.Min(N, p - o); if (a >= f + n) { if (link.Process_(Put(q, link, f, n), spare)) { f += n; o += n; } else { f = long.MinValue; late++; } continue; } }
                if (o > p) n = (int)Math.Min(N, o - p); if (!live && o < p) { nudge.WaitOne(2); continue; }
            }
            if (!room || hold) { if (fx && !joined && o < p && a >= f + Math.Min(N, p - o)) continue; nudge.WaitOne(rest ? 20 : 5); continue; }
            if (joined) {
                if (a < f + n) { nudge.WaitOne(2); continue; }
                bool ok = link.Process_(Put(q, link, f, n), spare); bool turnOff = ok && (link.Want || link.Version != version) || got == null; double m0 = mix, m1 = turnOff ? 0 : !live && p == first ? 1 : Math.Min(1, mix + 0.5); if (!live && p == first) m0 = 1;
                if (!ok) { joined = false; f = long.MinValue; mix = 0; late++; if (live && !rest) Cut(2, n * 1000.0 / Rate); continue; }
                for (int i = 0; i < n; i++) { double m = m0 + (m1 - m0) * (i + 1) / n; int j = (int)((p + i) % size) * 2; float x = q.pre[j], y = q.pre[j + 1]; q.wet[j] = m == 1 ? link.Out[2 * i] : (float)(x + (link.Out[2 * i] - x) * m); q.wet[j + 1] = m == 1 ? link.Out[2 * i + 1] : (float)(y + (link.Out[2 * i + 1] - y) * m); }
                mix = m1; f += n; o += n; if (turnOff) { joined = false; f = long.MinValue; }
            } else {
                if (a < p + n) { nudge.WaitOne(2); continue; }
                for (int i = 0; i < n; i++) { int j = (int)((p + i) % size) * 2; q.wet[j] = q.pre[j]; q.wet[j + 1] = q.pre[j + 1]; }
            }
            p += n; lock (gate) if (gone == turn) { q.to = p; q.seen = late; }
        } } finally { if (link != null) link.Drop(); }
    }
    static int Put(Line q, Rack k, long at, int n) { for (int i = 0; i < n; i++) { int j = (int)((at + i) % q.size) * 2; k.In[2 * i] = q.pre[j]; k.In[2 * i + 1] = q.pre[j + 1]; } return n; }
    public int Late { get { lock (gate) return line == null ? 0 : line.seen; } }   // 플러그인이 제때 답하지 못한 횟수 (시험용)
    public string Path_ { get { lock (gate) return line == null ? "plain" : blend + " " + (line.to - rd); } }
}
}
