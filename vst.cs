// VST와 VST3 플러그인을 돌리는 프로그램 (Toneko Rack.exe). 플러그인이 멈추거나 죽어도 플레이어는 멀쩡하도록 따로 띄운다.
//   Toneko Rack.exe <이름> <플레이어 창의 프로세스>   이펙트 랙. 명령은 표준 입력으로 한 줄씩(탭으로 나눔) 받고, 소리는 공유 메모리로 주고받는다 (rack.cs)
//   Toneko Rack.exe --scan <파일>                    파일 안의 플러그인 이름을 적고 끝난다 (rack.py)
// 개발 키트는 쓰지 않는다. 규격에 정해진 함수표의 순서와 구조체의 자리만 여기에 적어 두고 부른다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace TonekoVst {

static class W {
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr LoadLibraryEx(string path, IntPtr none, uint flags);
    [DllImport("kernel32", CharSet = CharSet.Ansi)] public static extern IntPtr GetProcAddress(IntPtr lib, string name);
    [DllImport("kernel32")] public static extern bool FreeLibrary(IntPtr lib);
    [DllImport("kernel32")] public static extern uint SetErrorMode(uint mode);
    [DllImport("kernel32")] public static extern bool TerminateProcess(IntPtr p, uint code);
    [DllImport("kernel32")] public static extern IntPtr GetCurrentProcess();
    [DllImport("user32")] public static extern bool SetProcessDPIAware();
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
    [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr w, uint how);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32")] public static extern bool IsWindowUnicode(IntPtr w);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr w, StringBuilder to, int max);
    [DllImport("user32")] public static extern bool TranslateMessage(ref Message m);
    [DllImport("user32", EntryPoint = "DispatchMessageW")] public static extern IntPtr DispatchW(ref Message m);
    [DllImport("user32", EntryPoint = "DispatchMessageA")] public static extern IntPtr DispatchA(ref Message m);
    [StructLayout(LayoutKind.Sequential)] public struct Message { public IntPtr to; public int what; public IntPtr w, l; public uint time; public int x, y; }
    [DllImport("user32")] public static extern int GetMessageTime(); [DllImport("user32")] public static extern int GetMessagePos();
    /// 플러그인이 만든 창에 온 키는 바로 넘긴다. Windows Forms에 맡기면 값을 적는 칸의 글자를 대화 상자의 단축키로 보고 삼킨다
    public static bool Key(ref System.Windows.Forms.Message m) {
        if (m.Msg < 0x100 || m.Msg > 0x103 || m.HWnd == IntPtr.Zero || Control.FromHandle(m.HWnd) != null) return false;   // 누름, 뗌, 글자
        var name = new StringBuilder(16); GetClassName(GetAncestor(m.HWnd, 2), name, 16); if (name.ToString() == "#32770") return false;   // Windows의 대화 상자는 Tab 등이 그대로 듣게 둔다
        int at = GetMessagePos(); var k = new Message { to = m.HWnd, what = m.Msg, w = m.WParam, l = m.LParam, time = (uint)GetMessageTime(), x = (short)at, y = (short)(at >> 16) };
        TranslateMessage(ref k); if (IsWindowUnicode(m.HWnd)) DispatchW(ref k); else DispatchA(ref k); return true;
    }
    [DllImport("avrt", CharSet = CharSet.Unicode)] public static extern IntPtr AvSetMmThreadCharacteristics(string task, ref int index);
    [DllImport("msvcrt", CallingConvention = CallingConvention.Cdecl)] public static extern uint _controlfp(uint value, uint mask);
    public static void Die(int code) { TerminateProcess(GetCurrentProcess(), (uint)code); }   // 플러그인의 뒷정리를 기다리지 않는다. 끝낼 때 죽는 것이 많다
}

unsafe static class N {   // 남이 만든 객체의 함수표에서 함수를 꺼낸다
    public delegate int D0(IntPtr me); public delegate int DI(IntPtr me, int a); public delegate int DP(IntPtr me, IntPtr a); public delegate int DII(IntPtr me, int a, int b); public delegate int DIP(IntPtr me, int a, IntPtr b);
    public delegate int DPP(IntPtr me, IntPtr a, IntPtr b); public delegate int DIIP(IntPtr me, int a, int b, IntPtr c); public delegate int DIIIP(IntPtr me, int a, int b, int c, IntPtr d); public delegate int DIIII(IntPtr me, int a, int b, int c, int d);
    public delegate int DPPP(IntPtr me, IntPtr a, IntPtr b, IntPtr c); public delegate int DPIPI(IntPtr me, IntPtr a, int b, IntPtr c, int d); public delegate IntPtr DView(IntPtr me, IntPtr name); public delegate int DSet(IntPtr me, uint id, double v); public delegate double DGet(IntPtr me, uint id); public delegate int DF(IntPtr me, float v);
    public static T F<T>(IntPtr o, int i) where T : class { return Marshal.GetDelegateForFunctionPointer(((IntPtr**)o)[0][i], typeof(T)) as T; }
    public static T P<T>(IntPtr f) where T : class { return Marshal.GetDelegateForFunctionPointer(f, typeof(T)) as T; }
    public static IntPtr Ask(IntPtr o, Guid id) { if (o == IntPtr.Zero) return o; IntPtr r = IntPtr.Zero; int hr = F<DPP>(o, 0)(o, new IntPtr(&id), new IntPtr(&r)); return hr == 0 ? r : IntPtr.Zero; }
    public static void Drop(ref IntPtr o) { if (o != IntPtr.Zero) F<D0>(o, 2)(o); o = IntPtr.Zero; }
    public static IntPtr Zeroed(int size) { IntPtr p = Marshal.AllocHGlobal(size); for (int i = 0; i < size; i++) ((byte*)p)[i] = 0; return p; }
    public static string Ansi(byte* p, int max) { int n = 0; while (n < max && p[n] != 0) n++; var b = new byte[n]; for (int i = 0; i < n; i++) b[i] = p[i]; string s = Encoding.UTF8.GetString(b); return (s.IndexOf('\uFFFD') >= 0 ? Encoding.Default.GetString(b) : s).Trim(); }
}

static class Id {   // VST3 인터페이스의 번호
    static Guid G(string s) { return new Guid(s); }
    public static readonly Guid Unknown = G("00000000000000C000000000000046".PadLeft(32, '0')), Base = G("22888DDB156E45AE8358B34808190625"), Factory2 = G("0007B650F24B4C0BA464EDB9F00B2ABB"), Factory3 = G("4555A2ABC1234E579B12291036878931"),
        Component = G("E831FF31F2D54301928EBBEE25697802"), Processor = G("42043F99B7DA453CA569E79D9AAEC33D"), Controller = G("DCD7BBE37742448DA874AACC979C759E"), Point = G("70A4156F6E6E4026989148BFAA60D8D1"),
        Frame = G("367FAF01AFA946938D4DA2A0ED0882A3"), Handler = G("93A0BEA30BD045DB8E890B0CC1E46AC6"), Handler2 = G("F040B4B3A36045ECABCDC045B4D5A2CC"), App = G("58E595CCDB2D49698B6AAF8C36A664E5"), Stream = G("C3BF6EA2309947529B6BF9901EE33E9B"),
        Attributes = G("1E5F0AEBCC7F4533A254401138AD5EE4"), Message = G("936F033BC6C047DBBB0882F813C1E613"), Changes = G("A47796630BB64A56B44384A8466FEB9D"), Queue = G("01263A18ED074F6F98C9D3564686F9BA"), Scale = G("65ED96908AC445258AADEF7A72EA703F");
}

