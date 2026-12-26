// 특수 테마. 색만이 아니라 테두리, 버튼, 글꼴까지 바꾼다. 패널과 글자의 자리는 다른 테마와 똑같이 두고, 비어 있는 틈에만 테두리를 두른다
using System; using System.Linq; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Runtime.InteropServices;
unsafe partial class Full {
    const int ARCADE = 1, RESPECT = 2, MUSE = 3, EVOLVE = 4, ENDLESS = 5, TRAVELER = 6, QUANTUM = 7; static readonly string[] SKINS = { "", "arcade", "respect", "muse", "evolve", "endless", "traveler", "quantum" };
    int K; bool dark; string theme = "pink";   // K: 특수 테마의 번호, 색만 바꾸는 테마는 0
    void Colors() {
        string t; if (!THEMES.TryGetValue(theme, out t)) t = THEMES["pink"]; var q = t.Split('|'); K = Math.Max(0, Array.IndexOf(SKINS, q[1])); dark = q[2] != ""; P.Clear(); foreach (var l in q[3].Split(' ')) { int i = l.IndexOf('='); P[l.Substring(0, i)] = l.Substring(i + 1); } inks.Clear(); Ramp();
        if (K == ENDLESS) { pinkWas = Rgba4("#ec2f66"); pinkMeter = Rgba4("#0a8a6c"); }
    }
    static double[] Rgba4(string h) { var q = Rgb(h.Substring(0, 7)); return new[] { q[0], q[1], q[2], h.Length > 7 ? Convert.ToInt32(h.Substring(7), 16) / 255.0 : 1 }; } double[] pinkWas, pinkMeter;

    // ---------- 글꼴 ----------
    // 글꼴 번호. 앞에서부터 찾고, 없는 글자는 다음 글꼴에서 찾는다. *는 프로그램에 든 글꼴, @는 이름|굵기|너비, #은 ttc 안의 차례
    static readonly string[] MORE = { "malgun", "YuGothM.ttc", "msyh.ttc", "seguisym", "simsun.ttc" }, MOREB = { "malgunbd", "YuGothB.ttc", "msyhbd.ttc", "seguisym", "simsun.ttc" };
    static readonly string[][] FONTS = {
        new[] { "*DejaVuSansMono" }, new[] { "*DejaVuSansMono-Bold" }, new[] { "@Bahnschrift|400" }, new[] { "@Bahnschrift|600" }, new[] { "@Bahnschrift|700" }, new[] { "segoeui" }, new[] { "seguisb" }, new[] { "segoeuib" }, new[] { "@Bahnschrift|700|3" },
        new[] { "*Lato-Regular", "segoeui" }, new[] { "*Lato-Bold", "segoeuib" }, new[] { "*Angle-Regular", "segoeui" }, new[] { "*Angle-Bold", "segoeuib" }, new[] { "seguibl", "ariblk" }, new[] { "trebuc" }, new[] { "trebucbd" }, new[] { "GOTHIC", "segoeui" }, new[] { "GOTHICB", "segoeuib" },
        new[] { "*DejaVuSansMono", "gulim.ttc#1" }, new[] { "*DejaVuSansMono-Bold", "gulim.ttc#1" }, new[] { "@Bahnschrift|400", "*DejaVuSansMono", "gulim.ttc#1" }, new[] { "@Bahnschrift|700", "*DejaVuSansMono-Bold", "gulim.ttc#1" },
        new[] { "@Noto Serif KR|500", "times", "batang.ttc" }, new[] { "@Noto Serif KR|700", "timesbd", "batang.ttc" }, new[] { "@Noto Serif KR|400", "times", "batang.ttc" } };
    // 글꼴마다 같은 크기에서도 글자 높이가 달라, 기본 글꼴의 높이에 맞추는 배율. 제목에만 쓰는 글꼴은 1
    static readonly double[] ZOOM = { 1, 1, 1.07, 1.07, 1.07, 1.08, 1.08, 1.08, 1, 1.07, 1.07, 1.14, 1, 1, 1.04, 1.04, 1.03, 1.03, 1, 1, 1.07, 1.07, 1.06, 1.06, 1.06 };
    static readonly HashSet<int> HEAVY_ = new HashSet<int> { 1, 3, 4, 6, 7, 8, 10, 12, 13, 15, 17, 19, 21, 23 };
    static readonly int[] TEXT = { 0, 18, 9, 22, 14, 5, 5, 5 }, TEXTB = { 1, 19, 10, 23, 15, 7, 6, 7 }, SIGN = { 0, 20, 10, 6, 3, 16, 2, 3 }, SIGNB = { 1, 21, 10, 7, 4, 17, 4, 4 };   // 내용과, 제목·이름표
    static readonly int[] BODY = { 0, 0, 9, 5, 14, 5, 5, 5 }, BODYB = { 1, 1, 10, 7, 15, 7, 7, 7 }, BARF = { 0, 20, 10, 6, 3, 6, 2, 3 }, SEEK = { 0, 0, 9, 24, 14, 5, 5, 5 }, BTNF = { 0, 20, 9, 5, 3, 5, 2, 3 };   // 메뉴와 창, 메뉴 줄, 검색 칸, 창의 단추
    int Font_(bool bold, double sp) { return (sp > 0 ? bold ? SIGNB : SIGN : bold ? TEXTB : TEXT)[K]; }
    static bool Hangul(string s) { foreach (char c in s) if (c >= 0x3131 && c <= 0xD7A3) return true; return false; }

