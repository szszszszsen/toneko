// 맥에는 없는 System.Windows.Forms 가운데 ui\*.cs가 쓰는 것만. 창과 입력은 window.cs의 Mac이 맡고, 여기서는 이름과 순서를 Windows와 같게 맞춘다
#if MAC
using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Threading;

namespace System.Windows.Forms {
    [Flags] public enum Keys {
        None = 0, Back = 8, Tab = 9, Enter = 13, ShiftKey = 16, ControlKey = 17, Menu = 18, Pause = 19, CapsLock = 20, HangulMode = 21, HanjaMode = 25, Escape = 27, Space = 32, Prior = 33, Next = 34, End = 35, Home = 36, Left = 37, Up = 38, Right = 39, Down = 40, Insert = 45, Delete = 46,
        D0 = 48, D1, D2, D3, D4, D5, D6, D7, D8, D9, A = 65, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z, LWin = 91, RWin = 92, Apps = 93, NumPad0 = 96, NumPad1, NumPad2, NumPad3, NumPad4, NumPad5, NumPad6, NumPad7, NumPad8, NumPad9, Multiply = 106, Add = 107, Subtract = 109, Decimal = 110, Divide = 111,
        F1 = 112, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, F13, F14, F15, F16, F17, F18, F19, F20, F21, F22, F23, F24, Sign = 186, Oemplus = 187, OemMinus = 189, ProcessKey = 229, KeyCode = 0xffff, Shift = 0x10000, Control = 0x20000, Alt = 0x40000 }   // Sign: 기호 글쇠. 글자는 Mac.Sign이 안다
    public enum MouseButtons { None = 0, Left = 0x100000, Right = 0x200000, Middle = 0x400000 }
    [Flags] public enum DragDropEffects { None = 0, Copy = 1 }
    public enum FormWindowState { Normal, Minimized, Maximized } public enum FormStartPosition { Manual, CenterScreen = 1 } public enum DialogResult { None, OK, Cancel } public enum ImeMode { Disable = 3 } [Flags] public enum ControlStyles { UserPaint = 2, Opaque = 4, AllPaintingInWmPaint = 0x2000 }
    public struct Message { public IntPtr HWnd, WParam, LParam, Result; public int Msg; }
    public class MouseEventArgs : EventArgs { public MouseButtons Button; public int Clicks, X, Y, Delta; }
    public class KeyEventArgs : EventArgs { public Keys KeyCode; } public class KeyPressEventArgs : EventArgs { public char KeyChar; public bool Handled; }
    public class DataObject { public string[] files; public void SetFileDropList(System.Collections.Specialized.StringCollection c) { files = c.Cast<string>().ToArray(); } public bool GetDataPresent(string k) { return files != null && files.Length > 0; } public object GetData(string k) { return files; } }
    public static class DataFormats { public const string FileDrop = "FileDrop"; }
    public class DragEventArgs : EventArgs { public DataObject Data; public int X, Y; public DragDropEffects Effect; }
    public class Cursor { public string name; } public static class Cursors { static Cursor C(string n) { return new Cursor { name = n }; } public static readonly Cursor Default = C("arrowCursor"), Hand = C("pointingHandCursor"), IBeam = C("IBeamCursor"), No = C("operationNotAllowedCursor"), SizeWE = C("resizeLeftRightCursor"), SizeNS = C("resizeUpDownCursor"), Fist = C("closedHandCursor"), Copy = C("dragCopyCursor"); }
    public static class SystemInformation { public static int DoubleClickTime { get { return Mac.DoubleClick; } } }
    public static class Clipboard { public static void SetText(string s) { Mac.SetText(s); } public static string GetText() { return Mac.GetText() ?? ""; } }
    public static class Application { public static void DoEvents() { Mac.Pump(0); } }
    public class OpenFileDialog : IDisposable { public bool Multiselect; public string Filter = ""; public string[] FileNames; public DialogResult ShowDialog(Form f) { FileNames = Mac.PickFiles(false, Multiselect, Ends(Filter)); return FileNames == null ? DialogResult.Cancel : DialogResult.OK; } public void Dispose() { }
        public static string[] Ends(string filter) { return filter.Split('|').Where((v, i) => i % 2 == 1).First().Split(';').Select(v => v.Substring(2)).ToArray(); } }
    public class SaveFileDialog : IDisposable { public string FileName = "", Filter = ""; public DialogResult ShowDialog(Form f) { string s = Mac.PickSave(FileName, OpenFileDialog.Ends(Filter)); if (s == null) return DialogResult.Cancel; FileName = s; return DialogResult.OK; } public void Dispose() { } }