// ---------- 플러그인에게 건네는 객체들 ----------
unsafe abstract class Com {
    const int NO = unchecked((int)0x80004002);
    delegate int Qi(IntPtr me, Guid* id, IntPtr* to); delegate uint Count(IntPtr me);
    static readonly Dictionary<IntPtr, Com> all = new Dictionary<IntPtr, Com>(); static readonly List<Delegate> kept = new List<Delegate>();
    static readonly Qi qi = (me, id, to) => { if (to == null) return NO; Com o = Of<Com>(me); IntPtr p = o == null ? IntPtr.Zero : *id == Id.Unknown || *id == o.iid ? me : o.Other(*id); *to = p; if (p == IntPtr.Zero) return NO; Com q = Of<Com>(p); if (q != null) Interlocked.Increment(ref q.refs); return 0; };
    static readonly Count add = me => { Com o = Of<Com>(me); return o == null ? 1 : (uint)Interlocked.Increment(ref o.refs); };
    static readonly Count drop = me => { Com o = Of<Com>(me); if (o == null) return 0; int n = Interlocked.Decrement(ref o.refs); if (n <= 0 && o.brief) { lock (all) all.Remove(me); o.Gone(); Marshal.FreeHGlobal(me); } return (uint)Math.Max(0, n); };
    public readonly IntPtr P; readonly Guid iid; int refs = 1; readonly bool brief;   // brief: 아무도 안 쓰면 지운다. 아니면 끝까지 둔다
    protected static IntPtr Table(params Delegate[] f) {
        IntPtr t = Marshal.AllocHGlobal((f.Length + 3) * 8); lock (kept) { kept.Add(qi); kept.Add(add); kept.Add(drop); kept.AddRange(f); }
        ((IntPtr*)t)[0] = Marshal.GetFunctionPointerForDelegate(qi); ((IntPtr*)t)[1] = Marshal.GetFunctionPointerForDelegate(add); ((IntPtr*)t)[2] = Marshal.GetFunctionPointerForDelegate(drop); for (int i = 0; i < f.Length; i++) ((IntPtr*)t)[i + 3] = Marshal.GetFunctionPointerForDelegate(f[i]); return t;
    }
    protected Com(Guid id, IntPtr table, bool brief) { iid = id; this.brief = brief; P = Marshal.AllocHGlobal(16); ((IntPtr*)P)[0] = table; ((IntPtr*)P)[1] = IntPtr.Zero; lock (all) all[P] = this; }
    public static T Of<T>(IntPtr p) where T : Com { Com o; lock (all) all.TryGetValue(p, out o); return o as T; }
    protected virtual IntPtr Other(Guid id) { return IntPtr.Zero; } protected virtual void Gone() { }
    public void Drop() { drop(P); }
}

unsafe class Stream_ : Com {
    delegate int RW(IntPtr me, byte* p, int n, int* did); delegate int Seek_(IntPtr me, long at, int how, long* to); delegate int Tell_(IntPtr me, long* at);
    static readonly IntPtr table = Table(
        (RW)((me, p, n, did) => { var s = Of<Stream_>(me); n = Math.Max(0, Math.Min(n, s.size - s.at)); Marshal.Copy(s.data, s.at, new IntPtr(p), n); s.at += n; if (did != null) *did = n; return 0; }),
        (RW)((me, p, n, did) => { var s = Of<Stream_>(me); if (n < 0) return 1; if (s.at + n > s.data.Length) Array.Resize(ref s.data, Math.Max(s.at + n, s.data.Length * 2 + 4096)); Marshal.Copy(new IntPtr(p), s.data, s.at, n); s.at += n; s.size = Math.Max(s.size, s.at); if (did != null) *did = n; return 0; }),
        (Seek_)((me, at, how, to) => { var s = Of<Stream_>(me); long v = how == 0 ? at : how == 1 ? s.at + at : s.size + at; s.at = (int)Math.Max(0, Math.Min(s.size, v)); if (to != null) *to = s.at; return 0; }),
        (Tell_)((me, at) => { *at = Of<Stream_>(me).at; return 0; }));
    byte[] data; int at, size;
    public Stream_(byte[] d) : base(Id.Stream, table, true) { data = d ?? new byte[0]; size = data.Length; }
    public byte[] Bytes { get { var r = new byte[size]; Array.Copy(data, r, size); return r; } } public void Back() { at = 0; }
}

unsafe class Attrs : Com {
    delegate int SetI(IntPtr me, IntPtr id, long v); delegate int GetI(IntPtr me, IntPtr id, long* v); delegate int SetF(IntPtr me, IntPtr id, double v); delegate int GetF(IntPtr me, IntPtr id, double* v); delegate int SetS(IntPtr me, IntPtr id, char* v); delegate int GetS(IntPtr me, IntPtr id, char* v, uint bytes); delegate int SetB(IntPtr me, IntPtr id, byte* v, uint n); delegate int GetB(IntPtr me, IntPtr id, IntPtr* v, uint* n);
    static object Get(IntPtr me, IntPtr id) { object v; Of<Attrs>(me).map.TryGetValue(Marshal.PtrToStringAnsi(id), out v); return v; } static int Put(IntPtr me, IntPtr id, object v) { var a = Of<Attrs>(me); string k = Marshal.PtrToStringAnsi(id); a.Free(k); a.map[k] = v; return 0; }
    static readonly IntPtr table = Table((SetI)((me, id, v) => Put(me, id, v)), (GetI)((me, id, v) => { object o = Get(me, id); if (!(o is long)) return 1; *v = (long)o; return 0; }), (SetF)((me, id, v) => Put(me, id, v)), (GetF)((me, id, v) => { object o = Get(me, id); if (!(o is double)) return 1; *v = (double)o; return 0; }),
        (SetS)((me, id, v) => Put(me, id, new string(v))), (GetS)((me, id, v, bytes) => { string s = Get(me, id) as string; if (s == null || bytes < 2) return 1; int n = Math.Min(s.Length, (int)bytes / 2 - 1); for (int i = 0; i < n; i++) v[i] = s[i]; v[n] = '\0'; return 0; }),
        (SetB)((me, id, v, n) => { IntPtr p = Marshal.AllocHGlobal((int)n + 8); for (uint i = 0; i < n; i++) ((byte*)p)[i] = v[i]; return Put(me, id, new KeyValuePair<IntPtr, uint>(p, n)); }), (GetB)((me, id, v, n) => { object o = Get(me, id); if (!(o is KeyValuePair<IntPtr, uint>)) return 1; var k = (KeyValuePair<IntPtr, uint>)o; *v = k.Key; *n = k.Value; return 0; }));
    readonly Dictionary<string, object> map = new Dictionary<string, object>();
    void Free(string k) { object o; if (map.TryGetValue(k, out o) && o is KeyValuePair<IntPtr, uint>) Marshal.FreeHGlobal(((KeyValuePair<IntPtr, uint>)o).Key); }
    protected override void Gone() { foreach (var k in map.Keys) Free(k); map.Clear(); }
    public Attrs() : base(Id.Attributes, table, true) { }
}

unsafe class Message_ : Com {
    delegate IntPtr GetP(IntPtr me); delegate void SetP(IntPtr me, IntPtr s);
    static readonly IntPtr table = Table((GetP)(me => Of<Message_>(me).name), (SetP)((me, s) => { var m = Of<Message_>(me); Marshal.FreeHGlobal(m.name); m.name = s == IntPtr.Zero ? IntPtr.Zero : Marshal.StringToHGlobalAnsi(Marshal.PtrToStringAnsi(s)); }), (GetP)(me => Of<Message_>(me).attrs.P));
    IntPtr name; readonly Attrs attrs = new Attrs(); public Message_() : base(Id.Message, table, true) { } protected override void Gone() { Marshal.FreeHGlobal(name); attrs.Drop(); }
}

