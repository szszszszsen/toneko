// 소리를 장치로 내보내는 부분. WASAPI 공유/독점 모드와 ASIO. build.ps1이 output.dll로 만들고 engine.py가 쓴다.
// 넉넉한 통(ring)에 미리 받아 두고, 우선순위가 높은 별도 스레드가 조금씩 꺼내 장치에 준다. 그래서 파이썬이 잠깐 바빠도 끊기지 않는다.
// 음량이 100%이고 페이드 중이 아니고 dsp.cs의 기능이 꺼져 있으면 표본 값을 건드리지 않는다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace TonekoNative {

public abstract partial class Output {
    public int Rate;                 // 장치가 도는 샘플레이트
    public string Format = "";       // 장치에 주는 형식 (설명용)
    public volatile string Error;    // 재생 중에 장치가 사라지는 등 문제가 생기면 채워진다
    public volatile bool Started;    // 장치가 소리를 가져가기 시작했는지. 샘플레이트를 바꾼 직후에는 몇 초 걸리는 장치도 있다
    protected float[] work = new float[0];
    protected volatile bool quit;
    protected Thread thread;
    protected ManualResetEvent ready = new ManualResetEvent(false);
    readonly object gate = new object();
    float[] ring; int cap;
    long rd, wr, floor;              // 통에서 꺼낸/넣은 프레임 수. floor: 비운 뒤 새로 시작한 자리
    float[] tail = new float[0]; int tailAt, tailLen;  // 비울 때 뚝 끊기지 않게 짧게 줄여 가며 내보낼 조각
    bool paused = true; double fade = 1;
    double gain = 1, target = 1;
    Dsp dsp; bool began;             // began: floor부터 소리가 나가기 시작했는지
    // 최근에 장치로 보낸 묶음들: 장치 기준 시작 프레임, 통 기준 시작 프레임, 실제 소리의 길이
    const int LOG = 128;
    readonly long[] logDev = new long[LOG], logRd = new long[LOG]; readonly int[] logN = new int[LOG]; int logAt;
    protected long sent;             // 장치로 보낸 프레임 수 (무음 포함)
    double snap; long snapTick;      // snapTick 시각에 실제로 들리던 장치 기준 프레임