    // 뒤의 스레드가 화면 스레드에 맡긴 일
    public static class Later {
        static readonly Queue<Action> jobs = new Queue<Action>(); static Thread screen; public static void Start() { screen = Thread.CurrentThread; }   // 반드시 여기서 정한다. 초깃값으로 두면 NativeAOT가 처음 쓰는 스레드에서 정해 버린다
        public static void Add(Action a) { bool first; lock (jobs) { first = jobs.Count == 0; jobs.Enqueue(a); } if (first) Mac.Wakeup(); }
        public static void Run() { int n; lock (jobs) n = jobs.Count; while (n-- > 0) { Action a; lock (jobs) { if (jobs.Count == 0) return; a = jobs.Dequeue(); } a(); } lock (jobs) n = jobs.Count; if (n > 0) Mac.Wakeup(); }
        public static bool Here { get { return Thread.CurrentThread == screen; } }
    }
    public class Timer : IDisposable { public int Interval = 100; public event EventHandler Tick; IntPtr t; public void Start() { if (t == IntPtr.Zero) t = Mac.StartTimer(Interval, () => { Later.Run(); if (Tick != null) Tick(this, EventArgs.Empty); }); } public void Stop() { if (t != IntPtr.Zero) Mac.StopTimer(t); t = IntPtr.Zero; } public void Dispose() { Stop(); } }

    public class Control {
        public void BeginInvoke(Delegate d) { Later.Add((Action)d); }
        public void Invoke(Delegate d) { if (Later.Here) { ((Action)d)(); return; } using (var e = new ManualResetEvent(false)) { Exception bad = null; Later.Add(() => { try { ((Action)d)(); } catch (Exception x) { bad = x; } e.Set(); }); e.WaitOne(); if (bad != null) throw new InvalidOperationException("", bad); } }
        protected virtual void OnKeyPress(KeyPressEventArgs e) { } protected virtual bool ProcessCmdKey(ref Message m, Keys k) { return false; }
    }
    public class Form : Control {
        // ---------- 창 ----------
        Size size = new Size(800, 600); string text = ""; bool top, made; Cursor cursor = Cursors.Default; public Size MinimumSize; public FormStartPosition StartPosition; public Point Location; public ImeMode ImeMode; public bool AllowDrop; protected virtual bool ShowWithoutActivation { get { return false; } } protected void SetStyle(ControlStyles s, bool on) { }
        public IntPtr Handle { get { if (!made) { made = true; Mac.Make(this); } return (IntPtr)1; } } public bool Made { get { return made; } }
        public Size ClientSize { get { return size; } set { size = value; if (made) Mac.Resize(this); } } public Size Size { get { return size; } set { ClientSize = value; } }   // 화면 픽셀 기준. 맥이 쓰는 점이 아니다
        public string Text { get { return text; } set { text = value; if (made) Mac.Title(value); } } public bool TopMost { get { return top; } set { top = value; if (made) Mac.Float(value); } }
        public Cursor Cursor { get { return cursor; } set { if (cursor == value) return; cursor = value; if (made) Mac.Point(value); } }
        public int DeviceDpi { get { return (int)Math.Round(96 * Mac.Scale); } } public bool ContainsFocus { get { return Mac.Focused; } } public FormWindowState WindowState { get { return Mac.Minimized ? FormWindowState.Minimized : FormWindowState.Normal; } set { if (value != FormWindowState.Minimized) Mac.Restore(); } }
        public void Show() { var h = Handle; Mac.Show(!ShowWithoutActivation); } public void Hide() { Mac.Hide(); } public void Close() { if (closed) return; closed = true; if (FormClosing != null) FormClosing(this, EventArgs.Empty); } bool closed; public Point PointToClient(Point p) { return p; }
        public DragDropEffects DoDragDrop(DataObject d, DragDropEffects e) { return Mac.DragFiles(d.files) ? DragDropEffects.Copy : DragDropEffects.None; }