unsafe class HostApp : Com {
    delegate int Name(IntPtr me, char* to); delegate int Make(IntPtr me, Guid* cid, Guid* iid, IntPtr* to);
    static readonly IntPtr table = Table((Name)((me, to) => { const string s = "Toneko"; for (int i = 0; i < s.Length; i++) to[i] = s[i]; to[s.Length] = '\0'; return 0; }),
        (Make)((me, cid, iid, to) => { *to = *cid == Id.Message ? new Message_().P : *cid == Id.Attributes ? new Attrs().P : IntPtr.Zero; return *to == IntPtr.Zero ? 1 : 0; }));
    HostApp() : base(Id.App, table, false) { } public static readonly HostApp One = new HostApp();
}

unsafe class ParamQueue : Com {
    delegate uint GetId(IntPtr me); delegate int Pts(IntPtr me); delegate int Get(IntPtr me, int i, int* at, double* v); delegate int Add(IntPtr me, int at, double v, int* i);
    static readonly IntPtr table = Table((GetId)(me => Of<ParamQueue>(me).id), (Pts)(me => Of<ParamQueue>(me).any ? 1 : 0), (Get)((me, i, at, v) => { var q = Of<ParamQueue>(me); if (i != 0 || !q.any) return 1; *at = 0; *v = q.value; return 0; }), (Add)((me, at, v, i) => { var q = Of<ParamQueue>(me); q.value = v; q.any = true; if (i != null) *i = 0; return 0; }));
    public uint id; public double value; public bool any; public ParamQueue() : base(Id.Queue, table, false) { }
}
unsafe class ParamChanges : Com {   // 조절한 값들. 한 묶음에 값마다 마지막 것 하나만
    delegate int Num(IntPtr me); delegate IntPtr At(IntPtr me, int i); delegate IntPtr Add(IntPtr me, uint* id, int* i);
    static readonly IntPtr table = Table((Num)(me => Of<ParamChanges>(me).count), (At)((me, i) => { var c = Of<ParamChanges>(me); return i >= 0 && i < c.count ? c.q[i].P : IntPtr.Zero; }), (Add)((me, id, i) => { var c = Of<ParamChanges>(me); int k = c.Slot(*id); if (i != null) *i = k; return c.q[k].P; }));
    readonly List<ParamQueue> q = new List<ParamQueue>(); public int count; public ParamChanges() : base(Id.Changes, table, false) { }
    int Slot(uint id) { for (int i = 0; i < count; i++) if (q[i].id == id) return i; if (count == q.Count) q.Add(new ParamQueue()); q[count].id = id; q[count].any = false; return count++; }
    public void Put(uint id, double v) { var p = q[Slot(id)]; p.value = v; p.any = true; } public ParamQueue this[int i] { get { return q[i]; } }
}

unsafe class Handler_ : Com {   // 플러그인 화면에서 값을 움직이면 이곳으로 알려 온다
    delegate int Edit(IntPtr me, uint id); delegate int Perform(IntPtr me, uint id, double v); delegate int Flag(IntPtr me, int v); delegate int Open(IntPtr me, IntPtr name);
    static readonly IntPtr table = Table((Edit)((me, id) => 0), (Perform)((me, id, v) => { Of<Handler_>(me).fx.Edited(id, v); return 0; }), (Edit)((me, id) => { Of<Handler_>(me).fx.dirty = true; return 0; }), (Flag)((me, v) => { Of<Handler_>(me).fx.Restart(v); return 0; }));
    static readonly IntPtr table2 = Table((Flag)((me, v) => { Of<Second>(me).fx.dirty = true; return 0; }), (Open)((me, name) => 1), (N.D0)(me => 0), (N.D0)(me => 0));
    class Second : Com { public Vst3 fx; public Second(Vst3 f) : base(Id.Handler2, table2, false) { fx = f; } }
    readonly Vst3 fx; readonly Second two; public Handler_(Vst3 f) : base(Id.Handler, table, false) { fx = f; two = new Second(f); } protected override IntPtr Other(Guid id) { return id == Id.Handler2 ? two.P : IntPtr.Zero; }
}
unsafe class Frame_ : Com {
    delegate int Size(IntPtr me, IntPtr view, int* r); static readonly IntPtr table = Table((Size)((me, view, r) => { var f = Of<Frame_>(me).fx; if (f.form == null || r == null) return 1; f.form.Fit(r[2] - r[0], r[3] - r[1]); N.F<N.DP>(view, 10)(view, new IntPtr(r)); return 0; }));
    readonly Vst3 fx; public Frame_(Vst3 f) : base(Id.Frame, table, false) { fx = f; }
}

// ---------- 플러그인 하나 ----------
unsafe abstract class Fx {
    public const int MAX = 512;       // 한 번에 처리하는 가장 큰 묶음
    public int key; public string name = "", path; public bool on; public volatile bool dirty; public int latency; public Editor form; protected double rate; public bool still;   // still: 멈춘 동안 바꾼 값이 아직 전달되지 않았다
    protected static readonly IntPtr silent = N.Zeroed(MAX * 4), waste = N.Zeroed(MAX * 4);
    public abstract void Load(string path, string uid); public abstract void Setup(double rate); public abstract void Process(float** a, float** b, int n);
    public abstract bool HasEditor { get; } public abstract bool Open(Editor f); public abstract void Shut(); public virtual void Tick() { } public virtual void Sized(int w, int h) { } public virtual bool Check(ref int w, ref int h) { return true; }
    public abstract byte[] Save(); public abstract void Restore(byte[] b); public abstract void End();
    protected static byte[] Pack(int kind, params byte[][] parts) { var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(0x4B54564B); w.Write(kind); foreach (var p in parts) { w.Write(p.Length); w.Write(p); } return m.ToArray(); }
    protected static byte[][] Unpack(byte[] b, out int kind) { var r = new BinaryReader(new MemoryStream(b)); if (r.ReadInt32() != 0x4B54564B) throw new Exception("bad state"); kind = r.ReadInt32(); var l = new List<byte[]>(); while (r.BaseStream.Position < b.Length) l.Add(r.ReadBytes(r.ReadInt32())); return l.ToArray(); }
}

static class Lib {   // 한 파일은 한 번만 올린다
    delegate byte Init(); delegate IntPtr Get(); static readonly Dictionary<string, IntPtr> libs = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase), makers = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);
    public static string Real(string path) {   // 폴더 모양의 .vst3은 안쪽에 진짜 파일이 있다
        if (!Directory.Exists(path)) return path; string d = Path.Combine(path, "Contents", "x86_64-win"), f = Path.Combine(d, Path.GetFileName(path)); if (File.Exists(f)) return f; if (Directory.Exists(d)) foreach (string g in Directory.GetFiles(d, "*.vst3")) return g; throw new Exception("No 64-bit version");
    }
    public static IntPtr Open(string path) {
        IntPtr h; string f = Real(path); if (libs.TryGetValue(f, out h)) return h; if (!File.Exists(f)) throw new Exception("File not found");
        h = W.LoadLibraryEx(f, IntPtr.Zero, 8); if (h == IntPtr.Zero) { int e = Marshal.GetLastWin32Error(); throw new Exception(e == 193 ? "32-bit plug-ins are not supported" : "Couldn't load (error " + e + ")"); } libs[f] = h; return h;
    }
    public static IntPtr Factory(string path) {
        IntPtr p; if (makers.TryGetValue(path, out p)) return p; IntPtr h = Open(path), f = W.GetProcAddress(h, "InitDll"); if (f != IntPtr.Zero && N.P<Init>(f)() == 0) throw new Exception("Couldn't start"); f = W.GetProcAddress(h, "GetPluginFactory"); if (f == IntPtr.Zero) throw new Exception("Not a VST3 plug-in"); p = N.P<Get>(f)(); if (p == IntPtr.Zero) throw new Exception("Couldn't start"); return makers[path] = p;
    }
}