    // 끊김 세기. 0: 통이 비었다, 1: 장치에 줄 때를 놓쳤다, 2: 이펙트 랙이 늦었다. 소리를 바꾸지 않고 세기만 한다
    readonly int[] cuts = new int[3]; readonly double[] lost = new double[3];   // 횟수, 빈 길이(ms)
    long dryAt = -1, dry, called; int calls;   // dryAt: 통이 빈 자리. 여기에 소리가 이어서 들어와야 끊김이다 (곡이 끝나 빈 것은 아니다)
    public string Cuts { get { lock (gate) return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1:0},{2},{3:0},{4},{5:0}", cuts[0], lost[0], cuts[1], lost[1], cuts[2], lost[2]); } }
    void Cut(int kind, double ms) { lock (gate) { cuts[kind]++; lost[kind] += ms; } }
    // 장치가 소리를 가져갈 때마다. hold: 장치에 들어 있던 길이(초), 그보다 늦게 왔으면 그동안 장치가 비어 있었다. 여는 중이거나 컴퓨터가 잠들었던 것은 세지 않는다
    protected void Asked(double hold, bool empty) {
        long now = Stopwatch.GetTimestamp(); double late = (now - called) / (double)Stopwatch.Frequency - hold; called = now;
        if (++calls > 20 && empty && late > 0 && late < 3) lock (gate) if (began && !paused && rd < wr) Cut(1, late * 1000);
    }

    // ASIO용. 드라이버마다 부르는 버릇이 다르다. 몰아서 부르기도 하고, 늦은 뒤에 밀린 것을 한꺼번에 부르기도 한다. 그래서 0.5초마다 두 가지를 본다
    // 가져간 양이 시간보다 뒤처진 채로 남았는지(건너뛰었다), 부르는 간격이 처음 5초 동안 익힌 평소보다 훨씬 벌어졌는지(늦었다 따라잡았다)
    const int LEARN = 10; readonly double[] usual = new double[LEARN]; long firstAsk, windowAt; double given, least = double.MaxValue, before, widest, limit, behindBy, lateBy; int windows;
    protected void Asked(int frames) {
        long now = Stopwatch.GetTimestamp(); double f = Stopwatch.Frequency, gap = 0; if (firstAsk == 0) firstAsk = windowAt = now; else gap = (now - called) / f; called = now;
        double behind = (now - firstAsk) / f - given / Rate; given += frames; least = Math.Min(least, behind); widest = Math.Max(widest, gap);
        if (now - windowAt < f / 2) return;
        double skip = least - before, wait = widest - limit; before = least; least = double.MaxValue; widest = 0; windowAt = now;
        if (windows < LEARN) { usual[windows++] = wait + limit; if (windows == LEARN) { Array.Sort(usual); limit = 2 * Math.Max(usual[LEARN / 2], (double)frames / Rate); } return; }
        bool cut = false; if (skip > Math.Max(0.002, 0.5 * frames / Rate) && skip < 3) { behindBy += skip; cut = true; } if (wait > 0 && wait < 3) { lateBy += wait; cut = true; }
        if (cut) return; double ms = 1000 * Math.Max(behindBy, lateBy); behindBy = lateBy = 0;   // 두 구간에 걸친 것은 하나로 센다
        if (ms > 0) lock (gate) if (began && !paused && rd < wr) Cut(1, ms);
    }

    protected void Setup(int rate) {
        Rate = rate; cap = rate; ring = new float[cap * 2]; dsp = new Dsp(rate);
        snapTick = Stopwatch.GetTimestamp();
    }
    protected void Snap(double played, long tick) { lock (gate) { snap = played; snapTick = tick; } }

    // 넣은 프레임 수를 돌려준다. 자리가 없으면 wait ms까지 기다린다
    public unsafe int Write(long data, int frames, int wait) {
        lock (gate) {
            Join(); if (cap - (wr - rd) < 1 && wait > 0) Monitor.Wait(gate, wait);
            int n = (int)Math.Min(frames, cap - (wr - rd)), at = (int)(wr % cap), a = Math.Min(n, cap - at);
            if (n <= 0) return 0;
            Marshal.Copy(new IntPtr(data), ring, at * 2, a * 2);
            if (n > a) Marshal.Copy(new IntPtr(data + a * 8L), ring, 0, (n - a) * 2);
            if (dryAt == wr) Cut(0, dry * 1000.0 / Rate); dryAt = -1; dry = 0;
            wr += n;
            return n;
        }
    }
    public long Written { get { lock (gate) return wr; } }
    public long Taken { get { lock (gate) return rd; } }
    public void Volume(double v, bool now) { lock (gate) { target = v; if (now) gain = v; } }
    public void Shape(string s) { int mode, cross; double pre, width, hard; double[] gains; bool truth; Dsp.Parse(s, out mode, out pre, out gains, out cross, out width, out truth, out hard); gains = Eq.Solve(gains, Rate); lock (gate) { dsp.Set(mode, pre, gains, cross, width, truth, hard); if (!began) dsp.Snap(); Look(mode, pre, gains, cross, width, truth, hard); } }
    public double Took() { lock (gate) return Math.Max(dsp.Took(), line == null ? 0 : line.c.Took()); }   // 지난번 뒤로 리미터나 클리퍼가 가장 많이 줄인 양(dB)
    public void Play(bool fadeIn) { lock (gate) { if (fadeIn) fade = Math.Min(fade, 0); else fade = 1; paused = false; } }
    public void Resume() { lock (gate) paused = false; }
    public void Pause() { lock (gate) paused = true; }
    // 통에 남은 소리를 버린다. 소리가 나던 중이면 10ms 동안 줄이며 끝낸다. 새로 넣을 첫 프레임의 번호를 돌려준다
    public long Flush() {
        lock (gate) {
            tailAt = tailLen = 0;
            if (!paused && fade > 0) {
                int n = (int)Math.Min(Rate / 100, wr - rd);
                if (tail.Length < n * 2) tail = new float[n * 2];
                for (int i = 0; i < n; i++) {
                    double g = gain * fade * (1 - (i + 1.0) / n); float l, r; Sound(rd + i, out l, out r);
                    tail[2 * i] = (float)(l * g); tail[2 * i + 1] = (float)(r * g);
                }
                tailLen = n;
            }
            rd = floor = wr; began = false; dryAt = -1; dry = 0; dsp.Snap(); turn++; if (line != null) { line.c.Snap(); line.from = line.to = wr; blend = 0; } nudge.Set();
            Monitor.PulseAll(gate);
            return wr;
        }
    }
    // 장치에 줄 n프레임을 work에 채운다
    public void Fill(int n) {
        if (work.Length < n * 2) work = new float[n * 2];
        lock (gate) {
            int i = 0; double step = 100.0 / Rate, turn = 50.0 / Rate;
            for (; i < n && tailAt < tailLen; i++, tailAt++) { work[2 * i] = tail[2 * tailAt]; work[2 * i + 1] = tail[2 * tailAt + 1]; }
            int skip = i; long from = rd;
            for (; i < n && rd < wr; i++, rd++) {
                float l, r; if (!began && line != null && !Sound(rd, out l, out r)) { if (paused) fade = 0; break; }   // 랙의 첫 소리를 기다린다
                if (paused) { if (fade > 0) fade -= step; if (fade <= 0) { fade = 0; break; } }
                else if (fade < 1) fade = Math.Min(1, fade + step);
                if (gain != target) gain = Math.Abs(target - gain) <= turn ? target : gain + (target > gain ? turn : -turn);
                double g = gain * fade; Sound(rd, out l, out r); began = true;
                work[2 * i] = g == 1 ? l : (float)(l * g); work[2 * i + 1] = g == 1 ? r : (float)(r * g);
            }
            if (began && !paused && i < n && rd == wr) { dryAt = wr; dry += n - i; }
            if (paused && rd == wr) fade = 0;
            Array.Clear(work, 2 * i, 2 * (n - i));
            logAt = (logAt + 1) % LOG; logDev[logAt] = sent + skip; logRd[logAt] = from; logN[logAt] = (int)(rd - from);
            sent += n; if (line != null) nudge.Set();
            Monitor.PulseAll(gate);
        }
    }
    // 지금 스피커에서 들리는 자리 (통 기준 프레임)
    public double Heard {
        get {
            lock (gate) {
                double p = Math.Min(sent, snap + (Stopwatch.GetTimestamp() - snapTick) * (double)Rate / Stopwatch.Frequency);
                for (int i = 0, k = logAt; i < LOG && logDev[k] + logN[k] + logRd[k] > 0; i++, k = (k + LOG - 1) % LOG)
                    if (p >= logDev[k]) return Math.Max(floor, logRd[k] + Math.Min(p - logDev[k], logN[k]));
                return floor;
            }
        }
    }
    // 일시정지의 페이드나 비울 때의 꼬리까지 다 나가 조용해졌는지
    public bool Quiet { get { lock (gate) return tailAt >= tailLen && (rd == wr || paused && fade <= 0); } }

    protected void Launch(ThreadStart body, ApartmentState kind) {
        thread = new Thread(() => {
            try { body(); }
            catch (Exception e) { Error = e.Message; }
            ready.Set();
        });
        thread.IsBackground = true; thread.Priority = ThreadPriority.Highest; thread.SetApartmentState(kind);
        thread.Start();
        if (!ready.WaitOne(8000)) { quit = true; thread.Join(1000); throw new Exception("The device did not respond."); }
        if (Error != null) throw new Exception(Error);
    }
    public virtual void Close() { quit = true; if (thread != null) thread.Join(3000); }

    protected unsafe void Store(byte* to, int n, string kind, int stride, int ch) {  // ch: -1이면 좌우를 번갈아, 아니면 그 채널만
        int step = ch < 0 ? 1 : 2, count = ch < 0 ? 2 * n : n, k = Math.Max(ch, 0);
        for (int i = 0; i < count; i++, k += step, to += stride) {
            double v = work[k];
            if (kind == "float") { *(float*)to = work[k]; continue; }
            if (kind == "int32") { v = Math.Round(v * 2147483648.0); *(int*)to = v >= 2147483647.0 ? 2147483647 : v <= -2147483648.0 ? int.MinValue : (int)v; continue; }
            if (kind == "int16") { v = Math.Round(v * 32768.0); *(short*)to = (short)Math.Max(-32768, Math.Min(32767, v)); continue; }
            int q = (int)Math.Max(-8388608, Math.Min(8388607, Math.Round(v * 8388608.0)));
            if (kind == "int32low24") { *(int*)to = q; continue; }
            if (kind == "int24in32") { *(int*)to = q << 8; continue; }
            to[0] = (byte)q; to[1] = (byte)(q >> 8); to[2] = (byte)(q >> 16);  // int24
        }
    }
}

// ---------- WASAPI ----------
[StructLayout(LayoutKind.Sequential, Pack = 1)]
struct Wave { public ushort tag, channels; public uint rate, bytes; public ushort align, bits, extra, valid; public uint mask; public Guid sub; }
[StructLayout(LayoutKind.Sequential)]
struct PropKey { public Guid fmt; public int pid; }
[StructLayout(LayoutKind.Sequential)]
struct PropVar { public ushort vt, a, b, c; public IntPtr p, q; }

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceList { }
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDeviceList {
    void EnumAudioEndpoints(int flow, int mask, out IDevices list);
    [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice dev);
    [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice dev);
}
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevices { void GetCount(out int n); void Item(int i, out IDevice dev); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice {
    [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    void OpenPropertyStore(int mode, out IProps props);
    void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IProps { void GetCount(out int n); void GetAt(int i, out PropKey k); void GetValue(ref PropKey k, out PropVar v); }
[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IClient {
    [PreserveSig] int Initialize(int mode, uint flags, long buffer, long period, ref Wave fmt, IntPtr session);
    [PreserveSig] int GetBufferSize(out int frames);
    [PreserveSig] int GetStreamLatency(out long t);
    [PreserveSig] int GetCurrentPadding(out int frames);
    [PreserveSig] int IsFormatSupported(int mode, ref Wave fmt, IntPtr closest);
    [PreserveSig] int GetMixFormat(out IntPtr fmt);
    [PreserveSig] int GetDevicePeriod(out long normal, out long least);
    [PreserveSig] int Start();
    [PreserveSig] int Stop();
    [PreserveSig] int Reset();
    [PreserveSig] int SetEventHandle(IntPtr h);
    [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}
[ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IRender { [PreserveSig] int GetBuffer(int n, out IntPtr p); [PreserveSig] int ReleaseBuffer(int n, int flags); }
[ComImport, Guid("CD63314F-3FBA-4A1B-812C-EF96358728E7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IClock { [PreserveSig] int GetFrequency(out ulong f); [PreserveSig] int GetPosition(out ulong p, out ulong qpc); }

public class Wasapi : Output {
    [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern IntPtr AvSetMmThreadCharacteristics(string task, ref int index);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVar v);
    static readonly Guid FLOAT = new Guid("00000003-0000-0010-8000-00aa00389b71"), PCM = new Guid("00000001-0000-0010-8000-00aa00389b71");
    static readonly string[] KINDS = { "int32", "int24in32", "int24", "int16" };

    static Wave Make(string kind, int rate, uint mask) {
        int bits = kind == "int16" ? 16 : kind == "int24" ? 24 : 32;
        Wave w = new Wave(); w.tag = 0xFFFE; w.channels = 2; w.rate = (uint)rate; w.bits = (ushort)bits; w.align = (ushort)(bits / 4); w.bytes = (uint)(rate * bits / 4);
        w.extra = 22; w.valid = (ushort)(kind == "int24in32" ? 24 : bits); w.mask = mask; w.sub = kind == "float" ? FLOAT : PCM;
        return w;
    }
    // 독점 모드에서 장치가 받는 가장 좋은 형식. 채널 자리(mask)를 비워야만 받는 드라이버도 있다 (MOTU의 24비트)
    static string Best(IClient c, int rate, ref Wave w) {
        foreach (string k in KINDS) foreach (uint mask in new uint[] { 3, 0 }) { Wave v = Make(k, rate, mask); if (c.IsFormatSupported(1, ref v, IntPtr.Zero) == 0) { w = v; return k; } }
        return null;
    }
    static void Check(int hr) {
        if (hr >= 0) return;
        if (hr == unchecked((int)0x8889000A)) throw new Exception("The device is being used by another program.");
        if (hr == unchecked((int)0x88890004)) throw new Exception("The device was disconnected.");
        if (hr == unchecked((int)0x8889000E)) throw new Exception("Exclusive mode is turned off for this device in Windows.");
        throw new Exception("Audio device error 0x" + hr.ToString("X8"));
    }
    // 쓰고 난 것은 바로 놓아준다. 가비지 수집을 기다리면 곡을 틀 때마다 핸들이 하나씩 쌓인다
    static void Free(params object[] all) { foreach (object o in all) if (o != null) Marshal.ReleaseComObject(o); }
    static IDevice Find(string id) {  // id가 비었으면 Windows 기본 장치
        IDeviceList all = (IDeviceList)new DeviceList(); IDevice d;
        int hr = string.IsNullOrEmpty(id) ? all.GetDefaultAudioEndpoint(0, 0, out d) : all.GetDevice(id, out d); Free(all);
        if (hr < 0 || d == null) throw new Exception("No output device was found.");
        return d;
    }
    static IClient Open(IDevice d) {
        Guid iid = typeof(IClient).GUID; object o;
        Check(d.Activate(ref iid, 23, IntPtr.Zero, out o));
        return (IClient)o;
    }
    static Wave Mix(IClient c) {
        IntPtr p; Check(c.GetMixFormat(out p));
        try { return (Wave)Marshal.PtrToStructure(p, typeof(Wave)); } finally { Marshal.FreeCoTaskMem(p); }
    }
    public static string DefaultId() {
        IDeviceList all = (IDeviceList)new DeviceList(); IDevice d = null; string id = "";
        try { if (all.GetDefaultAudioEndpoint(0, 0, out d) >= 0 && d != null) d.GetId(out id); } finally { Free(d, all); }
        return id;
    }
    public static string[] List() {  // id, 이름을 번갈아
        IDevices list; int n; ((IDeviceList)new DeviceList()).EnumAudioEndpoints(0, 1, out list); list.GetCount(out n);
        List<string> r = new List<string>();
        for (int i = 0; i < n; i++) {
            IDevice d; string id; IProps props; PropVar v; list.Item(i, out d); d.GetId(out id); d.OpenPropertyStore(0, out props);
            PropKey k = new PropKey(); k.fmt = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"); k.pid = 14;
            props.GetValue(ref k, out v);
            r.Add(id); r.Add(v.vt == 31 ? Marshal.PtrToStringUni(v.p) : "Unknown device"); PropVariantClear(ref v);
        }
        return r.ToArray();
    }
    // 샘플레이트마다 이 장치에서 실제로 쓸 것. 공유 모드는 Windows 믹서의 것, 독점 모드는 되도록 곡의 것
    public static int[] Pick(string id, bool exclusive, int[] rates) {
        IDevice d = Find(id); IClient c = null;
        try {
            c = Open(d); int mix = (int)Mix(c).rate; Wave w = new Wave();
            return Array.ConvertAll(rates, r => exclusive && Best(c, r, ref w) != null ? r : mix);
        } finally { Free(c, d); }
    }

    readonly string id; readonly bool exclusive;
    public Wasapi(string id, bool exclusive, int rate) {
        this.id = id; this.exclusive = exclusive; Setup(rate);
        Launch(Run, ApartmentState.MTA);
    }
    unsafe void Run() {
        IDevice dev = Find(id); IClient c = Open(dev); object o1 = null, o2 = null;
        try {
            AutoResetEvent tick = new AutoResetEvent(false);
            string kind = "float"; Wave w = Make(kind, Rate, 3); int size;
            if (!exclusive) {
                Wave mix = Mix(c);
                uint flags = 0x00040000;  // 이벤트 방식
                if (mix.channels != 2 || mix.rate != Rate) flags |= 0x88000000;  // 스테레오가 아닌 장치는 Windows가 채널을 맞춘다
                Check(c.Initialize(0, flags, 400000, 0, ref w, IntPtr.Zero));
            } else {
                kind = Best(c, Rate, ref w);
                if (kind == null) throw new Exception("The device does not support this format in exclusive mode.");
                long normal, least; Check(c.GetDevicePeriod(out normal, out least));
                long period = Math.Max(200000, normal);
                int hr = c.Initialize(1, 0x00040000, period, period, ref w, IntPtr.Zero);
                if (hr == unchecked((int)0x88890019)) {  // 버퍼 크기를 장치 단위에 맞춰 다시
                    Check(c.GetBufferSize(out size)); Marshal.ReleaseComObject(c); c = Open(dev);
                    period = (long)(10000000.0 * size / Rate + 0.5);
                    hr = c.Initialize(1, 0x00040000, period, period, ref w, IntPtr.Zero);
                }
                Check(hr);
            }
            Format = kind; int stride = w.bits / 8;
            Check(c.SetEventHandle(tick.SafeWaitHandle.DangerousGetHandle())); Check(c.GetBufferSize(out size));
            Guid a = typeof(IRender).GUID, b = typeof(IClock).GUID;
            Check(c.GetService(ref a, out o1)); Check(c.GetService(ref b, out o2));
            IRender render = (IRender)o1; IClock clock = (IClock)o2; ulong freq; Check(clock.GetFrequency(out freq));
            int index = 0; AvSetMmThreadCharacteristics("Pro Audio", ref index);
            IntPtr p; Check(render.GetBuffer(size, out p)); Fill(size); Store((byte*)p, size, kind, stride, -1); Check(render.ReleaseBuffer(size, 0));
            Check(c.Start());
            ready.Set();
            int late = 0;
            while (!quit) {
                if (!tick.WaitOne(200)) { if (++late > 15) throw new Exception("The device stopped responding."); continue; }
                late = 0; Started = true;
                int n = size;
                if (!exclusive) { int pad; Check(c.GetCurrentPadding(out pad)); n = size - pad; }
                Asked((exclusive ? 2.0 : 1.0) * size / Rate, exclusive || n == size);
                if (n > 0) { Check(render.GetBuffer(n, out p)); Fill(n); Store((byte*)p, n, kind, stride, -1); Check(render.ReleaseBuffer(n, 0)); }
                ulong pos, qpc;
                if (clock.GetPosition(out pos, out qpc) >= 0) Snap(pos * (double)Rate / freq, (long)(qpc / 10000000.0 * Stopwatch.Frequency));
            }
        } finally {  // 문제가 생겨 끝날 때도 꼭 놓아준다. 독점 모드에서는 그러지 않으면 다른 프로그램이 장치를 못 쓴다
            c.Stop();
            foreach (object o in new object[] { o1, o2, c, dev }) if (o != null) Marshal.ReleaseComObject(o);
        }
    }
}

// ---------- ASIO ----------
public class Asio : Output {
    [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, int ctx, ref Guid iid, out IntPtr p);
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Info { public int input, channel; public IntPtr a, b; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] unsafe struct Channel { public int channel, input, active, group, type; public fixed byte name[32]; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Calls { public IntPtr swap, rate, message, swapTime; }
    delegate int D0(IntPtr me); delegate int D1(IntPtr me, IntPtr p); delegate int D2(IntPtr me, out int a, out int b); delegate int D4(IntPtr me, out int a, out int b, out int c, out int d);
    delegate int DRate(IntPtr me, double rate); delegate int DGet(IntPtr me, out double rate); delegate int DInfo(IntPtr me, ref Channel info); delegate int DMake(IntPtr me, IntPtr infos, int n, int size, IntPtr calls);
    delegate void Swap(int index, int direct); delegate void RateChanged(double rate); delegate int Message(int what, int value, IntPtr p, IntPtr q); delegate IntPtr SwapTime(IntPtr time, int index, int direct);

    // 드라이버 하나. 함수표의 순서는 ASIO 규격에 정해져 있다
    class Driver {
        public IntPtr p;
        T F<T>(int i) where T : class { return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(p), i * IntPtr.Size), typeof(T)) as T; }
        public Driver(string name) {
            Guid id = Guid.Empty;
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\ASIO\" + name)) if (k != null) id = new Guid((string)k.GetValue("CLSID"));
            if (id == Guid.Empty || CoCreateInstance(ref id, IntPtr.Zero, 1, ref id, out p) < 0 || p == IntPtr.Zero) throw new Exception("The ASIO driver was not found.");
            if (F<D1>(3)(p, IntPtr.Zero) == 0) {
                IntPtr text = Marshal.AllocHGlobal(256); Marshal.WriteByte(text, 0); F<D1>(6)(p, text);  // 드라이버가 말하는 까닭
                string why = Marshal.PtrToStringAnsi(text).Trim(); Marshal.FreeHGlobal(text); Release();
                throw new Exception("The ASIO device is not connected or is in use." + (why == "" ? "" : " (" + why + ")"));
            }
        }
        public void Start() { Ok(F<D0>(7)(p)); }
        public void Stop() { F<D0>(8)(p); }
        public int Outputs() { int i, o; Ok(F<D2>(9)(p, out i, out o)); return o; }
        public int Latency() { int i, o; return F<D2>(10)(p, out i, out o) == 0 ? o : 0; }
        public int Size() { int a, b, best, step; Ok(F<D4>(11)(p, out a, out b, out best, out step)); return best; }
        public bool Can(int rate) { return F<DRate>(12)(p, rate) == 0; }
        public int Rate() { double r; return F<DGet>(13)(p, out r) == 0 ? (int)Math.Round(r) : 0; }
        // 샘플레이트를 바꿔 달라고 하고 실제로 도는 것을 돌려준다. 바꿨다고만 하고 안 바꾸거나 조금 뒤에 바꾸는 드라이버가 있어 잠깐 지켜본다
        public int Turn(int rate) {
            if (Rate() == rate) return rate;
            if (F<DRate>(14)(p, rate) != 0) return Rate();
            for (int i = 0; ; i++) {
                int now = Rate(); if (now <= 0 || Near(now, rate)) return rate;   // 지금 것을 알려 주지 않으면 바꿨다는 말을 믿는다
                if (i == 25) return now; Thread.CurrentThread.Join(20);
            }
        }
        // 지금 도는 샘플레이트. 44099처럼 재어서 알려 주면 표준 값으로 고친다. 알려 주지 않으면 0
        public int Now() { int r = Rate(); foreach (int k in new int[] { 44100, 48000, 88200, 96000, 176400, 192000 }) if (Near(r, k)) return k; return Math.Max(0, r); }
        public static bool Near(double a, int b) { return Math.Abs(a - b) < b * 0.002; }   // 재어서 알려 주는 드라이버는 44099처럼 조금 어긋난다
        public unsafe string Name(int ch, out int type) {
            Channel c = new Channel(); c.channel = ch; Ok(F<DInfo>(18)(p, ref c)); type = c.type;
            return Marshal.PtrToStringAnsi(new IntPtr(c.name)).Trim();
        }
        public void Make(IntPtr infos, int n, int size, IntPtr calls) { Ok(F<DMake>(19)(p, infos, n, size, calls)); }
        public void Drop() { F<D0>(20)(p); }
        public D0 Ready() { D0 f = F<D0>(23); return f(p) == 0 ? f : null; }
        public void Release() { if (p != IntPtr.Zero) Marshal.Release(p); p = IntPtr.Zero; }
        static void Ok(int e) { if (e != 0 && e != 0x3f4847a0) throw new Exception("ASIO error " + e); }
    }
    static T OnSta<T>(Func<T> f) {  // ASIO 드라이버는 STA 스레드에서 만들어야 한다
        T r = default(T); Exception bad = null;
        Thread t = new Thread(() => { try { r = f(); } catch (Exception e) { bad = e; } });
        t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        if (!t.Join(8000)) throw new Exception("The ASIO driver did not respond.");
        if (bad != null) throw new Exception(bad.Message);
        return r;
    }
    public static string[] Drivers() { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\ASIO")) return k == null ? new string[0] : k.GetSubKeyNames(); }
    public static string[] Channels(string name) {
        return OnSta(() => { Driver d = new Driver(name); try { string[] r = new string[d.Outputs()]; int t; for (int i = 0; i < r.Length; i++) r[i] = d.Name(i, out t); return r; } finally { d.Release(); } });
    }
    // 샘플레이트마다 실제로 쓸 것. 바꾸면 몇 초씩 멈추는 드라이버가 있어, 바꾸지 않고 언제나 지금 도는 것을 따라간다
    public static int[] Pick(string name, int[] rates) {
        return OnSta(() => { Driver d = new Driver(name); try { int now = d.Now(); return Array.ConvertAll(rates, r => now > 0 ? now : d.Can(r) ? r : 0); } finally { d.Release(); } });
    }

    readonly string name; readonly int first; readonly bool settle;   // settle: 샘플레이트를 바꾸지 않고 지금 돌고 있는 것으로 연다. 그러면 Rate가 청한 것과 다르다
    Info[] infos; string kind; int stride, size, latency; Driver driver; D0 done;
    Swap swap; RateChanged rateChanged; Message message; SwapTime swapTime;  // 드라이버가 부르는 동안 지워지지 않게 붙들어 둔다
    public Asio(string name, int first, int rate) : this(name, first, rate, false) { }
    public Asio(string name, int first, int rate, bool settle) { this.name = name; this.first = first; this.settle = settle; Setup(rate); Launch(Run, ApartmentState.STA); }
    unsafe void Run() {
        driver = new Driver(name); IntPtr mem = IntPtr.Zero; bool made = false;
        try {
            int now = settle ? driver.Now() : 0, real = now > 0 ? now : driver.Turn(Rate);
            if (!Driver.Near(real, Rate)) { if (!settle || real <= 0) throw new Exception("The ASIO device refused " + (Rate / 1000.0).ToString(System.Globalization.CultureInfo.InvariantCulture) + " kHz."); Setup(real); }
            size = driver.Size();
            int type, at = first + 1 < driver.Outputs() ? first : 0; driver.Name(at, out type);
            if (type == 16) { kind = "int16"; stride = 2; } else if (type == 17) { kind = "int24"; stride = 3; } else if (type == 18) { kind = "int32"; stride = 4; }
            else if (type == 19) { kind = "float"; stride = 4; } else if (type == 27) { kind = "int32low24"; stride = 4; } else throw new Exception("This ASIO sample format is not supported.");
            Format = kind; int each = Marshal.SizeOf(typeof(Info)); mem = Marshal.AllocHGlobal(each * 2); infos = new Info[2];
            for (int i = 0; i < 2; i++) { infos[i].channel = at + i; Marshal.StructureToPtr(infos[i], new IntPtr(mem.ToInt64() + i * each), false); }
            swap = OnSwap; rateChanged = r => { if (r > 0 && !Driver.Near(r, Rate)) Error = "The device sample rate was changed."; };
            message = (what, value, p, q) => { if (what == 1) return value == 2 || value == 3 || value == 4 || value == 5 ? 1 : 0; if (what == 2) return 2; if (what == 3 || what == 4) { Error = "The ASIO device was reset."; return 1; } return what == 5 ? 1 : 0; };
            swapTime = (time, index, direct) => { OnSwap(index, direct); return IntPtr.Zero; };
            Calls calls = new Calls(); calls.swap = Marshal.GetFunctionPointerForDelegate(swap); calls.rate = Marshal.GetFunctionPointerForDelegate(rateChanged);
            calls.message = Marshal.GetFunctionPointerForDelegate(message); calls.swapTime = Marshal.GetFunctionPointerForDelegate(swapTime);
            IntPtr table = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Calls))); Marshal.StructureToPtr(calls, table, false);
            driver.Make(mem, 2, size, table); made = true;  // 드라이버가 이 표를 계속 볼 수 있어 풀지 않는다
            for (int i = 0; i < 2; i++) infos[i] = (Info)Marshal.PtrToStructure(new IntPtr(mem.ToInt64() + i * each), typeof(Info));
            latency = driver.Latency(); done = driver.Ready();
            OnSwap(1, 1); driver.Start(); ready.Set();
            while (!quit) { Thread.CurrentThread.Join(20); }  // 기다리는 동안 드라이버의 창 메시지를 처리한다
            driver.Stop();
        } finally { if (made) driver.Drop(); driver.Release(); if (mem != IntPtr.Zero) Marshal.FreeHGlobal(mem); }
    }
    unsafe void OnSwap(int index, int direct) {
        long now = Stopwatch.GetTimestamp(); Snap(sent - latency, now);
        Asked(size); Fill(size); if (driver != null && ready.WaitOne(0)) Started = true;
        for (int i = 0; i < 2; i++) { byte* to = (byte*)(index == 0 ? infos[i].a : infos[i].b); if (to != null) Store(to, size, kind, stride, i); }
        if (done != null) done(driver.p);
    }
}
}