        // ---------- 입력. Mac이 부른다 ----------
        public event EventHandler SizeChanged, MouseLeave, Deactivate, DragLeave, FormClosing; public event Action<object, MouseEventArgs> MouseMove, MouseDown, MouseUp, MouseDoubleClick, MouseWheel; public event Action<object, KeyEventArgs> KeyUp; public event Action<object, DragEventArgs> DragEnter, DragOver, DragDrop;
        public static Keys ModifierKeys { get { return Mac.Mods; } }
        public void Sized(int w, int h) { if (w == size.Width && h == size.Height) return; size = new Size(w, h); if (SizeChanged != null) SizeChanged(this, EventArgs.Empty); }
        MouseButtons twice; static void Tell<T>(Action<object, T> f, object me, T e) { if (f != null) f(me, e); } static void Tell(EventHandler f, object me) { if (f != null) f(me, EventArgs.Empty); }
        public void Moved_(int x, int y, MouseButtons b) { Tell(MouseMove, this, new MouseEventArgs { Button = b, X = x, Y = y }); } public void Left_() { Tell(MouseLeave, this); }
        public void Down_(int x, int y, MouseButtons b, int count) { int c = count > 0 && count % 2 == 0 ? 2 : 1; twice = c == 2 ? b : MouseButtons.None; Tell(MouseDown, this, new MouseEventArgs { Button = b, X = x, Y = y, Clicks = c }); }
        public void Up_(int x, int y, MouseButtons b) { if (twice == b) Tell(MouseDoubleClick, this, new MouseEventArgs { Button = b, X = x, Y = y, Clicks = 2 }); twice = MouseButtons.None; Tell(MouseUp, this, new MouseEventArgs { Button = b, X = x, Y = y, Clicks = 1 }); }
        public void Wheel_(int x, int y, int delta) { Tell(MouseWheel, this, new MouseEventArgs { X = x, Y = y, Delta = delta }); }
        public bool Key_(Keys k, bool arrow, bool again) { var m = new Message { Msg = 0x100, LParam = (IntPtr)((arrow ? 1L << 24 : 0) | (again ? 1L << 30 : 0)) }; return ProcessCmdKey(ref m, k); } public void KeyUp_(Keys k) { Tell(KeyUp, this, new KeyEventArgs { KeyCode = k }); }
        public void Away_() { Tell(Deactivate, this); }
        public bool Drag_(int kind, string[] files, int x, int y) { var e = new DragEventArgs { Data = new DataObject { files = files }, X = x, Y = y }; if (kind == 0) Tell(DragEnter, this, e); else if (kind == 1) Tell(DragOver, this, e); else if (kind == 2) Tell(DragDrop, this, e); else Tell(DragLeave, this); return e.Effect != DragDropEffects.None; }
        // 글을 쓰는 칸과 한글 입력기. ui.cs가 채운다
        public virtual bool Writing { get { return false; } } public virtual void Typed_(string s) { } public virtual void Composing_(string s) { } public virtual void CaretBox_(out double x, out double y, out double h) { x = y = h = 0; }
        public virtual void Frame() { } public virtual void Rescaled() { } public virtual void Files_(string[] paths) { }
    }
}
#endif