unsafe class Vst3 : Fx {
    IntPtr comp, proc, ctrl, view, scale, p1, p2; bool joined, active; readonly Handler_ handler; readonly Frame_ frame; N.DP process;
    readonly IntPtr data = N.Zeroed(80), context = N.Zeroed(112); IntPtr ins, outs; int nIn, nOut, chIn, chOut; long time;
    readonly Dictionary<uint, double> edits = new Dictionary<uint, double>(), shown = new Dictionary<uint, double>(); readonly ParamChanges give = new ParamChanges(), take = new ParamChanges();
    public Vst3() { handler = new Handler_(this); frame = new Frame_(this); }
    static void Ok(int hr, string what) { if (hr != 0) throw new Exception(what); }
    static IntPtr Make(IntPtr fac, Guid cid, Guid iid) { IntPtr o = IntPtr.Zero; N.F<N.DPPP>(fac, 6)(fac, new IntPtr(&cid), new IntPtr(&iid), new IntPtr(&o)); return o; }
    public override void Load(string path, string uid) {
        IntPtr fac = Lib.Factory(path), f3 = N.Ask(fac, Id.Factory3); if (f3 != IntPtr.Zero) { N.F<N.DP>(f3, 9)(f3, HostApp.One.P); N.Drop(ref f3); }
        comp = Make(fac, new Guid(uid), Id.Component); if (comp == IntPtr.Zero) throw new Exception("Couldn't start"); Ok(N.F<N.DP>(comp, 3)(comp, HostApp.One.P), "Couldn't start");
        proc = N.Ask(comp, Id.Processor); if (proc == IntPtr.Zero) throw new Exception("Not an audio effect"); process = N.F<N.DP>(proc, 9);
        ctrl = N.Ask(comp, Id.Controller); joined = ctrl != IntPtr.Zero;
        if (!joined) { Guid cid = Guid.Empty; if (N.F<N.DP>(comp, 5)(comp, new IntPtr(&cid)) == 0) { ctrl = Make(fac, cid, Id.Controller); if (ctrl != IntPtr.Zero && N.F<N.DP>(ctrl, 3)(ctrl, HostApp.One.P) != 0) N.Drop(ref ctrl); } }
        if (ctrl != IntPtr.Zero) {
            N.F<N.DP>(ctrl, 16)(ctrl, handler.P); if (!joined) { p1 = N.Ask(comp, Id.Point); p2 = N.Ask(ctrl, Id.Point); if (p1 != IntPtr.Zero && p2 != IntPtr.Zero) { N.F<N.DP>(p1, 3)(p1, p2); N.F<N.DP>(p2, 3)(p2, p1); } }
            var s = new Stream_(null); if (N.F<N.DP>(comp, 13)(comp, s.P) == 0) { s.Back(); N.F<N.DP>(ctrl, 5)(ctrl, s.P); } s.Drop();
        }
        nIn = N.F<N.DII>(comp, 7)(comp, 0, 0); nOut = N.F<N.DII>(comp, 7)(comp, 0, 1); if (nIn < 1 || nOut < 1) throw new Exception("Not an audio effect");
        ulong* a = stackalloc ulong[nIn]; ulong* b = stackalloc ulong[nOut]; var arr = N.F<N.DIIP>(proc, 4); for (int i = 0; i < nIn; i++) { a[i] = 3; if (i > 0 && arr(proc, 0, i, new IntPtr(a + i)) != 0) a[i] = 3; } for (int i = 0; i < nOut; i++) { b[i] = 3; if (i > 0 && arr(proc, 1, i, new IntPtr(b + i)) != 0) b[i] = 3; }
        N.F<N.DPIPI>(proc, 3)(proc, new IntPtr(a), nIn, new IntPtr(b), nOut); var on = N.F<N.DIIII>(comp, 10); for (int i = 0; i < nIn; i++) on(comp, 0, 0, i, i == 0 ? 1 : 0); for (int i = 0; i < nOut; i++) on(comp, 0, 1, i, i == 0 ? 1 : 0);
    }
    IntPtr Buses(int dir, int n, IntPtr spare, out int main) {   // 첫 버스만 쓰고, 나머지(사이드체인 등)에는 무음을 이어 둔다
        IntPtr p = N.Zeroed(24 * n), info = N.Zeroed(280); main = 2; for (int i = 0; i < n; i++) { int c = N.F<N.DIIIP>(comp, 8)(comp, 0, dir, i, info) == 0 ? Math.Max(0, Math.Min(64, ((int*)info)[2])) : 2; if (i == 0) main = c; IntPtr ch = N.Zeroed(8 * Math.Max(1, c)); for (int k = 0; k < c; k++) ((IntPtr*)ch)[k] = spare; byte* b = (byte*)p + 24 * i; *(int*)b = c; *(IntPtr*)(b + 16) = ch; } Marshal.FreeHGlobal(info); return p;
    }
    public override void Setup(double r) {
        Halt(); rate = r; if (N.F<N.DI>(proc, 5)(proc, 0) != 0) throw new Exception("32-bit float audio is not supported"); byte* s = stackalloc byte[24]; ((int*)s)[0] = 0; ((int*)s)[1] = 0; ((int*)s)[2] = MAX; ((int*)s)[3] = 0; *(double*)(s + 16) = r; N.F<N.DP>(proc, 7)(proc, new IntPtr(s));
        ins = Buses(0, nIn, silent, out chIn); outs = Buses(1, nOut, waste, out chOut); if (chIn < 1 || chOut < 1 || chIn > 2 || chOut > 2) throw new Exception("Stereo is not supported"); Go();
        byte* d = (byte*)data; ((int*)d)[3] = nIn; ((int*)d)[4] = nOut; *(IntPtr*)(d + 24) = ins; *(IntPtr*)(d + 32) = outs; *(IntPtr*)(d + 40) = give.P; *(IntPtr*)(d + 48) = take.P; *(IntPtr*)(d + 72) = context;
        byte* c = (byte*)context; *(uint*)c = 1 << 1 | 1 << 9 | 1 << 10 | 1 << 13 | 1 << 17; *(double*)(c + 8) = r; *(double*)(c + 72) = 120; *(int*)(c + 80) = 4; *(int*)(c + 84) = 4;
    }
    void Go() { Ok(N.F<N.DI>(comp, 11)(comp, 1), "Couldn't start"); active = true; latency = Math.Max(0, N.F<N.D0>(proc, 6)(proc)); N.F<N.DI>(proc, 8)(proc, 1); }
    void Halt() { if (!active) return; N.F<N.DI>(proc, 8)(proc, 0); N.F<N.DI>(comp, 11)(comp, 0); active = false; }
    public override void Process(float** a, float** b, int n) {
        lock (edits) { give.count = 0; foreach (var e in edits) give.Put(e.Key, e.Value); edits.Clear(); still = false; } take.count = 0;
        IntPtr* i = *(IntPtr**)((byte*)ins + 16), o = *(IntPtr**)((byte*)outs + 16); if (chIn == 1) for (int k = 0; k < n; k++) a[0][k] = (a[0][k] + a[1][k]) / 2; i[0] = new IntPtr(a[0]); if (chIn > 1) i[1] = new IntPtr(a[1]); o[0] = new IntPtr(b[0]); if (chOut > 1) o[1] = new IntPtr(b[1]); *(ulong*)((byte*)ins + 8) = 0; *(ulong*)((byte*)outs + 8) = 0;
        ((int*)data)[2] = n; byte* c = (byte*)context; *(long*)(c + 16) = *(long*)(c + 32) = time; *(double*)(c + 40) = time / rate * 2; *(double*)(c + 48) = Math.Floor(time / rate / 2) * 4; time += n;
        if (process(proc, data) != 0) { Buffer.MemoryCopy_(a[0], b[0], n); Buffer.MemoryCopy_(a[chIn > 1 ? 1 : 0], b[1], n); } else if (chOut == 1) Buffer.MemoryCopy_(b[0], b[1], n);
        if (take.count > 0) lock (shown) for (int k = 0; k < take.count; k++) if (take[k].any) shown[take[k].id] = take[k].value;
    }
    public void Edited(uint id, double v) { lock (edits) { edits[id] = v; still = true; } dirty = true; }
    volatile int again;
    public void Restart(int flags) { again |= flags; }
    public override void Tick() {   // 창 스레드에서 30ms마다
        if (shown.Count > 0 && ctrl != IntPtr.Zero) { KeyValuePair<uint, double>[] s; lock (shown) { s = new KeyValuePair<uint, double>[shown.Count]; int i = 0; foreach (var p in shown) s[i++] = p; shown.Clear(); } var f = N.F<N.DSet>(ctrl, 15); foreach (var p in s) f(ctrl, p.Key, p.Value); }
        int a = again; if (a == 0) return; again = 0; dirty = true; if ((a & 11) != 0) Program.Locked(() => { Halt(); Go(); });   // 지연이 바뀌었다
    }
    public override bool HasEditor { get { return ctrl != IntPtr.Zero; } }
    public override bool Open(Editor f) {
        IntPtr n = Marshal.StringToHGlobalAnsi("editor"), t = Marshal.StringToHGlobalAnsi("HWND"); view = N.F<N.DView>(ctrl, 17)(ctrl, n); if (view == IntPtr.Zero || N.F<N.DP>(view, 3)(view, t) != 0) { N.Drop(ref view); return false; }
        N.F<N.DP>(view, 12)(view, frame.P); scale = N.Ask(view, Id.Scale); float k; using (var g = f.CreateGraphics()) k = g.DpiX / 96; if (scale != IntPtr.Zero) N.F<N.DF>(scale, 3)(scale, k);
        int* r = stackalloc int[4]; if (N.F<N.DP>(view, 9)(view, new IntPtr(r)) == 0) f.Fit(r[2] - r[0], r[3] - r[1]); f.Free(N.F<N.D0>(view, 13)(view) == 0); form = f;
        if (N.F<N.DPP>(view, 4)(view, f.Area, t) != 0) { form = null; N.F<N.DP>(view, 12)(view, IntPtr.Zero); N.Drop(ref scale); N.Drop(ref view); return false; } if (N.F<N.DP>(view, 9)(view, new IntPtr(r)) == 0) f.Fit(r[2] - r[0], r[3] - r[1]); return true;
    }
    public override void Shut() { form = null; if (view == IntPtr.Zero) return; N.F<N.DP>(view, 12)(view, IntPtr.Zero); N.F<N.D0>(view, 5)(view); N.Drop(ref scale); N.Drop(ref view); }
    public override void Sized(int w, int h) { if (view == IntPtr.Zero) return; int* r = stackalloc int[4]; r[0] = r[1] = 0; r[2] = w; r[3] = h; N.F<N.DP>(view, 10)(view, new IntPtr(r)); }
    public override bool Check(ref int w, ref int h) { if (view == IntPtr.Zero) return true; int* r = stackalloc int[4]; r[0] = r[1] = 0; r[2] = w; r[3] = h; if (N.F<N.DP>(view, 14)(view, new IntPtr(r)) == 0) { w = r[2] - r[0]; h = r[3] - r[1]; } return true; }
    byte[] StateOf(IntPtr o, int i) { if (o == IntPtr.Zero) return new byte[0]; var s = new Stream_(null); try { return N.F<N.DP>(o, i)(o, s.P) == 0 ? s.Bytes : new byte[0]; } finally { s.Drop(); } }
    public override byte[] Save() { return Pack(3, StateOf(comp, 13), StateOf(ctrl, 7)); }
    public override void Restore(byte[] b) {
        int kind; var p = Unpack(b, out kind); if (kind != 3 || p.Length < 2) return; if (p[0].Length > 0) { var s = new Stream_(p[0]); N.F<N.DP>(comp, 12)(comp, s.P); s.Back(); if (ctrl != IntPtr.Zero) N.F<N.DP>(ctrl, 5)(ctrl, s.P); s.Drop(); } if (p[1].Length > 0 && ctrl != IntPtr.Zero) { var s = new Stream_(p[1]); N.F<N.DP>(ctrl, 6)(ctrl, s.P); s.Drop(); }
    }
    public override void End() {
        Halt(); if (p1 != IntPtr.Zero && p2 != IntPtr.Zero) { N.F<N.DP>(p1, 4)(p1, p2); N.F<N.DP>(p2, 4)(p2, p1); } N.Drop(ref p1); N.Drop(ref p2);
        if (ctrl != IntPtr.Zero) { N.F<N.DP>(ctrl, 16)(ctrl, IntPtr.Zero); if (!joined) N.F<N.D0>(ctrl, 4)(ctrl); N.Drop(ref ctrl); } N.Drop(ref proc); if (comp != IntPtr.Zero) { N.F<N.D0>(comp, 4)(comp); N.Drop(ref comp); }
    }
    public static void Scan(string path, Action<string, string, string, bool> found) {
        IntPtr fac = Lib.Factory(path), f2 = N.Ask(fac, Id.Factory2), info = N.Zeroed(1024); byte* b = (byte*)info; string maker = N.F<N.DP>(fac, 3)(fac, info) == 0 ? N.Ansi(b, 64) : ""; int n = N.F<N.D0>(fac, 4)(fac);
        for (int i = 0; i < n; i++) {
            for (int k = 0; k < 1024; k++) b[k] = 0; bool two = f2 != IntPtr.Zero && N.F<N.DIP>(f2, 7)(f2, i, info) == 0; if (!two && N.F<N.DIP>(fac, 5)(fac, i, info) != 0) continue; if (N.Ansi(b + 20, 32) != "Audio Module Class") continue;
            string sub = two ? N.Ansi(b + 120, 128) : "", by = two ? N.Ansi(b + 248, 64) : ""; found((*(Guid*)b).ToString("N"), N.Ansi(b + 52, 64), by == "" ? maker : by, sub.IndexOf("Fx", StringComparison.Ordinal) >= 0 || sub.IndexOf("Instrument", StringComparison.Ordinal) < 0);
        }
    }
}

