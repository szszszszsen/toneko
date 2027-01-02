// 맥에서 실제 마우스와 글쇠를 넣어 보는 시험. try-input.sh가 PROBE를 켜고 따로 만든 앱에만 들어간다. 나눠 주는 앱에는 없다
#if MAC && PROBE
using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms;

static unsafe partial class Mac {
    const string HI = "/System/Library/Frameworks/Carbon.framework/Carbon";
    [DllImport(CG)] static extern IntPtr CGEventCreateMouseEvent(IntPtr from, uint type, CGPoint at, uint button); [DllImport(CG)] static extern IntPtr CGEventCreateKeyboardEvent(IntPtr from, ushort code, byte down); [DllImport(CG)] static extern IntPtr CGEventCreateScrollWheelEvent2(IntPtr from, uint unit, uint n, int a, int b, int c);
    [DllImport(CG)] static extern void CGEventSetFlags(IntPtr e, ulong f); [DllImport(CG)] static extern void CGEventSetIntegerValueField(IntPtr e, uint field, long v); [DllImport(CG)] static extern void CGEventPost(uint tap, IntPtr e); [DllImport(CG)] static extern byte CGPreflightPostEventAccess();
    [DllImport(HI)] static extern IntPtr TISCreateInputSourceList(IntPtr what, byte all); [DllImport(HI)] static extern IntPtr TISGetInputSourceProperty(IntPtr s, IntPtr key); [DllImport(HI)] static extern int TISEnableInputSource(IntPtr s); [DllImport(HI)] static extern int TISSelectInputSource(IntPtr s); [DllImport(HI)] static extern IntPtr TISCopyCurrentKeyboardInputSource();
    [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")] static extern void Marked_(IntPtr o, IntPtr s, IntPtr text, NSRange a, NSRange b); [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")] static extern void Insert_(IntPtr o, IntPtr s, IntPtr text, NSRange a);
    public static bool MayPost { get { return CGPreflightPostEventAccess() != 0; } }
    static void Send(IntPtr e, ulong flags) { CGEventSetFlags(e, flags); CGEventPost(0, e); CFRelease(e); Thread.Sleep(35); }
    public static void Mouse(int type, CGPoint at, int button, int clicks, ulong flags) { IntPtr e = CGEventCreateMouseEvent(IntPtr.Zero, (uint)type, at, (uint)button); CGEventSetIntegerValueField(e, 1, clicks); Send(e, flags); }
    public static void KeyEvent(int code, bool down, ulong flags) { Send(CGEventCreateKeyboardEvent(IntPtr.Zero, (ushort)code, (byte)(down ? 1 : 0)), flags); }
    public static void Scroll(int lines) { Send(CGEventCreateScrollWheelEvent2(IntPtr.Zero, 1, 1, lines, 0, 0), 0); }
    // 창 안의 화면 픽셀을 전체 화면의 자리(왼쪽 위가 0)로
    public static CGPoint Global(double x, double y) { double k = Scale; var p = ObjC.P(view, "convertPoint:toView:", new CGPoint(x / k, y / k), IntPtr.Zero); var r = ObjC.R(window, "convertRectToScreen:", new CGRect(p.x, p.y, 0, 0)); var s = ObjC.R(ObjC.M(ObjC.M("NSScreen", "screens"), "objectAtIndex:", 0), "frame"); return new CGPoint(r.x, s.h - r.y); }
    static string IdOf(IntPtr s) { return ObjC.Str(TISGetInputSourceProperty(s, ObjC.Const(ObjC.Load("Carbon"), "kTISPropertyInputSourceID"))); }
    public static string Source { get { IntPtr s = TISCopyCurrentKeyboardInputSource(); return s == IntPtr.Zero ? "" : IdOf(s); } }
    public static string Select(params string[] ids) { string said = ""; var all = ObjC.Each(TISCreateInputSourceList(IntPtr.Zero, 1)).ToArray(); foreach (string id in ids) { IntPtr s = all.FirstOrDefault(v => IdOf(v) == id); if (s == IntPtr.Zero) { said += id + " missing; "; continue; } int a = TISEnableInputSource(s), b = id == ids[ids.Length - 1] ? TISSelectInputSource(s) : 0; said += id + " " + a + "/" + b + "; "; } return said + "now " + Source; }
    public static void Content(double w, double h) { ObjC.MP(window, "setContentSize:", new CGPoint(w, h)); } public static CGPoint Corner(double x, double y) { ObjC.MP(window, "setFrameOrigin:", new CGPoint(x, y)); var r = ObjC.R(view, "bounds"); return new CGPoint(r.w, r.h); }   // CGSize와 CGPoint는 모양이 같다
    public static void FakeMark(string s) { Marked_(view, ObjC.Sel("setMarkedText:selectedRange:replacementRange:"), ObjC.Str(s), new NSRange((ulong)s.Length, 0), new NSRange(long.MaxValue, 0)); }
    public static void FakeText(string s) { Insert_(view, ObjC.Sel("insertText:replacementRange:"), ObjC.Str(s), new NSRange(long.MaxValue, 0)); }
}