    // ---------- 도구 ----------
    IntPtr Down_(double a, double b, params string[] c) { return Grad(true, a, b, c); } IntPtr Across(double a, double b, params string[] c) { return Grad(false, a, b, c); }
    IntPtr Metal(double a, double b) { return Grad(true, a, b, "#f4f7f8", "#b3bcc1", "#7d868b", "#4a5157", "#6d767b"); }
    Dictionary<string, IntPtr> dashes = new Dictionary<string, IntPtr>();
    IntPtr Dashed(double w) { string k = w.ToString(inv); IntPtr r; if (dashes.TryGetValue(k, out r)) return r; var s = new Style { miter = 10, dashStyle = 5 }; float* d = stackalloc float[2]; d[0] = (float)(7 / w); d[1] = (float)(5 / w); V.Ok(V.F<MkStyle>(fac, 11)(fac, ref s, d, 2, out r)); return dashes[k] = r; }
    void Dash(string c, double w, bool on, params double[] p) { Stroke(q => { for (int i = 0; i < p.Length; i += 2) q.L(p[i], p[i + 1]); }, Ink(c), w, on ? Dashed(w) : IntPtr.Zero); }
    void Gem(double x, double y, double r, string c) { Facet(c, x, y - r, x + r, y, x, y + r, x - r, y); }
    void Paint1(IntPtr geo, IntPtr br) { V.F<FGeo>(rt, 23)(rt, geo, br, IntPtr.Zero); } void Edge1(IntPtr geo, IntPtr br, double w) { V.F<DGeo>(rt, 22)(rt, geo, br, (float)w, IntPtr.Zero); }
    static double[] Poly8(double x0, double y0, double x1, double y1, double a, double b, double c, double d) {   // 네 귀를 왼쪽 위부터 시계 방향으로 비스듬히 깎은 판
        double[] p = { x0 + a, y0, x1 - b, y0, x1, y0 + b, x1, y1 - c, x1 - c, y1, x0 + d, y1, x0, y1 - d, x0, y0 + a }; var r = new List<double>(); for (int i = 0; i < 8; i++) { int q = (i + 7) % 8; if (p[2 * i] != p[2 * q] || p[2 * i + 1] != p[2 * q + 1]) { r.Add(p[2 * i]); r.Add(p[2 * i + 1]); } } return r.ToArray();
    }
    IntPtr Soft_(double[] p, double r) { int n = p.Length / 2; return Shape(w => { w.M((p[0] + p[2]) / 2, (p[1] + p[3]) / 2); for (int i = 1; i <= n; i++) w.Turn(p[2 * (i % n)], p[2 * (i % n) + 1], p[2 * ((i + 1) % n)], p[2 * ((i + 1) % n) + 1], r); }, true); }
    IntPtr PlateOf(double x0, double y0, double x1, double y1, double a, double b, double c, double d, double r = 5) { return Soft_(Poly8(x0, y0, x1, y1, a, b, c, d), r); }
    void RoundEdge(double x, double y, double w, double h, double r, IntPtr br, double lw) { var q = new RR { r = new F4(x, y, x + w, y + h), x = (float)r, y = (float)r }; V.F<DRound>(rt, 18)(rt, ref q, br, (float)lw, IntPtr.Zero); }
    IntPtr Slant(double x0, double y0, double x1, double y1, params string[] c) { return GradAt(x0, y0, x1, y1, c); }
    // 도형의 그림자. 다각형을 화면 픽셀로 칠하고 흐리게 한 그림 한 장. sigma는 화면 픽셀 기준
    void Shadow(double[] p, double sigma, string color) {
        int n = p.Length / 2; var q = new PointF[n]; double l = 1e9, t = 1e9, r = -1e9, b = -1e9; for (int i = 0; i < n; i++) { double x = p[2 * i] * now.a + now.e, y = p[2 * i + 1] * now.d + now.f; q[i] = new PointF((float)x, (float)y); l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y); }
        int m = (int)Math.Ceiling(sigma * 3) + 1, X = (int)Math.Floor(l) - m, Y = (int)Math.Floor(t) - m, w = (int)Math.Ceiling(r) + m - X, h = (int)Math.Ceiling(b) + m - Y; if (w <= 0 || h <= 0 || (long)w * h > 60000000) return; for (int i = 0; i < n; i++) { q[i].X -= X; q[i].Y -= Y; }
        var a = new float[w * h]; using (var bm = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) { using (var g = Graphics.FromImage(bm)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.FillPolygon(Brushes.Black, q); } var d = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); for (int y = 0; y < h; y++) { byte* s = (byte*)d.Scan0 + y * d.Stride; for (int x = 0; x < w; x++) a[y * w + x] = s[4 * x + 3]; } bm.UnlockBits(d); }
        Blur(a, w, h, 1, sigma); var c = Rgba4(color); var px = new int[w * h]; for (int i = 0; i < px.Length; i++) px[i] = a[i] < 0.4 ? 0 : Pack(c, c[3] * Math.Min(1, a[i] / 255)); IntPtr img; fixed (int* s = px) img = Bmp(s, w, h, w * 4); var was = now; Set(new M32(1, 0, 0, 1, 0, 0)); Image_(img, new F4(X, Y, X + w, Y + h), new F4(0, 0, w, h)); Set(was); Marshal.Release(img);
    }
    static void Blur(float[] a, int w, int h, int ch, double sigma) {   // 가우스 흐림. 상자 흐림을 세 번 겹친다
        if (sigma < 0.3) return; double ideal = Math.Sqrt(12 * sigma * sigma / 3 + 1); int lo = (int)ideal; if (lo % 2 == 0) lo--; int k = (int)Math.Round((12 * sigma * sigma - 3 * lo * lo - 12 * lo - 9) / (-4.0 * lo - 4)); var t = new float[Math.Max(w, h)];
        for (int pass = 0; pass < 3; pass++) { int r = ((pass < k ? lo : lo + 2) - 1) / 2; for (int c = 0; c < ch; c++) { for (int y = 0; y < h; y++) Box1(a, y * w * ch + c, ch, w, r, t); for (int x = 0; x < w; x++) Box1(a, x * ch + c, w * ch, h, r, t); } }
    }
    static void Box1(float[] a, int at, int step, int n, int r, float[] t) {
        for (int i = 0; i < n; i++) t[i] = a[at + i * step]; double sum = 0, inv_ = 1.0 / (2 * r + 1); for (int i = -r; i <= r; i++) sum += t[Math.Max(0, Math.Min(n - 1, i))]; for (int i = 0; i < n; i++) { a[at + i * step] = (float)(sum * inv_); sum += t[Math.Min(n - 1, i + r + 1)] - t[Math.Max(0, i - r)]; }
    }

    // ---------- 자리 ----------
    double[][] TopFrames() { return new[] { new[] { GL - 18, 12, LR + 18, 52 }, new[] { GM - 18, 12, MR + Gap, 52 }, new[] { GR - Gap, 12 + NY, GE + 18, 52 + NY } }; }   // 메뉴, 검색, NEXT
    double[][] Frames() {   // BEAT, PLAYLIST, METER, SPECTROGRAM, METADATA, DOTS와 재생 버튼 자리. 뒤의 넷은 크게 깎을 귀
        double e = Gap; return new[] { new[] { GL - 18, 60, LR + 18, 942 + LB, 0, 1, 0, 0 }, new[] { GM - 18, 60 + PT, MR + e, 440 + PT + R1, 0, 0, 0, 1 }, new[] { GR - e, 60 + MT, GE + 18, 440 + MT + RM, 0, 1, 1, 0 }, new[] { GM - 18, SY - 20, GE + 18, SY + 98 + SH, 0, 1, 1, 0 },
            new[] { QX - 18, QT - 20, QX + QW + (QX == GM ? e : 18), QT + 83.5 + 5 * QG, 0, 1, 0, 0 }, new[] { DX - (DX == GR ? e : 18), DT - 20, DE + 18, DT + DH + 101.5, 0, 1, 1, 0 }, new[] { GL - 18, 953 + LB, LR + 18, 1078 + LB, 0, 0, 0, 0 } };
    }
    IntPtr stageRt, stageBmp, lampRt, lampBmp; string stageOf = "";
    void DropStage() { Drop(ref stageBmp); Drop(ref stageRt); Drop(ref lampBmp); Drop(ref lampRt); stageOf = ""; }
    void Stage() {   // 바탕과 테두리는 한 번만 그려 둔 그림을 쓴다
        string of = theme + W + "x" + H + (K == RESPECT ? coverOf : ""); double x0 = -ox / scale, y0 = -oy / scale, w = W / scale, h = H / scale;
        if (of != stageOf) {
            DropStage(); IntPtr main = rt; V.Ok(V.F<MkCompat>(win, 12)(win, null, null, null, 0, out stageRt)); V.Ok(V.F<MkOut>(stageRt, 57)(stageRt, out stageBmp)); rt = stageRt; V.F<Do0>(rt, 48)(rt); Clear("bg"); Base();
            if (K == ARCADE) StageArcade(x0, y0, w, h); else if (K == RESPECT) StageRespect(x0, y0, w, h); else if (K == MUSE) StageMuse(x0, y0, w, h); else if (K == EVOLVE) StageEvolve(x0, y0, w, h); else if (K == ENDLESS) StageEndless(x0, y0, w, h); else if (K == TRAVELER) StageTraveler(x0, y0, w, h); else StageQuantum(x0, y0, w, h);
            V.Ok(V.F<EndD>(rt, 49)(rt, null, null)); if (K == ARCADE) LampArcade(); rt = main; stageOf = of;
        }
        Set(new M32(1, 0, 0, 1, 0, 0)); var all = new F4(0, 0, W, H); V.F<DBmp>(rt, 26)(rt, stageBmp, ref all, 1, 0, null); Base();
    }

    // ---------- 공통 자리에 끼우는 그림 ----------
    void HeadK(string no, string name, double x, double y) {
        bool gr = x == GR && GR != GM; double l = x - (gr ? Gap : 18), z = no == "06" ? LR : no == "04" ? QX + QW : GE;
        switch (K) {
            case ARCADE: {
                double i = gr ? 12 : 15, t = y - 17, w = 78 + i + name.Length * 12; l = x - i; IntPtr g = Shape(q => { q.M(l, t + 4); q.L(l + 4, t); q.L(l + w - 34, t); q.L(l + w - 24, t + 8); q.L(l + w, t + 8); q.L(l + w, t + 24); q.L(l, t + 24); }, true); Paint1(g, Down_(t, t + 24, "#2f8ec4", "#14587f", "#0c3249")); Edge1(g, Ink("#5cbce8aa"), 1); Marshal.Release(g);
                Txt(no, x, y, 14 / ZOOM[21], Ink("#9fe8ff"), true, 0, 0, 21, 1.2); Txt(name, x + 36, y, 14 / ZOOM[21], Ink("#ffffff"), true, 0.8, 0, 21, 1.2); break;
            }
            case RESPECT: Rect(l, y - 20, 4, 27, Ink("#ff9a2e")); Line(x, y + 8, no == "01" ? x + 150 : no == "06" ? LR : z, y + 8, Ink("#ffffff40"), 1.2); Txt(no, x, y, 14 / ZOOM[10], Ink("#ffc629"), false, 0, 0, 10); Txt(name, x + 36, y, 15 / ZOOM[10], Ink("#f2f3f5"), false, 0.6, 0, 10); break;
            case MUSE: {
                if (no == "01") z = x + 150; double mid = x + Wide(no, 12.5, false, 0, 12) / 2; Gem(mid, y - 4.5, 14.5, "#c8061a"); Dash("#141213", 1.2, false, mid + 14.5, y - 4.5, mid + 27, y + 8, z, y + 8); Txt(no, x, y, 12.5, Ink("#ffffff"), false, 0, 0, 12); Txt(name, x + 36, y, 15, Ink("#141213"), false, 1, 0, 12); break;
            }
            case EVOLVE: {
                Txt(no, x, y, 18, Ink("#ffcb1f"), false, 0, 0, 8); var was = now; Set(new M32(now.a * 1.3, 0, 0, now.d, now.e + (x + 36) * now.a, now.f + y * now.d));
                Outline(name, 0, 1.4, 15, -0.3, 13, "#4a0716", 4.4); Outline(name, 0, 0.6, 15, -0.3, 13, "#e0284c", 2.8); Txt(name, 0, 0, 15, Down_(-11, 1, "#ffffff", "#ffffff", "#b9bfc6"), false, -0.3, 0, 13); Set(was); break;
            }
            case ENDLESS: {
                double wide = 78 + name.Length * 12.4, r = l + wide; if (no == "01") z = r + 30; Facet("#ffffff", l + 10, y - 20, r + 10, y - 20, r - 8, y + 8, l, y + 8, l, y - 10);
                double[] p = { l, y + 7, r - 8, y + 7, r + 4, y - 11, z, y - 11, z, y - 9.4, r + 6.5, y - 9.4, r - 5.5, y + 11, l, y + 11 }; Fill(q => { for (int i = 0; i < p.Length; i += 2) q.L(p[i], p[i + 1]); }, Across(l, r, "#ff4f7d", "#c4164a"));
                for (int i = 0; r + 16 + i * 7 < z; i++) for (int j = 0; j < 2; j++) if ((i * 7 + j * 5) % 11 < 7) Dot(r + 16 + i * 7, y - 4 + j * 6, 1.5, Ink(i % 9 < 6 ? "#ff6b95" : "#2fc4a6", Math.Max(0.1, 0.7 - i / 34.0)));
                Txt(no, x, y, 14 / ZOOM[17], Ink("#0a8a72"), false, 0, 0, 17); double at = x + 36; int half = name == "PLAYLIST" || name == "METADATA" ? 4 : name == "SPECTROGRAM" ? 7 : 1;
                for (int i = 0; i < name.Length; i++) { string c = name.Substring(i, 1); int f = i > 0 && i < half ? 16 : 17; Txt(c, at, y, 15.5 / ZOOM[f], i < half ? Down_(y - 11, y + 1, "#ff4f7d", "#c4164a") : Down_(y - 11, y + 1, "#0f5a4c", "#08201b"), false, 0, 0, f); double w = Wide(c, 15.5 / ZOOM[f], false, 0, f); if (c == "O") Dot(at + w / 2, y - 5.6, 2.3, Ink("#ec2f66")); at += w + 0.7; } break;
            }
            case QUANTUM: {   // 비스듬한 제목판과 기울인 글자, 오른쪽으로 사라지는 선
                double t = y - 15, d = y + 8, wide = Wide(name, 17, false, 0.5, 8) * 1.08, r = x + 36 + wide + 14; double[] p = { l + 11, t, r + 7, t, r, d, l + 4, d }; IntPtr g = Shape(q => { for (int i = 0; i < 8; i += 2) q.L(p[i], p[i + 1]); }, true); Paint1(g, Down_(t, d, "#0f4f94", "#0a2c5a", "#071c3c")); Edge1(g, Across(l, r, "#9ff0ff", "#2fd6ff", "#1f8fff"), 1.5); Marshal.Release(g);
                if (no != "01") Rect(r + 8, d - 0.7, Math.Max(0, z - r - 8), 1.4, Across(r + 8, z, "#2fa9e8", "#2fa9e800")); var was = now; Action<string, double, double, IntPtr> lean = (s, at, k, br) => { Set(new M32(was.a * k, 0, -0.2 * was.d, was.d, was.e + at * was.a, was.f + y * was.d)); Txt(s, 0, 0, 17, br, false, 0.5, 0, 8); Set(was); };
                lean(no, x, 1, Ink("#ffe63c")); lean(name, x + 36, 1.08, Down_(-12, 1, "#ffffff", "#ffffff", "#a9ecff")); break;
            }
            default: { l += 5; double t = y - 16, r = x + 58 + name.Length * 11.5; Facet("#0f1a16", l, t, r, t, r, y - 2, r - 8, y + 6, l, y + 6); Stroke(w => { w.M(l, y + 6); w.L(r - 8, y + 6); w.L(r, y - 2); w.L(r, y - 9); }, Ink("#19d69a"), 1.6, IntPtr.Zero); Txt(no, x, y, 14 / ZOOM[3], Ink("#ffb52e"), false, 0, 0, 3); Mark(x + 26, y - 5, 3.3, 1.5); Txt(name, x + 36, y, 15 / ZOOM[2], Ink("#2be3a7"), false, 0.8, 0, 2); break; }
        }
    }
    string Lamp(string k) {
        bool gold = k == "MOMENTARY" || k == "INTEGRATED" || k == "KEY" || k == "SCALE" || k == "TRACK";
        switch (K) {
            case ARCADE: return k == "MOMENTARY" || k == "INTEGRATED" ? "#2ce89a" : k == "RMS MAX" || k == "TEMPO" ? "#ff77b8" : k == "KEY" || k == "SCALE" ? "#f5d32a" : k == "TRACK" ? "#62d8ff" : "ink";
            case RESPECT: return "ink"; case MUSE: return k == "KEY" || k == "SCALE" || k == "TEMPO" || k == "TRACK" ? "#c8061a" : "#141213";
            case EVOLVE: return gold || k == "GRID" ? "#ffcb1f" : k == "TEMPO" || k == "RMS MAX" ? "#ff6480" : "#ffffff"; case ENDLESS: return k == "TEMPO" || k == "RMS MAX" ? "#d81f55" : gold || k == "GRID" ? "#0a8a6c" : "#0d2a25";
            case QUANTUM: return k == "RMS MAX" ? "#ff6a5c" : gold || k == "TEMPO" || k == "GRID" ? "#ffe63c" : "#ffffff"; case TRAVELER: return k == "RMS MAX" ? "#ff5a6e" : gold || k == "TEMPO" || k == "GRID" ? "#ffb52e" : "#f4f7f5";
        }
        return "ink";
    }
    static readonly string[] LABEL = { "gray", "#ffa24a", "#a4a8ae", "#6d696c", "#b3b8c0", "#546b66", "#1cc48c", "#4cc4ee" }, BOXINK = { "gray", "#9ccfe4", "#d9dbde", "#141213", "#eef0f3", "#0d2a25", "#1cc48c", "#a9dcf5" }, SUBINK = { "mark", "mark", "#ffffff", "#c8061a", "#ff5f7b", "#d81f55", "#ffb52e", "#ffe63c" }, RULE = { "faint", "#2a343a", "#ffffff24", "#0000001c", "#ffffff1f", "#0d2a251f", "#19d69a30", "#2b5f9445" }, METAK = { "gray", "#ffa24a", "", "#8a0606", "#ffb92e", "#0a8a6c", "#1cc48c", "#4cc4ee" };
    static readonly string[] METAR = { "#f5c723", "#f9ab35", "#fb8f4c", "#fb7668", "#f7608a", "#ee52a6" }, LIT = { "mark", "mark", "mark", "mark", "mark", "#ec2f66", "#ffb52e", "#ffe63c" }, BEATINK = { "pink", "#ffffff", "", "pink", "#ffd21f", "#0d2a25", "#19f0d8", "#8feaff" }, HALOK = { "pink", "#bfe9ff", "#ffb52e", "#ea0616", "#ffb31f", "#0fa588", "#19d69a", "#1f9bff" };
    static readonly string[][] ARCK = { new[] { "pink", "sd", "teal" }, new[] { "#ffa24a", "#2fc8ff", "#ff62ad" }, new[] { "#ff5f8f", "#ffc629", "#f5f4f4" }, new[] { "#141213", "#c8061a", "#8f8a8d" }, new[] { "#ff2f55", "#ff8a2a", "#e9eef2" }, new[] { "#ec2f66", "#0d2a25", "#0fa588" }, new[] { "#ffb52e", "#19d69a", "#f4f7f5" }, new[] { "#2fd6ff", "#ffe63c", "#f2f8ff" } };
    static readonly int[] STATF = { 0, 20, 10, 6, 3, 17, 2, 3 }, VALF = { 0, 21, 9, 12, 4, 17, 3, 4 }; static readonly double[] STATPX = { 13, 13, 13, 13, 13, 13, 13, 13 }, STATSP = { 1.5, 1.5, 0, 1, 0.8, 0.6, 0.8, 0.6 }, VALPX = { 20, 20, 20, 20, 20, 20, 20, 20 };
    void Stat(string label, string val, double x, double y) {
        if (isStill) { if (K == RESPECT) { double w = Wide(label, 13, false, 0, 10) + 26, a = x - 7, b = y - 13.5; Facet("#ffffff26", a, b, a + w - 11, b, a + w, b + 18, a, b + 18); Txt(label, x, y, 13, Ink("#ffffff"), false, 0, 0, 10); } else Txt(label, x, y, STATPX[K], Ink(LABEL[K]), false, STATSP[K], 0, STATF[K]); }
        if (!live) return; double max = label == "TRACK" ? 96 : 0; int f = VALF[K]; string c = Lamp(label); if (K == RESPECT) { bool pink = label == "TEMPO" || label == "RMS MAX", gold = label == "MOMENTARY" || label == "INTEGRATED" || label == "TRACK" || label == "KEY" || label == "SCALE"; f = gold || pink ? 10 : 9; c = gold ? "#ffd02e" : pink ? "#ff86bd" : "#ffffff"; } Txt(val, x, y + 28, VALPX[K], Ink(c), false, 0, 0, f, K == ARCADE ? 1.1 : 1, max);
    }
    void KeyMark() {
        switch (K) { case ARCADE: Rect(64, 106, 18, 18, Ink("#f5d32a")); break; case RESPECT: Rect(64, 114, 20, 2, Ink("#ffc629")); break; case MUSE: Facet("#8a0606", 66, 104, 78, 115, 66, 126); break; case EVOLVE: Key3d(64, 106, 18, 18, 4, true); break; case ENDLESS: Target(73, 115, 10, "#ec2f66"); break; case TRAVELER: Mark(73, 115, 5.2, 2.7); break; case QUANTUM: Facet("#2fd6ff", 69, 106, 84, 106, 79, 124, 64, 124); break; default: Rect(64, 106, 18, 18, Ink("fill")); break; }
    }
    static readonly int[] KEYF = { 1, 21, 9, 11, 13, 17, 3, 4 }; static readonly double[] KEYPX = { 20, 20, 20, 20, 21, 20, 20, 20 };
    void Platter() {
        switch (K) {
            case RESPECT: break;
            case MUSE: {
                ArcLine(182, 0, 7, "#ffffff", 104, 0.55, false); double st = 2 * PI / 20; for (int i = 0; i < 20; i++) { double a = i * st + PI / 20; var p = Polar(a, 134); var q = Polar(a + 0.09, 230); if (i % 2 == 1) Fill(w => { w.Arc(CX, CY, 230, a + 0.09, a + 0.09 + st); w.Back(CX, CY, 134, a + st, a); }, Ink("#0000000a")); Line(p.x, p.y, q.x, q.y, Ink("#12a5a855"), 1.2); }
                ArcLine(230, 0, 7, "#12a5a8", 1.2, 0.6, false); break;
            }
            case EVOLVE: ArcLine(139, 0, 7, "#ff3a5c", 2, 0.7, false); break; case QUANTUM: for (int i = 0; i < 4; i++) ArcLine(133 + i * 1.5, 0, 7, "#1f8fff", 6 + i * 5, 0.11, false); break; case ENDLESS: Dot(CX, CY, 128, Ink("#ffffff")); Circle(138, Ink("#0d2a25"), 4); break;
            case TRAVELER:
                Dot(CX, CY, 128, Ink("#020504")); Circle(135, Ink("#121a17"), 13); Circle(142, Ink("#aeb7b3"), 2.4); for (int i = 0; i < 4; i++) { double a = i * PI / 2 + PI / 4; ArcLine(135.5, a - 0.2, a + 0.2, "#19d69a", 6, 1, false); }
                Stroke(w => { for (int i = 0; i < 120; i++) if (i % 30 != 0) { F2 p = Polar(i * PI / 60, 224), q = Polar(i * PI / 60, 230); w.M(p.x, p.y); w.L(q.x, q.y); } }, Ink("#1c5a45"), 1.6, IntPtr.Zero); break;
            default: for (int r = 138; r < 236; r += 7) if ((r - 124) % 28 != 0) Circle(r, grooveBrush, 1.2); break;
        }
    }
    void RingK() {   // 커버를 두른 고리
        switch (K) {
            case ARCADE: ArcLine(130, 0, 7, "#eaf8ff", 17, 0.05, false); ArcLine(130, 0, 7, "#eaf8ff", 12, 0.09, false); ArcLine(130, 0, 7, "#eaf8ff", 8, 0.16, false); ArcLine(130, 0, 7, "#eaf8ff", 4.5, 1, false); for (int i = 0; i < 4; i++) { double a = PI * (i / 2.0 + 0.25); ArcLine(244, a - 0.42, a + 0.42, "#dfe7ea", 3, 1, false); } break;
            case RESPECT: Circle(130, Ink("#ffffff"), 3); break; case MUSE: Circle(129, Ink("#ffffff"), 9); Circle(134, Ink("#141213"), 1.4); Circle(124.5, Ink("#141213"), 1.4); break; case EVOLVE: Circle(131, Ink("#0a0a0c"), 9); Circle(125.5, Ink("#e9eef2"), 2); break;
            case ENDLESS: Circle(129.5, Slant(CX - 90, CY - 90, CX + 90, CY + 90, "#ffffff", "#8b9299", "#f2f5f7", "#6b7278", "#d5dade"), 8); Circle(125.2, Ink("#14181c"), 1.4); break; case TRAVELER: Circle(127.5, Ink("#d5dbd8"), 3); break; case QUANTUM: Circle(131.5, Ink("#1f9bff"), 3.4); Circle(127.6, Ink("#050b18"), 4.4); Circle(124.6, Ink("#ffffff"), 2.4); break;
        }
    }
    static readonly double[][] NOTER = { new[] { 20, 0.13, 13, 0.26, 6, 1 }, new[] { 20, 0.13, 13, 0.26, 6, 1 }, new[] { 18, 0.18, 10.5, 1, 7.5, 1 }, new[] { 21, 0.16, 13, 1, 10, 1 }, new[] { 19, 0.22, 11.5, 1, 8.5, 1, 6, 1, 2.6, 1 }, new[] { 18, 0.14, 10.5, 1, 7.5, 1, 4.5, 1 }, new[] { 19, 0.2, 11, 1, 8, 1, 4.5, 1 }, new[] { 20, 0.2, 11.5, 1, 9, 1, 5.5, 1, 2.6, 1 } };
    static readonly string[][] NOTEC = { null, null, new[] { "#ffd9a0", "#ffffff", "#ff3f75" }, new[] { "#ea0616", "#ffffff", "#c8061a" }, new[] { "#ffb31f", "#ffffff", "#6d6a6c", "#ffffff", "#2a2527" }, new[] { "#0fa588", "#0d2a25", "#ffffff", "#ec2f66" }, new[] { "#19f0d8", "#f4f7f5", "#0d1512", "#19f0d8" }, new[] { "#1f9bff", "#ffffff", "#0a1526", "#2fd6ff", "#ffffff" } };
    void Note_(double x, double y) { var r = NOTER[K]; for (int i = 0; i < r.Length / 2; i++) { string c = NOTEC[K] != null ? NOTEC[K][i] : i == 2 && dark ? "#ffffff" : HALOK[K]; if (K == MUSE) { double q = r[2 * i]; Fill(w => { w.L(x, y - q); w.L(x + q, y); w.L(x, y + q); w.L(x - q, y); }, Ink(c, r[2 * i + 1] * lines)); } else Dot(x, y, r[2 * i], Ink(c, r[2 * i + 1] * lines)); } }
    void RowK(double x, double y, double w, double h) {
        switch (K) {
            case ARCADE: Rect(x, y, w, h, Across(x, x + w, "#94702c", "#6c4f1a", "#33240a")); Frame(x + 0.5, y + 0.5, w - 1, h - 1, Ink("#e3b44e99"), 1); break;
            case RESPECT: Fill(q => { q.L(x, y); q.L(x + w, y); q.L(x + w - 8, y + h); q.L(x, y + h); }, Across(x, x + w, "#ffc71f", "#ffab22", "#ff7f2c")); break;
            case MUSE: Facet("#111011", x, y, x + w, y, x + w, y + h, x, y + h); Rect(x, y, 3, h, Ink("#ea0616")); Facet("#ea0616", x + w, y + h - 9, x + w, y + h, x + w - 9, y + h); break;
            case EVOLVE: Rect(x, y, w, h, Across(x, x + w, "#a3112c", "#5c0c1c", "#1f0d14")); Rect(x, y, w, 1.2, Ink("#ff5f7b")); Rect(x, y + h - 1.2, w, 1.2, Ink("#ff5f7b")); Rect(x, y, 3, h, Ink("#ffcb1f")); break;
            case ENDLESS: { double r = h / 2; Fill(q => { q.L(x, y); q.L(x + w - r, y); q.Arc(x + w - r, y + r, r, -PI / 2, PI / 2); q.L(x, y + h); }, Across(x, x + w, "#ec2f66", "#ff6b95")); break; }
            case QUANTUM: Rect(x, y, w, h, Across(x, x + w, "#0d6fc4", "#0a3f7c", "#07213f")); Frame(x + 0.6, y + 0.6, w - 1.2, h - 1.2, Ink("#4fdcff"), 1.2); Rect(x, y, 4, h, Ink("#ffffff")); break;
            case TRAVELER: Rect(x, y, w, h, Across(x, x + w, "#04140e", "#0a4a36")); Rect(x, y, w, 1.2, Ink("#19d69a")); Rect(x, y + h - 1.2, w, 1.2, Ink("#19d69a")); Rect(x + w - 4, y, 4, h, Ink("#2bf0c0")); break;
            default: Rect(x, y, w, h, Ink("fill")); break;
        }
    }
    void Box(double x, double y, double w, double h, string title) {
        switch (K) {
            case ARCADE: RoundEdge(x, y, w, h, 4, Metal(y, y + h), 2.6); break; case RESPECT: Rect(x, y, w, h, Ink("#00000070")); Rect(x, y, w, 1.6, Ink("#ffffff59")); break;
            case MUSE: Rect(x, y, w, h, Ink("#ffffffb0")); Dash("#141213", 1.2, false, x + w, y, x, y, x, y + h - 14, x + 14, y + h, x + w, y + h); Dash("#14121366", 1.2, true, x + w, y, x + w, y + h); break;
            case EVOLVE: Rect(x, y, w, h, Ink("#00000085")); Frame(x, y, w, h, Ink("#4a505a"), 1); Stroke(q => { for (int i = 0; i < 4; i++) { double a = i == 1 || i == 2 ? x + w : x, b = i > 1 ? y + h : y, p = a == x ? 9 : -9, r = b == y ? 9 : -9; q.M(a + p, b); q.L(a, b); q.L(a, b + r); } }, Ink("#ffffff"), 1.8, IntPtr.Zero); break;
            case ENDLESS: { double r = Math.Min(9, w / 4); Round_(x, y, w, h, r, Ink("#ffffff")); RoundEdge(x, y, w, h, r, Ink("#8fb3a9"), 1.4); break; }
            case QUANTUM: Rect(x, y, w, h, Ink("#030814")); Frame(x, y, w, h, Ink("#1c4672"), 1); Rect(x, y - 0.8, w, 1.6, Across(x, x + w, "#2fd6ff", "#1f8fff40")); Rect(x, y + h - 0.8, w, 1.6, Across(x, x + w, "#1f8fff40", "#2fd6ff")); break;
            case TRAVELER: { Rect(x, y, w, h, Ink("#020504")); Frame(x, y, w, h, Ink("#1f5a46"), 1.2); double n = Math.Min(8, w / 3); Facet("#19d69a", x + w - n, y, x + w, y, x + w, y + n); Facet("#19d69a", x, y + h - n, x + n, y + h, x, y + h); break; }
            default: Frame(x, y, w, h, Ink("line"), 1.5); break;
        }
        if (title != null) Txt(title, x + 14, y + 23, 13, Ink(BOXINK[K]), false, 1.5, 0, -1, 1, K > 0 ? title.Length * 9.327 : 0);   // 옆 글자에 닿지 않게 기본 테마의 폭까지만
    }
    static readonly double[][] GAUGE = new[] { "#fff3c4", "#ffe04a", "#ffc629", "#ffa23a", "#ff7f5a", "#ff5a7a" }.Select(Rgb).ToArray(); static readonly double[] MVU1 = { 20, 18, 19 }, MVU2 = { 186, 182, 184 }, EVU1 = { 10, 80, 66 }, EVU2 = { 96, 212, 184 };
    IntPtr VuInk(int i, double d) {
        double v = i / 35.0; switch (K) {
            case RESPECT: { double u = v * 5; int k = Math.Min(4, (int)Math.Floor(u)); return Rgba(Mix(GAUGE[k], GAUGE[k + 1], u - k), 1); } case MUSE: return v < 0.18 ? Ink("#ea0616") : Rgba(Mix(MVU1, MVU2, (v - 0.18) / 0.82), 1); case EVOLVE: return Ink(v < 0.18 ? "#ff2f55" : v < 0.36 ? "#ff8a2a" : "#ffd21f");
            case ENDLESS: return v < 0.18 ? Ink("#ec2f66") : Rgba(Mix(EVU1, EVU2, (v - 0.18) / 0.82), 1); case QUANTUM: return Ink(v < 0.18 ? "#ffe63c" : v < 0.36 ? "#b8f3ff" : "#27c9f5"); case TRAVELER: return Ink(v < 0.18 ? "#ff5a6e" : v < 0.36 ? "#ffb52e" : "#19d69a");
        }
        return Ink(d > -6 ? "ink" : d > -18 ? "pink" : d > -30 ? "sd" : "low");
    }
    IntPtr Bar() { switch (K) { case 0: return Ink("ink"); case ARCADE: return Ink("pink"); case RESPECT: return Across(GL, LR, "#ffc91f", "#ff7a2a"); case MUSE: return Ink("#c8061a"); case EVOLVE: return Across(GL, LR, "#b3122f", "#ff3a5c"); case ENDLESS: return Across(GL, LR, "#ec2f66", "#0fa588"); case QUANTUM: return Across(GL, LR, "#1270d0", "#6fe9ff"); } return Across(GL, LR, "#0b7a55", "#19f0d8"); }
    void Fader(double x, double y) {
        switch (K) { case RESPECT: Rect(x - 2.5, y - 8, 5, 16, Ink("#ffffff")); break; case MUSE: Gem(x, y, 8, "#141213"); break; case EVOLVE: Key3d(x - 5, y - 9, 10, 18, 3, true); break; case ENDLESS: Dot(x, y, 8.5, Ink("#ffffff")); Target(x, y, 7, "#ec2f66"); break; case QUANTUM: Facet("#ffffff", x - 2.5, y - 9, x + 7.5, y - 9, x + 2.5, y + 9, x - 7.5, y + 9); Facet("#1f8fff", x + 1, y - 6, x + 3, y - 6, x - 1, y + 6, x - 3, y + 6); break; case TRAVELER: Key(x - 5, y - 9, 10, 18, false); Rect(x - 1, y - 6, 2, 12, Ink("#0c8a63")); break; default: Dot(x, y, 5, Ink("ink")); break; }
    }
    static readonly HashSet<string> CTRL = new HashSet<string> { "fineEarlier", "fineLater", "beatEarlier", "beatLater", "tempoHalf", "tempoDouble", "beatReset" };   // BEAT CORRECTION의 작은 버튼
    string Keycap(string id, double half, bool main, bool picked, bool over, bool off, bool p) {   // 버튼 바탕을 그리고 아이콘 색을 돌려준다
        bool top = id.StartsWith("order"), fix = CTRL.Contains(id), hot = over || p; half = Math.Min(half, 19);
        switch (K) {
            case ARCADE: {
                double w = top ? 17 : half, h = top ? 14 : 18; IntPtr g = PlateOf(-w, -h, w, h, 5, 5, 5, 5, 3); Paint1(g, picked ? Ink("#16e391") : Metal(-h, h)); Edge1(g, Ink("#00000088"), 1); Marshal.Release(g); g = PlateOf(-w + 2.5, -h + 2.5, w - 2.5, h - 2.5, 4, 4, 4, 4, 2);
                Paint1(g, main ? Down_(-16, 16, "#0d3042", "#1b86b2", "#9af0ff") : hot ? Down_(-16, 16, "#1b3a48", "#0e2530") : Down_(-16, 16, "#2a3035", "#0b0e10")); Marshal.Release(g); return main ? "#ffffff" : picked ? "#3df0a6" : null;
            }
            case RESPECT: {
                bool small = !main && !top; double w = top ? 17 : small ? Math.Min(half, 16) : 18, h = top || small ? 13 : 16; if (small && !hot) return off ? null : id == "beatReset" ? "#ffc629" : "#e2e4e7"; Round_(-w, -h, w * 2, h * 2, 3, Ink(main || picked ? "#ffc629" : hot ? "#ffffff55" : "#ffffff24")); return main || picked ? "#1a1000" : "#ffffff";
            }
            case MUSE: { double r = main ? 20 : top ? 18 : Math.Min(half + 4, 18); if (main || picked || hot && !off) Gem(0, 0, r, main ? hot ? "#ea0616" : "#c8061a" : picked ? "#111011" : "#dcd8da"); return main || picked ? "#ffffff" : null; }
            case EVOLVE: { double w = top ? 17 : fix ? Math.Min(half, 15) : 18, h = top ? 14 : fix ? 13 : 17; if (!fix || hot) Key3d(-w, -h, w * 2, h * 2, 5, main || picked || hot && !off); return main || picked || hot ? "#ffffff" : off ? null : id == "beatReset" ? "#ffcb1f" : "#e8ebef"; }
            case ENDLESS: { double r = main ? 19 : top ? 17 : fix ? Math.Min(half, 15) : 18; bool lit = main || picked; if (lit || !fix || hot && !off) { Dot(0, 0, r, main ? Down_(-r, r, "#ff6b95", "#ec2f66", "#b8124a") : picked ? Down_(-r, r, "#1d2725", "#08100e", "#0b4238") : Ink(hot ? "#c9f0e6" : "#ffffff")); Ellipse(0, 0, r - (lit ? 3 : 0.7), Ink(lit ? "#ffffff" : "#1b5a4e"), 1.3); } return lit ? "#ffffff" : null; }
            case QUANTUM: {   // 비스듬한 건반
                double w = top ? 18 : fix ? Math.Min(half, 16) : 19, h = top ? 13 : fix ? 13 : 16, s = 4; bool lit = main || picked; hot = hot && !off; if (fix && !hot) return off ? null : id == "beatReset" ? "#ffe63c" : "#dff4ff";
                IntPtr g = Shape(q => { q.L(-w + s, -h); q.L(w, -h); q.L(w - s, h); q.L(-w, h); }, true); Paint1(g, lit ? Down_(-h, h, "#b8f6ff", "#2fd6ff", "#1276d6") : hot ? Down_(-h, h, "#1c6fb8", "#0c3a6e") : Down_(-h, h, "#14305a", "#0a1a36")); Edge1(g, Ink(lit ? "#ffffff" : hot ? "#8feaff" : "#2c7fbd"), 1.3); Marshal.Release(g); return lit ? "#04122a" : "#ffffff";
            }
            default: { double w = top ? 17 : fix ? Math.Min(half, 15) : 18, h = top ? 14 : fix ? 13 : 17; hot = hot && !off; if (!fix || hot) Key(-w, -h, w * 2, h * 2, main || picked || hot); return fix && !hot ? null : off ? "#7d8783" : "#07120e"; }
        }
    }
    void Key3d(double x, double y, double w, double h, double r, bool on) { Round_(x, y, w, h, r, on ? Down_(y, y + h, "#ff7d86", "#f0263f", "#a80d24") : Down_(y, y + h, "#3b4048", "#23272d", "#15181c")); RoundEdge(x, y, w, h, r, Ink(on ? "#ffd9dd" : "#666d78"), 1.2); }
    void Key(double x, double y, double w, double h, bool on) { Round_(x, y, w, h, 4, on ? Down_(y, y + h, "#5ff5cd", "#19d69a", "#0c8a63") : Down_(y, y + h, "#f6f8f7", "#cfd5d2", "#a3aca8")); RoundEdge(x, y, w, h, 4, Ink(on ? "#c9ffee" : "#ffffff"), 1); }
    void Target(double x, double y, double r, string c) { Dot(x, y, r, Ink(c)); Dot(x, y, r * 0.72, Ink("#ffffff")); Dot(x, y, r * 0.44, Ink(c)); }
    void Mark(double x, double y, double r, double d) { Dot(x, y - r, d, Ink("#19d69a")); Dot(x + r, y, d, Ink("#19d69a")); Dot(x, y + r, d, Ink("#19d69a")); Dot(x - r, y, d, Ink("#19d69a")); }

    // ---------- 박자에 맞춘 빛 ----------
    void BeatLight(double b, double f, double power) {   // b: 몇 번째 박, f: 터진 뒤 지난 박, power: 세기
        if (K == ARCADE && lampBmp != IntPtr.Zero) { Set(new M32(1, 0, 0, 1, 0, 0)); var z = new F4(0, 0, W, LampH); V.F<DBmp>(rt, 26)(rt, lampBmp, ref z, (float)(power * Math.Exp(-3 * f)), 0, null); Base(); }
        if (K == MUSE) { double x = LR + 18, y = 60; Fill(w => { w.L(x - 52, y + 34); w.L(x, y + 34); w.L(x, y + 86); }, Ink("#ff4a55", 0.9 * power * Math.Exp(-4 * f))); }
        if (K == RESPECT) {   // 박자마다 판정선의 네 자리 중 하나가 짧게 빛난다
            double lane = (LW + 36) / 4, x = GL - 18 + lane * (b % 4 + 0.5), y = JUDGE + LB + 1.5; if (glowBrush == IntPtr.Zero) glowBrush = Radial(0, 0, 62, new[] { 0, 0.4, 1 }, "#ffffff", "#ffe3a0cc", "#ff6a5a00"); V.F<SetF>(glowBrush, 4)(glowBrush, (float)(power * Math.Exp(-4 * f)));
            Set(new M32(scale, 0, 0, scale * 0.13, ox + x * scale, oy + y * scale)); IntPtr dc = Context(rt); if (dc != IntPtr.Zero) V.F<SetI>(dc, 78)(dc, 2); Dot(0, 0, 62, glowBrush); if (dc != IntPtr.Zero) V.F<SetI>(dc, 78)(dc, 0); Base();
        }
    }
    const double JUDGE = 949.5; IntPtr glowBrush, context; delegate int Query(IntPtr o, ref Guid id, out IntPtr r);
    IntPtr Context(IntPtr t) { if (context == IntPtr.Zero && t == win) { var id = new Guid("e8f7fe7a-191c-466d-ad95-975678bda998"); IntPtr r; if (V.F<Query>(win, 0)(win, ref id, out r) >= 0) context = r; } return t == win ? context : IntPtr.Zero; }   // 더하기로 겹치는 것은 확장 기능에만 있다
    double LampH { get { return Math.Max(1, Math.Ceiling(oy + 60 * scale)); } }

    // ---------- Reboot: 은색 금속 테두리와 파란 제목판 ----------
    void Streaks() {   // 천장의 조명. 창 위쪽에만 걸친다
        double x0 = -ox / scale, w = W / scale, mid = x0 + w / 2; for (int i = 0; i < 34; i++) { double v = Math.Sin(i * 127.1 + 11.7) * 43758.5453, u = v - Math.Floor(v), a = PI * (0.27 + 0.46 * u), z = a + 0.02 + 0.03 * ((u * 7) % 1); int k = i; Stroke(q => q.Oval(mid, -w * 0.21 + (k % 8) * 11, w * 0.78, w * 0.21, a, z), Ink(i % 3 != 0 ? "#1ca6ff" : "#a5ebff"), 4, round); }
    }
    void FrameArcade(double x0, double y0, double x1, double y1, double a, double b, double c, double d, double w) {
        Shadow(Poly8(x0, y0, x1, y1, a, b, c, d), 8 * scale, "#000000"); IntPtr g = PlateOf(x0, y0, x1, y1, a, b, c, d); Paint1(g, Ink("bg")); Edge1(g, Ink("#1c2024"), w + 4); Edge1(g, Metal(y0, y1), w); Edge1(g, Ink("#ffffff90"), 0.9); Marshal.Release(g);
    }
    void StageArcade(double x0, double y0, double w, double h) {
        Rect(x0, y0, w, h, Down_(y0, y0 + h, "#0b0e10", "#171c20", "#060809")); for (int i = 0; i < 9; i++) { int k = i; Action<Way> d = q => q.Oval(x0 + w / 2, -w * 0.21 + k * 11, w * 0.78, w * 0.21, 0, PI); Stroke(d, Ink(i % 2 == 1 ? "#2a3035" : "#090b0d"), 13, IntPtr.Zero); Stroke(d, Ink("#69747a55"), 1, IntPtr.Zero); }
        alpha = 0.5; Streaks(); alpha = 1; foreach (var f in TopFrames()) FrameArcade(f[0], f[1], f[2], f[3], 0, 12, 0, 0, 3); var all = Frames(); for (int i = 0; i < 6; i++) { var f = all[i]; FrameArcade(f[0], f[1], f[2], f[3], f[4] > 0 ? 22 : 6, f[5] > 0 ? 22 : 6, f[6] > 0 ? 22 : 6, f[7] > 0 ? 22 : 6, 6); }
        double a = all[6][0], y = all[6][1], b = all[6][2], z = all[6][3]; IntPtr g = PlateOf(a, y, b, z, 6, 8, 6, 6); Paint1(g, Down_(y, z, "#d5dcdf", "#98a2a7", "#6b747a", "#50585e")); Line(a + 1.5, y, b - 2, y, Ink("#ffffff16"), 0.7); for (double i = y + 2.6; i < z; i += 2.6) { double s = Math.Max(0, Math.Max(6 - (i - y), 6 - (z - i))), e = Math.Max(0, Math.Max(8 - (i - y), 6 - (z - i))); Line(a + s, i, b - e, i, Ink("#ffffff16"), 0.7); } Edge1(g, Ink("#ffffffaa"), 1.4); Marshal.Release(g);
        foreach (var f in new[] { new[] { 433, 963 + LB, LR + 9, 991 + LB }, new[] { GL - 9, 1004 + LB, LR + 9, 1064 + LB } }) { g = PlateOf(f[0], f[1], f[2], f[3], 5, 5, 5, 5, 3); Paint1(g, Ink("#07090b")); Edge1(g, Ink("#3b4348"), 2); Marshal.Release(g); }
        double t = 947.5 + LB; Shadow(new[] { a + 4, t - 1.5, b - 4, t - 1.5, b - 4, t + 1.5, a + 4, t + 1.5 }, 4.5 * scale, "#ff2f6d"); Line(a + 4, t, b - 4, t, Ink("#ff5a8c"), 3);
    }
    void LampArcade() {   // 박자에 맞춰 밝아지는 조명만 따로 그려 둔다. 메뉴와 패널에 가린 곳은 비운다
        var z = new F2(W, LampH); V.Ok(V.F<MkCompat2>(win, 12)(win, &z, null, null, 0, out lampRt)); V.Ok(V.F<MkOut>(lampRt, 57)(lampRt, out lampBmp)); rt = lampRt; V.F<Do0>(rt, 48)(rt); var none = new F4(0, 0, 0, 0); V.F<SetC>(rt, 47)(rt, ref none); Base(); Streaks();
        foreach (var f in TopFrames()) { var b = new F4(f[0] - 3, f[1] - 3, f[2] + 3, f[3] + 3); V.F<PushClip>(rt, 45)(rt, ref b, 0); V.F<SetC>(rt, 47)(rt, ref none); V.F<Do0>(rt, 46)(rt); } V.Ok(V.F<EndD>(rt, 49)(rt, null, null));
    }
    void Tab_(double l, double y, double z, bool on) { Round_(l, y, z - l, 19, 3, on ? Down_(y, y + 19, "#7be9f7", "#1da5bc") : Down_(y, y + 19, "#29698e", "#123a52")); }

    // ---------- Respect: 흐린 커버 위에 테두리 없는 유리판 ----------
    void StageRespect(double x0, double y0, double w, double h) {
        Rect(x0, y0, w, h, Ink("#211c1f")); if (coverData == null || !BlurCover(x0, y0, w, h)) { double[] at = { 0.35, 0.05, 0.62, 0.5, 0.95, 0.2, 0.8, 1, 0.3, 0.95 }; string[] c = { "#8e5a2c", "#6e3348", "#a8456a", "#9c6a2e", "#7a3a55" }; for (int i = 0; i < 5; i++) { IntPtr b = Radial(x0 + at[2 * i] * w, y0 + at[2 * i + 1] * h, w * 0.4, new double[] { 0, 1 }, c[i], c[i] + "00"); Rect(x0, y0, w, h, b); Marshal.Release(b); } }
        Rect(x0, y0, w, h, Ink("#0b0a0b59")); Stroke(q => { for (double i = -h; i < w; i += 7) { q.M(x0 + i, y0); q.L(x0 + i + h, y0 + h); } }, Ink("#ffffff0b"), 1.2, IntPtr.Zero);
        Rect(x0, y0, w, 54 - y0, Ink("#161416cc")); if (NY > 0) Rect(GR - 18, 58, x0 + w - GR + 18, NY - 4, Ink("#161416cc")); foreach (var f in Frames()) Rect(f[0], f[1], f[2] - f[0], f[3] - f[1], Ink("#1c1a1cb8")); Rect(GL - 18, JUDGE + LB, LW + 36, 3, Ink("#ffffff")); Rect(DX, DT + 10, DE - DX, DH + 16, Ink("#00000059"));
    }
    bool BlurCover(double x0, double y0, double w, double h) {   // 크게 흐린 그림이라 작게 만들어 흐린 뒤 늘려 쓴다
        double k = Math.Max(w, h) * 1.2, real = k * scale; int size = Math.Max(64, (int)(real / 8)); double sigma = 42 * scale * size / real; float[] a = new float[size * size * 3]; var px = new int[size * size];
        try {
            using (var ms = new MemoryStream(coverData)) using (var im = new Bitmap(ms)) using (var bm = new Bitmap(size, size, PixelFormat.Format32bppRgb)) {
                using (var g = Graphics.FromImage(bm)) using (var ia = new ImageAttributes()) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(im, new Rectangle(0, 0, size, size), 0, 0, im.Width, im.Height, GraphicsUnit.Pixel, ia); }
                var d = bm.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); for (int y = 0; y < size; y++) { byte* s = (byte*)d.Scan0 + y * d.Stride; for (int x = 0; x < size; x++) for (int c = 0; c < 3; c++) a[(y * size + x) * 3 + c] = s[4 * x + 2 - c]; } bm.UnlockBits(d);
            }
        } catch (ArgumentException) { return false; }
        Blur(a, size, size, 3, sigma); double q = 1.2; for (int i = 0; i < px.Length; i++) { double r = a[3 * i], g = a[3 * i + 1], b = a[3 * i + 2], l = 0.213 * r + 0.715 * g + 0.072 * b; px[i] = Pack(new[] { Clamp(l + (r - l) * q, 0, 255), Clamp(l + (g - l) * q, 0, 255), Clamp(l + (b - l) * q, 0, 255) }, 1); }
        IntPtr img; fixed (int* s = px) img = Bmp(s, size, size, size * 4); double X = x0 + (w - k) / 2, Y = y0 + (h - k) / 2; Image_(img, new F4(X, Y, X + k, Y + k), new F4(0, 0, size, size)); Marshal.Release(img); return true;
    }

    // ---------- New World: 45도로 접은 흰 종이 ----------
    void Tri(double x, double y, double r, string c, int d) { if (d == 0) Facet(c, x - r, y, x + r, y, x, y - r); else if (d == 1) Facet(c, x - r, y, x + r, y, x, y + r); else if (d == 2) Facet(c, x, y - r, x, y + r, x - r, y); else Facet(c, x, y - r, x, y + r, x + r, y); }   // 위, 아래, 왼쪽, 오른쪽
    void StageMuse(double x0, double y0, double w, double h) {
        double u = h / 4, X = x0 + w, Y = y0 + h; Rect(x0, y0, w, h, Ink("#f7f7f7")); Tri(x0 + w * 0.3, y0, u * 2, "#8a0606", 1); Tri(x0 + w * 0.3, y0, u * 1.1, "#ea0606", 1); Tri(x0 + w * 0.3 + u, y0 + u, u, "#0a0a0a", 3);
        Tri(x0, y0 + u * 2, u * 1.5, "#0a0a0a", 3); Tri(x0, y0 + u * 3, u, "#8a0606", 3); Tri(x0 + u, Y, u, "#5f5f5d", 0); Tri(X, y0 + u * 1.2, u * 1.6, "#0a0a0a", 2); Tri(X, y0 + u * 1.6, u, "#8a0606", 2); Tri(X - u * 0.6, y0, u * 0.8, "#c9c7c8", 1);
        Tri(x0 + w * 0.62, Y, u * 1.7, "#8a0606", 0); Tri(x0 + w * 0.62, Y, u * 0.9, "#0a0a0a", 0); Tri(x0 + w * 0.62 + u * 1.7, Y, u, "#dcdadb", 0); Tri(X, Y - u * 0.7, u * 0.9, "#ea0606", 2); Tri(x0 + w * 0.55, y0 + u * 2, u * 0.8, "#dcdadb", 3); Tri(x0 + w * 0.45, y0 + u * 2, u * 0.7, "#0a0a0a", 2);
        Rect(x0, y0, w, 54 - y0, Down_(y0, 54, "#d2d0d1", "#f6f5f5")); Line(x0, 54, X, 54, Ink("#141213"), 1.2); if (NY > 0) { Rect(GR - 18, 58, X - GR + 18, NY - 4, Ink("#f6f5f5")); Line(GR - 18, 54 + NY, X, 54 + NY, Ink("#141213"), 1.2); }
        foreach (var f in Frames()) { double a = f[0], b = f[1], c = f[2], d = f[3]; Facet("#faf9f9ee", a, b, c, b, c, d, a + 14, d, a, d - 14); Rect(a, b, c - a, 2, Ink("#8a0606")); }
        double cx = LR + 18, cy = 60, bx = rx, by = ry, r = 330 * rk; Clip(GL - 18, 60, LW + 36, 760 + LB, () => {
            Facet("#d9d6d8", bx - r, by, bx, by - r, bx, by); Facet("#ebe9ea", bx, by - r, bx + r, by, bx, by); Facet("#e3e0e2", bx, by + r, bx + r, by, bx, by); Dash("#141213", 1.2, false, bx - r, by, bx, by - r, bx + r, by); Dash("#14121388", 1.2, true, bx - r, by, bx, by + r, bx + r, by);
            Facet("#0a0a0a", cx - 104, cy + 34, cx, cy + 34, cx, cy + 138); Facet("#c8061a", cx - 52, cy + 34, cx, cy + 34, cx, cy + 86);
        }); Dash("#14121355", 1.2, true, DX, DT + 10, DE, DT + 10); Dash("#14121355", 1.2, true, DX, DT + DH + 26, DE, DT + DH + 26);
    }

    // ---------- Evolve: 테가 붉게 빛나는 판 ----------
    void StageEvolve(double x0, double y0, double w, double h) {
        double Y = y0 + h; Rect(x0, y0, w, h, Down_(y0, Y, "#0a0e12", "#07080a", "#0b0709")); var was = now; Set(new M32(now.a * 1.25, 0, 0, now.d, now.e + (x0 + w / 2) * now.a, now.f + (y0 + h / 2) * now.d));
        foreach (var v in new[] { new[] { h * 0.56, h * 0.13 }, new[] { h * 0.3, h * 0.07 } }) { double r = v[0], t = v[1]; double[] p = { 14, -(r - 14), r, 0, 14, r - 14, 14, r - 14 - t, r - t, 0, 14, -(r - 14 - t) }; for (int i = 1; i >= -1; i -= 2) { int m = i; IntPtr g = Shape(q => { for (int k = 0; k < 12; k += 2) q.L(p[k] * m, p[k + 1]); }, true); Paint1(g, Ink("#0e1114")); Edge1(g, Ink("#22272c"), 1.2); Marshal.Release(g); } } Set(was);
        var all = Frames(); for (int i = 0; i < 7; i++) {   // 왼쪽은 제목만큼, 오른쪽은 짧게 솟은 판. 재생 버튼 자리만 위가 평평하다
            double a = all[i][0], c = all[i][2], d = all[i][3]; bool flat = i == 6; double b = flat ? all[i][1] : all[i][1] - (i == 1 && NY > 0 ? 4 : 8), dip = flat ? 0 : 6; double[] p = { a, b + 9, a + 9, b, a + 214, b, a + 220, b + dip, c - 64, b + dip, c - 58, b, c - 9, b, c, b + 9, c, d - 9, c - 9, d, a + 9, d, a, d - 9 };
            IntPtr g = Shape(q => { for (int k = 0; k < p.Length; k += 2) q.L(p[k], p[k + 1]); }, true); Paint1(g, Down_(b, d, "#14181d", "#0c0e11", "#0f0b0d")); Edge1(g, Down_(b, d, "#aab6be", "#625b62", "#a82a42"), 1.6); Marshal.Release(g);
        }
    }

    // ---------- Endless: 흰 바탕에 끝없이 도는 화살표 고리 ----------
    void Arrows(double x, double y, double r0, double r1, int n, double turn, IntPtr br) {
        double mid = (r0 + r1) / 2, e = (r1 - r0) * 0.22; for (int i = 0; i < n; i++) { double a = turn + i * 2 * PI / n + 0.04, z = a + 2 * PI / n - 0.36; Func<double, double, F2> at = (q, r) => new F2(x + Math.Cos(q) * r, y + Math.Sin(q) * r); Fill(w => { w.Arc(x, y, r1, a, z); foreach (var p in new[] { at(z, r1 + e), at(z + 0.27, mid), at(z, r0 - e) }) w.L(p.x, p.y); w.Back(x, y, r0, z, a); var k = at(a + 0.13, mid); w.L(k.x, k.y); }, br); }
    }
    void StageEndless(double x0, double y0, double w, double h) {
        double X = x0 + w, Y = y0 + h, cx = x0 + w * 0.6, cy = y0 + h * 0.52; Rect(x0, y0, w, h, Down_(y0, Y, "#ffffff", "#fbf9fd", "#f1f7fa")); string[] ink = { "#eecbe4", "#c4e8ef", "#d9d0ea" };
        for (int i = 0; i < 12; i++) {
            double a = w * (0.14 + i * 0.075), b = h * (0.1 + i * 0.1), y = y0 + h * 0.16; var e = new F4(cx, y, a, b); V.F<DRect>(rt, 20)(rt, ref e, Ink(ink[i % 3]), 1.6f, IntPtr.Zero); for (int k = 0; k < 10; k++) { double t = 0.25 + k * 0.29 + i * 0.05, x = cx + Math.Cos(t) * a, v = y + Math.Sin(t) * b, z = 5 + i * 0.7; Facet("#cbc4d8", x - z, v - z, x + z, v, x - z, v + z, x - z * 0.35, v); }
        }
        IntPtr pale = Down_(cy - h * 0.44, cy + h * 0.44, "#e6f0f3", "#d6e6ec"); Arrows(cx, cy, h * 0.27, h * 0.44, 3, -0.6, pale); Dot(cx, cy, h * 0.17, pale); Rect(x0, y0, w, 52 - y0, Ink("#ffffff")); Rect(x0, 52, w, 2.4, Across(x0, X, "#ec2f66", "#ec2f66", "#0fa588")); if (NY > 0) { Rect(GM - 18, 57, X - GM + 18, NY - 5, Ink("#ffffff")); Rect(GM - 18, 52 + NY, X - GM + 18, 2, Ink("#0fa588")); }
        foreach (var f in Frames()) { Shadow(Poly8(f[0], f[1], f[2], f[3], 5, 14, 5, 14), 4.5 * scale, "#0b2f2950"); IntPtr g = PlateOf(f[0], f[1], f[2], f[3], 5, 14, 5, 14, 3); Paint1(g, Ink("#ffffff")); Edge1(g, Ink("#1b5a4e"), 1.5); Marshal.Release(g); }
    }

    // ---------- Time Traveler: 은색 틀에 끼운 검은 화면 ----------
    void StageTraveler(double x0, double y0, double w, double h) {
        double Y = y0 + h; Rect(x0, y0, w, h, Down_(y0, Y, "#06120d", "#030705", "#05140e")); string[] ink = { "#0b3a2a", "#0f5a41", "#168a62" }; var fr = V.F<FRect>(rt, 17);
        for (int lot = 0; lot < 3; lot++) { Ink(ink[lot]); double z = 1.6 + lot * 0.4; for (double y = 60 + NY; y < Y; y += 15) for (double x = x0 + 8; x < x0 + w; x += 15) { double v = Math.Sin(x / 130 + Math.Sin(y / 95) * 1.6) * Math.Cos(y / 120 - x / 420); int k = (int)Math.Floor((v + 0.2) * 2.6); if (k >= 0 && Math.Min(2, k) == lot) { var q = new F4(x, y + v * 7, x + z, y + v * 7 + z); fr(rt, ref q, brush); } } }
        var all = Frames(); double low = 0; foreach (var f in all) low = Math.Max(low, f[3]);
        for (int i = 0; i < 7; i++) {
            double a = all[i][0], b = all[i][1], c = all[i][2], d = low - all[i][3] < 12 ? low + 4 : all[i][3], up = i == 6 ? b - 4 : b; IntPtr g = PlateOf(a, up, c, d, 11, 11, 11, 11, 1); Paint1(g, Down_(up, d, "#f3f5f4", "#c3cac7", "#dfe4e2", "#9aa39f")); Edge1(g, Ink("#020403"), 1.5); Marshal.Release(g);
            for (int k = 0; k < 2; k++) { double x = k == 0 ? c : a, y = k == 0 ? up : d, m = k == 0 ? -1 : 1, n = -m; Facet("#19d69a", x + m * 13, y + n * 1.2, x + m * 22, y + n * 1.2, x + m * 19, y + n * 4.2, x + m * 13, y + n * 4.2); }
            g = PlateOf(a + 5, up + 4, c - 5, d - 4, 9, 9, 9, 9, 1); Paint1(g, Down_(up, d, "#0a110e", "#040706", "#06130e")); Edge1(g, Ink("#0d3427"), 1.2); Marshal.Release(g);
        }
    }

    // ---------- Quantum: 빛나는 건반 길 위의 남색 판 ----------
    void StageQuantum(double x0, double y0, double w, double h) {
        double Y = y0 + h, mid = x0 + w / 2, vy = y0 - h * 0.35; Rect(x0, y0, w, h, Down_(y0, Y, "#040d1d", "#06172f", "#082040")); Func<double, double, double> at = (k, y) => mid + k * w * (y - vy) / (Y - vy);   // 위로 모이는 길
        double[] lane = { -0.62, -0.44, -0.27, -0.2, -0.03, 0.03, 0.2, 0.27, 0.44, 0.62 };
        for (int i = 0; i < 9; i += 2) { double a = lane[i], b = lane[i + 1]; if (i == 4) { Facet("#2a78b0", at(-0.004, y0), y0, at(0.004, y0), y0, at(0.004, Y), Y, at(-0.004, Y), Y); continue; } for (double t = 0, y = y0; y < Y; t++) { double d = 26 + (y - y0) * 0.11, z = Math.Min(Y, y + d - 5); Facet((t + i) % 4 == 3 ? "#0c2f58" : "#12467c", at(a, y), y, at(b, y), y, at(b, z), z, at(a, z), z); y += d; } }
        Rect(x0, y0, w, h, Ink("#04102668")); Rect(x0, y0, w, 52 - y0, Ink("#050c1b")); Rect(x0, 52, w, 1.8, Across(x0, x0 + w, "#2fd6ff", "#1f8fff", "#1f8fff40")); if (NY > 0) { Rect(GM - 18, 57, x0 + w - GM + 18, NY - 5, Ink("#050c1b")); Rect(GM - 18, 52 + NY, x0 + w - GM + 18, 1.8, Across(GM, x0 + w, "#2fd6ff", "#1f8fff40")); }
        var all = Frames(); double low = 0; foreach (var f in all) low = Math.Max(low, f[3]);
        for (int i = 0; i < 7; i++) {
            double a = all[i][0], b = all[i][1], c = all[i][2], d = low - all[i][3] < 12 ? low : all[i][3]; bool desk = i == 6; Shadow(Poly8(a, b, c, d, 0, 0, 14, 0), 5 * scale, "#1fa4ff38"); IntPtr g = desk ? PlateOf(a, b, c, d, 12, 12, 14, 14, 1) : PlateOf(a, b, c, d, 0, 0, 14, 0, 1); Paint1(g, Down_(b, d, "#0a1830", "#060e1e", "#050b18")); Edge1(g, Ink(desk ? "#2fb8f0" : "#1b4d80"), desk ? 1.8 : 1.2); Marshal.Release(g);
            if (desk) { Line(a + 15, d, c - 15, d, Ink("#ffe63c"), 2.4); continue; } Rect(a, b - 1, c - a, 2, Across(a, c, "#7fe9ff", "#2fa9ff", "#1f8fff60")); Rect(a, d - 1, c - a - 14, 2, Across(a, c - 14, "#2fd6ff", "#1f8fff60"));
        }
        double top = all[0][1] + 34, end = all[0][3] - 26, gx = all[0][2] - 9; Rect(gx - 2, top - 3, 7, end - top + 6, Ink("#030814")); for (double y = top; y + 5 <= end; y += 8) Rect(gx, y, 3, 5, Ink("#27c9f5"));   // 오른쪽 가장자리의 눈금 막대
    }
}