unsafe static class Buffer { public static void MemoryCopy_(float* a, float* b, int n) { if (a != b) for (int i = 0; i < n; i++) b[i] = a[i]; } }

unsafe class Vst2 : Fx {
    delegate IntPtr Master(IntPtr fx, int op, int i, IntPtr v, IntPtr p, float f); delegate IntPtr Main(Master m); delegate IntPtr Do(IntPtr fx, int op, int i, IntPtr v, IntPtr p, float f); delegate void Run(IntPtr fx, float** a, float** b, int n); delegate void SetPar(IntPtr fx, int i, float v); delegate float GetPar(IntPtr fx, int i);
    static readonly Master master = Called; static Vst2 making; static int shell; static readonly Dictionary<IntPtr, Vst2> all = new Dictionary<IntPtr, Vst2>(); static readonly IntPtr times = N.Zeroed(88);
    IntPtr fx; Do ask; Run run; IntPtr* ins; IntPtr* outs; int nIn, nOut; bool on_; long time; volatile bool moved;
    int I(int at) { return *(int*)((byte*)fx + at); } IntPtr Tell(int op, int i = 0, int v = 0, IntPtr p = default(IntPtr), float f = 0) { return ask(fx, op, i, new IntPtr(v), p, f); }
    static void Put(IntPtr p, string s) { if (p == IntPtr.Zero) return; for (int i = 0; i < s.Length; i++) ((byte*)p)[i] = (byte)s[i]; ((byte*)p)[s.Length] = 0; }
    static IntPtr Called(IntPtr e, int op, int i, IntPtr v, IntPtr p, float f) {
        Vst2 me; lock (all) all.TryGetValue(e, out me); if (me == null) me = making;
        switch (op) {
            case 0: case 42: case 44: if (me != null) me.dirty = true; return IntPtr.Zero; case 1: return new IntPtr(2400); case 2: return new IntPtr(shell);
            case 7: if (me == null) return IntPtr.Zero; double* t = (double*)times; t[0] = me.time; t[1] = me.rate; t[2] = Stopwatch.GetTimestamp() * 1e9 / Stopwatch.Frequency; t[3] = me.time / Math.Max(1, me.rate) * 2; t[4] = 120; t[5] = Math.Floor(t[3] / 4) * 4; ((int*)times)[16] = 4; ((int*)times)[17] = 4; ((int*)times)[21] = 1 << 1 | 1 << 8 | 1 << 9 | 1 << 10 | 1 << 11 | 1 << 13; return times;
            case 13: if (me != null) me.moved = true; return new IntPtr(1); case 15: if (me == null || me.form == null) return IntPtr.Zero; me.form.Fit(i, v.ToInt32()); return new IntPtr(1);
            case 16: return new IntPtr(me == null ? 48000 : (int)me.rate); case 17: return new IntPtr(MAX); case 23: return new IntPtr(Program.OnAudio ? 2 : 1); case 24: return new IntPtr(1);
            case 32: Put(p, "senjou"); return new IntPtr(1); case 33: Put(p, "Toneko"); return new IntPtr(1); case 34: return new IntPtr(1000); case 38: return new IntPtr(1);
            case 37: string s = Marshal.PtrToStringAnsi(p); return new IntPtr(s == "sendVstTimeInfo" || s == "sizeWindow" || s == "shellCategory" || s == "startStopProcess" || s == "supplyIdle" ? 1 : 0);
        }
        return IntPtr.Zero;
    }
    static IntPtr Create(string path, int id) {
        IntPtr h = Lib.Open(path), f = W.GetProcAddress(h, "VSTPluginMain"); if (f == IntPtr.Zero) f = W.GetProcAddress(h, "main"); if (f == IntPtr.Zero) throw new Exception("Not a VST plug-in");
        shell = id; IntPtr e = N.P<Main>(f)(master); if (e == IntPtr.Zero || *(int*)e != 0x56737450) throw new Exception("Couldn't start"); return e;
    }
    public override void Load(string path, string uid) {
        int id; int.TryParse(uid, out id); making = this; rate = 48000; try { fx = Create(path, id); lock (all) all[fx] = this; ask = N.P<Do>(*(IntPtr*)((byte*)fx + 8)); IntPtr r = *(IntPtr*)((byte*)fx + 120); if ((I(56) & 16) == 0 || r == IntPtr.Zero) throw new Exception("This plug-in is too old"); run = N.P<Run>(r); Tell(0); } finally { making = null; shell = 0; }
        nIn = I(48); nOut = I(52); if ((I(56) & 256) != 0 || nIn < 1 || nOut < 1 || nIn > 128 || nOut > 128) throw new Exception("Not an audio effect"); ins = (IntPtr*)N.Zeroed(8 * nIn); outs = (IntPtr*)N.Zeroed(8 * nOut); for (int i = 0; i < nIn; i++) ins[i] = silent; for (int i = 0; i < nOut; i++) outs[i] = waste;
    }
    public override void Setup(double r) { Halt(); rate = r; Tell(10, 0, 0, IntPtr.Zero, (float)r); Tell(11, 0, MAX); Go(); }
    void Go() { Tell(12, 0, 1); Tell(71); on_ = true; latency = Math.Max(0, I(80)); } void Halt() { if (!on_) return; Tell(72); Tell(12, 0, 0); on_ = false; }
    public override void Process(float** a, float** b, int n) {
        if (nIn == 1) for (int k = 0; k < n; k++) a[0][k] = (a[0][k] + a[1][k]) / 2; ins[0] = new IntPtr(a[0]); if (nIn > 1) ins[1] = new IntPtr(a[1]); outs[0] = new IntPtr(b[0]); if (nOut > 1) outs[1] = new IntPtr(b[1]); run(fx, (float**)ins, (float**)outs, n); time += n; if (nOut == 1) Buffer.MemoryCopy_(b[0], b[1], n);
    }
    public override bool HasEditor { get { return (I(56) & 1) != 0; } }
    public override bool Open(Editor f) {
        IntPtr r = IntPtr.Zero; Tell(13, 0, 0, new IntPtr(&r)); if (r != IntPtr.Zero) f.Fit(((short*)r)[3] - ((short*)r)[1], ((short*)r)[2] - ((short*)r)[0]); f.Free(false); form = f; Tell(14, 0, 0, f.Area); r = IntPtr.Zero; Tell(13, 0, 0, new IntPtr(&r)); if (r != IntPtr.Zero && ((short*)r)[3] > ((short*)r)[1]) f.Fit(((short*)r)[3] - ((short*)r)[1], ((short*)r)[2] - ((short*)r)[0]); return true;
    }
    public override void Shut() { if (form != null) Tell(15); form = null; }
    public override void Tick() { if (form != null) Tell(19); if (moved) { moved = false; dirty = true; Program.Locked(() => { Halt(); Go(); }); } }
    public override byte[] Save() {
        if ((I(56) & 32) != 0) { IntPtr p = IntPtr.Zero; int n = Tell(23, 0, 0, new IntPtr(&p)).ToInt32(); if (n <= 0 || p == IntPtr.Zero) return null; var b = new byte[n]; Marshal.Copy(p, b, 0, n); return Pack(2, b); }
        var f = N.P<GetPar>(*(IntPtr*)((byte*)fx + 32)); var m = new MemoryStream(); var w = new BinaryWriter(m); for (int i = 0; i < I(44); i++) w.Write(f(fx, i)); return Pack(1, m.ToArray());
    }
    public override void Restore(byte[] b) {
        int kind; var p = Unpack(b, out kind); if (p.Length < 1) return; if (kind == 2) { fixed (byte* q = p[0]) Tell(24, 0, p[0].Length, new IntPtr(q)); return; } if (kind != 1) return; var f = N.P<SetPar>(*(IntPtr*)((byte*)fx + 24)); for (int i = 0; i < I(44) && i * 4 + 4 <= p[0].Length; i++) f(fx, i, BitConverter.ToSingle(p[0], i * 4));
    }
    public override void End() { if (fx == IntPtr.Zero) return; if (ask != null) { Halt(); Tell(1); } lock (all) all.Remove(fx); fx = IntPtr.Zero; }
    public static void Scan(string path, Action<string, string, string, bool> found) {
        const uint LOOK = 1; IntPtr h = W.LoadLibraryEx(path, IntPtr.Zero, LOOK); if (h == IntPtr.Zero) throw new Exception(Marshal.GetLastWin32Error() == 193 ? "32-bit" : "Couldn't load"); bool any = W.GetProcAddress(h, "VSTPluginMain") != IntPtr.Zero || W.GetProcAddress(h, "main") != IntPtr.Zero; W.FreeLibrary(h); if (!any) return;   // 옆에 놓인 다른 DLL은 실행하지 않는다
        var v = new Vst2(); making = v; v.rate = 48000; v.fx = Create(path, 0); v.ask = N.P<Do>(*(IntPtr*)((byte*)v.fx + 8)); IntPtr t = N.Zeroed(1024); byte* b = (byte*)t; Func<int, string> say = op => { for (int i = 0; i < 1024; i++) b[i] = 0; v.Tell(op, 0, 0, t); return N.Ansi(b, 256); }; v.Tell(0); string by = say(47), file = Path.GetFileNameWithoutExtension(path);
        if (v.Tell(35).ToInt32() == 10) { while (true) { for (int i = 0; i < 1024; i++) b[i] = 0; int id = v.Tell(70, 0, 0, t).ToInt32(); if (id == 0) break; found(id.ToString(), N.Ansi(b, 256), by, true); } return; }
        string s = say(45); if (s == "") s = say(48); found("0", s == "" ? file : s, by, (v.I(56) & 256) == 0 && v.I(48) > 0);
    }
}