partial class Full {
    const ulong USHIFT = 1 << 17, UCTRL = 1 << 18, UCMD = 1 << 20; static readonly Dictionary<ulong, int> MODKEY = new Dictionary<ulong, int> { { USHIFT, 56 }, { UCTRL, 59 }, { UCMD, 55 } };
    int bad, away;
    T On<T>(Func<T> f) { T v = default(T); Invoke((Action)(() => v = f())); return v; }
    bool Till(Func<bool> ok, int ms = 2500) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { if (On(ok)) return true; Thread.Sleep(30); } return On(ok); }
    void Is(string what, bool ok) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what); if (!ok) { bad++; Console.WriteLine("       " + On(() => "focus " + ContainsFocus + ", mouse " + (int)mx + "," + (int)my + ", songs " + songs.Count + ", sel " + sel.Count + ", menus " + menus.Count + ", dialog " + (dlg != null) + ", writing " + Writing + " [" + seek.text + "|" + seek.comp + "], paused " + paused + ", at " + Cur.ToString("0.0") + ", volume " + volume + ", song " + songId)); } }
    void Press(int code, ulong mod = 0) { ulong f = 0; foreach (var m in MODKEY) if ((mod & m.Key) != 0) { f |= m.Key; Mac.KeyEvent(m.Value, true, f); } Mac.KeyEvent(code, true, f); Mac.KeyEvent(code, false, f); foreach (var m in MODKEY) if ((mod & m.Key) != 0) { f &= ~m.Key; Mac.KeyEvent(m.Value, false, f); } }
    void Type(params int[] codes) { foreach (int c in codes) Press(c); }
    CGPoint Spot(double x, double y) { return On(() => Mac.Global(ox + x * scale, oy + y * scale)); }
    void Tap(CGPoint p, int button = 0, int clicks = 1, ulong mod = 0) {
        ulong f = 0; foreach (var m in MODKEY) if ((mod & m.Key) != 0) { f |= m.Key; Mac.KeyEvent(m.Value, true, f); } Mac.Mouse(5, p, 0, 0, f); for (int i = 1; i <= clicks; i++) { Mac.Mouse(button == 0 ? 1 : 3, p, button, i, f); Mac.Mouse(button == 0 ? 2 : 4, p, button, i, f); } foreach (var m in MODKEY) if ((mod & m.Key) != 0) { f &= ~m.Key; Mac.KeyEvent(m.Value, false, f); }
    }
    void Pull(CGPoint a, CGPoint b, Action half) { Mac.Mouse(5, a, 0, 0, 0); Mac.Mouse(1, a, 0, 1, 0); for (int i = 1; i <= 16; i++) { Mac.Mouse(6, new CGPoint(a.x + (b.x - a.x) * i / 16, a.y + (b.y - a.y) * i / 16), 0, 1, 0); if (i == 12 && half != null) half(); } Thread.Sleep(150); Mac.Mouse(2, b, 0, 1, 0); }
    void Snap(string name) { try { using (var p = Process.Start("/usr/sbin/screencapture", "-x \"" + Environment.GetEnvironmentVariable("TONEKO_SHOTS") + "/" + name + ".png\"")) p.WaitForExit(8000); } catch (Exception e) { Console.WriteLine("no picture: " + e.Message); } }
    // soak.sh: 모든 테마와 창 크기를 차례로 바꾸고 처음 모습으로 돌아오기를 끝없이 되풀이한다. 돌아와 잠잠해질 때마다 CYCLE을 적는다
    void Soaking() {
        Is("songs opened and playing", Till(() => booted > 0 && songs.Count > 1 && D != null && !D.pending && !paused && Cur > 1, 60000)); var home = On(() => Mac.Corner(20, 60)); Console.WriteLine("may change " + THEMES.Count + " themes, window " + home.x + "x" + home.y);
        for (int n = 1; ; n++) {
            foreach (string t in THEMES.Keys.ToArray()) { On(() => { Theme(t); return 0; }); Thread.Sleep(3000); }
            foreach (var k in new[] { 0.7, 0.95, 0.8, 0.6, 0.9 }) { On(() => { Mac.Content(home.x * k, home.y * (1.6 - k)); return 0; }); Thread.Sleep(2000); }
            On(() => { Mac.Content(home.x, home.y); Theme("pink"); return 0; }); Thread.Sleep(11000); Console.WriteLine("CYCLE " + n + ": " + On(() => theme + " " + ClientSize.Width + "x" + ClientSize.Height + ", song " + songId + " at " + Cur.ToString("0") + ", cover " + (coverData != null) + (paused ? ", paused" : ""))); Thread.Sleep(5000);
        }
    }
    public void Probe_() { if (Environment.GetEnvironmentVariable("TONEKO_SOAK") != null) { new Thread(() => { try { Soaking(); } catch (Exception e) { Console.WriteLine("FAIL " + e); } }) { IsBackground = true }.Start(); return; } new Thread(() => { try { Probing(); } catch (Exception e) { bad++; Console.WriteLine("FAIL " + e); } Console.WriteLine(bad == 0 ? "ALL OK" : bad + " FAILED"); Press(12, UCMD); }) { IsBackground = true }.Start(); }   // 마지막의 ⌘Q로 꺼지는지는 try-input.sh가 본다

    void Probing() {
        Is("songs opened and playing", Till(() => booted > 0 && songs.Count == 3 && D != null && !D.pending && !paused && Cur > 1, 25000)); Console.WriteLine("may post events: " + Mac.MayPost + ", keyboard: " + On(() => Mac.Source)); Is("the window has the keyboard", Till(() => ContainsFocus));
        // 가운데에 뜬 다른 앱의 물음 창을 피해 목록의 오른쪽 끝을 누른다
        double x = On(() => LX + LWD - 8), top = On(() => LY), row = ROW; Func<int, CGPoint> at = i => Spot(x, top + (i + 0.5) * row); string first = On(() => songs[0].id), second = On(() => songs[1].id);
        Mac.Mouse(5, at(1), 0, 0, 0); Is("the mouse is followed", Till(() => Math.Abs(mx - x) < 3 && Math.Abs(my - (top + 1.5 * row)) < 3));
        Tap(at(0)); Is("click selects a row", Till(() => sel.Count == 1 && sel.Contains(first))); Thread.Sleep(600); Tap(at(1), 0, 1, USHIFT); Is("Shift+click extends", Till(() => sel.Count == 2)); Thread.Sleep(600); Tap(at(2), 0, 1, UCMD); Is("Cmd+click adds", Till(() => sel.Count == 3)); Press(53); Is("Esc clears", Till(() => sel.Count == 0)); Press(0, UCMD); Is("Cmd+A selects all", Till(() => sel.Count == 3)); Press(53);
        Tap(at(1), 1); Is("right click opens a menu", Till(() => menus.Count == 1)); Snap("menu"); Press(53); Is("Esc closes it", Till(() => menus.Count == 0)); Tap(at(1), 0, 1, UCTRL); Is("Ctrl+click opens a menu", Till(() => menus.Count == 1)); Press(53); Is("Esc closes it", Till(() => menus.Count == 0)); Is("and it selected only that row", On(() => sel.Count) == 1); Thread.Sleep(600);
        Tap(at(1), 0, 2); Is("double click plays the row", Till(() => songId == second && !paused && D != null && !D.pending && Cur > 0.3, 15000));
        Press(49); Is("Space pauses", Till(() => paused)); double was = On(() => Cur); Press(124); Is("Right goes forward 5 s", Till(() => Math.Abs(Cur - was - 5) < 0.6)); Press(123); Is("Left goes back", Till(() => Math.Abs(Cur - was) < 0.6)); Press(49); Is("Space plays", Till(() => !paused));
        double vol = On(() => volume); Press(24, USHIFT); Is("+ raises the volume", Till(() => volume == vol + 5)); Press(27); Is("- lowers it", Till(() => volume == vol)); Mac.Mouse(5, Spot(500, On(() => 977 + LB)), 0, 0, 0); Mac.Scroll(1); Is("wheel on the volume bar", Till(() => volume > vol)); string song = On(() => songId); Press(9); Is("V plays the next song", Till(() => songId != song && D != null && !D.pending, 15000));

        Press(3, UCMD); Is("Cmd+F opens search", Till(() => Writing)); Type(45, 34, 5, 4, 17); Is("typing filters", Till(() => seek.text == "night" && songs.Count == 1)); Press(51); Is("Backspace edits", Till(() => seek.text == "nigh")); Press(0, UCMD); Press(7, UCMD); Is("Cmd+X cuts the text", Till(() => seek.text == "")); Press(9, UCMD); Is("Cmd+V pastes it", Till(() => seek.text == "nigh")); Press(53); Press(53); Is("Esc leaves search", Till(() => !Writing)); On(() => { CloseSearch(); return 0; }); Is("all songs are back", Till(() => songs.Count == 3)); Press(3, UCTRL); Is("Ctrl+F also opens it", Till(() => Writing)); Press(53); Is("Esc leaves it", Till(() => !Writing));
        Korean();
        Press(35, UCMD); Is("Cmd+P opens preferences", Till(() => dlg != null)); Thread.Sleep(400); Snap("preferences"); Press(53); Is("Esc closes them", Till(() => dlg == null));
        first = On(() => songs[0].id); Pull(at(0), Spot(x, top + 2.9 * row), null); Is("dragging a row reorders", Till(() => songs.Count == 3 && songs[0].id != first)); Thread.Sleep(500); Press(6, UCMD); Is("Cmd+Z undoes", Till(() => songs[0].id == first));
        Floating(); Seeking(); Looks();
        // 창
        var size = On(() => ClientSize); long f0 = 0, f1 = 0; var c = On(() => Mac.Global(size.Width, size.Height)); c.x -= 1; c.y -= 1; Pull(c, new CGPoint(c.x - 120, c.y - 60), () => { f0 = On(() => (long)frames); Thread.Sleep(300); f1 = On(() => (long)frames); }); Is("the window resizes (" + size.Width + "x" + size.Height + " to " + On(() => ClientSize.Width + "x" + ClientSize.Height) + ")", Till(() => ClientSize.Width < size.Width - 60 && ClientSize.Height < size.Height - 30)); Is("it keeps drawing while resizing (" + (f1 - f0) + " pictures in 0.3 s)", f1 > f0 + 3); Snap("resized");
        Press(46, UCMD); Is("Cmd+M minimizes", Till(() => WindowState == FormWindowState.Minimized, 4000)); On(() => { Mac.Restore(); return 0; }); Is("and it comes back", Till(() => WindowState != FormWindowState.Minimized && ContainsFocus, 4000)); Is("still playing", On(() => !paused));
        Missing();
    }

    CGPoint At(double x, double y) { return On(() => Mac.Global(x * dp, y * dp)); }   // 창 안의 자리(ux, uy와 같은 눈금)
    Dlg Win(string kind) { return On(() => floats.Find(d => d.kind == kind)); }
    void Floating() {   // 떠 있는 Settings와 이펙트 랙: 함께 열기, 제목 줄로 끌기, 뒤의 목록 누르기, 자리 기억
        On(() => { sel.Clear(); return 0; }); Press(35, UCMD); Is("Cmd+P opens Settings", Till(() => Win("prefs") != null)); Press(14, UCMD); Is("Cmd+E opens the rack next to it", Till(() => floats.Count == 2 && dlg != null && dlg.kind == "rack" && !Asking)); Thread.Sleep(300); Snap("both");
        var r = Win("rack"); var p = Win("prefs"); double ax = On(() => r.x), ay = On(() => r.y); Pull(At(ax + r.w - 70, ay + 20), At(ax + r.w - 190, ay + 50), null); Is("the rack moves by its title (" + On(() => (r.x - ax) + ", " + (r.y - ay)) + ")", Till(() => Math.Abs(r.x - ax + 120) < 3 && Math.Abs(r.y - ay - 30) < 3)); ax = On(() => r.x); ay = On(() => r.y);
        double bx = On(() => p.x), by = On(() => p.y); Tap(At(bx + 60, by + 20)); Is("clicking Settings brings it to the front", Till(() => dlg == p && floats[1] == p)); Pull(At(bx + 60, by + 20), At(bx + 90, by + 60), null); Is("Settings moves too", Till(() => Math.Abs(p.x - bx - 30) < 3 && Math.Abs(p.y - by - 40) < 3));
        double[] free = On(() => { for (int i = 0; i < songs.Count; i++) for (double x = LX + LWD - 8; x > LX + LWD - 90; x -= 12) { double y = LY + (i + 0.5) * ROW, u = (ox + x * scale) / dp, v = (oy + y * scale) / dp; if (FloatAt(u, v) == null) return new[] { x, y, i }; } return null; });
        if (free == null) Console.WriteLine("SKIP the windows cover the whole list on this screen"); else { string id = On(() => songs[(int)free[2]].id); Tap(Spot(free[0], free[1])); Is("the list behind them still works", Till(() => dlg == null && floats.Count == 2 && sel.Count == 1 && sel.Contains(id))); Press(53); Is("Esc clears the selection first", Till(() => sel.Count == 0) && On(() => floats.Count) == 2); }
        Press(53); Is("Esc closes one window", Till(() => floats.Count == 1)); Press(53); Is("and then the other", Till(() => floats.Count == 0)); Press(14, UCMD); Is("the rack opens where it was", Till(() => floats.Count == 1 && Math.Abs(floats[0].x - ax) < 2 && Math.Abs(floats[0].y - ay) < 2)); Press(14, UCMD); Is("Cmd+E closes it", Till(() => floats.Count == 0));
    }
    void Seeking() {   // 재생 위치 막대: 가리키기, 누르기, 끌기
        Is("a song is open", Till(() => D != null && !D.pending && dur > 20)); Func<double, CGPoint> at = q => Spot(On(() => GL + LW * q), On(() => 1054 + LB)); Func<double, bool> near = q => Math.Abs(Cur - q * dur) < 2.5; double was = On(() => Cur);
        Mac.Mouse(5, at(0.6), 0, 0, 0); Is("pointing at the bar shows the time", Till(() => OnSeek)); Is("without moving", On(() => Math.Abs(Cur - was) < 2.5)); Snap("seek"); Tap(at(0.5)); Is("a click moves to the middle", Till(() => near(0.5))); Thread.Sleep(500);
        bool held = false; Pull(at(0.5), at(0.2), () => held = On(() => OnSeek && dragging != null)); Is("dragging the handle moves it", held && Till(() => near(0.2))); Mac.Mouse(5, Spot(500, 300), 0, 0, 0); Is("pointing elsewhere hides the time", Till(() => !OnSeek));
    }
    void Looks() {   // 새로 그린 테마가 맥에서 그려지고, 그리기가 이어지는지
        foreach (string name in new[] { "respect", "umbra", "forest", "future" }) { On(() => { Theme(name); return 0; }); Thread.Sleep(1500); long a = On(() => (long)frames); Thread.Sleep(500); long b = On(() => (long)frames); Is(name + " is drawn (" + (b - a) + " pictures in 0.5 s)", b > a + 5); Snap("theme-" + name); }
        On(() => { Theme("pink"); return 0; }); Thread.Sleep(500);
    }
    void Missing() {   // 파일이 사라졌다 돌아오면 MISSING이 저절로 붙었다 없어진다
        string id = On(() => songs.First(s => s.id != songId).id), path = On(() => lib[id].path); System.IO.File.Move(path, path + ".away"); Is("MISSING appears by itself", Till(() => absent.Contains(id), 9000)); Snap("missing"); System.IO.File.Move(path + ".away", path); Is("and goes away", Till(() => !absent.Contains(id), 9000));
    }
    void Korean() {   // 두벌식으로 '한글'. 입력기가 뜨지 않는 맥이면 건너뛴 것으로 적고, 입력기가 하는 호출을 대신 넣어 본다
        Console.WriteLine("Korean keyboard: " + On(() => Mac.Select("com.apple.inputmethod.Korean", "com.apple.inputmethod.Korean.2SetKorean"))); Thread.Sleep(2500); bool there = On(() => { Deactivate += (o, e) => away++; return Mac.Source; }).Contains("Korean");
        Press(3, UCMD); Is("Cmd+F with the Korean keyboard", Till(() => Writing));
        if (there) {
            // 처음 한 번은 입력기가 막 켜지는 때라 따로 적기만 하고, 그 뒤로 검색을 새로 열며 네 번 되풀이한다
            for (int n = 0; n < 5; n++) {
                if (n > 0) { Press(3, UCMD); Is("search opens again (" + n + ")", Till(() => Writing)); } int lost = away; Type(5); Till(() => seek.All == "ㅎ", 1500); string one = On(() => seek.text + "|" + seek.comp); Type(40); bool half = Till(() => seek.comp == "하" && seek.text == "", 1500); string two = On(() => seek.text + "|" + seek.comp);
                Type(1, 15, 46, 3); bool whole = Till(() => seek.All == "한글", 1500); Console.WriteLine("       [" + one + "] [" + two + "] [" + On(() => seek.text + "|" + seek.comp) + "] focus lost " + (away - lost) + " times"); if (n == 0) { if (!half && On(() => seek.All).All(ch => ch < 128)) { there = false; On(() => { seek.Reset("", false); return 0; }); break; } Console.WriteLine((whole ? "ok   " : "NOTE ") + "the very first word"); Snap("korean"); }
                else { Is("Korean letters are joined", half); Is("two letters", whole); Press(51); Is("Backspace takes one stroke", Till(() => seek.All == "한그")); Type(3); Is("and it goes on", Till(() => seek.All == "한글")); if (n == 2) { Press(49); Is("Space ends the word", Till(() => seek.text == "한글 " && seek.comp == "")); } }
                Press(53); if (On(() => Writing)) Press(53); Is("Esc leaves search", Till(() => !Writing)); On(() => { CloseSearch(); return 0; });
            }
            if (there) { On(() => { PlayRow(songs[0].id); return 0; }); Till(() => D != null && !D.pending && !paused && Cur > 0.3, 15000); Press(49); Is("Space works with the Korean keyboard", Till(() => paused)); Press(49); Is("and again", Till(() => !paused)); string s = On(() => songId); Press(9); Is("V works with the Korean keyboard", Till(() => songId != s && D != null && !D.pending, 15000)); }
        }
        if (!there) {
            Console.WriteLine("SKIP the real Korean keyboard is not running on this Mac; its calls are made directly"); On(() => { Mac.FakeMark("하"); return 0; }); Is("composing text is shown", Till(() => seek.comp == "하")); On(() => { Mac.FakeMark("한"); Mac.FakeText("한"); Mac.FakeMark("글"); return 0; }); Is("a finished letter stays", Till(() => seek.text == "한" && seek.comp == "글")); On(() => { Mac.FakeText("글"); return 0; }); Is("two letters", Till(() => seek.text == "한글" && seek.comp == "")); Press(53); Press(53); On(() => { CloseSearch(); return 0; });
        }
        Console.WriteLine("keyboard back: " + On(() => Mac.Select("com.apple.keylayout.ABC"))); Thread.Sleep(600); Is("search is closed", Till(() => !Writing && songs.Count == 3));
    }
}
#endif