// ---------- 플러그인 화면을 담는 창 ----------
class Editor : Form {
    readonly Fx fx; readonly Panel area = new Panel(); bool fitting;
    public IntPtr Area { get { return area.Handle; } }
    public Editor(Fx f, Icon icon) { fx = f; Text = f.name + " – Toneko"; Icon = icon; AutoScaleMode = AutoScaleMode.None; MaximizeBox = false; FormBorderStyle = FormBorderStyle.FixedSingle; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(400, 300); area.Dock = DockStyle.Fill; Controls.Add(area); }
    public void Free(bool can) { FormBorderStyle = can ? FormBorderStyle.Sizable : FormBorderStyle.FixedSingle; }
    public void Fit(int w, int h) { if (w < 1 || h < 1 || ClientSize.Width == w && ClientSize.Height == h) return; fitting = true; ClientSize = new Size(w, h); if (!Visible) CenterToScreen(); fitting = false; }
    protected override void OnClientSizeChanged(EventArgs e) {
        base.OnClientSizeChanged(e); if (fitting || fx == null || fx.form != this || WindowState == FormWindowState.Minimized) return; int w = ClientSize.Width, h = ClientSize.Height; fx.Check(ref w, ref h); if (w != ClientSize.Width || h != ClientSize.Height) Fit(w, h); fx.Sized(w, h);
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); Program.Doing(fx, () => fx.Shut()); fx.dirty = true; Program.Say("closed", fx.key); }
}

// ---------- 찾는 동안 플러그인이 띄우는 창 ----------
static class Quiet {   // 이름만 묻는데 안내 창을 띄우는 플러그인이 있다(FL Studio 등). 보이지 않게 하고, 답을 기다리느라 멈추면 그만둔다
    delegate bool Each(IntPtr h, IntPtr p); [DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr p); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int how);
    public static void Start() { new Thread(Watch) { IsBackground = true, Priority = ThreadPriority.Highest }.Start(); }
    static void Watch() {
        uint me = (uint)Process.GetCurrentProcess().Id; int since = 0, began = Environment.TickCount; Each f = (h, p) => { uint pid; W.GetWindowThreadProcessId(h, out pid); if (pid == me && IsWindowVisible(h)) { ShowWindowAsync(h, 0); if (since == 0) since = Environment.TickCount | 1; } return true; };
        while (true) { EnumWindows(f, IntPtr.Zero); if (Environment.TickCount - began > 45000) W.Die(1); if (since != 0 && Environment.TickCount - since > 5000) { Program.Say("bad", "Opened a window"); W.Die(1); } Thread.Sleep(5); }
    }
}

// ---------- 랙 ----------
unsafe static class Program {
    static readonly object gate = new object(), outGate = new object(); static readonly Dictionary<int, Fx> all = new Dictionary<int, Fx>(); static Fx[] chain = new Fx[0], next; static double rate = 48000;
    static int* head; static float* bufIn, bufOut; static EventWaitHandle go, done; static StreamWriter to; static Control desk; static uint player; static Icon icon; static long lastRun; [ThreadStatic] public static bool OnAudio; static bool above;
    // 공유 메모리 머리의 자리 (rack.cs와 같다)
    const int KIND = 0, FRAMES = 1, RATE = 2, LATENCY = 3, VERSION = 4, WANT = 5, ACTIVE = 6, INAUDIO = 7, INMAIN = 8, HEAD = 4096;
    public static void Say(params object[] a) { lock (outGate) { try { to.Write("\u0001" + string.Join("\t", a) + "\n"); to.Flush(); } catch (IOException) { } } }
    public static void Locked(Action a) { lock (gate) { a(); Count(); head[VERSION]++; } }   // 소리 처리를 잠깐 세우고
    public static void Doing(Fx f, Action a) { int was = head == null ? 0 : head[INMAIN]; if (head != null) head[INMAIN] = f.key; a(); if (head != null) head[INMAIN] = was; }   // 죽으면 누구를 부르던 중이었는지 남는다
    static void Count() { int n = 0; foreach (var f in chain) n += f.latency; head[LATENCY] = n; head[ACTIVE] = chain.Length; }

    [STAThread] static int Main(string[] a) {
        W.SetErrorMode(0x8003); W.SetProcessDPIAware(); to = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
        AppDomain.CurrentDomain.UnhandledException += (s, e) => { Console.Error.WriteLine(e.ExceptionObject); W.Die(3); };
        if (a.Length == 2 && a[0] == "--scan") {
            Quiet.Start(); int code = 0; try { Action<string, string, string, bool> found = (id, name, by, fx) => Say("fx", id, One(name), One(by), fx ? 1 : 0); if (a[1].EndsWith(".vst3", StringComparison.OrdinalIgnoreCase)) Vst3.Scan(a[1], found); else Vst2.Scan(a[1], found); Say("end"); } catch (Exception e) { Say("bad", One(e.Message)); code = 1; } W.Die(code); return code;
        }
        if (a.Length < 2) return 2; player = uint.Parse(a[1]); Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException); try { icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        var map = MemoryMappedFile.OpenExisting(a[0]); byte* p = null; map.CreateViewAccessor().SafeMemoryMappedViewHandle.AcquirePointer(ref p); head = (int*)p; bufIn = (float*)(p + HEAD); bufOut = bufIn + 2 * Fx.MAX; go = EventWaitHandle.OpenExisting(a[0] + "-go"); done = EventWaitHandle.OpenExisting(a[0] + "-done");
        desk = new Control(); desk.CreateControl(); IntPtr h = desk.Handle; Application.AddMessageFilter(new Watch()); var t = new System.Windows.Forms.Timer { Interval = 30 }; t.Tick += (s, e) => Tick(); t.Start();
        new Thread(Read) { IsBackground = true }.Start(); var au = new Thread(Audio) { IsBackground = true, Priority = ThreadPriority.Highest }; au.SetApartmentState(ApartmentState.MTA); au.Start(); Say("ready"); Application.Run(); return 0;
    }
    static string One(string s) { return s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ').Trim(); }
    class Watch : IMessageFilter { public bool PreFilterMessage(ref System.Windows.Forms.Message m) { int k = 0; if (m.HWnd != IntPtr.Zero) { IntPtr top = W.GetAncestor(m.HWnd, 2); foreach (var f in all.Values) if (f.form != null && f.form.Handle == top) k = f.key; } head[INMAIN] = k; return W.Key(ref m); } }   // 창에 온 소식은 그 창의 플러그인이 처리한다

    static void Read() {
        var r = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)); string line;
        while ((line = r.ReadLine()) != null) { var c = line.Split('\t'); desk.BeginInvoke((Action)(() => Order(c))); }
        desk.BeginInvoke((Action)(() => { foreach (var f in all.Values) Keep(f); W.Die(0); })); Thread.Sleep(3000); W.Die(0);   // 플레이어가 끝났다
    }
    static void Order(string[] c) {
        int key = c.Length > 1 && c[0] != "chain" ? int.Parse(c[1]) : 0; Fx f; all.TryGetValue(key, out f);
        switch (c[0]) {
            case "load": Load(key, c[2], c[3], c[4], c[5], c[6]); break;   // 번호, 형식, 경로, 고유 번호, 이름, 상태 파일
            case "drop": if (f != null) { if (f.form != null) f.form.Close(); all.Remove(key); f.on = false; trash.Add(f); } break;
            case "chain": var l = new List<Fx>(); for (int i = 1; i < c.Length; i++) if (c[i] != "" && all.TryGetValue(int.Parse(c[i]), out f)) l.Add(f); lock (gate) { next = l.ToArray(); head[WANT] = 1; } Settle(); break;   // 켜진 것들을 순서대로
            case "edit": if (f != null) Edit(f); break;
            case "above": above = c[1] == "1"; break;
        }
    }
    static readonly List<Fx> trash = new List<Fx>(); static readonly Dictionary<int, string> files = new Dictionary<int, string>();
    static void Load(int key, string kind, string path, string uid, string name, string file) {
        Fx f = kind == "VST3" ? (Fx)new Vst3() : new Vst2(); f.key = key; f.name = name; f.path = path; files[key] = file;
        try { Doing(f, () => { f.Load(path, uid); try { if (File.Exists(file)) f.Restore(File.ReadAllBytes(file)); } catch (Exception e) { Console.Error.WriteLine(e); } f.Setup(rate); }); f.dirty = false; all[key] = f; Say("loaded", key, f.HasEditor ? 1 : 0); }
        catch (Exception e) { Say("failed", key, One(e.Message)); }   // 반쯤 만들어진 것은 건드리지 않고 둔다
    }
    static void Edit(Fx f) {   // Waves는 이 프로그램의 경로에 한글이 있으면 창을 열다가 오류를 던진다. 그래도 소리는 계속 낸다
        if (f.form != null) { if (f.form.WindowState == FormWindowState.Minimized) f.form.WindowState = FormWindowState.Normal; f.form.Activate(); return; }
        if (!f.HasEditor) { Say("note", f.key, "No window"); return; } var e = new Editor(f, icon); bool ok = false; string why = "No window"; try { Doing(f, () => ok = f.Open(e)); } catch (Exception x) { Console.Error.WriteLine(x); head[INMAIN] = 0; ok = false; why = "Window failed to open"; } if (!ok) { f.form = null; e.Dispose(); Say("note", f.key, why); return; } e.Show(); e.Activate(); Say("opened", f.key);
    }
    static void Keep(Fx f) { if (!f.dirty) return; f.dirty = false; try { byte[] b = null; Doing(f, () => b = f.Save()); if (b == null) return; string to = files[f.key], tmp = to + ".tmp"; File.WriteAllBytes(tmp, b); if (File.Exists(to)) File.Replace(tmp, to, null); else File.Move(tmp, to); } catch (Exception e) { Console.Error.WriteLine(e); } }
    static void Swap() { if (next != null) { chain = next; next = null; } head[WANT] = 0; Count(); }
    static void Settle() { lock (gate) if (next != null && Environment.TickCount - lastRun > 200) { Swap(); head[VERSION]++; } }   // 재생 중이 아니면 바로 바꾼다
    static int beat; static bool front;
    static void Tick() {
        beat++; Settle(); foreach (var f in new List<Fx>(all.Values)) { Doing(f, f.Tick); if (f.still && Environment.TickCount - lastRun > 200) lock (gate) Doing(f, () => Idle(f)); if (f.dirty && beat % 33 == 0) Keep(f); }
        for (int i = trash.Count - 1; i >= 0; i--) { var f = trash[i]; bool used; lock (gate) used = Array.IndexOf(chain, f) >= 0; if (!used) { trash.RemoveAt(i); Doing(f, f.End); } }
        if (beat % 5 == 0) Float();
    }
    static void Float() {   // 플레이어가 앞에 있는 동안에는 플러그인 창이 그 위에 떠 있는다
        IntPtr w = W.GetForegroundWindow(); uint pid; W.GetWindowThreadProcessId(w, out pid); bool now = pid == player || pid == (uint)Process.GetCurrentProcess().Id; if (now == front && !now) return; bool turned = now != front; front = now;
        foreach (var f in all.Values) if (f.form != null && (turned || !f.form.TopMost)) { if (now) f.form.TopMost = true; else { f.form.TopMost = false; W.SetWindowPos(f.form.Handle, w, 0, 0, 0, 0, 0x13); } }
    }
    static readonly float** x = Pair(), y = Pair(); static float** Pair() { var p = (float**)N.Zeroed(16); p[0] = (float*)N.Zeroed(Fx.MAX * 4); p[1] = (float*)N.Zeroed(Fx.MAX * 4); return p; }
    static readonly float** ix = Pair(), iy = Pair();
    static void Idle(Fx f) { for (int i = 0; i < Fx.MAX; i++) ix[0][i] = ix[1][i] = 0; f.Process(ix, iy, Fx.MAX); }   // 멈춘 동안 바꾼 값도 플러그인에 닿게 무음을 한 번 지나게 한다

    static void Audio() {
        OnAudio = true; int i = 0; W.AvSetMmThreadCharacteristics("Pro Audio", ref i); W._controlfp(0x01000000, 0x03000000);
        while (true) {
            go.WaitOne(); int kind = head[KIND];
            if (kind == 2) {   // 새 순서를 쓰거나 샘플레이트를 바꾼다
                double r = head[RATE]; if (r != rate) desk.Invoke((Action)(() => { lock (gate) { rate = r; foreach (var f in all.Values) Doing(f, () => f.Setup(r)); } }));
                lock (gate) { Swap(); lastRun = Environment.TickCount; }
            } else lock (gate) {
                int n = head[FRAMES]; for (int k = 0; k < n; k++) { x[0][k] = bufIn[2 * k]; x[1][k] = bufIn[2 * k + 1]; } float** a = x, b = y;
                foreach (var f in chain) { head[INAUDIO] = f.key; f.Process(a, b, n); float** t = a; a = b; b = t; } head[INAUDIO] = 0;
                for (int k = 0; k < n; k++) { float l = a[0][k], r = a[1][k]; bufOut[2 * k] = l > -1e4f && l < 1e4f ? l : 0; bufOut[2 * k + 1] = r > -1e4f && r < 1e4f ? r : 0; } lastRun = Environment.TickCount;
            }
            done.Set();
        }
    }
}
}
