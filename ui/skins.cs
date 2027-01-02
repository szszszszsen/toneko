// 특수 테마. 색만이 아니라 테두리, 버튼, 글꼴까지 바꾼다. 패널과 글자의 자리는 다른 테마와 똑같이 두고, 비어 있는 틈에만 테두리를 두른다
using System; using System.Linq; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Runtime.InteropServices;
unsafe partial class Full {
    const int ARCADE = 1, RESPECT = 2, MUSE = 3, EVOLVE = 4, ENDLESS = 5, TRAVELER = 6, QUANTUM = 7, BALLERS = 8, DIVE = 9, NIHIL = 10, FOREST = 11, UMBRA = 12, FUTURE = 13; static readonly string[] SKINS = { "", "arcade", "respect", "muse", "evolve", "endless", "traveler", "quantum", "ballers", "dive", "nihil", "forest", "umbra", "future" };
    int K; bool dark; string theme = "pink";   // K: 특수 테마의 번호, 색만 바꾸는 테마는 0
    void Colors() {
        string t; if (!THEMES.TryGetValue(theme, out t)) t = THEMES["pink"]; var q = t.Split('|'); K = Math.Max(0, Array.IndexOf(SKINS, q[1])); dark = q[2] != ""; P.Clear(); foreach (var l in q[3].Split(' ')) { int i = l.IndexOf('='); P[l.Substring(0, i)] = l.Substring(i + 1); } inks.Clear(); Ramp();
        if (K == ENDLESS) { pinkWas = Rgba4("#ec2f66"); pinkMeter = Rgba4("#0a8a6c"); } if (K == DIVE) { pinkWas = Rgba4("#fd0285"); pinkMeter = Rgba4("#1fb4ff"); }
    }
    static double[] Rgba4(string h) { var q = Rgb(h.Substring(0, 7)); return new[] { q[0], q[1], q[2], h.Length > 7 ? Convert.ToInt32(h.Substring(7), 16) / 255.0 : 1 }; } double[] pinkWas, pinkMeter;

    // ---------- 글꼴 ----------
    // 글꼴 번호. 앞에서부터 찾고, 없는 글자는 다음 글꼴에서 찾는다. *는 프로그램에 든 글꼴, @는 이름|굵기|너비, #은 ttc 안의 차례
    static readonly string[] MORE = { "malgun", "YuGothM.ttc", "msyh.ttc", "seguisym", "simsun.ttc" }, MOREB = { "malgunbd", "YuGothB.ttc", "msyhbd.ttc", "seguisym", "simsun.ttc" };
    static readonly string[][] FONTS = {
        new[] { "*DejaVuSansMono" }, new[] { "*DejaVuSansMono-Bold" }, new[] { "@Bahnschrift|400" }, new[] { "@Bahnschrift|600" }, new[] { "@Bahnschrift|700" }, new[] { "segoeui" }, new[] { "seguisb" }, new[] { "segoeuib" }, new[] { "@Bahnschrift|700|3" },
        new[] { "*Lato-Regular", "segoeui" }, new[] { "*Lato-Bold", "segoeuib" }, new[] { "*Angle-Regular", "segoeui" }, new[] { "*Angle-Bold", "segoeuib" }, new[] { "seguibl", "ariblk" }, new[] { "trebuc" }, new[] { "trebucbd" }, new[] { "GOTHIC", "segoeui" }, new[] { "GOTHICB", "segoeuib" },
        new[] { "*DejaVuSansMono", "gulim.ttc#1" }, new[] { "*DejaVuSansMono-Bold", "gulim.ttc#1" }, new[] { "@Bahnschrift|400", "*DejaVuSansMono", "gulim.ttc#1" }, new[] { "@Bahnschrift|700", "*DejaVuSansMono-Bold", "gulim.ttc#1" },
        new[] { "@Noto Serif KR|500", "times", "batang.ttc" }, new[] { "@Noto Serif KR|700", "timesbd", "batang.ttc" }, new[] { "@Noto Serif KR|400", "times", "batang.ttc" }, new[] { "Gabriola", "times" }, new[] { "cambria.ttc", "batang.ttc" }, new[] { "cambriab", "batang.ttc" }, new[] { "@Bahnschrift|700|3", "segoeuib" } };
    // 글꼴마다 같은 크기에서도 글자 높이가 달라, 기본 글꼴의 높이에 맞추는 배율. 제목에만 쓰는 글꼴은 1
    static readonly double[] ZOOM = { 1, 1, 1.07, 1.07, 1.07, 1.08, 1.08, 1.08, 1, 1.07, 1.07, 1.14, 1, 1, 1.04, 1.04, 1.03, 1.03, 1, 1, 1.07, 1.07, 1.06, 1.06, 1.06, 1, 1.08, 1.08, 1.14 };
    static readonly HashSet<int> HEAVY_ = new HashSet<int> { 1, 3, 4, 6, 7, 8, 10, 12, 13, 15, 17, 19, 21, 23, 27, 28 };
    static readonly int[] TEXT = { 0, 18, 9, 22, 14, 5, 5, 5, 5, 5, 5, 5, 5, 5 }, TEXTB = { 1, 19, 10, 23, 15, 7, 6, 7, 7, 7, 6, 7, 7, 7 }, SIGN = { 0, 20, 10, 6, 3, 16, 2, 3, 3, 3, 5, 26, 23, 28 }, SIGNB = { 1, 21, 10, 7, 4, 17, 4, 4, 4, 4, 6, 27, 23, 28 };   // 내용과, 제목·이름표
    static readonly int[] BODY = { 0, 0, 9, 5, 14, 5, 5, 5, 5, 5, 5, 5, 5, 5 }, BODYB = { 1, 1, 10, 7, 15, 7, 7, 7, 7, 7, 7, 7, 7, 7 }, BARF = { 0, 20, 10, 6, 3, 6, 2, 3, 3, 6, 5, 5, 23, 16 }, SEEK = { 0, 0, 9, 24, 14, 5, 5, 5, 5, 5, 5, 5, 5, 5 }, BTNF = { 0, 20, 9, 5, 3, 5, 2, 3, 3, 6, 5, 5, 5, 5 };   // 메뉴와 창, 메뉴 줄, 검색 칸, 창의 단추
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
        int z = Rough && sigma >= 2 ? 2 : 1; sigma /= z; int n = p.Length / 2; var q = new PointF[n]; double l = 1e9, t = 1e9, r = -1e9, b = -1e9; for (int i = 0; i < n; i++) { double x = (p[2 * i] * now.a + now.e) / z, y = (p[2 * i + 1] * now.d + now.f) / z; q[i] = new PointF((float)x, (float)y); l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y); }
        int m = (int)Math.Ceiling(sigma * 3) + 1, X = (int)Math.Floor(l) - m, Y = (int)Math.Floor(t) - m, w = (int)Math.Ceiling(r) + m - X, h = (int)Math.Ceiling(b) + m - Y; if (w <= 0 || h <= 0 || (long)w * h > 60000000) return; for (int i = 0; i < n; i++) { q[i].X -= X; q[i].Y -= Y; }
        var a = new float[w * h]; using (var bm = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) { using (var g = Graphics.FromImage(bm)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.FillPolygon(Brushes.Black, q); } var d = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); for (int y = 0; y < h; y++) { byte* s = (byte*)d.Scan0 + y * d.Stride; for (int x = 0; x < w; x++) a[y * w + x] = s[4 * x + 3]; } bm.UnlockBits(d); }
        Blur(a, w, h, 1, sigma); var c = Rgba4(color); var px = new int[w * h]; for (int i = 0; i < px.Length; i++) px[i] = a[i] < 0.4 ? 0 : Pack(c, c[3] * Math.Min(1, a[i] / 255)); IntPtr img; fixed (int* s = px) img = Bmp(s, w, h, w * 4); var was = now; Set(new M32(1, 0, 0, 1, 0, 0)); Image_(img, new F4(X * z, Y * z, (X + w) * z, (Y + h) * z), new F4(0, 0, w, h)); Set(was); Marshal.Release(img);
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
            new[] { QX - 18, QT - 20, QX + QW + (QX == GM ? e : 18), QT + 83.5 + 5 * QG, 0, 1, 0, 0 }, new[] { DX - (place == "wide" ? e : 18), DT - 20, DE + 18, DT + DH + 101.5, 0, 1, 1, 0 }, new[] { GL - 18, 953 + LB, LR + 18, 1078 + LB, 0, 0, 0, 0 } };
    }
    IntPtr stageRt, stageBmp, lampRt, lampBmp; string stageOf = "";
    void DropStage() { if (!Rough) { Drop(ref canvas); Drop(ref paper); Drop(ref vinyl); } if (!light) { Drop(ref haze); Drop(ref backBmp); Drop(ref backRt); } if (K != FOREST) { sceneWas = null; sceneOf = ""; } DropOpen(); Drop(ref logoGlow); Drop(ref stageBmp); Drop(ref stageRt); Drop(ref lampBmp); Drop(ref lampRt); stageOf = ""; }
    void Stage() {   // 바탕과 테두리는 한 번만 그려 둔 그림을 쓴다
        string of = theme + W + "x" + H + (K == RESPECT ? coverOf : ""); double x0 = -ox / scale, y0 = -oy / scale, w = W / scale, h = H / scale;
        if (of != stageOf) {
            DropStage(); IntPtr main = rt; V.Ok(V.F<MkCompat>(win, 12)(win, null, null, null, 0, out stageRt)); V.Ok(V.F<MkOut>(stageRt, 57)(stageRt, out stageBmp)); rt = stageRt; V.F<Do0>(rt, 48)(rt); Clear("bg"); Base();
            Stage_(x0, y0, w, h);
            V.Ok(V.F<EndD>(rt, 49)(rt, null, null)); if (K == ARCADE) LampArcade(); rt = main; stageOf = of;
        }
        Set(new M32(1, 0, 0, 1, 0, 0)); var all = new F4(0, 0, W, H); V.F<DBmp>(rt, 26)(rt, stageBmp, ref all, 1, 0, null); Base();
    }
    bool bare;   // 바탕만 그린다. 로딩 화면이 쓴다
    void Stage_(double x0, double y0, double w, double h) {
            if (K == ARCADE) StageArcade(x0, y0, w, h); else if (K == RESPECT) StageRespect(x0, y0, w, h); else if (K == MUSE) StageMuse(x0, y0, w, h); else if (K == EVOLVE) StageEvolve(x0, y0, w, h); else if (K == ENDLESS) StageEndless(x0, y0, w, h); else if (K == TRAVELER) StageTraveler(x0, y0, w, h); else if (K == QUANTUM) StageQuantum(x0, y0, w, h); else if (K == BALLERS) StageBallers(x0, y0, w, h); else if (K == NIHIL) StageNihil(x0, y0, w, h); else if (K == FOREST) StageForest(x0, y0, w, h); else if (K == UMBRA) StageUmbra(x0, y0, w, h); else if (K == FUTURE) StageFuture(x0, y0, w, h); else StageDive(x0, y0, w, h);
    }
    IntPtr openRt, openBmp;
    void DropOpen() { Drop(ref openBmp); Drop(ref openRt); }
    void Opening(double op) {   // 스페셜 테마의 로딩 화면: 그 테마의 바탕 위에 이름. 한 번만 그려 두고 옅어지게 한다
        if (openBmp == IntPtr.Zero) {
            IntPtr main = rt; double al = alpha; alpha = 1; V.Ok(V.F<MkCompat>(win, 12)(win, null, null, null, 0, out openRt)); V.Ok(V.F<MkOut>(openRt, 57)(openRt, out openBmp)); rt = openRt; V.F<Do0>(rt, 48)(rt); Clear("bg"); Base(); bare = true; try { Stage_(-ox / scale, -oy / scale, W / scale, H / scale); } finally { bare = false; }
            double n = Math.Ceiling(210 * dp); Set(new M32(dp, 0, 0, dp, Math.Floor((W - n) / 2) + n / 2, Math.Floor((H - n) / 2) + n / 2)); Plate_(); if (K == NIHIL) SilverLogo(false); else if (K == FOREST) Name_("#1f241c", "", 0.85); else if (K == UMBRA) Name_("#0b0d10", "#2e6d99", 0.63); else if (K == FUTURE) TitleFuture(); else { Stroke(w => Logo(w, false), Ink("ink"), 5, joined); Stroke(w => Logo(w, true), Ink("pink"), 5, joined); } V.Ok(V.F<EndD>(rt, 49)(rt, null, null)); rt = main; alpha = al;
        }
        var was = now; Set(new M32(1, 0, 0, 1, 0, 0)); var all = new F4(0, 0, W, H); V.F<DBmp>(rt, 26)(rt, openBmp, ref all, (float)op, 0, null); Set(was);
    }
    void Plate_() {   // 바탕 무늬에 이름이 묻히는 테마만 이름 뒤를 받친다
        if (K == MUSE) { Facet("#8a0606", 0, -222, 222, 0, 0, 222, -222, 0); Facet("#f7f7f7", 0, -212, 212, 0, 0, 212, -212, 0); }
        else if (K == BALLERS) { Rect(-153, -141, 306, 282, Ink("#15181b")); Rect(-151, -139, 302, 278, Slant(-151, -139, 151, 139, "#ffffff", "#e9edef", "#fbfcfc", "#dfe4e7")); for (int i = 0; i < 4; i++) Rivet(i % 2 == 0 ? -139 : 139, i < 2 ? -127 : 127, 3.4); }
        else if (K == NIHIL) { Beam(-330, 330, 128, -150, 1); Star(150, 128, 26, 1); }
        else if (K == FOREST) { Dot(0, 0, 172, Ink("#fbfaf4")); Dot(0, 0, 172, Paper()); Ellipse(0, 0, 172, Ink("#475939"), 2); Ellipse(0, 0, 164, Ink("#c7a250"), 1.2); }
        else if (K == UMBRA) PlateUmbra(); else if (K == DIVE) { Dot(0, 0, 176, Ink("#0b0a0e")); Dot(0, 0, 173.5, Ink("#ffffff")); Dot(0, 0, 164, Ink("bg")); }
    }

    // ---------- 공통 자리에 끼우는 그림 ----------
    void HeadK(string no, string name, double x, double y) {
        bool gr = GR != GM && (x == GR || x == DX && place == "wide"); double l = x - (gr ? Gap : 18), z = no == "06" ? LR : no == "04" ? QX + QW : GE;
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
            case DIVE: {   // 곡 고르는 화면의 이름판: 분홍 번호, 끝이 비스듬한 흰 판, 회색 띠
                double t = y - 20, d = y + 9, a = x - 18, r = x + 36 + Wide(name, 15, false, 0.4, 17), e = no == "01" ? MR + Gap : z + 18; Rect(a + 1, t + 1, e - a - 2, d - t - 1, Across(a, e, "#4b4954", "#3a3842", "#1d1b22")); 
                Facet("#ffffff", a + 1, t + 1, r + 30, t + 1, r + 16, d, a + 1, d); Facet("#17151c", a + 1, t + 1, x + 35, t + 1, x + 21, d, a + 1, d); Txt(no, x, y, 13, Ink("#ffffff"), false, 0, 0, 7); Txt(name, x + 36, y, 15, Ink("#17151c"), false, 0.4, 0, 17); break;
            }
            case NIHIL: {   // 은빛 붓 획 글자와, 양 끝이 사라지는 빛줄기
                Txt(no, x, y, 14 / ZOOM[22], Ink("#8a8a8a"), false, 0, 0, 22); Pen(name, x + 36, y, 12, Down_(y - 12, y + 1, "#ffffff", "#ffffff", "#c4c4c4", "#ffffff"), 3.4); double e = no == "01" ? x + 170 : z; Beam(l, e, y + 9, x + 36, 0.75); break;
            }
            case BALLERS: {   // 빨간 번호판, 기울인 검은 글자, 차체의 줄무늬
                double t = y - 15, d = y + 7, r = x + 36 + Wide(name, 15, false, 0.4, 13); Facet("#15181b", l + 6, t, x + 31, t, x + 24, d, l, d); Facet("#e8401c", l + 6, t, l + 12, t, l + 6, d, l, d); var was = now;
                Action<string, double, string> lean = (s, at, c) => { Set(new M32(was.a, 0, -0.2 * was.d, was.d, was.e + at * was.a, was.f + y * was.d)); Txt(s, 0, 0, 15, Ink(c), false, 0.4, 0, 13); Set(was); }; lean(no, x, "#ffffff"); lean(name, x + 36, "#15181b");
                string[] c3 = { "#e8401c", "#15181b", "#00866a" }; for (int i = 0; i < 3; i++) { double q = r + 14 + i * 9; Facet(c3[i], q + 6, t + 4, q + 11, t + 4, q + 5, d, q, d); } if (no != "01") Rect(r + 42, d - 1.4, Math.Max(0, z - r - 42), 1.4, Across(r + 42, z, "#15181b", "#15181b20")); break;
            }
            case UMBRA: HeadUmbra(no, name, x, y, z); break; case FUTURE: HeadFuture(no, name, x, y); break;
            case FOREST: {   // 가는 장식 글자와, 제목 뒤로 뻗는 덩굴
                Txt(no, x, y, 14, Ink("#c8371c"), false, 0, 0, 26); Txt(name, x + 36, y, 22, Ink("#20261d"), false, 0.8, 0, 25); double r = x + 36 + Wide(name, 22, false, 0.8, 25) + 12; Vine(r, no == "01" ? x + 210 : no == "06" ? LR - 40 : z, y - 5); break;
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
            case DIVE:
                return "#ffffff"; case NIHIL: return "#f4f4f4";
            case FUTURE: return k == "RMS MAX" || k == "TEMPO" ? "#d42a7d" : "#231815"; case UMBRA: return k == "RMS MAX" || k == "TEMPO" ? "#d92f3a" : gold || k == "GRID" ? "#2e6d99" : "#0b0d10"; case FOREST: return k == "RMS MAX" || k == "TEMPO" ? "#c8371c" : gold || k == "GRID" ? "#258f46" : "#20261d";
            case BALLERS: return k == "RMS MAX" || k == "TEMPO" || k == "KEY" || k == "SCALE" ? "#d2350f" : gold ? "#00785e" : "#15181b"; case QUANTUM: return k == "RMS MAX" ? "#ff6a5c" : gold || k == "TEMPO" || k == "GRID" ? "#ffe63c" : "#ffffff"; case TRAVELER: return k == "RMS MAX" ? "#ff5a6e" : gold || k == "TEMPO" || k == "GRID" ? "#ffb52e" : "#f4f7f5";
        }
        return "ink";
    }
    static readonly string[] LABEL = { "gray", "#ffa24a", "#a4a8ae", "#6d696c", "#b3b8c0", "#546b66", "#1cc48c", "#4cc4ee", "#0a7660", "#a9a7b4", "#a2a2a2", "#5f6655", "#4f6273", "#018463" }, BOXINK = { "gray", "#9ccfe4", "#d9dbde", "#141213", "#eef0f3", "#0d2a25", "#1cc48c", "#a9dcf5", "#2b3136", "#fdfbfc", "#d8d8d8", "#475939", "#1b242c", "#018463" }, SUBINK = { "mark", "mark", "#ffffff", "#c8061a", "#ff5f7b", "#d81f55", "#ffb52e", "#ffe63c", "#d2350f", "#ffffff", "#ffffff", "#c8371c", "#d92f3a", "#601986" }, RULE = { "faint", "#2a343a", "#ffffff24", "#0000001c", "#ffffff1f", "#0d2a251f", "#19d69a30", "#2b5f9445", "#15181b1c", "#ffffff16", "#ffffff14", "#47593924", "#0b0d1018", "#2318151c" }, METAK = { "gray", "#ffa24a", "", "#8a0606", "#ffb92e", "#0a8a6c", "#1cc48c", "#4cc4ee", "#0a7660", "#a9a7b4", "#a2a2a2", "#258f46", "#3f6a8a", "#018463" };
    static readonly string[] METAR = { "#f5c723", "#f9ab35", "#fb8f4c", "#fb7668", "#f7608a", "#ee52a6" }, LIT = { "mark", "mark", "mark", "mark", "mark", "#ec2f66", "#ffb52e", "#ffe63c", "#d2350f", "#ffd400", "#ffffff", "#e1401c", "#e8303c", "#e02f86" }, BEATINK = { "pink", "#ffffff", "", "pink", "#ffd21f", "#0d2a25", "#19f0d8", "#8feaff", "#e8401c", "#ffd400", "#ffffff", "#265436", "#ffffff", "#ffffff" }, HALOK = { "pink", "#bfe9ff", "#ffb52e", "#ea0616", "#ffb31f", "#0fa588", "#19d69a", "#1f9bff", "#ff6a2a", "#fd0285", "#ffffff", "#5dba4c", "#8cc4ea", "#ff9ccb" };
    static readonly string[][] ARCK = { new[] { "pink", "sd", "teal" }, new[] { "#ffa24a", "#2fc8ff", "#ff62ad" }, new[] { "#ff5f8f", "#ffc629", "#f5f4f4" }, new[] { "#141213", "#c8061a", "#8f8a8d" }, new[] { "#ff2f55", "#ff8a2a", "#e9eef2" }, new[] { "#ec2f66", "#0d2a25", "#0fa588" }, new[] { "#ffb52e", "#19d69a", "#f4f7f5" }, new[] { "#2fd6ff", "#ffe63c", "#f2f8ff" }, new[] { "#00a07f", "#ff5a26", "#f4f6f7" }, new[] { "#fd0285", "#ffd400", "#1fb4ff" }, new[] { "#ffffff", "#9c9c9c", "#5e5e5e" }, new[] { "#e1401c", "#299847", "#d9992b" }, new[] { "#f0a62c", "#5fa9d8", "#dfe9f0" }, new[] { "#f7ee13", "#4fd6b4", "#ff8cc4" } };
    static readonly int[] STATF = { 0, 20, 10, 6, 3, 17, 2, 3, 3, 6, 5, 26, 23, 28 }, VALF = { 0, 21, 9, 12, 4, 17, 3, 4, 4, 4, 22, 26, 3, 16 }; static readonly double[] STATPX = { 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13 }, STATSP = { 1.5, 1.5, 0, 1, 0.8, 0.6, 0.8, 0.6, 0.7, 0.7, 0.9, 0.8, 0.8, 1.1 }, VALPX = { 20, 20, 20, 20, 20, 20, 20, 20, 20, 20, 20, 20, 20, 20 };
    void Stat(string label, string val, double x, double y) {
        if (isStill) { if (K == RESPECT) { double w = Wide(label, 13, false, 0, 10) + 26, a = x - 7, b = y - 13.5; Facet("#ffffff26", a, b, a + w - 11, b, a + w, b + 18, a, b + 18); Txt(label, x, y, 13, Ink("#ffffff"), false, 0, 0, 10); } else Txt(label, x, y, STATPX[K], Ink(LABEL[K]), false, STATSP[K], 0, STATF[K]); }
        if (!live) return; double max = label == "TRACK" ? 96 : 0; int f = VALF[K]; string c = Lamp(label); if (K == FUTURE && val.IndexOf('·') >= 0) f = 5; if (K == RESPECT) { bool pink = label == "TEMPO" || label == "RMS MAX", gold = label == "MOMENTARY" || label == "INTEGRATED" || label == "TRACK" || label == "KEY" || label == "SCALE"; f = gold || pink ? 10 : 9; c = gold ? "#ffd02e" : pink ? "#ff86bd" : "#ffffff"; } Txt(val, x, y + 28, VALPX[K], Ink(c), false, 0, 0, f, K == ARCADE ? 1.1 : 1, max);
    }
    void KeyMark() {
        switch (K) { case ARCADE: Rect(64, 106, 18, 18, Ink("#f5d32a")); break; case RESPECT: Rect(64, 114, 20, 2, Ink("#ffc629")); break; case MUSE: Facet("#8a0606", 66, 104, 78, 115, 66, 126); break; case EVOLVE: Key3d(64, 106, 18, 18, 4, true); break; case ENDLESS: Target(73, 115, 10, "#ec2f66"); break; case TRAVELER: Mark(73, 115, 5.2, 2.7); break; case DIVE: Facet("#ff0a7b", 62.5, 124, 83.5, 124, 73, 105); Facet("#ffffff", 69, 120.5, 77, 120.5, 73, 113.2); break; case NIHIL: Star(73, 115, 11, 1); break; case UMBRA: Slashes(64, 105.5, 17, "#0b0d10"); break; case FUTURE: Hatch(73, 115, 10, "#e95098"); break; case FOREST: Leaf(65, 124, -PI / 4, 24, "#299847"); break; case BALLERS: Rect(64, 106, 18, 18, Ink("#ffffff")); for (int i = 0; i < 9; i += 2) Rect(64 + i % 3 * 6, 106 + i / 3 * 6, 6, 6, Ink("#15181b")); Frame(64, 106, 18, 18, Ink("#15181b"), 1.2); break; case QUANTUM: Facet("#2fd6ff", 69, 106, 84, 106, 79, 124, 64, 124); break; default: Rect(64, 106, 18, 18, Ink("fill")); break; }
    }
    static readonly int[] KEYF = { 1, 21, 9, 11, 13, 17, 3, 4, 4, 17, 22, 27, 4, 17 }; static readonly double[] KEYPX = { 20, 20, 20, 20, 21, 20, 20, 20, 20, 20, 20, 20, 20, 20 };
    void Platter() {
        switch (K) {
            case RESPECT: break; case NIHIL: Dot(CX, CY, 243, Slant(CX - 170, CY - 170, CX + 170, CY + 170, "#050505", "#0c0c0c", "#070707")); Circle(243, Slant(CX - 170, CY - 170, CX + 170, CY + 170, "#000000", "#2a2a2a", "#7c7c7c"), 1.4); for (double r = 142; r < 230; r += 4) Circle(r, Ink("#ffffff07"), 1); Circle(236, Ink("#ffffff1c"), 1); break;
            case DIVE: {   // 둥근 화면: 가운데에서 뻗는 가는 선, 박자 선이 될 고리, 바깥의 발광판
                Dot(CX, CY, 249, Across(CX - (rx - GL + 18) / rk, CX + (LR + 18 - rx) / rk, "#050408", "#17151b", "#232128"));
                Stroke(w => { for (int i = 0; i < 36; i++) { F2 p = Polar(i * PI / 18, 137), q = Polar(i * PI / 18, 231); w.M(p.x, p.y); w.L(q.x, q.y); } }, Ink("#ffffff1c"), 1, IntPtr.Zero); Dot(CX, CY, 128, Ink("bg"));
                Turn(0); Lit(0.2, -PI / 2, 1.5 * PI); Spokes(1); break;
            }
            case FUTURE: DiscFuture(); break; case UMBRA: Glow(246, 0, 7, "#ffffff", 4, 1); Dot(CX, CY, 246, Ink("#090b0e")); Circle(246, Ink("#ffffff"), 1.6); for (double r = 142; r < 230; r += 5) Circle(r, Ink("#ffffff0a"), 1); DiscUmbra(); Circle(236, Ink("#ffffff2e"), 1); break;   // 일식처럼 검은 원판과 흰 테
            case FOREST: Dot(CX, CY, 246, Ink("#fbfaf4")); WashForest(); DiscForest(); Dot(CX, CY, 246, Paper()); { IntPtr q = Radial(CX, CY, 246, new[] { 0, 0.55, 0.86, 1 }, "#fffef450", "#fffef410", "#81b74a18", "#71b97658"); Dot(CX, CY, 246, q); Marshal.Release(q); } Circle(246, Ink("#475939"), 1.6); Circle(241.5, Ink("#c7a250"), 1); foreach (double r in new double[] { 142, 166, 194, 222 }) Circle(r, Ink("#47593920"), 1); Circle(236, Ink("#47593930"), 1); Marks("#fbfaf4", "#475939"); break;
            case BALLERS:   // 턴테이블: 스트로브 점이 박힌 은색 테, 검은 판과 홈, 빛이 닿은 자리
                for (int i = 0; i < 3; i++) Circle(230 + i * 2, Ink("#15181b12"), 5); Circle(224.5, Slant(CX - 160, CY - 160, CX + 160, CY + 160, "#ffffff", "#aab2b8", "#eef1f3", "#8d959b", "#dfe3e6"), 10); Circle(229.6, Ink("#15181b"), 1.4);
                for (int i = 0; i < 90; i++) { F2 p = Polar(i * PI / 45, 224.8); Dot(p.x, p.y, 1.7, Ink("#15181b")); } Dot(CX, CY, 219.5, Ink("#101214")); Dot(CX, CY, 128, Ink("#f6f8f8")); for (double r = 138; r < 217; r += 3.2) Circle(r, Ink(r > 164 && r < 168 || r > 193 && r < 197 ? "#ffffff30" : "#ffffff12"), 1);
                for (int s = 0; s < 2; s++) for (int i = 0; i < 4; i++) { double a = -0.95 + s * PI, h = 0.34 - i * 0.075; Fill(w => { w.Arc(CX, CY, 218, a - h, a + h); w.Back(CX, CY, 134, a + h, a - h); }, Ink("#ffffff0b")); } break;
            case MUSE: {
                ArcLine(182, 0, 7, "#f4f2f3", 104, 1, false); double st = 2 * PI / 20; for (int i = 0; i < 20; i++) { double a = i * st + PI / 20; var p = Polar(a, 134); var q = Polar(a + 0.09, 230); if (i % 2 == 1) Fill(w => { w.Arc(CX, CY, 230, a + 0.09, a + 0.09 + st); w.Back(CX, CY, 134, a + st, a); }, Ink("#0000000a")); Line(p.x, p.y, q.x, q.y, Ink("#12a5a855"), 1.2); }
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
            case ENDLESS: Circle(129.5, Slant(CX - 90, CY - 90, CX + 90, CY + 90, "#ffffff", "#8b9299", "#f2f5f7", "#6b7278", "#d5dade"), 8); Circle(125.2, Ink("#14181c"), 1.4); break; case TRAVELER: Circle(127.5, Ink("#d5dbd8"), 3); break; case DIVE: Circle(127.5, Ink("#ffffff"), 6); Circle(131.4, Ink("#050408"), 1.8); break;
            case FUTURE: Circle(129.5, Ink("#ffffff"), 9); break; case UMBRA: Circle(129.5, Ink("#ffffff"), 9); Circle(134, Ink("#0b0d10"), 1.4); Circle(125.2, Ink("#0b0d10"), 1.4); break;
            case FOREST: Circle(129.5, Ink("#fdfbf3"), 9); Fill(q => { for (int i = 0; i <= 90; i++) { double g = i * PI / 45; q.L(CX + Math.Cos(g) * 133.4, CY + Math.Sin(g) * 133.4); } for (int i = 90; i >= 0; i--) { double g = i * PI / 45, m = 132.4 - 5.6 * Math.Pow(0.5 - 0.5 * Math.Cos(g + 0.5), 2); q.L(CX + Math.Cos(g) * m, CY + Math.Sin(g) * m); } }, Ink("#1a1a17")); Circle(124.5, Ink("#1a1a1780"), 0.7); foreach (double g in new[] { -2.62, 2.9, 1.9, -0.42 }) Thorn(CX, CY, 133, g, 7, "#1a1a17"); Leaf(CX + Math.Cos(2.3) * 131, CY + Math.Sin(2.3) * 131, 4.4, 13, "#26aa4e"); Leaf(CX + Math.Cos(2.24) * 131, CY + Math.Sin(2.24) * 131, 2.6, 11, "#81b74a"); break;
            case BALLERS: Circle(131, Ink("#0a0c0d"), 11); Circle(131.5, Slant(CX - 90, CY - 90, CX + 90, CY + 90, "#ffffff", "#9aa2a8", "#e9edef", "#7d858b"), 4.5); ArcLine(131.5, -PI / 2 + 0.12, -PI / 2 + 0.72, "#e8401c", 4.5, 1, false); ArcLine(131.5, PI / 2 + 0.12, PI / 2 + 0.72, "#00a07f", 4.5, 1, false); break;
            case NIHIL: Circle(130, Ink("#000000"), 9); Circle(129.5, Slant(CX - 92, CY - 92, CX + 92, CY + 92, "#ffffff", "#7c7c7c", "#d4d4d4", "#3e3e3e", "#8a8a8a", "#f2f2f2"), 5); break;
            case QUANTUM: Circle(131.5, Ink("#1f9bff"), 3.4); Circle(127.6, Ink("#050b18"), 4.4); Circle(124.6, Ink("#ffffff"), 2.4); break;
        }
    }
    static readonly double[][] NOTER = { new[] { 20, 0.13, 13, 0.26, 6, 1 }, new[] { 20, 0.13, 13, 0.26, 6, 1 }, new[] { 18, 0.18, 10.5, 1, 7.5, 1 }, new[] { 21, 0.16, 13, 1, 10, 1 }, new[] { 19, 0.22, 11.5, 1, 8.5, 1, 6, 1, 2.6, 1 }, new[] { 18, 0.14, 10.5, 1, 7.5, 1, 4.5, 1 }, new[] { 19, 0.2, 11, 1, 8, 1, 4.5, 1 }, new[] { 20, 0.2, 11.5, 1, 9, 1, 5.5, 1, 2.6, 1 }, new[] { 19, 0.2, 11.5, 1, 8.5, 1, 5, 1, 2.2, 1 }, new[] { 8.0, 1 }, new[] { 15, 0.07, 9, 0.16, 4, 1 }, new[] { 17, 0.2, 10.5, 1, 7.5, 1, 4, 1 }, new[] { 18, 0.22, 10.5, 1, 7.5, 1, 4, 1 }, new[] { 18, 0.25, 11, 1, 7.5, 1 } };
    static readonly string[][] NOTEC = { null, null, new[] { "#ffd9a0", "#ffffff", "#ff3f75" }, new[] { "#ea0616", "#ffffff", "#c8061a" }, new[] { "#ffb31f", "#ffffff", "#6d6a6c", "#ffffff", "#2a2527" }, new[] { "#0fa588", "#0d2a25", "#ffffff", "#ec2f66" }, new[] { "#19f0d8", "#f4f7f5", "#0d1512", "#19f0d8" }, new[] { "#1f9bff", "#ffffff", "#0a1526", "#2fd6ff", "#ffffff" }, new[] { "#ff6a2a", "#15181b", "#f1f3f4", "#e8401c", "#ffffff" }, new[] { "#ffffff" }, new[] { "#ffffff", "#ffffff", "#ffffff" }, new[] { "#e0913a", "#265436", "#fdfbf3", "#e1401c" }, new[] { "#e8303c", "#0b0d10", "#f6fafc", "#e8303c" }, new[] { "#f7ee13", "#ffffff", "#e95098" } };
    void Note_(double x, double y) { var r = NOTER[K]; for (int i = 0; i < r.Length / 2; i++) { string c = NOTEC[K] != null ? NOTEC[K][i] : i == 2 && dark ? "#ffffff" : HALOK[K]; if (K == MUSE) { double q = r[2 * i]; Fill(w => { w.L(x, y - q); w.L(x + q, y); w.L(x, y + q); w.L(x - q, y); }, Ink(c, r[2 * i + 1] * lines)); } else Dot(x, y, r[2 * i], Ink(c, r[2 * i + 1] * lines)); } if (K == NIHIL) Star(x, y, 26, lines); }
    void RowK(double x, double y, double w, double h) {
        switch (K) {
            case ARCADE: Rect(x, y, w, h, Across(x, x + w, "#94702c", "#6c4f1a", "#33240a")); Frame(x + 0.5, y + 0.5, w - 1, h - 1, Ink("#e3b44e99"), 1); break;
            case RESPECT: RowRespect(x, y, w, h); break;
            case MUSE: Facet("#111011", x, y, x + w, y, x + w, y + h, x, y + h); Rect(x, y, 3, h, Ink("#ea0616")); Facet("#ea0616", x + w, y + h - 9, x + w, y + h, x + w - 9, y + h); break;
            case EVOLVE: Rect(x, y, w, h, Across(x, x + w, "#a3112c", "#5c0c1c", "#1f0d14")); Rect(x, y, w, 1.2, Ink("#ff5f7b")); Rect(x, y + h - 1.2, w, 1.2, Ink("#ff5f7b")); Rect(x, y, 3, h, Ink("#ffcb1f")); break;
            case ENDLESS: { double r = h / 2; Fill(q => { q.L(x, y); q.L(x + w - r, y); q.Arc(x + w - r, y + r, r, -PI / 2, PI / 2); q.L(x, y + h); }, Across(x, x + w, "#ec2f66", "#ff6b95")); break; }
            case DIVE: break; case NIHIL: Rect(x, y, w, h, Across(x, x + w, "#ffffff3a", "#ffffff1c", "#ffffff08")); Rect(x, y + h - 1, w, 1, Across(x, x + w, "#ffffff", "#ffffff60", "#ffffff00")); Rect(x, y, 2, h, Ink("#ffffff")); break;
            case FUTURE: Rect(x, y, w, h, Across(x, x + w, "#018f6b", "#2f5a7c", "#601986", "#601986")); break; case UMBRA: Rect(x, y, w, h, Ink("#0b0d10")); Rect(x, y, 4, h, Ink("#e89a1c")); break;
            case FOREST: Rect(x, y, w, h, Across(x, x + w, "#265436", "#258f46", "#299847")); Rect(x, y, 4, h, Ink("#d3902d")); break;
            case BALLERS: Rect(x, y, w, h, Across(x, x + w, "#15181b", "#23282d", "#4a5258")); Frame(x + 0.8, y + 0.8, w - 1.6, h - 1.6, Ink("#c6ee1e"), 1.6); Rect(x, y, 4, h, Ink("#c6ee1e")); break;
            case QUANTUM: Rect(x, y, w, h, Across(x, x + w, "#0d6fc4", "#0a3f7c", "#07213f")); Frame(x + 0.6, y + 0.6, w - 1.2, h - 1.2, Ink("#4fdcff"), 1.2); Rect(x, y, 4, h, Ink("#ffffff")); break;
            case TRAVELER: Rect(x, y, w, h, Across(x, x + w, "#04140e", "#0a4a36")); Rect(x, y, w, 1.2, Ink("#19d69a")); Rect(x, y + h - 1.2, w, 1.2, Ink("#19d69a")); Rect(x + w - 4, y, 4, h, Ink("#2bf0c0")); break;
            default: Rect(x, y, w, h, Ink("fill")); break;
        }
    }
    void RowRespect(double x, double y, double w, double h) {   // 검은 띠 위에 비스듬한 조각. 글자가 오는 왼쪽은 비워 둔다
        Rect(x, y, w, h, Across(x, x + w, "#0a0a0a", "#171717", "#242426")); Func<double, double> at = p => x + w * p; Facet("#202022", at(0.28), y, at(0.62), y, at(0.5), y + h, at(0.235), y + h);
        Fill(q => { q.L(at(0.585), y); q.L(at(0.905), y); q.L(at(0.79), y + h); q.L(at(0.645), y + h); }, GradStops(at(0.585), 0, at(0.905), 0, new[] { 0, 0.55, 0.8, 1 }, "#a82a1c", "#cf5216", "#f29a1c", "#ffc629")); Facet("#2e2e31", at(0.93), y + h * 0.4, x + w, y + h * 0.2, x + w, y + h, at(0.79), y + h); Rect(x, y, 3, h, Ink("#ffc629"));
    }
    void Box(double x, double y, double w, double h, string title) {
        switch (K) {
            case ARCADE: RoundEdge(x, y, w, h, 4, Metal(y, y + h), 2.6); break; case RESPECT: Rect(x, y, w, h, Ink("#00000070")); Rect(x, y, w, 1.6, Ink("#ffffff59")); break;
            case MUSE: Rect(x, y, w, h, Ink("#fefdfd")); Dash("#141213", 1.2, false, x + w, y, x, y, x, y + h - 14, x + 14, y + h, x + w, y + h); Dash("#14121366", 1.2, true, x + w, y, x + w, y + h); break;
            case EVOLVE: Rect(x, y, w, h, Ink("#00000085")); Frame(x, y, w, h, Ink("#4a505a"), 1); Stroke(q => { for (int i = 0; i < 4; i++) { double a = i == 1 || i == 2 ? x + w : x, b = i > 1 ? y + h : y, p = a == x ? 9 : -9, r = b == y ? 9 : -9; q.M(a + p, b); q.L(a, b); q.L(a, b + r); } }, Ink("#ffffff"), 1.8, IntPtr.Zero); break;
            case ENDLESS: { double r = Math.Min(9, w / 4); Round_(x, y, w, h, r, Ink("#ffffff")); RoundEdge(x, y, w, h, r, Ink("#8fb3a9"), 1.4); break; }
            case NIHIL: Rect(x, y, w, h, Down_(y, y + h, "#050505", "#0b0b0b")); Frame(x, y, w, h, Down_(y, y + h, "#000000", "#2c2c2c", "#6a6a6a"), 1.4); break;
            case DIVE: Rect(x, y, w, h, Ink("#050408")); Frame(x, y, w, h, Ink("#4a4853"), 1.2); break;
            case FUTURE: Frame(x, y, w, h, Ink("#d9d3d1"), 1.2); break; case UMBRA: { Rect(x, y, w, h, Ink("#f9fbfd")); Frame(x, y, w, h, Ink("#0b0d10"), 1.1); if (w > 40) Bits(x + w - 9, y + h - 9, 3, "#0b0d10", "..#/.#./#.#"); break; }
            case FOREST: Round_(x, y, w, h, 4, Ink("#fdfcf6")); Rect(x + 1, y + 1, w - 2, 9, Down_(y, y + 10, "#5f753b20", "#bc8d4300")); RoundEdge(x, y, w, h, 4, Ink("#96b69e"), 1.2); break;
            case BALLERS: { Rect(x, y, w, h, Ink("#ffffff")); Frame(x, y, w, h, Ink("#8b9399"), 1.2); Rect(x - 0.6, y - 0.6, w + 1.2, 2.6, Ink("#15181b")); double n = Math.Min(10, w / 3); Facet("#e8401c", x + w, y + h - n, x + w, y + h, x + w - n, y + h); break; }
            case QUANTUM: Rect(x, y, w, h, Ink("#030814")); Frame(x, y, w, h, Ink("#1c4672"), 1); Rect(x, y - 0.8, w, 1.6, Across(x, x + w, "#2fd6ff", "#1f8fff40")); Rect(x, y + h - 0.8, w, 1.6, Across(x, x + w, "#1f8fff40", "#2fd6ff")); break;
            case TRAVELER: { Rect(x, y, w, h, Ink("#020504")); Frame(x, y, w, h, Ink("#1f5a46"), 1.2); double n = Math.Min(8, w / 3); Facet("#19d69a", x + w - n, y, x + w, y, x + w, y + n); Facet("#19d69a", x, y + h - n, x + n, y + h, x, y + h); break; }
            default: Frame(x, y, w, h, Ink("line"), 1.5); break;
        }
        if (title != null) Txt(title, x + 14, y + 23, 13, Ink(BOXINK[K]), false, 1.5, 0, -1, 1, K > 0 ? title.Length * 9.327 : 0);   // 옆 글자에 닿지 않게 기본 테마의 폭까지만
    }
    static readonly double[][] GAUGE = new[] { "#fff3c4", "#ffe04a", "#ffc629", "#ffa23a", "#ff7f5a", "#ff5a7a" }.Select(Rgb).ToArray(); static readonly double[] MVU1 = { 20, 18, 19 }, MVU2 = { 186, 182, 184 }, VV1 = { 255, 255, 255 }, VV2 = { 92, 92, 92 }, EVU1 = { 10, 80, 66 }, EVU2 = { 96, 212, 184 };
    IntPtr VuInk(int i, double d) {
        double v = i / 35.0; switch (K) {
            case RESPECT: { double u = v * 5; int k = Math.Min(4, (int)Math.Floor(u)); return Rgba(Mix(GAUGE[k], GAUGE[k + 1], u - k), 1); } case MUSE: return v < 0.18 ? Ink("#ea0616") : Rgba(Mix(MVU1, MVU2, (v - 0.18) / 0.82), 1); case EVOLVE: return Ink(v < 0.18 ? "#ff2f55" : v < 0.36 ? "#ff8a2a" : "#ffd21f");
            case ENDLESS: return v < 0.18 ? Ink("#ec2f66") : Rgba(Mix(EVU1, EVU2, (v - 0.18) / 0.82), 1); case DIVE: return Rgba(Logo(v), 1); case NIHIL: return Rgba(Mix(VV1, VV2, v), 1); case FUTURE: return Ink(v < 0.18 ? "#e95098" : v < 0.36 ? "#f0d800" : "#01af84"); case UMBRA: return Ink(v < 0.18 ? "#d92f3a" : v < 0.36 ? "#e89a1c" : "#2e6d99"); case FOREST: return Ink(v < 0.18 ? "#e1401c" : v < 0.36 ? "#e09f27" : "#26aa4e"); case BALLERS: return Ink(v < 0.18 ? "#e8401c" : v < 0.36 ? "#f2a516" : "#00966f"); case QUANTUM: return Ink(v < 0.18 ? "#ffe63c" : v < 0.36 ? "#b8f3ff" : "#27c9f5"); case TRAVELER: return Ink(v < 0.18 ? "#ff5a6e" : v < 0.36 ? "#ffb52e" : "#19d69a");
        }
        return Ink(d > -6 ? "ink" : d > -18 ? "pink" : d > -30 ? "sd" : "low");
    }
    IntPtr Bar() { switch (K) { case 0: return Ink("ink"); case ARCADE: return Ink("pink"); case RESPECT: return Across(GL, LR, "#ffc91f", "#ff7a2a"); case MUSE: return Ink("#c8061a"); case EVOLVE: return Across(GL, LR, "#b3122f", "#ff3a5c"); case ENDLESS: return Across(GL, LR, "#ec2f66", "#0fa588"); case DIVE: return Ink("#fd0285"); case NIHIL: return Across(GL, LR, "#6e6e6e", "#ffffff"); case FUTURE: return Ink("#e95098"); case UMBRA: return Across(GL, LR, "#6f9dbd", "#0b0d10"); case FOREST: return Across(GL, LR, "#299847", "#d9992b", "#e1401c"); case BALLERS: return Across(GL, LR, "#00866a", "#c6d21e", "#e8401c"); case QUANTUM: return Across(GL, LR, "#1270d0", "#6fe9ff"); } return Across(GL, LR, "#0b7a55", "#19f0d8"); }
    void Fader(double x, double y) {
        switch (K) { case NIHIL: Star(x, y, 17, 1); Dot(x, y, 4, Ink("#ffffff")); break; case RESPECT: Rect(x - 2.5, y - 8, 5, 16, Ink("#ffffff")); break; case MUSE: Gem(x, y, 8, "#141213"); break; case EVOLVE: Key3d(x - 5, y - 9, 10, 18, 3, true); break; case ENDLESS: Dot(x, y, 8.5, Ink("#ffffff")); Target(x, y, 7, "#ec2f66"); break; case DIVE: Dot(x, y, 9, Ink("#ff0a7b")); Dot(x, y, 6.4, Ink("#ffffff")); Facet("#ff0a7b", x - 3.4, y + 2.4, x + 3.4, y + 2.4, x, y - 3.6); break; case FUTURE: Dot(x, y, 7.5, Ink("#601986")); break; case UMBRA: Rect(x - 6, y - 8, 12, 16, Ink("#f9fbfd")); Frame(x - 6, y - 8, 12, 16, Ink("#0b0d10"), 1.3); Line(x - 6, y - 8, x + 6, y + 8, Ink("#0b0d10"), 1); Line(x + 6, y - 8, x - 6, y + 8, Ink("#0b0d10"), 1); break; case FOREST: Dot(x, y, 8, Ink("#265436")); Dot(x, y, 6.2, Ink("#fdfbf3")); Dot(x, y, 3.4, Ink("#e1401c")); break; case BALLERS: Round_(x - 6, y - 10, 12, 20, 2, Down_(y - 10, y + 10, "#4a5157", "#15181b", "#33393e")); Rect(x - 6, y - 1.2, 12, 2.4, Ink("#ffffff")); break; case QUANTUM: Facet("#ffffff", x - 2.5, y - 9, x + 7.5, y - 9, x + 2.5, y + 9, x - 7.5, y + 9); Facet("#1f8fff", x + 1, y - 6, x + 3, y - 6, x - 1, y + 6, x - 3, y + 6); break; case TRAVELER: Key(x - 5, y - 9, 10, 18, false); Rect(x - 1, y - 6, 2, 12, Ink("#0c8a63")); break; default: Dot(x, y, 5, Ink("ink")); break; }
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
            case DIVE: {   // 흰 고리가 든 둥근 단추
                double r = main ? 20 : top ? 16 : fix ? Math.Min(half, 15) : 18; hot = hot && !off; if (fix && !hot) return off ? null : id == "beatReset" ? "#ff4fa6" : null; Dot(0, 0, r, main || picked ? Down_(-r, r, "#ff5aa8", "#ff0a7b", "#d80064") : hot ? Down_(-r, r, "#5cc8ff", "#1f9bf0") : Down_(-r, r, "#3fb4f5", "#0e7fd8")); Ellipse(0, 0, r - 2.6, Ink("#ffffffc0"), 1.2); return "#ffffff";
            }
            case NIHIL: {   // 테두리 없이 아이콘만. 재생만 은빛 원
                double r = main ? 19 : top ? 15 : fix ? Math.Min(half, 15) : 17; hot = hot && !off; if (main) Dot(0, 0, r, Down_(-r, r, "#ffffff", hot ? "#f2f2f2" : "#cfcfcf", hot ? "#d0d0d0" : "#8e8e8e", "#ececec")); else if (picked || hot) { Dot(0, 0, r, Ink(hot ? "#ffffff26" : "#ffffff14")); if (picked) Ellipse(0, 0, r, Ink("#ffffff"), 1.2); } return main ? "#0c0c0c" : off ? null : "#ffffff";
            }
            case UMBRA: return KeyUmbra(half, main, picked, hot, off, top, fix); case FUTURE: return KeyFuture(half, main, picked, hot, off, top, fix);
            case FOREST: {   // 잎사귀 모양 단추
                double w = top ? 17 : fix ? Math.Min(half, 15) : 18, h = top ? 14 : fix ? 13 : 17; hot = hot && !off; if (fix && !hot) return off ? null : id == "beatReset" ? "#c8371c" : null; IntPtr g = LeafKey(w, h);
                Paint1(g, main ? Down_(-h, h, hot ? "#5dba4c" : "#26aa4e", "#265436") : picked ? Ink("#258f46") : hot ? Ink("#def1b6") : Ink("#fdfbf3")); Edge1(g, Ink(main || picked ? "#264331" : "#7c937a"), 1.2); Marshal.Release(g); return main || picked ? "#ffffff" : "#20261d";
            }
            case BALLERS: {   // 두 귀를 깎은 검은 누름쇠
                double w = top ? 17 : fix ? Math.Min(half, 15) : 18, h = top ? 13 : fix ? 13 : 16; hot = hot && !off; if (fix && !hot) return off ? null : id == "beatReset" ? "#d2350f" : null;
                IntPtr g = PlateOf(-w, -h, w, h, 0, 7, 0, 7, 1); Paint1(g, main ? Down_(-h, h, "#ff6a3c", "#e8401c", "#b52a0c") : picked ? Down_(-h, h, "#e2ff4a", "#bfe61a") : hot ? Down_(-h, h, "#5c656c", "#2b3136") : Down_(-h, h, "#3a4147", "#15181b")); Edge1(g, Ink(main ? "#7d1c06" : "#0b0d0e"), 1.2); Marshal.Release(g); return picked ? "#15181b" : "#ffffff";
            }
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
        alpha = 0.5; Streaks(); alpha = 1; if (bare) return; foreach (var f in TopFrames()) FrameArcade(f[0], f[1], f[2], f[3], 0, 12, 0, 0, 3); var all = Frames(); for (int i = 0; i < 6; i++) { var f = all[i]; FrameArcade(f[0], f[1], f[2], f[3], f[4] > 0 ? 22 : 6, f[5] > 0 ? 22 : 6, f[6] > 0 ? 22 : 6, f[7] > 0 ? 22 : 6, 6); }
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
        Rect(x0, y0, w, h, Ink("#211c1f")); if (bare || coverData == null || !BlurCover(x0, y0, w, h)) { double[] at = { 0.35, 0.05, 0.62, 0.5, 0.95, 0.2, 0.8, 1, 0.3, 0.95 }; string[] c = { "#8e5a2c", "#6e3348", "#a8456a", "#9c6a2e", "#7a3a55" }; for (int i = 0; i < 5; i++) { IntPtr b = Radial(x0 + at[2 * i] * w, y0 + at[2 * i + 1] * h, w * 0.4, new double[] { 0, 1 }, c[i], c[i] + "00"); Rect(x0, y0, w, h, b); Marshal.Release(b); } }
        Rect(x0, y0, w, h * 0.55, Down_(y0, y0 + h * 0.55, "#050605a0", "#05060568", "#05060500"));   // 위는 어둡고 아래는 뿌옇게 밝다. 옆은 어둡게 하지 않는다
        double end = h * 0.74; Stroke(q => { for (double i = -end; i < w; i += 11.67) { q.M(x0 + i, y0); q.L(x0 + i + end, y0 + end); } }, GradStops(0, y0, 0, y0 + end, new[] { 0, 0.27, 0.57, 0.8, 1 }, "#00000038", "#00000034", "#00000026", "#00000012", "#00000000"), 1.5, IntPtr.Zero);   // 옅은 빗금. 위에서부터 조금씩 옅어져 화면 아래 3분의 1쯤에서 사라진다
        if (bare) return; Rect(x0, y0, w, 54 - y0, Ink("#0000003a")); if (NY > 0) Rect(GR - 18, 58, x0 + w - GR + 18, NY - 4, Ink("#0000003a")); var all = Frames(); for (int i = 0; i < all.Length; i++) { var f = all[i]; Rect(f[0], f[1], f[2] - f[0], f[3] - f[1], Ink(i == 6 ? "#0d0c0ca0" : "#00000026")); } Rect(GL - 18, JUDGE + LB, LW + 36, 3, Ink("#ffffff")); Rect(DX, DT + 10, DE - DX, DH + 16, Ink("#00000059"));
    }
    IntPtr haze; string hazeOf = "";   // 섹션 틈을 끄는 동안만 들고 있는다
    bool BlurCover(double x0, double y0, double w, double h) {   // 곡 고르는 화면처럼 매끄럽게 흐린다. 작게 만들어 흐린 뒤, 화면 크기로 늘리면서 색을 어둡게 하고 계단이 보이지 않게 잡음을 섞는다
        int pw = (int)Math.Ceiling(w * scale), ph = (int)Math.Ceiling(h * scale); string of = coverOf + "/" + pw + "x" + ph; var to = new F4(x0, y0, x0 + pw / scale, y0 + ph / scale); var all = new F4(0, 0, pw, ph); if (haze != IntPtr.Zero && hazeOf == of) { Image_(haze, to, all); return true; }
        int iw = Math.Max(64, (int)(w * scale / 4)), ih = Math.Max(2, (int)Math.Round(iw * h / w)); double sigma = 12.0 * iw / w; float[] a = new float[iw * ih * 3];   // 창을 꽉 채우는 가장 작은 크기. 창이 그림보다 넓으면 위아래가, 길면 양옆이 잘린다
        try {
            using (var ms = new MemoryStream(coverData)) using (var im = new Bitmap(ms)) {
                int cw = Math.Min(im.Width, Math.Max(1, (int)Math.Round((double)im.Height * iw / ih))), ch = Math.Min(im.Height, Math.Max(1, (int)Math.Round((double)im.Width * ih / iw))); using (var bm = new Bitmap(iw, ih, PixelFormat.Format32bppRgb)) {
                    using (var g = Graphics.FromImage(bm)) using (var ia = new ImageAttributes()) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(im, new Rectangle(0, 0, iw, ih), (im.Width - cw) / 2, (im.Height - ch) / 2, cw, ch, GraphicsUnit.Pixel, ia); }
                    var d = bm.LockBits(new Rectangle(0, 0, iw, ih), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); for (int y = 0; y < ih; y++) { byte* s = (byte*)d.Scan0 + y * d.Stride; for (int x = 0; x < iw; x++) for (int c = 0; c < 3; c++) a[(y * iw + x) * 3 + c] = s[4 * x + 2 - c]; } bm.UnlockBits(d);
                }
            }
        } catch (ArgumentException) { return false; }
        Blur(a, iw, ih, 3, sigma); var lum = new float[iw * ih]; for (int i = 0; i < lum.Length; i++) lum[i] = 0.213f * a[3 * i] + 0.715f * a[3 * i + 1] + 0.072f * a[3 * i + 2]; Array.Sort(lum); double dim = Math.Min(0.5, 96 / Math.Max(1.0, lum[lum.Length * 9 / 10]));   // 밝기만 절반으로. 흰 커버는 글자가 읽히게 더 어둡게
        var px = new int[pw * ph]; double kx = (double)iw / pw, ky = (double)ih / ph;
        Scene(pw, ph, px, j => {
            double v = Clamp((j + 0.5) * ky - 0.5, 0, ih - 1); int y = Math.Min(ih - 2, (int)v); double fy = v - y;
            for (int i = 0; i < pw; i++) {
                double u = Clamp((i + 0.5) * kx - 0.5, 0, iw - 1); int x = Math.Min(iw - 2, (int)u), at = (y * iw + x) * 3, dn = at + iw * 3, c = 255; double fx = u - x, n = NOISE[(i * 73 + j * 4099) & 65535];
                for (int q = 0; q < 3; q++) c = c << 8 | (int)Clamp(((a[at + q] * (1 - fx) + a[at + 3 + q] * fx) * (1 - fy) + (a[dn + q] * (1 - fx) + a[dn + 3 + q] * fx) * fy) * dim + n, 0, 255); px[j * pw + i] = c;
            }
        }, false);
        Drop(ref haze); fixed (int* s = px) haze = Bmp(s, pw, ph, pw * 4); hazeOf = of; Image_(haze, to, all); if (!light) Drop(ref haze); return true;
    }


    // ---------- New World: 45도로 접은 흰 종이 ----------
    void Tri(double x, double y, double r, string c, int d) { if (d == 0) Facet(c, x - r, y, x + r, y, x, y - r); else if (d == 1) Facet(c, x - r, y, x + r, y, x, y + r); else if (d == 2) Facet(c, x, y - r, x, y + r, x - r, y); else Facet(c, x, y - r, x, y + r, x + r, y); }   // 위, 아래, 왼쪽, 오른쪽
    void StageMuse(double x0, double y0, double w, double h) {
        double u = h / 4, X = x0 + w, Y = y0 + h; Rect(x0, y0, w, h, Ink("#f7f7f7")); Tri(x0 + w * 0.3, y0, u * 2, "#8a0606", 1); Tri(x0 + w * 0.3, y0, u * 1.1, "#ea0606", 1); Tri(x0 + w * 0.3 + u, y0 + u, u, "#0a0a0a", 3);
        Tri(x0, y0 + u * 2, u * 1.5, "#0a0a0a", 3); Tri(x0, y0 + u * 3, u, "#8a0606", 3); Tri(x0 + u, Y, u, "#5f5f5d", 0); Tri(X, y0 + u * 1.2, u * 1.6, "#0a0a0a", 2); Tri(X, y0 + u * 1.6, u, "#8a0606", 2); Tri(X - u * 0.6, y0, u * 0.8, "#c9c7c8", 1);
        Tri(x0 + w * 0.62, Y, u * 1.7, "#8a0606", 0); Tri(x0 + w * 0.62, Y, u * 0.9, "#0a0a0a", 0); Tri(x0 + w * 0.62 + u * 1.7, Y, u, "#dcdadb", 0); Tri(X, Y - u * 0.7, u * 0.9, "#ea0606", 2); Tri(x0 + w * 0.55, y0 + u * 2, u * 0.8, "#dcdadb", 3); Tri(x0 + w * 0.45, y0 + u * 2, u * 0.7, "#0a0a0a", 2);
        if (bare) return; Rect(x0, y0, w, 54 - y0, Down_(y0, 54, "#d2d0d1", "#f6f5f5")); Line(x0, 54, X, 54, Ink("#141213"), 1.2); if (NY > 0) { Rect(GR - 18, 58, X - GR + 18, NY - 4, Ink("#f6f5f5")); Line(GR - 18, 54 + NY, X, 54 + NY, Ink("#141213"), 1.2); }
        foreach (var f in Frames()) { double a = f[0], b = f[1], c = f[2], d = f[3]; Facet("#faf9f9", a, b, c, b, c, d, a + 14, d, a, d - 14); Rect(a, b, c - a, 2, Ink("#8a0606")); }
        double cx = LR + 18, cy = 60, bx = rx, by = ry, r = 330 * rk; Clip(GL - 18, 60, LW + 36, 760 + LB, () => {
            Facet("#d9d6d8", bx - r, by, bx, by - r, bx, by); Facet("#ebe9ea", bx, by - r, bx + r, by, bx, by); Facet("#e3e0e2", bx, by + r, bx + r, by, bx, by); Dash("#141213", 1.2, false, bx - r, by, bx, by - r, bx + r, by); Dash("#14121388", 1.2, true, bx - r, by, bx, by + r, bx + r, by);
            Facet("#0a0a0a", cx - 104, cy + 34, cx, cy + 34, cx, cy + 138); Facet("#c8061a", cx - 52, cy + 34, cx, cy + 34, cx, cy + 86);
        }); Dash("#14121355", 1.2, true, DX, DT + 10, DE, DT + 10); Dash("#14121355", 1.2, true, DX, DT + DH + 26, DE, DT + DH + 26);
    }

    // ---------- Evolve: 테가 붉게 빛나는 판 ----------
    void StageEvolve(double x0, double y0, double w, double h) {
        double Y = y0 + h; Rect(x0, y0, w, h, Down_(y0, Y, "#0a0e12", "#07080a", "#0b0709")); var was = now; Set(new M32(now.a * 1.25, 0, 0, now.d, now.e + (x0 + w / 2) * now.a, now.f + (y0 + h / 2) * now.d));
        foreach (var v in new[] { new[] { h * 0.56, h * 0.13 }, new[] { h * 0.3, h * 0.07 } }) { double r = v[0], t = v[1]; double[] p = { 14, -(r - 14), r, 0, 14, r - 14, 14, r - 14 - t, r - t, 0, 14, -(r - 14 - t) }; for (int i = 1; i >= -1; i -= 2) { int m = i; IntPtr g = Shape(q => { for (int k = 0; k < 12; k += 2) q.L(p[k] * m, p[k + 1]); }, true); Paint1(g, Ink("#0e1114")); Edge1(g, Ink("#22272c"), 1.2); Marshal.Release(g); } } Set(was);
        if (bare) return; var all = Frames(); for (int i = 0; i < 7; i++) {   // 왼쪽은 제목만큼, 오른쪽은 짧게 솟은 판. 재생 버튼 자리만 위가 평평하다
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
        IntPtr pale = Down_(cy - h * 0.44, cy + h * 0.44, "#e6f0f3", "#d6e6ec"); Arrows(cx, cy, h * 0.27, h * 0.44, 3, -0.6, pale); Dot(cx, cy, h * 0.17, pale); if (bare) return; Rect(x0, y0, w, 52 - y0, Ink("#ffffff")); Rect(x0, 52, w, 2.4, Across(x0, X, "#ec2f66", "#ec2f66", "#0fa588")); if (NY > 0) { Rect(GM - 18, 57, X - GM + 18, NY - 5, Ink("#ffffff")); Rect(GM - 18, 52 + NY, X - GM + 18, 2, Ink("#0fa588")); }
        foreach (var f in Frames()) { Shadow(Poly8(f[0], f[1], f[2], f[3], 5, 14, 5, 14), 4.5 * scale, "#0b2f2950"); IntPtr g = PlateOf(f[0], f[1], f[2], f[3], 5, 14, 5, 14, 3); Paint1(g, Ink("#ffffff")); Edge1(g, Ink("#1b5a4e"), 1.5); Marshal.Release(g); }
    }

    // ---------- Time Traveler: 은색 틀에 끼운 검은 화면 ----------
    void StageTraveler(double x0, double y0, double w, double h) {
        double Y = y0 + h; Rect(x0, y0, w, h, Down_(y0, Y, "#06120d", "#030705", "#05140e")); string[] ink = { "#0b3a2a", "#0f5a41", "#168a62" }; var fr = V.F<FRect>(rt, 17);
        for (int lot = 0; lot < 3; lot++) { Ink(ink[lot]); double z = 1.6 + lot * 0.4; for (double y = 60 + NY - (bare ? 15 * Math.Floor((60 + NY - y0) / 15) : 0); y < Y; y += 15) for (double x = x0 + 8; x < x0 + w; x += 15) { double v = Math.Sin(x / 130 + Math.Sin(y / 95) * 1.6) * Math.Cos(y / 120 - x / 420); int k = (int)Math.Floor((v + 0.2) * 2.6); if (k >= 0 && Math.Min(2, k) == lot) { var q = new F4(x, y + v * 7, x + z, y + v * 7 + z); fr(rt, ref q, brush); } } }
        if (bare) return; var all = Frames(); double low = 0; foreach (var f in all) low = Math.Max(low, f[3]);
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
        Rect(x0, y0, w, h, Ink("#04102668")); if (bare) return; Rect(x0, y0, w, 52 - y0, Ink("#050c1b")); Rect(x0, 52, w, 1.8, Across(x0, x0 + w, "#2fd6ff", "#1f8fff", "#1f8fff40")); if (NY > 0) { Rect(GM - 18, 57, x0 + w - GM + 18, NY - 5, Ink("#050c1b")); Rect(GM - 18, 52 + NY, x0 + w - GM + 18, 1.8, Across(GM, x0 + w, "#2fd6ff", "#1f8fff40")); }
        var all = Frames(); double low = 0; foreach (var f in all) low = Math.Max(low, f[3]);
        for (int i = 0; i < 7; i++) {
            double a = all[i][0], b = all[i][1], c = all[i][2], d = low - all[i][3] < 12 ? low : all[i][3]; bool desk = i == 6; Shadow(Poly8(a, b, c, d, 0, 0, 14, 0), 5 * scale, "#1fa4ff38"); IntPtr g = desk ? PlateOf(a, b, c, d, 12, 12, 14, 14, 1) : PlateOf(a, b, c, d, 0, 0, 14, 0, 1); Paint1(g, Down_(b, d, "#0a1830", "#060e1e", "#050b18")); Edge1(g, Ink(desk ? "#2fb8f0" : "#1b4d80"), desk ? 1.8 : 1.2); Marshal.Release(g);
            if (desk) { Line(a + 15, d, c - 15, d, Ink("#ffe63c"), 2.4); continue; } Rect(a, b - 1, c - a, 2, Across(a, c, "#7fe9ff", "#2fa9ff", "#1f8fff60")); Rect(a, d - 1, c - a - 14, 2, Across(a, c - 14, "#2fd6ff", "#1f8fff60"));
        }
        double top = all[0][1] + 34, end = all[0][3] - 26, gx = all[0][2] - 9; Rect(gx - 2, top - 3, 7, end - top + 6, Ink("#030814")); for (double y = top; y + 5 <= end; y += 8) Rect(gx, y, 3, 5, Ink("#27c9f5"));   // 오른쪽 가장자리의 눈금 막대
    }

    // ---------- Ballers: 흰 차체와 줄무늬, 턴테이블 ----------
    void Kerb(double a, double c, double y, double h) { double s = 14; Clip(a, y, c - a, h, () => { Rect(a, y, c - a, h, Ink("#ffffff")); for (double x = a - s; x < c; x += 2 * s) Facet("#e8401c", x + h, y, x + s + h, y, x + s, y + h, x, y + h); }); }
    IntPtr Brushed() {   // 가로로 갈아 낸 쇠의 결. 작은 그림 한 장을 이어 깐다
        int n = 512; var px = new int[n * n]; double[] dark = Rgb("#5b666e"), white = Rgb("#ffffff"); for (int y = 0; y < n; y++) for (int at = 0, k = 0; at < n; k++) { double v = Rnd(y * 31 + k * 7); int e = k > 3 ? n : Math.Min(n, at + 60 + (int)(300 * Rnd(y * 17 + k * 13 + 5))), q = v < 0.5 ? Pack(dark, 1 - 2 * v) : Pack(white, Math.Min(1, 3 * (2 * v - 1))); for (int s = (int)(n * Rnd(y * 5 + 2)); at < e; at++) px[y * n + (at + s) % n] = q; }
        fixed (int* p = px) { IntPtr r = BmpBrush(p, n, n * 4, 1, 0, 0); V.F<SetI>(r, 8)(r, 1); V.F<SetI>(r, 9)(r, 1); return r; }
    }
    static double Rnd(int i) { double v = Math.Sin(i * 12.9898 + 4.137) * 43758.5453; return v - Math.Floor(v); }
    void Rivet(double x, double y, double r) { Dot(x + 0.5, y + 1, r + 0.8, Ink("#15181b40")); Dot(x, y, r, Ink("#b4bdc2")); Dot(x - r * 0.25, y - r * 0.25, r * 0.6, Ink("#ffffff")); Ellipse(x, y, r, Ink("#6d777d"), 0.8); }
    void StageBallers(double x0, double y0, double w, double h) {
        double Y = y0 + h, X = x0 + w, mid = x0 + w * 0.42, vy = y0 - h * 0.9; Rect(x0, y0, w, h, Down_(y0, Y, "#fbfcfc", "#eceff0", "#d9dee0")); Func<double, double, double> at = (k, y) => mid + k * w * (y - vy) / (Y - vy);
        double pw = w / 2, ph = h / 2; int row = 0;   // 큰 판 몇 장
        IntPtr grain = Brushed(); for (double v = y0; v < Y; v += ph, row++) for (double u = x0 - (row % 2) * pw / 2; u < X; u += pw) Rect(u, v, pw, ph, Slant(u, v, u + pw, v + ph, Rnd(row * 9 + (int)(u / 50)) < 0.5 ? new[] { "#ffffff", "#e3e8ea", "#f6f8f9", "#d3dadd" } : new[] { "#f1f4f5", "#fbfcfc", "#d9dfe2", "#eef1f3" })); V.F<SetF>(grain, 4)(grain, 0.16f); Rect(x0, y0, w, h, grain); V.F<SetF>(grain, 4)(grain, 0.065f);
        Action<string, double, double> band = (c, a, b) => Facet(c, x0 + w * a + h * 0.42, y0, x0 + w * b + h * 0.42, y0, x0 + w * b - h * 0.42, Y, x0 + w * a - h * 0.42, Y); band("#ffffff", 0.41, 0.63); band("#00866a", 0.42, 0.5); band("#15181b", 0.505, 0.515); band("#e8401c", 0.52, 0.585); row = 0;
        for (double v = y0; v < Y; v += ph, row++) { Rect(x0, v - 0.8, w, 1.6, Ink("#8f9aa0")); Rect(x0, v + 0.8, w, 1, Ink("#ffffff")); for (double u = x0 - (row % 2) * pw / 2; u < X; u += pw) { Rect(u - 0.8, v, 1.6, ph, Ink("#8f9aa0")); Rect(u + 0.8, v, 1, ph, Ink("#ffffff")); for (int k = 0; k < 4; k++) Rivet(k % 2 == 0 ? u + 16 : u + pw - 16, k < 2 ? v + 16 : v + ph - 16, 4); } }
        if (bare) return; Rect(x0, y0, w, 51 - y0, Down_(y0, 51, "#ffffff", "#e9edef")); Rect(x0, 51, w, 2.6, Across(x0, X, "#e8401c", "#e8401c", "#15181b", "#00866a", "#00866a")); if (NY > 0) { Rect(GM - 18, 57, X - GM + 18, NY - 6, Ink("#f6f8f8")); Rect(GM - 18, 51 + NY, X - GM + 18, 2.2, Ink("#00866a")); }
        var all = Frames(); double low = 0; foreach (var f in all) low = Math.Max(low, f[3]);
        for (int i = 0; i < 7; i++) {
            double a = all[i][0], b = all[i][1], c = all[i][2], d = low - all[i][3] < 12 ? low : all[i][3], n = 16; bool desk = i == 6; double[] cut = { 4, desk ? 4 : all[i][5] > 0 ? n : 4, desk ? 4 : all[i][6] > 0 ? n : 4, desk ? 4 : all[i][7] > 0 ? n : 4 };
            Shadow(Poly8(a, b + 2, c, d + 2, cut[0], cut[1], cut[2], cut[3]), 4.5 * scale, "#15181b48"); IntPtr g = PlateOf(a, b, c, d, cut[0], cut[1], cut[2], cut[3], 1); Paint1(g, Slant(a, b, c, d, "#ffffff", "#eff2f3", "#fbfcfc", "#e4e9eb", "#f6f8f8")); Paint1(g, grain); Edge1(g, Ink("#ffffff"), 4.4); Edge1(g, Ink("#23282d"), 1.6); Marshal.Release(g);
            if (cut[1] == n) Facet("#e8401c", c - n - 11, b + 0.8, c - n - 5, b + 0.8, c - 0.8, b + n + 5, c - 0.8, b + n + 11); if (cut[2] == n) Facet("#00866a", c - n - 11, d - 0.8, c - n - 5, d - 0.8, c - 0.8, d - n - 5, c - 0.8, d - n - 11);
            if (!desk) { if (cut[3] < n) Rivet(a + 8.5, d - 8.5, 2.8); if (cut[2] < n) Rivet(c - 8.5, d - 8.5, 2.8); }
            if (desk) Kerb(a + 4.5, c - 4.5, d - 5.4, 4.6);
        } Marshal.Release(grain);
    }
    void Deck() {   // 판 위에 놓이는 톤암
        double px_ = CX + 214, py = CY - 214, hx = CX + 172, hy = CY + 66, l = Math.Sqrt((hx - px_) * (hx - px_) + (hy - py) * (hy - py)), dx = (hx - px_) / l, dy = (hy - py) / l;
        Dot(px_ + 1, py + 3, 35, Ink("#15181b30")); Dot(px_, py, 33, Slant(px_ - 24, py - 24, px_ + 24, py + 24, "#ffffff", "#c3cacf", "#8f979d")); Ellipse(px_, py, 33, Ink("#23282d"), 1.4); Dot(px_, py, 23, Ink("#1b1f23"));
        Line(px_ + 4, py + 5, hx + 4, hy + 5, Ink("#00000048"), 7); Line(px_ - dx * 47, py - dy * 47, px_ - dx * 22, py - dy * 22, Ink("#15181b"), 21); Line(px_ - dx * 34, py - dy * 34, px_ - dx * 30, py - dy * 30, Ink("#e8401c"), 21); Line(px_ - dx * 24, py - dy * 24, hx, hy, Ink("#4a5258"), 7.6); Line(px_ - dx * 24, py - dy * 24, hx, hy, Ink("#d9dee1"), 5.2); Line(px_ - dx * 24 - 0.9, py - dy * 24, hx - 0.9, hy, Ink("#ffffff"), 1.6);
        Dot(px_, py, 12, Ink("#e8401c")); Dot(px_, py, 5, Ink("#ffffff")); double c = Math.Cos(0.36), s = Math.Sin(0.36), ex = dx * c - dy * s, ey = dx * s + dy * c; Func<double, double, F2> sh = (u, k) => new F2(hx + ex * u - ey * k, hy + ey * u + ex * k); Action<string, double[]> box = (ink, z) => Fill(w => { for (int i = 0; i < z.Length; i += 2) { F2 o = sh(z[i], z[i + 1]); w.L(o.x, o.y); } }, Ink(ink));
        box("#15181b", new double[] { -5, -5, 4, -9.5, 36, -9.5, 39, -6, 39, 6, 36, 9.5, 4, 9.5, -5, 5 }); box("#e8401c", new double[] { 7, -7, 34, -7, 36, -5, 36, 5, 34, 7, 7, 7 }); box("#ffffff", new double[] { 26, -7, 30, -7, 30, 7, 26, 7 });
    }

    // ---------- Nihil: 검은 화면에 은빛 광택의 금속판 ----------
    void Star(double x, double y, double r, double al) {   // 가로로 길고 세로로 짧은 별빛
        IntPtr b = Radial(x, y, r * 0.5, new[] { 0, 0.3, 1 }, "#ffffff", "#ffffff40", "#ffffff00"); V.F<SetF>(b, 4)(b, (float)(0.8 * al)); Dot(x, y, r * 0.5, b); Marshal.Release(b); Action<double, double> ray = (a, c) => Facet_(Ink("#ffffff", al), x - a, y, x, y - c, x + a, y, x, y + c); ray(r, 0.8); ray(0.8, r * 0.62);
    }
    void Facet_(IntPtr br, params double[] p) { Fill(q => { for (int i = 0; i < p.Length; i += 2) q.L(p[i], p[i + 1]); }, br); }
    void Beam(double a, double z, double y, double at, double al) {   // 양 끝이 사라지는 선과 그 위의 작은 별빛 하나
        IntPtr b = GradStops(a, 0, z, 0, new[] { 0, Clamp((at - a) / (z - a), 0.02, 0.98), 1 }, "#ffffff00", "#ffffff", "#ffffff08"); V.F<SetF>(b, 4)(b, (float)(0.55 * al)); Rect(a, y - 0.5, z - a, 1, b); V.F<SetF>(b, 4)(b, 1); Star(at, y, 13, al);
    }
    // 붓으로 쓴 한자. 획마다 (x, y, 굵기)의 점들이고 크기는 100. 글꼴을 쓰지 않아 어느 PC에서나 같다
    static readonly string MU = "40 3 5 34 16 6 24 29 3.5 15 38 1|34 19 4 60 14 4.5 76 11 6 80 13 3|18 42 3.5 50 37 4 80 33 5.5 86 35 3|3 68 5 20 65 4.5 55 60 4.5 88 56 7 97 60 3|28 27 5 31 45 4.5 33 63 4|43 19 5 44 40 4.5 45 61 4|57 17 5 56 40 4.5 55 60 4|72 15 6 69 38 5 66 58 4|24 73 3 19 84 6 13 93 8 11 97 4|38 74 2 42 82 6 45 91 7 43 94 3|56 72 2 62 80 6 67 89 7 65 92 3|75 69 2 84 76 7 92 85 9 92 92 4";
    // 제목 글자. 한자와 같은 붓 획이고, 맨 앞의 수는 글자의 너비, 높이는 100
    static readonly Dictionary<char, string> PEN = new Dictionary<char, string> { { 'A', "92 50 0 9 40 36 11 24 72 9 2 101 3|46 14 5 58 46 10 74 78 14 92 100 5" }, { 'B', "78 8 0 13 8 12 10 8 60 10 8 100 7|8 3 6 42 3 8 62 24 13 42 47 8 14 48 6|38 47 6 60 54 10 70 74 14 46 98 9 8 98 6" }, { 'C', "90 84 16 14 62 2 7 30 10 9 7 50 13 30 90 10 60 98 8 86 82 3" }, { 'D', "92 8 0 13 8 12 10 8 60 10 8 100 7|8 3 6 42 4 8 76 24 12 84 52 14 70 82 11 40 98 8 8 98 6" }, { 'E', "76 4 4 6 38 3 7 62 2 9 72 1 14|10 51 6 37 50 7 54 49 9 64 48 14|2 98 6 38 97 7 64 96 9 74 95 14" }, { 'F', "72 8 0 13 8 12 10 8 60 10 8 100 7|8 4 6 38 3 7 58 2 9 68 1 14|16 50 6 38 49 7 50 48 9 60 47 14" }, { 'G', "94 82 14 14 60 2 7 30 10 9 7 50 13 30 90 10 60 98 8 82 88 7|52 56 6 70 55 7 78 54 9 88 53 14|82 56 12 82 76 11 82 102 6" }, { 'H', "90 8 0 13 8 12 10 8 60 10 8 100 7|80 0 13 80 12 10 80 60 10 80 100 7|18 50 6 44 49 7 72 48 6" }, { 'I', "16 8 0 13 8 12 10 8 60 10 8 100 7" }, { 'J', "58 48 0 13 48 50 10 42 84 9 24 99 7 2 96 3" }, { 'K', "84 8 0 13 8 12 10 8 60 10 8 100 7|78 0 12 52 34 8 20 56 3|34 46 5 54 70 11 82 100 14" }, { 'L', "70 8 0 13 8 12 10 8 60 10 8 100 7|8 98 7 34 98 8 58 97 10 68 95 14" }, { 'M', "108 14 0 12 12 50 10 4 101 5|18 6 6 38 46 10 54 78 11|90 0 11 72 42 8 54 78 4|92 0 10 96 50 12 102 101 9" }, { 'N', "90 8 0 13 8 12 10 8 60 10 8 100 7|12 4 7 44 50 11 80 98 12|80 0 12 80 50 10 80 96 6" }, { 'O', "102 58 1 4 26 10 9 7 48 13 24 88 12 52 99 9 82 84 9 94 50 13 78 14 10 66 5 4" }, { 'P', "76 8 0 13 8 12 10 8 60 10 8 100 7|8 3 6 44 3 8 68 27 14 44 53 9 18 54 4" }, { 'Q', "104 58 1 4 26 10 9 7 48 13 24 88 12 52 99 9 82 84 9 94 50 13 78 14 10 66 5 4|60 70 5 78 88 11 98 104 6" }, { 'R', "84 8 0 13 8 12 10 8 60 10 8 100 7|8 3 6 44 3 8 68 26 14 44 51 9 18 52 4|38 54 5 58 76 11 82 101 14" }, { 'S', "76 70 14 13 46 1 8 18 10 10 12 30 13 38 50 12 66 70 14 56 92 10 30 99 8 4 86 4" }, { 'T', "84 2 5 6 40 4 7 70 3 9 82 1 14|42 6 9 42 50 10 42 101 7" }, { 'U', "90 8 0 13 8 50 10 20 88 10 44 99 8 70 88 7 80 70 6|80 0 13 80 50 10 80 101 7" }, { 'V', "90 4 0 13 24 50 11 45 100 7|88 0 11 66 50 9 45 100 5" }, { 'W', "128 4 0 12 20 52 11 36 100 6|64 8 7 50 56 8 36 100 5|64 8 8 78 56 11 92 100 6|124 0 11 108 52 9 92 100 5" }, { 'X', "86 6 0 12 42 50 12 82 100 14|80 0 11 44 50 8 3 101 4" }, { 'Y', "86 4 0 13 24 28 10 43 50 7|82 0 13 62 28 9 43 50 6|43 50 9 43 76 10 43 101 7" }, { 'Z', "80 6 4 6 40 3 7 64 2 9 74 1 14|72 4 8 40 52 9 6 98 5|4 98 6 41 97 7 68 96 9 78 95 14" }, { '&', "92 80 100 6 50 70 11 22 28 11 40 3 8 54 20 9 20 60 10 14 88 11 44 99 9 80 56 4" }, { '1', "44 4 22 5 16 12 9 26 1 13|26 2 11 26 50 11 25 101 8" }, { '2', "72 8 20 7 28 2 9 54 12 13 50 44 10 26 76 8 4 97 6|4 97 7 36 96 10 70 91 14" }, { '3', "70 8 12 7 32 1 9 54 16 12 42 40 8 22 47 5|24 46 6 50 52 10 62 74 13 40 98 10 4 92 5" }, { '4', "82 50 0 11 28 40 9 4 68 7|4 68 7 40 68 9 78 63 13|58 34 9 57 70 12 57 102 8" }, { '?', "62 6 18 8 30 1 9 54 20 13 30 52 9 28 70 6|28 92 12 28 98 12" }, { '-', "50 6 54 8 40 53 10" }, { ' ', "40" } };
    double PenWide(string s, double cap, double sp) { double w = 0; foreach (char c in s.ToUpperInvariant()) { string v; if (!PEN.TryGetValue(c, out v)) return -1; w += double.Parse(v.Split(' ')[0], inv) * cap / 100 + sp; } return w - sp; }
    static readonly Dictionary<char, List<double[]>> CUT = new Dictionary<char, List<double[]>>();
    static List<double[]> Cut(char c) {   // 획마다 둘레의 점들. 한 번만 만든다
        List<double[]> all; if (CUT.TryGetValue(c, out all)) return all; all = new List<double[]>(); string v = PEN[c]; int cut = v.IndexOf(' ');
        if (cut > 0) foreach (var one in v.Substring(cut + 1).Split('|')) {
            var a = one.Split(' ').Select(q => double.Parse(q, inv)).ToArray(); int n = a.Length / 3; var o = new List<double[]>(); Func<int, int, double> g = (i, e) => a[3 * Math.Max(0, Math.Min(n - 1, i)) + e];
            for (int i = 0; i < n - 1; i++) for (int j = i == 0 ? 0 : 1; j <= 8; j++) { double u = j / 8.0; Func<int, double> f = e => { double p = g(i - 1, e), b = g(i, e), z = g(i + 1, e), d = g(i + 2, e); return b + 0.5 * u * (z - p + u * (2 * p - 5 * b + 4 * z - d + u * (3 * (b - z) + d - p))); }; o.Add(new[] { f(0), f(1), Math.Max(1, f(2)) * 0.6 }); }
            var l = new List<double>(); var r = new List<double[]>(); for (int i = 0; i < o.Count; i++) { var p = o[Math.Max(0, i - 1)]; var z = o[Math.Min(o.Count - 1, i + 1)]; double dx = z[0] - p[0], dy = z[1] - p[1], h = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy)), w = o[i][2]; l.Add(o[i][0] - dy / h * w); l.Add(o[i][1] + dx / h * w); r.Add(new[] { o[i][0] + dy / h * w, o[i][1] - dx / h * w }); }
            r.Reverse(); foreach (var p in r) l.AddRange(p); all.Add(l.ToArray());
        }
        return CUT[c] = all;
    }
    void Pen(string s, double x, double y, double cap, IntPtr br, double sp) {
        double k = cap / 100; foreach (char c in s.ToUpperInvariant()) { double at = x; foreach (var l in Cut(c)) Fill(q => { for (int i = 0; i < l.Length; i += 2) q.L(at + l[i] * k, y - cap + l[i + 1] * k); }, br); x += double.Parse(PEN[c].Split(' ')[0], inv) * k + sp; }
    }
    // 비트 섹션의 선: 먹으로 한 번에 그은 원. 여러 가닥의 털이 겹쳐 굵은 획이 되고, 끝에서는 가닥마다 다른 자리에서 갈라져 마른다
    void Hair(Way q, double r, double a, double z, Func<double, double> half) {
        if (z - a < 0.004) return; int n = Math.Max(6, (int)((z - a) * 16)); var p = stackalloc F2[2 * n + 2]; for (int j = 0; j <= n; j++) { double v = a + (z - a) * j / n, h = half(v), c = Math.Cos(v), s = Math.Sin(v); p[j] = new F2(CX + c * (r + h), CY + s * (r + h)); p[2 * n + 1 - j] = new F2(CX + c * (r - h), CY + s * (r - h)); }
        q.End(true); q.M(p[0].x, p[0].y); V.F<AddLs>(q.s, 6)(q.s, p + 1, 2 * n + 1);
    }
    void Hairs(double al, IntPtr br, Action<Way, int> one) { if (al > 0.995) Fill(q => { for (int i = 0; i < HAIRR.Length; i++) one(q, i); }, br); else for (int i = 0; i < HAIRR.Length; i++) { int k = i; Fill(q => one(q, k), br); } }   // 다 켜졌을 때는 한 획을 한 번에 칠한다
    static readonly double[] HAIRR = { 0, -2.7, 2.6, -4.6, 4.5, 1.2, -1.4 }, HAIRW = { 2.6, 1.5, 1.6, 0.8, 0.7, 1.1, 1.0 }, HAIRS = { 0, 0.05, 0.02, 0.11, 0.08, 0.03, 0.01 }, HAIRE = { 0.16, 0.42, 0.3, 0.75, 0.6, 0.05, 0 };
    void Sumi(double r, double a, double z, double size, double dry, string ink, double al, bool back) {   // a에서 눌러 z로 빼는 획. back이면 거꾸로
        double len = z - a; if (len < 0.01) return; Hairs(al, Ink(ink, al), (g, i) => {
            double s = Math.Min(len * 0.3, HAIRS[i]), e = Math.Min(len * 0.62 * HAIRE[i] / 0.75, dry * HAIRE[i]), lo = back ? a + e : a + s, hi = back ? z - s : z - e, w = HAIRW[i] * size, off = HAIRR[i] * size;
            Hair(g, r + off, lo, hi, v => { double p = back ? hi - v : v - lo, q = back ? v - lo : hi - v; return w * Math.Sqrt(Math.Min(1, p / 0.05)) * (0.5 + 0.5 * Math.Exp(-p / 1.3)) * Math.Min(1, 0.12 + q / Math.Min(0.55, len * 0.5)); });
        });
    }
    void Enso(double top, double end, double tail) {   // 네 박을 도는 큰 획: 위에서 눌러 시작하고, 지금 자리의 뒤는 더 밝다
        double al = lines; Sumi(236, top, end, 1, 0.55, "#ffffff", (beatTail ? 0.42 : 0.95) * al, false); if (!beatTail) return; double a = Math.Max(top, end - tail); IntPtr br = Ink("#ffffff", al);
        Hairs(al, br, (g, i) => { double w = HAIRW[i], from = a + (end - a) * Math.Min(0.8, HAIRE[i] * 0.9); Hair(g, 236 + HAIRR[i] * 0.8, from, end, v => w * (v - from) / (end - from + 1e-6)); });
        var tip = Polar(end, 236); Note_(tip.x, tip.y);
    }
    static void Brush_(Graphics g, string s, double k, double dx, double dy) {
        foreach (var one in s.Split('|')) {
            var v = one.Split(' ').Select(q => double.Parse(q, inv)).ToArray(); int n = v.Length / 3; Func<int, int, double> at = (i, c) => v[3 * Math.Max(0, Math.Min(n - 1, i)) + c];
            for (int i = 0; i < n - 1; i++) { int steps = Math.Max(4, (int)(Math.Sqrt(Math.Pow(at(i + 1, 0) - at(i, 0), 2) + Math.Pow(at(i + 1, 1) - at(i, 1), 2)) * k)); for (int j = 0; j <= steps; j++) { double u = j / (double)steps; Func<int, double> f = c => { double a = at(i - 1, c), b = at(i, c), e = at(i + 1, c), d = at(i + 2, c); return b + 0.5 * u * (e - a + u * (2 * a - 5 * b + 4 * e - d + u * (3 * (b - e) + d - a))); }; double r = Math.Max(0.4, f(2) * 0.46) * k; g.FillEllipse(Brushes.White, (float)(dx + f(0) * k - r), (float)(dy + f(1) * k - r * 0.9), (float)(2 * r), (float)(1.8 * r)); } }
        }
    }
    IntPtr Threads(int seed, string color, double sharp) {   // 가로로 촘촘히 밝기가 다른 붓. 세로 결이 된다
        int n = 110; var at = new double[n]; var cs = new string[n]; for (int i = 0; i < n; i++) { at[i] = i / (n - 1.0); cs[i] = color + ((int)(255 * Math.Pow(0.55 * Rnd(seed * 131 + i) + 0.45 * Rnd(seed * 131 + 5000 + i / 5), sharp))).ToString("x2"); } return GradStops(-112, 0, 112, 0, at, cs);
    }
    IntPtr LogoGlow(double k, int w, int h, bool disc) {
        var a = new float[w * h]; using (var bm = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) {
            using (var g = Graphics.FromImage(bm)) using (var pen = new Pen(Color.White, 5)) {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TranslateTransform(w / 2f, h / 2f); g.ScaleTransform((float)k, (float)k); pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round; Action<float[]> line = q => g.DrawLines(pen, Enumerable.Range(0, q.Length / 2).Select(n => new PointF(q[2 * n], q[2 * n + 1])).ToArray());
                line(new[] { -74f, -91, -10, -91 }); line(new[] { -42f, -91, -42, -41 }); line(new[] { -98f, 25, -98, -25, -10, 25, -10, -25 }); line(new[] { 98f, -25, 18, -25, 10, -17, 10, 17, 18, 25, 98, 25 }); line(new[] { 10f, 0, 84, 0 }); line(new[] { -74f, 41, -74, 91 }); line(new[] { -10f, 41, -74, 66, -10, 91 });
                foreach (float y in new[] { -91f, 41 }) { g.DrawArc(pen, 10, y, 50, 50, 90, 180); g.DrawArc(pen, 24, y, 50, 50, 270, 180); line(new[] { 35f, y, 49, y }); line(new[] { 35f, y + 50, 49, y + 50 }); }
            }
            var d = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); for (int y = 0; y < h; y++) { byte* q = (byte*)d.Scan0 + y * d.Stride; for (int x = 0; x < w; x++) a[y * w + x] = q[4 * x + 3] / 255f; } bm.UnlockBits(d);
        }
        Func<double, int, bool, float[]> blur = (r, times, wide) => { var v = (float[])a.Clone(); var tmp = new float[Math.Max(w, h)]; for (int i = 0; i < times; i++) { for (int x = 0; x < w; x++) Box1(v, x, w, h, (int)(r * k), tmp); if (wide) for (int y = 0; y < h; y++) Box1(v, y * w, 1, w, (int)(r * k), tmp); } return v; };
        float[] near = blur(22, 3, false), far = blur(62, 3, false), halo = blur(5, 3, true); var px = new int[w * h]; double[] white = Rgb("#ffffff"); Func<double, int, double> soft = (v, s) => { int i = (int)Math.Floor(v); double u = v - i; u = u * u * (3 - 2 * u); return Rnd(s + i) * (1 - u) + Rnd(s + i + 1) * u; };
        for (int x = 0; x < w; x++) { double q = x / k, f = 0.25 + 0.75 * Math.Pow(0.5 * soft(q / 1.7, 700) + 0.5 * soft(q / 7, 1900), 1.5), l = soft(q / 5, 3100); for (int y = 0; y < h; y++) { int o = y * w + x; double v = 0.19 * f * (0.7 * Math.Sqrt(Math.Max(0, near[o])) + (0.35 + 0.65 * l) * Math.Sqrt(Math.Max(0, far[o]))) + 0.2 * halo[o]; if (disc) { double dx = (x - w / 2) / k, dy = (y - h / 2) / k; v *= Clamp((156 - Math.Sqrt(dx * dx + dy * dy)) / 50, 0, 1); } if (v > 0.002) px[o] = Pack(white, Math.Min(0.75, v)); } }
        IntPtr img; fixed (int* n = px) img = Bmp(n, w, h, w * 4); return img;
    }
    IntPtr logoGlow; double logoK;
    void SilverLogo(bool disc) {   // 은빛 이름: 획마다 위아래로 번지는 희끗한 세로 빛, 옅은 후광, 은빛 결. disc는 커버 자리의 둥근 판 안에만
        var was = now; double k = Math.Sqrt(was.a * was.a + was.b * was.b), e = 1 / k; int w = (int)(300 * k), h = (int)(560 * k); if (disc && (logoGlow == IntPtr.Zero || logoK != k)) { Drop(ref logoGlow); logoGlow = LogoGlow(k, w, h, true); logoK = k; }
        IntPtr img = disc ? logoGlow : LogoGlow(k, w, h, false); Image_(img, new F4(-w / 2 * e, -h / 2 * e, (w - w / 2) * e, (h - h / 2) * e), new F4(0, 0, w, h)); if (!disc) Marshal.Release(img);
        Action<IntPtr, double, double> both = (br, wide, al) => { V.F<SetF>(br, 4)(br, (float)al); Stroke(q => { Logo(q, false); Logo(q, true); }, br, wide, joined); V.F<SetF>(br, 4)(br, 1); };
        both(GradStops(-20, -96, 20, 96, new[] { 0, 0.1, 0.2, 0.3, 0.36, 0.46, 0.56, 0.64, 0.7, 0.8, 0.9, 1 }, "#ffffff", "#f4f4f4", "#a2a2a2", "#e8e8e8", "#ffffff", "#dcdcdc", "#8e8e8e", "#e2e2e2", "#ffffff", "#c8c8c8", "#8a8a8a", "#f6f6f6"), 5, 1); both(Threads(9, "#000000", 1.6), 5, 0.5);
        V.F<SetF>(Ink("#ffffff"), 4)(Ink("#ffffff"), 1); Set(new M32(was.a, was.b, was.c, was.d, was.e - 0.7 * was.a - 1.3 * was.c, was.f - 0.7 * was.b - 1.3 * was.d)); both(Ink("#ffffff"), 0.9, 0.55); Set(was);
    }
    void Emblem(double cx, double cy, double size) {   // BEAT 섹션 오른쪽 위의 작은 은빛 한자와, 획에서 위아래로 뻗는 빛
        double k = now.a; int w = (int)(size * k * 1.3), h = (int)(size * k * 3.6); if (w < 4 || (long)w * h > 40000000) return; var a = new float[w * h];
        using (var bm = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) {
            using (var g = Graphics.FromImage(bm)) { g.SmoothingMode = SmoothingMode.AntiAlias; Brush_(g, MU, size * k / 100, (w - size * k) / 2, (h - size * k) / 2); }
            var d = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); for (int y = 0; y < h; y++) { byte* q = (byte*)d.Scan0 + y * d.Stride; for (int x = 0; x < w; x++) a[y * w + x] = q[4 * x + 3] / 255f; } bm.UnlockBits(d);
        }
        var v = (float[])a.Clone(); var t = new float[h]; for (int i = 0; i < 2; i++) for (int x = 0; x < w; x++) Box1(v, x, w, h, (int)(size * k * 0.6), t); var px = new int[w * h]; double top = (h - size * k) / 2;
        for (int y = 0; y < h; y++) { double u = Clamp((y - top) / (size * k), 0, 1), s = u < 0.45 ? 255 - 35 * u / 0.45 : u < 0.55 ? 220 - 50 * (u - 0.45) / 0.1 : 170 + 85 * (u - 0.55) / 0.45; for (int x = 0; x < w; x++) { double f = Math.Min(1, 2.1 * a[y * w + x]), g = 0.4 * v[y * w + x] * (1 - f), z = f + g; if (z > 0.002) { double c = (f * s + g * 255) / z; px[y * w + x] = Pack(new[] { c, c, c }, Math.Min(1, z)); } } }
        IntPtr img; fixed (int* q = px) img = Bmp(q, w, h, w * 4); Image_(img, new F4(cx - w / k / 2, cy - h / k / 2, cx + w / k / 2, cy + h / k / 2), new F4(0, 0, w, h)); Marshal.Release(img);
    }
    IntPtr Satin() {   // 세로로 곱게 갈아 낸 검은 쇠의 결. 작은 그림 한 장을 이어 깐다
        if (paper != IntPtr.Zero) { Marshal.AddRef(paper); return paper; } int n = 512; var px = new int[n * n]; double[] dark = Rgb("#000000"), white = Rgb("#ffffff"); for (int x = 0; x < n; x++) for (int at = 0, k = 0; at < n; k++) { double v = 0.6 * Rnd(x * 31) + 0.4 * Rnd(x * 31 + k * 7 + 3); int e = k > 3 ? n : Math.Min(n, at + 80 + (int)(300 * Rnd(x * 17 + k * 13 + 5))), q = v < 0.5 ? Pack(dark, 1 - 2 * v) : Pack(white, 2 * v - 1); for (int s = (int)(n * Rnd(x * 5 + 2)); at < e; at++) px[(at + s) % n * n + x] = q; }
        fixed (int* p = px) { IntPtr r = BmpBrush(p, n, n * 4, 1, 0, 0); V.F<SetI>(r, 8)(r, 1); V.F<SetI>(r, 9)(r, 1); if (light) { paper = r; Marshal.AddRef(r); } return r; }
    }
    void Slab(double a, double b, double c, double d, IntPtr grain) {   // 솟아오른 판: 그림자, 결, 은빛 모서리, 안쪽의 밝은 윗변과 어두운 밑변
        double lw = c - a, lh = d - b; Shadow(Poly8(a - 1, b + 3, c + 1, d + 5, 3, 3, 3, 3), 6 * scale, "#000000"); IntPtr g = PlateOf(a, b, c, d, 4, 4, 4, 4, 2); double m = Math.Min(lw, lh) * 0.9 + 60;
        Paint1(g, Down_(b, d, "#242424", "#191919", "#141414", "#101010")); Paint1(g, grain); Paint1(g, GradStops(a, b, a + m, b + m, new[] { 0, 0.32, 0.5, 0.62, 1 }, "#ffffff16", "#ffffff06", "#ffffff12", "#ffffff02", "#ffffff00"));
        Edge1(g, Ink("#000000"), 4); Edge1(g, GradStops(a, b, c, d, new[] { 0, 0.1, 0.24, 0.38, 0.52, 0.66, 0.84, 1 }, "#ffffff", "#b8b8b8", "#4c4c4c", "#9c9c9c", "#3a3a3a", "#6c6c6c", "#2e2e2e", "#d0d0d0"), 1.7); Marshal.Release(g);
        g = PlateOf(a + 1.9, b + 1.9, c - 1.9, d - 1.9, 3, 3, 3, 3, 2); Edge1(g, GradStops(0, b, 0, d, new[] { 0, Math.Min(0.3, 30 / lh), 0.7, 1 }, "#ffffff66", "#ffffff14", "#00000000", "#000000b0"), 1.2); Marshal.Release(g);
    }
    void Veil(double a, double b, double c, double d, double cx, double cy, double wide, double tall, int seed, double al) {   // 글자 뒤로 번지는 희끗한 세로 빛. (a, b)~(c, d) 안에만 그린다
        double k = now.a; a = Math.Max(a, cx - wide); c = Math.Min(c, cx + wide); int w = (int)((c - a) * k), h = (int)((d - b) * k); if (w < 2 || h < 2) return; var px = new int[w * h]; double[] white = Rgb("#ffffff"); Func<double, int, double> soft = (v, s) => { int i = (int)Math.Floor(v); double u = v - i; u = u * u * (3 - 2 * u); return Rnd(seed * 97 + s + i) * (1 - u) + Rnd(seed * 97 + s + i + 1) * u; };
        for (int x = 0; x < w; x++) {
            double q = a + x / k - cx, e = Math.Abs(q) / wide, v = soft((q + 2000) / 11, 0), f = soft((q + 2000) / 2.6, 5000), s = Math.Pow(0.62 * v + 0.38 * f, 2.2) * Math.Pow(1 - e * e, 2) * al, mid = cy + (soft((q + 2000) / 17, 9000) - 0.5) * tall * 0.35, len = tall * (0.45 + 0.55 * soft((q + 2000) / 7, 13000));
            for (int y = 0; y < h; y++) { double g = Math.Abs(b + y / k - mid) / len; if (g < 1) { g = 1 - g * g; px[y * w + x] = Pack(white, Math.Min(1, s * g * g)); } }
        }
        IntPtr img; fixed (int* n = px) img = Bmp(n, w, h, w * 4); Image_(img, new F4(a, b, a + w / k, b + h / k), new F4(0, 0, w, h)); Marshal.Release(img);
    }
    void StageNihil(double x0, double y0, double w, double h) {
        double X = x0 + w, Y = y0 + h; IntPtr grain = Satin(); Rect(x0, y0, w, h, Down_(y0, Y, "#0c0c0c", "#070707", "#0a0a0a")); V.F<SetF>(grain, 4)(grain, 0.022f); Rect(x0, y0, w, h, grain); if (bare) { Marshal.Release(grain); return; } V.F<SetF>(grain, 4)(grain, 0.032f);
        Beam(x0, X, 51.5, x0 + w * 0.5, 0.7); if (NY > 0) Beam(GM - 18, X, 51.5 + NY, GM + 60, 0.5); var all = Frames(); double low = 0; foreach (var f in all) low = Math.Max(low, f[3]);
        for (int i = 0; i < 7; i++) { double a = all[i][0], b = all[i][1], c = all[i][2], d = low - all[i][3] < 12 ? low : all[i][3]; Slab(a, b, c, d, grain); }
        for (int i = 0; i < 7; i++) if (all[i][3] - all[i][1] > 150) Veil(all[i][0] + 2, all[i][1] + 2, all[i][2] - 2, all[i][3] - 2, all[i][0] + 118, all[i][1] + 14, 130, 74, i + 3, 0.33);
        Veil(all[0][0] + 2, all[0][1] + 26, all[0][2] - 2, all[0][3] - 2, rx, ry, 250 * rk, 372 * rk, 1, 0.62);
        Star(all[0][2] - 60, all[0][1], 34, 0.9); Star(all[3][2] - 90, all[3][3], 30, 0.7); Emblem(all[0][2] - 31, all[0][1] + 48, 34); Marshal.Release(grain);
    }

    // ---------- 숲 테마의 도구 ----------
    void Marks(string ground, string edge) { for (int i = 0; i < 4; i++) { double nx = i == 1 ? CX + 262 : i == 3 ? CX - 262 : CX, ny = (i == 0 ? CY - 255 : i == 2 ? CY + 269 : CY + 7) - 7; Dot(nx, ny, 13.4, Ink(edge)); Dot(nx, ny, 12, Ink(ground)); } }
    // ---------- 숲: 종이판과 덩굴, 숲이 보이는 아치 창 ----------
    void Leaf(double x, double y, double a, double len, string c) {
        double cs = Math.Cos(a), sn = Math.Sin(a); Func<double, double, F2> at = (u, v) => new F2(x + (cs * u - sn * v) * len, y + (sn * u + cs * v) * len); Fill(w => { for (int s = 1; s >= -1; s -= 2) for (int i = 0; i <= 8; i++) { double u = s > 0 ? i / 8.0 : 1 - i / 8.0; F2 p = at(u, s * 0.24 * Math.Sin(PI * Math.Pow(u, 0.8))); w.L(p.x, p.y); } }, Ink(c)); F2 q = at(0.85, 0); Line(x, y, q.x, q.y, Ink("#fffdf680"), Math.Max(0.6, len / 26));
    }
    void Vine(double a, double z, double y) {
        if (z - a < 24) return; Func<double, double> at = v => y + 2.2 * Math.Sin((v - a) / 17); Stroke(w => { for (double v = a; v <= z; v += 3) w.L(v, at(v)); }, Across(a, z, "#475939", "#475939", "#47593950"), 1.1, IntPtr.Zero); int i = 0;
        for (double v = a + 9; v < Math.Min(z - 8, a + 150); v += 13, i++) Leaf(v, at(v), i % 2 == 0 ? -0.75 : 0.75, 9.5 - i * 0.35, i % 4 == 3 ? "#d9992b" : i % 2 == 0 ? "#299847" : "#81b74a");
    }
    IntPtr LeafKey(double w, double h) { double r = Math.Min(w, h) * 1.15, s = 3; return Shape(q => { q.M(-w + r, -h); q.Turn(w, -h, w, h, s); q.Turn(w, h, -w, h, r); q.Turn(-w, h, -w, -h, s); q.Turn(-w, -h, w, -h, r); }, true); }
    static double[] Smooth(double[] p) {   // 점들을 부드럽게 잇는 닫힌 곡선
        int n = p.Length / 2; var o = new List<double>(); for (int i = 0; i < n; i++) for (int k = 0; k < 7; k++) { double s = k / 7.0; for (int m = 0; m < 2; m++) { double a = p[(i + n - 1) % n * 2 + m], b = p[i * 2 + m], c = p[(i + 1) % n * 2 + m], d = p[(i + 2) % n * 2 + m]; o.Add(0.5 * (2 * b + (c - a) * s + (2 * a - 5 * b + 4 * c - d) * s * s + (3 * b - a - 3 * c + d) * s * s * s)); } } return o.ToArray();
    }
    static readonly double[][] WINGS = {   // 가까운 앞날개, 가까운 뒷날개, 먼 앞날개, 먼 뒷날개
        new double[] { 0, 0, 3, -20, 16, -46, 38, -68, 66, -82, 76, -78, 74, -58, 66, -36, 50, -17, 26, -3 }, new double[] { 0, 0, 26, -5, 46, 2, 53, 16, 45, 30, 34, 44, 22, 40, 10, 22 },
        new double[] { 0, 0, -3, -18, -12, -42, -27, -62, -38, -66, -42, -52, -38, -32, -26, -13, -12, -2 }, new double[] { 0, 0, -14, -2, -26, 5, -28, 18, -19, 30, -8, 20 } };
    static readonly double[][] FIRE = { Rgb("#fabd2d"), Rgb("#f79119"), Rgb("#eb501f"), Rgb("#c42e29"), Rgb("#882746"), Rgb("#4d2344") };
    void Wing(double x, double y, double s, double turn, bool pale, double far = 0) {   // far: 멀리 있을수록 흐리고 주위 색에 잠긴다
        double half = Rough ? 2 : 1, px1 = now.a / half; int R = (int)Math.Ceiling(s * 1.12 * px1) + 2, n = R * 2; if (R > 400 || NOISE == null) return; double cx = (x * now.a + now.e) / half, cy = (y * now.d + now.f) / half; if (cx < -R || cy < -R || cx > W / half + R || cy > H / half + R) return;
        int seed = (int)(Math.Abs(s * 31 + turn * 77)) + 9000; double k = s / 100 * px1, cs = Math.Cos(turn), sn = Math.Sin(turn), fold = 0.72 + 0.5 * Rnd(seed), wide = 0.86 + 0.2 * Rnd(seed + 1), soft = Math.Max(0.75 / k, (pale ? 1.3 : 1.5) + 2.6 * far); var px = new int[n * n]; var acc = new double[n * n * 4]; double[] mist = Rgb("#93a878"), night = Rgb("#2a1a24"), cream = Rgb("#fdfcf4");
        foreach (int part in new[] { 3, 2, 1, 0 }) {
            var g = Smooth(WINGS[part]); bool fore = part % 2 == 0; double wx = part > 1 ? fold : wide, reach = 0, lead = double.MaxValue, trail = double.MinValue, sg = part > 1 ? -1 : 1; int m = g.Length / 2; for (int i = 0; i < m; i++) { g[i * 2] *= wx; double q = Math.Sqrt(g[i * 2] * g[i * 2] + g[i * 2 + 1] * g[i * 2 + 1]); reach = Math.Max(reach, q); if (q > 18) { double e = Math.Atan2(g[i * 2 + 1], g[i * 2] * sg); lead = Math.Min(lead, e); trail = Math.Max(trail, e); } }
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) {
                double ax = (i - R + 0.5) / k, ay = (j - R + 0.5) / k, a = ax * cs + ay * sn, b = ay * cs - ax * sn; if (a * sg < -6 || a * a + b * b > (reach + 6) * (reach + 6)) continue; double d2 = double.MaxValue; bool inside = false;
                for (int p = 0, q = m - 1; p < m; q = p++) { double x0 = g[q * 2], y0 = g[q * 2 + 1], ex = g[p * 2] - x0, ey = g[p * 2 + 1] - y0, t0 = Clamp(((a - x0) * ex + (b - y0) * ey) / (ex * ex + ey * ey + 1e-9), 0, 1), hx = a - x0 - ex * t0, hy = b - y0 - ey * t0; d2 = Math.Min(d2, hx * hx + hy * hy); if ((y0 > b) != (y0 + ey > b) && a < ex * (b - y0) / ey + x0) inside = !inside; }
                double d = Math.Sqrt(d2) * (inside ? 1 : -1), cover = Ease(d / soft * 0.5 + 0.5); if (cover <= 0.003) continue; double t = Math.Sqrt(a * a + b * b) / reach, u = Clamp((Math.Atan2(b, a * sg) - lead) / (trail - lead), 0, 1), blot = Soft2(a / 11, b / 11, seed) - 0.5, grain = Soft2(a / 3.2, b / 3.2, seed + 50) - 0.5; double[] c;
                if (pale) { c = Mix(cream, Rgb("#dfe6d0"), Clamp((fore ? 0.1 : 0.45) + 0.5 * (1 - t) + blot * 0.5, 0, 1)); cover *= 0.9; }
                else { double heat = (fore ? 0.02 : 0.5) + 0.62 * u + 0.3 * Math.Pow(1 - t, 2) + 0.5 * Ease((t - 0.66) / 0.2) + blot * 0.42 + grain * 0.1 + 0.16 * far, h = Clamp(heat, 0, 0.999) * (FIRE.Length - 1); int f = (int)h; c = Mix(FIRE[f], FIRE[f + 1], h - f);
                    double edge = (fore ? 1.4 + 15 * Math.Pow(t, 4) : 2.5 + 11 * t * t) + blot * 5, dark = 1 - Ease((d - edge) / 5 + 0.5), vein = 0; for (int q = 1; q < 5; q++) { double e = (u - q * 0.2 - 0.03 * Math.Sin(t * 5 + q)) * t * reach * (trail - lead); vein = Math.Max(vein, Math.Exp(-e * e / 1.6)); } vein *= 0.5 * Ease((t - 0.2) / 0.2); c = Mix(c, night, Clamp(Math.Max(dark * 0.94, vein), 0, 1)); c = Mix(c, mist, 0.34 * far); cover *= 1 - 0.18 * far; }
                int o = (j * n + i) * 4; acc[o] = acc[o] * (1 - cover) + c[0] * cover; acc[o + 1] = acc[o + 1] * (1 - cover) + c[1] * cover; acc[o + 2] = acc[o + 2] * (1 - cover) + c[2] * cover; acc[o + 3] = acc[o + 3] * (1 - cover) + cover; } }
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) {   // 몸통
            double ax = (i - R + 0.5) / k, ay = (j - R + 0.5) / k, a = ax * cs + ay * sn, b = ay * cs - ax * sn, t0 = Clamp((b + 9) / 33, 0, 1), hx = a - 3 * t0, hy = b + 9 - 33 * t0, cover = Ease((3.1 - 1.3 * t0 - Math.Sqrt(hx * hx + hy * hy)) / soft * 0.5 + 0.5) * (1 - 0.18 * far); int o = (j * n + i) * 4; if (cover > 0.003) { var c = pale ? cream : Mix(night, mist, 0.3 * far); for (int q = 0; q < 3; q++) acc[o + q] = acc[o + q] * (1 - cover) + c[q] * cover; acc[o + 3] = acc[o + 3] * (1 - cover) + cover; }
            px[j * n + i] = (int)(acc[o + 3] * 255 + 0.5) << 24 | (int)(acc[o] + 0.5) << 16 | (int)(acc[o + 1] + 0.5) << 8 | (int)(acc[o + 2] + 0.5); }
        IntPtr img; fixed (int* p = px) img = Bmp(p, n, n, n * 4); double w = R / px1; Image_(img, new F4(x - w, y - w, x + w, y + w), new F4(0, 0, n, n)); Marshal.Release(img);
    }
    void Notched(Way w, double a, double b, double c, double d, double r) { w.M(a, b + r); w.Back(a, b, r, PI / 2, 0); w.Back(c, b, r, PI, PI / 2); w.Back(c, d, r, 1.5 * PI, PI); w.Back(a, d, r, 2 * PI, 1.5 * PI); }
    void Rim(double[] f, double n, string c, double lw) { IntPtr g = Shape(w => Notched(w, f[0] + n, f[1] + n, f[2] - n, f[3] - n, 10), true); Edge1(g, Ink(c), lw); Marshal.Release(g); }
    class Daub { public double[] p, c0, c1, g, ink; public double al, size = 1, rag = 1, rim = 0.4, thin = 0.45, inkAl, wide, l, t, r, b; public bool open, near; public int seed; }   // 붓질 하나. 점은 화면 좌표, g는 색이 번지는 방향
    List<Daub> daubs = new List<Daub>();
    Daub Lay(double[] p, string c0, string c1, double al, double[] g) { var d = new Daub { p = p, c0 = Rgb(c0.Substring(0, 7)), c1 = Rgb(c1.Substring(0, 7)), al = al, g = g ?? new double[] { 0, 0, 0, 1 }, seed = 9100 + daubs.Count * 13 % 1700 }; daubs.Add(d); return d; }
    void Line_(double[] p, string c, double wide) { var d = Lay(p, c, c, 0, null); d.open = true; d.ink = d.c0; d.inkAl = c.Length > 7 ? Convert.ToInt32(c.Substring(7, 2), 16) / 255.0 : 1; d.wide = wide; }
    void Brush_(double sink, bool every = false) {   // 쌓아 둔 붓질을 칠한다. 가장자리는 종이에 걸려 거칠고, 물감은 고이거나 묽어지고, 연필 선은 군데군데 사라진다. sink 아래로는 땅에 번져 없어진다
        var all = daubs.ToArray(); daubs.Clear(); if (all.Length == 0) return; if (NOISE == null) Scene(1, 0, new int[1], j => { }, false); double step = (dp >= 1.75 ? 2 : 1) * (Rough ? 2 : 1), K1 = scale / step, U = rk * K1, bx = (rx * scale + ox) / step, by = (ry * scale + oy) / step, L = 1e9, T = 1e9, R = -1e9, B = -1e9; bool whole = bare || every;
        foreach (var d in all) { d.l = d.t = 1e9; d.r = d.b = -1e9; var q = new double[d.p.Length]; for (int i = 0; i < q.Length; i += 2) { q[i] = (d.p[i] * scale + ox) / step; q[i + 1] = (d.p[i + 1] * scale + oy) / step; d.l = Math.Min(d.l, q[i]); d.r = Math.Max(d.r, q[i]); d.t = Math.Min(d.t, q[i + 1]); d.b = Math.Max(d.b, q[i + 1]); } d.p = q; d.g = new[] { (d.g[0] * scale + ox) / step, (d.g[1] * scale + oy) / step, (d.g[2] * scale + ox) / step, (d.g[3] * scale + oy) / step }; d.near = Math.Abs((d.l + d.r) / 2 - bx) < 330 * U; double m = d.rag * U * 2.6 + (d.ink == null ? 0 : d.wide * K1 * 2.5) + 2; d.l -= m; d.t -= m; d.r += m; d.b += m; L = Math.Min(L, d.l); T = Math.Min(T, d.t); R = Math.Max(R, d.r); B = Math.Max(B, d.b); }
        int x0 = (int)Math.Max(0, L), y0 = (int)Math.Max(0, T), iw = (int)Math.Min(W / step + 1, R + 1) - x0, ih = (int)Math.Min(H / step + 1, B + 1) - y0; if (iw <= 0 || ih <= 0) return; var px = new int[iw * ih];
        Scene(iw, ih, px, j => {
            double fy = y0 + j + 0.5, v = (fy - by) / U; float[] acc = null, wx = null, wy = null, gr = null;
            foreach (var d in all) {
                if (fy < d.t || fy > d.b) continue; var p = d.p; int n = p.Length / 2; double m = d.rag * U * 2.6 + (d.ink == null ? 0 : d.wide * K1 * 2.5) + 2, lo = 1e9, hi = -1e9;
                for (int a = 0, z = d.open ? 0 : n - 1; a < n; z = a++) { double ya = p[a * 2 + 1], yz = p[z * 2 + 1], xa = p[a * 2], xz = p[z * 2]; if (Math.Max(ya, yz) < fy - m || Math.Min(ya, yz) > fy + m) continue; double dy = ya - yz, s0 = 0, s1 = 1; if (Math.Abs(dy) > 1e-6) { double q0 = Clamp((fy - m - yz) / dy, 0, 1), q1 = Clamp((fy + m - yz) / dy, 0, 1); s0 = Math.Min(q0, q1); s1 = Math.Max(q0, q1); } double e0 = xz + (xa - xz) * s0, e1 = xz + (xa - xz) * s1; lo = Math.Min(lo, Math.Min(e0, e1)); hi = Math.Max(hi, Math.Max(e0, e1)); }
                int i0 = Math.Max(0, (int)(lo - m) - x0), i1 = Math.Min(iw - 1, (int)(hi + m) - x0 + 1); if (i1 < i0) continue; if (acc == null) { acc = new float[iw * 4]; wx = new float[iw]; wy = new float[iw]; gr = new float[iw]; }
                double gx = d.g[2] - d.g[0], gy = d.g[3] - d.g[1], gg = gx * gx + gy * gy + 1e-9, soft = Math.Max(0.9, 0.9 * U), wl = d.wide * K1;
                for (int i = i0; i <= i1; i++) {
                    double fx = x0 + i + 0.5, h = (fx - bx) / U; if (gr[i] == 0) { wx[i] = (float)((Soft2(h / 14, v / 14, 9300) - 0.5) * 2.8 + (Soft2(h / 3.2, v / 3.2, 9310) - 0.5) * 1.9); wy[i] = (float)((Soft2(h / 14, v / 14, 9320) - 0.5) * 2.8 + (Soft2(h / 3.2, v / 3.2, 9330) - 0.5) * 1.9); gr[i] = (float)(0.01 + 0.55 * Soft2(h / 1.5, v / 1.5, 9340) + 0.44 * NOISE[((i + x0) * 7919 + (j + y0) * 104729) & 65535]); }
                    double qx = fx + wx[i] * d.rag * U, qy = fy + wy[i] * d.rag * U, d2 = 1e18; bool inside = false;
                    for (int a = 0, z = d.open ? 0 : n - 1; a < n; z = a++) { double ax = p[z * 2], ay = p[z * 2 + 1], ex = p[a * 2] - ax, ey = p[a * 2 + 1] - ay, s = Clamp(((qx - ax) * ex + (qy - ay) * ey) / (ex * ex + ey * ey + 1e-9), 0, 1), hx = qx - ax - ex * s, hy = qy - ay - ey * s, dd = hx * hx + hy * hy; if (dd < d2) d2 = dd; if (!d.open && (ay > qy) != (ay + ey > qy) && qx < ex * (qy - ay) / ey + ax) inside = !inside; }
                    double far = Math.Sqrt(d2), dist = inside ? far : -far, sunk = whole || !d.near ? 1 - Ease((v + 34 * (Soft2(h / 24, v / 24, 9350) - 0.5) + 10 * (gr[i] - 0.5) - sink) / 44) : 1; if (sunk <= 0) continue; int o = i * 4;
                    if (d.al > 0 && dist > -soft) {
                        double cover = Ease(dist / soft * 0.5 + 0.5), blot = Clamp(0.5 + 1.25 * (Cloudy(h / (24 * d.size), v / (24 * d.size), d.seed) - 0.5), 0, 1), t = Clamp(((fx - d.g[0]) * gx + (fy - d.g[1]) * gy) / gg + (blot - 0.5) * 1.1, 0, 1), pool = d.rim * Math.Exp(-Math.Max(0, dist) / (2.2 * U)) * (0.5 + blot), dark = 1 - Math.Min(0.6, pool + 0.16 * (gr[i] - 0.5));
                        double k = cover * sunk * d.al * Clamp(1 - d.thin * Ease((blot - 0.4) / 0.36) + 0.5 * pool, 0, 1) * (0.88 + 0.24 * gr[i]); if (k > 1) k = 1; for (int c = 0; c < 3; c++) acc[o + c] = (float)(acc[o + c] * (1 - k) + Math.Min(255, (d.c0[c] + (d.c1[c] - d.c0[c]) * t) * (c == 0 ? dark : c == 1 ? 0.25 + 0.75 * dark : 0.1 + 0.9 * dark)) * k); acc[o + 3] = (float)(acc[o + 3] * (1 - k) + k); }
                    if (d.ink != null) { double w1 = wl * (0.35 + 0.7 * Soft2(h / 8, v / 8, 9360)), e = far / Math.Max(0.4, w1); if (e < 3) { double k = sunk * d.inkAl * Math.Exp(-e * e) * Clamp((Soft2(h / 26, v / 26, 9370) - 0.24) * 2, 0.06, 1) * (0.45 + 0.75 * gr[i]); if (k > 1) k = 1; for (int c = 0; c < 3; c++) acc[o + c] = (float)(acc[o + c] * (1 - k) + d.ink[c] * k); acc[o + 3] = (float)(acc[o + 3] * (1 - k) + k); } } } }
            if (acc != null) for (int i = 0; i < iw; i++) { int o = i * 4; if (acc[o + 3] > 0.002) px[j * iw + i] = (int)(acc[o + 3] * 255 + 0.5) << 24 | (int)(acc[o] + 0.5) << 16 | (int)(acc[o + 1] + 0.5) << 8 | (int)(acc[o + 2] + 0.5); } }, false);
        IntPtr img; fixed (int* q = px) img = Bmp(q, iw, ih, iw * 4); var was = now; Set(new M32(1, 0, 0, 1, 0, 0)); Image_(img, new F4(x0 * step, y0 * step, (x0 + iw) * step, (y0 + ih) * step), new F4(0, 0, iw, ih)); Set(was); Marshal.Release(img);
    }
    class Tinge { public string a, b; public double[] g; }
    void Rubble(double u) {   // 턴테이블 밑의 폐허: 이가 빠진 돌계단, 부러진 기둥, 쓰러진 기둥 토막, 그 위를 덮은 담쟁이
        Func<double, double> deep = v => v < 246 ? 246 + (v - 246) * 1.9 : 246 + (v - 246) * 1.36; Func<double, double, F2> at = (x, v) => new F2(rx + x * 1.24 * u, ry + deep(v) * u); Func<double, double, Tinge> face = (a, b) => new Tinge { a = "#d3d2b4", b = "#6f9070", g = new[] { 0, ry + deep(a) * u, 0, ry + deep(b) * u } }, top = (a, b) => new Tinge { a = "#fbf9e8", b = "#d3e2bd", g = new[] { 0, ry + deep(a) * u, 0, ry + deep(b) * u } };
        Func<double[], double[]> pts = g => { var o = new double[g.Length]; for (int i = 0; i < g.Length; i += 2) { F2 e = at(g[i], g[i + 1]); o[i] = e.x; o[i + 1] = e.y; } return o; }; Action<Tinge, string, double, double[]> stone = (br, ink, lw, g) => { var d = Lay(pts(g), br.a, br.b, 0.97, br.g); d.thin = 0.26; d.ink = Rgb(ink); d.inkAl = 0.85; d.wide = lw * 1.05 * u; };
        Action<string, double, double[]> ink_ = (c, lw, g) => Line_(pts(g), c, lw * 0.85 * u);
        Action<double, double, double, double, string> stain = (x, v, a, b, c) => { F2 o = at(x, v); var q = new double[36]; for (int i = 0; i < 18; i++) { double g = i * PI / 9, m = 0.75 + 0.45 * Rnd(i + (int)(x * 7 + v) + 95000); q[i * 2] = o.x + Math.Cos(g) * a * m * u; q[i * 2 + 1] = o.y + Math.Sin(g) * b * m * u; } var d = Lay(q, c, c, 0.5, null); d.rag = 2.4; d.thin = 0.8; d.rim = 0.25; }; Action<double, double, double, double, string> sprig = (x, y, g, l, c) => { double cs = Math.Cos(g), sn = Math.Sin(g), b = l * 0.34; var q = new double[12]; double[] f = { 0, 0.35, 0.7, 1, 0.7, 0.35 }, m = { 0, 1, 0.75, 0, -0.75, -1 }; for (int i = 0; i < 6; i++) { q[i * 2] = x + cs * l * f[i] - sn * b * m[i]; q[i * 2 + 1] = y + sn * l * f[i] + cs * b * m[i]; } var d = Lay(q, c, c, 0.86, null); d.rag = 0.45; d.rim = 0.5; };
        Action<double, double, double, int> ivy = (x, v, sp, n) => { for (int k = 0; k < n; k++) { int id = 96000 + (int)(x * 13 + v * 5) + k * 5; double g = Rnd(id) * 6.28, m = sp * Math.Sqrt(Rnd(id + 1)); F2 o = at(x + Math.Cos(g) * m * 1.35, v + Math.Sin(g) * m * 0.62); double z = Math.Sin(g) * m / sp; sprig(o.x, o.y, 0.4 + 2.3 * Rnd(id + 2), (6 + 5.5 * Rnd(id + 3)) * u, z > 0.3 ? "#258f46" : z > -0.1 ? "#5dba4c" : z > -0.45 ? "#abbf41" : "#d5ee91"); } };
        Action<double, double, double> hang = (x, v, len) => { double px_ = x; for (int k = 0; k * 5 < len; k++) { double nx = x + 5 * Math.Sin(k * 0.9 + x), nv = v + k * 5; ink_("#3e6742", 0.8, new[] { px_, nv - 5, nx, nv }); px_ = nx; F2 o = at(nx, nv); sprig(o.x, o.y, k % 2 == 0 ? 0.5 : 2.5, (8.5 - 4 * k * 5 / len) * u, k % 3 == 0 ? "#abbf41" : k % 3 == 1 ? "#5dba4c" : "#258f46"); } };
        const string LINE = "#38463a"; double[] wide = { 104, 140, 178 }, head = { 244, 265, 291 }, step = { 8, 10, 12 }, tall = { 13, 16, 36 };
        for (int s = 0; s < 3; s++) {   // 계단. 모서리마다 이가 빠졌고, 오른쪽 위는 무너졌다
            double a = -wide[s] - 6 * Rnd(s + 97000), b = s == 0 ? 62 : wide[s] - (s == 1 ? 14 : 0), y = head[s], lip = y + step[s], foot = lip + tall[s]; var edge = new List<double>(); edge.Add(a); edge.Add(lip); int parts = 13; for (int k = 1; k < parts; k++) { double x = a + (b - a) * k / parts, bite = Rnd(k + s * 40 + 97100); if (bite > 0.72) { edge.Add(x - 4); edge.Add(lip + 0.4); edge.Add(x - 1.5); edge.Add(lip + 3 + 5 * (bite - 0.72) / 0.28); edge.Add(x + 4); edge.Add(lip + 2.2); edge.Add(x + 6.5); edge.Add(lip); } else { edge.Add(x); edge.Add(lip + 0.7 * (Rnd(k + s * 40 + 97200) - 0.5)); } } edge.Add(b); edge.Add(lip + 1);
            var front = new List<double>(edge); front.Add(b + (s == 0 ? 5 : 2)); front.Add(foot); front.Add(a - 1); front.Add(foot); stone(face(lip - 2, foot + 4), LINE, 1.1, front.ToArray());
            Lay(pts(new[] { a, lip, b, lip, b, lip + 5.5, a, lip + 4 }), "#286054", "#3f7f52", 0.4, null).rag = 1.8;
            if (s == 2) ink_("#5c765ca0", 0.85, new[] { a, lip + 17, a + 90, lip + 17.6, b - 70, lip + 16.6, b, lip + 17.2 });
            var tread = new List<double> { a + 13, y }; for (int k = 1; k < 8; k++) { tread.Add(a + 13 + (b - a - 24) * k / 8); tread.Add(y + 0.8 * (Rnd(k + s * 9 + 97300) - 0.5)); } tread.Add(b - 11); tread.Add(y); for (int k = edge.Count - 2; k >= 0; k -= 2) { tread.Add(edge[k]); tread.Add(edge[k + 1]); } stone(top(y, lip + 3), LINE, 0.9, tread.ToArray());
            double q0 = a + 26 + 12 * Rnd(s + 97400); while (q0 < b - 12) { ink_("#5c765cb0", 0.85, new[] { q0, lip + 3, q0 + 0.8, (lip + foot) / 2, q0 - 0.5, foot }); ink_("#5c765c70", 0.7, new[] { q0 - q0 * 0.05, y + 0.8, q0 + 0.5, lip }); for (int k = 0; k < 4; k++) { double hx = q0 + 5 + 22 * Rnd((int)q0 + k * 3 + 97500), hv = lip + 5 + (tall[s] - 8) * Rnd((int)q0 + k * 3 + 97501); ink_("#5c765c70", 0.7, new[] { hx, hv, hx + 4 + 4 * Rnd((int)q0 + k + 97502), hv + 0.6 }); } q0 += 30 + 22 * Rnd((int)q0 + 97600); }
            stain((a + b) / 2 - 50 + 40 * s, foot - 5, 34, 6, "#33be5e38"); stain(a + 24, lip + 7, 20, 8, "#49ac7834"); stain(b - 40, foot - 6, 26, 7, "#e0b54a30");
        }
        ink_("#38463ab0", 0.9, new double[] { -34, 253, -30, 260, -36, 266, -29, 270, -33, 279, -26, 287, -31, 296 }); ink_("#38463a90", 0.8, new double[] { 58, 278, 53, 285, 60, 291, 55, 297, 62, 305, 57, 318, 63, 330 });
        foreach (var g in new[] { new double[] { 66, 262, 80, 254, 93, 260, 96, 270, 72, 271 }, new double[] { 92, 268, 104, 262, 113, 270, 95, 272 }, new double[] { 70, 254, 78, 249, 84, 254, 77, 258 }, new double[] { -124, 293, -112, 284, -98, 288, -94, 297, -120, 298 }, new double[] { 20, 331, 30, 320, 48, 322, 54, 333, 24, 338 } }) { stone(face(g.Where((k, i) => i % 2 == 1).Min(), g.Where((k, i) => i % 2 == 1).Max()), LINE, 1, g); ink_("#5c765c80", 0.7, new[] { g[2], g[3], (g[0] + g[4]) / 2 + 2, (g[1] + g[5]) / 2 + 3, g[g.Length - 2], g[g.Length - 1] }); }   // 떨어져 나온 돌
        // 왼쪽: 창틀만 남은 벽
        stone(new Tinge { a = "#8fae90", b = "#f3efd6", g = new[] { rx - 262 * u, 0, rx - 170 * u, 0 } }, LINE, 1.1, new double[] { -206, 300, -206, 222, -198, 215, -190, 219, -184, 209, -175, 214, -168, 206, -160, 214, -152, 211, -147, 222, -140, 226, -140, 300 }); { var o = new List<double> { -188, 300 }; for (int k = 0; k <= 12; k++) { double g = PI - k * PI / 12; o.Add(-173 + Math.Cos(g) * 15); o.Add(246 - Math.Sin(g) * 11); } o.Add(-158); o.Add(300); Lay(pts(o.ToArray()), "#7cc06c", "#24613c", 0.9, new[] { 0, ry + 225 * u, 0, ry + 330 * u }); ink_(LINE, 1, o.ToArray()); ink_("#eef3ded0", 2, new double[] { -173, 236, -173, 300 }); } for (int k = 0; k < 6; k++) { ink_("#5c765c80", 0.7, new[] { -205.0, 230 + k * 11, -190, 230.4 + k * 11 }); ink_("#5c765c80", 0.7, new[] { -156.0, 233 + k * 11, -141, 233.3 + k * 11 }); }
        // 오른쪽: 부러진 채 서 있는 기둥
        stone(new Tinge { a = "#fbf9e6", b = "#7f9a7c", g = new[] { rx + 150 * u, 0, rx + 206 * u, 0 } }, LINE, 1.2, new double[] { 121, 300, 121, 224, 126, 214, 131, 221, 137, 206, 143, 216, 149, 210, 155, 226, 161, 220, 161, 300 }); for (int k = 0; k < 5; k++) { double x = 127 + k * 7; ink_("#5c765ca0", 0.8, new[] { x, 228 + 4 * (k % 2), x + 0.4, 262, x - 0.3, 298 }); ink_("#ffffff90", 0.9, new[] { x + 1.6, 230.0 + 4 * (k % 2), x + 1.6, 297 }); } stone(top(298, 306), LINE, 1.1, new double[] { 116, 299, 166, 299, 168, 306, 114, 306 }); stone(face(306, 318), LINE, 1.1, new double[] { 110, 306, 172, 306, 173, 318, 109, 318 }); ink_("#38463aa0", 0.8, new double[] { 150, 226, 146, 240, 152, 250, 147, 262 });
        // 왼쪽: 쓰러진 기둥 토막
        stone(face(284, 334), LINE, 1.2, new double[] { -196, 292, -128, 283, -120, 286, -115, 298, -114, 312, -118, 324, -124, 329, -190, 339, -204, 326 }); for (int k = 0; k < 5; k++) ink_("#5c765c90", 0.8, new[] { -198.0, 299 + k * 8, -150, 293 + k * 7.8, -118 + (k == 2 ? 3 : 0), 290 + k * 7.6 }); { var o = new List<double>(); for (int k = 0; k < 24; k++) { double g = k * PI / 12; o.Add(-123 + Math.Cos(g) * 10); o.Add(306 + Math.Sin(g) * 22.5); } stone(top(284, 332), LINE, 1.1, o.ToArray()); var o2 = new List<double>(); for (int k = 0; k <= 24; k++) { double g = k * PI / 12; o2.Add(-122.5 + Math.Cos(g) * 6); o2.Add(306 + Math.Sin(g) * 14); } ink_("#5c765c80", 0.8, o2.ToArray()); }
        ivy(-196, 219, 13, 22); hang(-203, 222, 40); hang(-150, 220, 34); ivy(-168, 289, 22, 34); hang(-150, 292, 34); hang(-176, 294, 38); ivy(141, 220, 17, 26); hang(126, 224, 62); hang(155, 228, 44); hang(140, 222, 28); ivy(-96, 252, 15, 24); hang(-88, 256, 30); ivy(70, 299, 14, 20); hang(76, 303, 26); ivy(-20, 299, 10, 12); hang(-14, 303, 22); ivy(112, 322, 20, 26); ivy(-60, 332, 26, 28); ivy(48, 336, 20, 18);
        for (int k = 0; k < 150; k++) { double x = -214 + 428 * Rnd(k + 98000), len = 5 + 13 * Rnd(k + 98100) * (0.4 + Math.Abs(x) / 214), lean = (Rnd(k + 98200) - 0.5) * 9; F2 e = at(x, 338), m = at(x + lean * 0.3, 338 - len * 0.6), z = at(x + lean, 338 - len); string tint = k % 4 == 0 ? "#d5ee91" : k % 4 == 1 ? "#81b74a" : k % 4 == 2 ? "#56a548" : "#258f46"; var d = Lay(new double[] { e.x - 1.9 * u, e.y, m.x - 1.3 * u, m.y, z.x, z.y, m.x + 1.3 * u, m.y, e.x + 1.9 * u, e.y }, tint, tint, 0.85, null); d.rag = 0.6; }
        Action<double, double, double, string> petal = (x, y, m, c) => { var q = new double[16]; for (int i = 0; i < 8; i++) { q[i * 2] = x + Math.Cos(i * PI / 4) * m; q[i * 2 + 1] = y + Math.Sin(i * PI / 4) * m; } var d = Lay(q, c, c, 0.92, null); d.rag = 0.35; d.rim = 0.15; d.thin = 0.15; };
        foreach (var f in new[] { new double[] { -158, 284, 4 }, new double[] { -104, 249, 3.4 }, new double[] { 134, 217, 3.8 }, new double[] { 64, 296, 3.4 }, new double[] { 104, 318, 4 }, new double[] { -72, 328, 4.2 }, new double[] { -48, 333, 3.4 }, new double[] { 148, 224, 3 }, new double[] { 38, 332, 3.6 } }) { F2 o = at(f[0], f[1]); for (int k = 0; k < 5; k++) { double g = k * PI * 0.4 + f[0]; petal(o.x + Math.Cos(g) * f[2] * 0.75 * u, o.y + Math.Sin(g) * f[2] * 0.65 * u, f[2] * 0.56 * u, "#fffef4"); } petal(o.x, o.y, f[2] * 0.36 * u, "#e9a93a"); }   // 흰 들꽃
    }
    void Ruins(double x0, double w, double gy, double al) {   // 연필로 그린 옛 성당. 선마다 조금씩 떨린다
        const double SPAN = 860; double u = rk; int a0 = (int)Math.Floor((x0 - rx) / u / SPAN - 0.5), a1 = (int)Math.Ceiling((x0 + w - rx) / u / SPAN + 0.5); if (NOISE == null) Scene(1, 0, new int[1], j => { }, false);
        for (int turn = al == 1 ? 0 : 1; turn < 2; turn++) { if (turn == 1) Brush_(gy - 130, true);
        for (int n = a0; n <= a1; n++) { double mid = n * SPAN; if (rx + (mid + 430) * u < x0 || rx + (mid - 430) * u > x0 + w) continue; int tick = 0; Func<double, double, F2> at = (x, v) => { tick++; return new F2(rx + (mid + x + 1.5 * (Rnd(tick * 2 + 70000) - 0.5)) * u, ry + (v + 1.5 * (Rnd(tick * 2 + 70001) - 0.5)) * u); };
            var stone = new List<double[]>(); foreach (int sd in new[] { -1, 1 }) { stone.Add(new[] { sd * 150.0, gy, sd * 150, -236, sd * 164, -300, sd * 178, -236, sd * 178, gy }); stone.Add(new[] { sd * 188.0, gy, sd * 188, -168, sd * 222, -262, sd * 256, -168, sd * 256, gy }); stone.Add(new[] { sd * 266.0, gy, sd * 266, -208, sd * 282, -282, sd * 298, -208, sd * 298, gy }); stone.Add(new[] { sd * 310.0, gy, sd * 310, -120, sd * 360, -214, sd * 410, -120, sd * 410, gy }); } stone.Add(new[] { -146.0, -150, 0, -326, 146, -150 });
            if (turn == 0) { foreach (var g in stone) { var q = new double[g.Length]; for (int i = 0; i < g.Length; i += 2) { q[i] = rx + (mid + g[i]) * u; q[i + 1] = ry + g[i + 1] * u; } var d = Lay(q, "#fbf8e2", "#a4d694", 0.62, new[] { 0, ry - 300 * u, 0, ry + (gy - 20) * u }); d.rag = 2.2; d.thin = 0.85; d.rim = 0.25; d.size = 3.2; d.seed = 9200; } continue; }
            int layer = 0; Action<Way, double[]> run = (q, g) => { q.End(false); bool first = true; for (int i = 0; i + 3 < g.Length; i += 2) { double len = Math.Sqrt(Math.Pow(g[i + 2] - g[i], 2) + Math.Pow(g[i + 3] - g[i + 1], 2)); int parts = Math.Max(1, (int)(len / 24)); F2 was_ = at(g[i], g[i + 1]); for (int k = 1; k <= parts; k++) { double gx = g[i] + (g[i + 2] - g[i]) * k / parts, gy_ = g[i + 1] + (g[i + 3] - g[i + 1]) * k / parts; F2 o = at(gx, gy_); double f = Clamp((Soft2((mid + gx) / 62, gy_ / 62, 7400) - 0.3) * 1.9 + (Soft2((mid + gx) / 13, gy_ / 13, 7450) - 0.5) * 0.7, 0, 0.999); if ((int)(f * 4) != layer) { if (!first) q.End(false); first = true; } else { if (first) { q.M(was_.x, was_.y); first = false; } q.L(o.x, o.y); } was_ = o; } } q.End(false); };
            Func<double, double, double, double, double[]> gothic = (c, half, top, foot) => { var o = new List<double> { c - half, foot }; double rise = half * 1.7; for (int k = 0; k <= 7; k++) { double s = k / 7.0; o.Add(c - half * Math.Cos(s * PI / 2)); o.Add(top + rise * (1 - Math.Pow(s, 0.72))); } for (int k = 6; k >= 0; k--) { double s = k / 7.0; o.Add(c + half * Math.Cos(s * PI / 2)); o.Add(top + rise * (1 - Math.Pow(s, 0.72))); } o.Add(c + half); o.Add(foot); return o.ToArray(); };
            Action<Way> bold = q => { foreach (var g in stone) run(q, g); for (int k = 0; k < 2; k++) run(q, gothic(0, 118 - k * 9, -286 + k * 12, gy)); foreach (int sd in new[] { -1, 1 }) { for (int k = 0; k < 4; k++) run(q, gothic(sd * 222, 21, -150 + k * 108, -62 + k * 108)); for (int k = 0; k < 3; k++) run(q, gothic(sd * 360, 30, -100 + k * 130, 10 + k * 130)); } };
            Action<Way> fine = q => { foreach (int sd in new[] { -1, 1 }) { for (int k = 0; k < 4; k++) { double b = -150 + k * 108; run(q, gothic(sd * 222, 15, b + 9, b + 88)); run(q, new[] { sd * 222.0, b + 18, sd * 222, b + 88 }); run(q, new[] { sd * 188.0, b + 94, sd * 256, b + 94 }); run(q, new[] { sd * 186.0, b + 99, sd * 258, b + 99 }); for (int m = 0; m < 5; m++) run(q, new[] { sd * (190.0 + m * 13), b + 100, sd * (190 + m * 13), b + 106 }); } foreach (double c in new[] { 157.0, 164, 171, 274, 282, 290 }) run(q, new[] { sd * c, c < 200 ? -236.0 : -208, sd * c, gy }); for (int k = 0; k < 7; k++) { run(q, new[] { sd * 148.0, -236 + k * 74, sd * 180, -236 + k * 74 }); run(q, new[] { sd * 264.0, -208 + k * 70, sd * 300, -208 + k * 70 }); run(q, new[] { sd * 148.0, -231 + k * 74, sd * 180, -231 + k * 74 }); } run(q, new[] { sd * 205.0, -214, sd * 239, -214 }); for (int k = 0; k < 5; k++) { double s = k / 5.0; run(q, new[] { sd * (188 + 34 * s), -168 - 94 * s, sd * (182 + 34 * s), -176 - 94 * s }); run(q, new[] { sd * (146.0 - 146 * s), -150 - 176 * s, sd * (152 - 146 * s), -160 - 176 * s }); } }
                for (int k = 0; k < 2; k++) { var o = new List<double>(); for (int m = 0; m <= 24; m++) { o.Add(Math.Cos(m * PI / 12) * (38 - k * 6)); o.Add(-232 + Math.Sin(m * PI / 12) * (38 - k * 6)); } run(q, o.ToArray()); } for (int k = 0; k < 8; k++) { var o = new List<double>(); for (int m = 0; m <= 10; m++) { double g = m * PI / 5; o.Add(Math.Cos(k * PI / 4) * 21 + Math.Cos(g) * 8); o.Add(-232 + Math.Sin(k * PI / 4) * 21 + Math.Sin(g) * 8); } run(q, o.ToArray()); } };
            for (layer = 0; layer < 4; layer++) {   // 세기가 다른 네 겹. 같은 떨림이 나오도록 번호를 되돌린다
                Func<string, int, string> ink = (c, most) => c + ((int)(most * new[] { 0.14, 0.46, 0.8, 1.1 }[layer] * (al < 1 ? 0.42 : 1))).ToString("x2"); double m0 = ry - 330 * u, m1 = ry + (gy - 20) * u;
                tick = 0; Stroke(bold, Down_(m0, m1, ink("#4a3a30", 225), ink("#5a4a3a", 190), ink("#5a5a40", 40)), 1.15, joined); tick = 0; Stroke(fine, Down_(m0, m1, ink("#5f4c3e", 180), ink("#6a5a48", 140), ink("#6a6448", 24)), 0.75, joined); } } }
    }
    const double SNIP = -196, SNIPL = -236, SNIPR = 232;   // 채색이 끊기는 높이와 양 끝. 그 위는 선화만 남는다
    static double Unpainted(double x, double v) { return v >= SNIP || x < -330 || x > 330 ? 0 : x < SNIPL ? 1 - Ease((SNIPL - x) / 70) * 0.55 : 1 - Ease((x - 250) / 80); }
    static readonly double[][] GREENL = { Rgb("#000000"), Rgb("#0c1b10"), Rgb("#173720"), Rgb("#20532c"), Rgb("#227238"), Rgb("#229143"), Rgb("#27af4e"), Rgb("#3fc757"), Rgb("#6ed95d"), Rgb("#a4e869"), Rgb("#d0f797"), Rgb("#ffffff") }, GREENR = { Rgb("#000000"), Rgb("#0e1a13"), Rgb("#1b3526"), Rgb("#215236"), Rgb("#256f46"), Rgb("#2d8c56"), Rgb("#3aa767"), Rgb("#4dc07a"), Rgb("#75d291"), Rgb("#a3e39e"), Rgb("#d3f3b3"), Rgb("#ffffff") };   // 커버 왼쪽과 오른쪽의 초록을 어두운 것부터
    static int Leafy(double r, double g, double b, double side) {
        double l = 0.2126 * r + 0.7152 * g + 0.0722 * b, t = Clamp(l / 255, 0, 0.9999) * 11, k = 0.9 * Clamp((Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) - 6) / 20, 0, 1) * (g >= r ? 1 : 0); int i = (int)t; t -= i; double[] p = GREENL[i], q = GREENL[i + 1], u = GREENR[i], v = GREENR[i + 1]; Func<int, double, double> go = (c, w) => w + ((p[c] + (q[c] - p[c]) * t) * (1 - side) + (u[c] + (v[c] - u[c]) * t) * side - w) * k;
        return -16777216 | (int)Clamp(go(0, r), 0, 255) << 16 | (int)Clamp(go(1, g), 0, 255) << 8 | (int)Clamp(go(2, b), 0, 255);
    }
    void ForestScene(double x0, double y0, double w, double h) {   // 수채화: 흰 종이에 연필로 그린 폐허, 겹쳐 번진 초록과 청록 물감, 잉크 선을 두른 잎. 물감은 빛을 빼는 양으로 쌓는다
        const double SPAN = 860; double u = rk, foot = 822 + LB, gy = (foot - ry) / u - 70; int step = hurry ? 5 : 2, iw = (int)W / step + 2, ih = (int)H / step + 2; var px = new int[iw * ih]; Func<double, double> fold = x => x - SPAN * Math.Floor(x / SPAN + 0.5);
        Func<string, double[]> pig = c => new[] { 1, 3, 5 }.Select(i => -Math.Log(Math.Max(0.03, Convert.ToInt32(c.Substring(i, 2), 16) / 255.0))).ToArray(); double[] sap = pig("#c2ea69"), emerald = pig("#73d95d"), deep = pig("#26aa4e"), teal = pig("#3f9a7e"), blue = pig("#3f878c"), night = pig("#294f47"), ochre = pig("#e5a439"), aqua = pig("#bce6cb");
        Scene(iw, ih, px, j => { double v0 = ((j * step - oy) / scale - ry) / u; for (int i = 0; i < iw; i++) {
            double xx = ((i * step - ox) / scale - rx) / u, x = xx + 34 * (Soft2(xx / 46, v0 / 46, 700) - 0.5) + 9 * (Soft2(xx / 11, v0 / 11, 760) - 0.5), v = v0 + 34 * (Soft2(xx / 46, v0 / 46, 820) - 0.5) + 9 * (Soft2(xx / 11, v0 / 11, 880) - 0.5), q = fold(xx), es = Clamp(Math.Abs(q) / 250, 0, 1), hh = Clamp((v0 + 285) / 330, 0, 1), side = Clamp((xx > 215 ? 1.05 : 0.5 + 0.85 * Math.Sin(Math.Max(xx, -215) / SPAN * 2 * PI)) + (Soft2(x / 90, v / 90, 940) - 0.5) * 0.7, 0, 1); double A = 0, B = 0, C = 0;
            Action<double[], double[], double, double> lay = (a, b, m, d) => { if (d <= 0) return; A += d * (a[0] + (b[0] - a[0]) * m); B += d * (a[1] + (b[1] - a[1]) * m); C += d * (a[2] + (b[2] - a[2]) * m); };
            double pool = Cloudy(x / 70, v / 60, 1500), glow = Math.Exp(-(q * q / 26000 + (v0 + 150) * (v0 + 150) / 30000)); lay(sap, aqua, side, (0.2 + 0.75 * hh) * (0.35 + 0.9 * pool));
            for (int k = 0; k < 5; k++) { double z = 150 - k * 25, n = Cloudy(x / z + k * 9.7, v / (z * 0.85) + k * 4.3, 2000 + k * 60), s = n - (0.665 - 0.25 * hh - 0.13 * es + k * 0.022); if (s <= 0) continue; double a = Clamp(s / 0.008, 0, 1), rim = Math.Exp(-s / 0.011), d = a * (0.2 + 0.42 * rim + 0.55 * Clamp(pool - 0.32, 0, 0.5)) * (0.55 + 0.5 * hh); if (k < 2) lay(emerald, teal, side, d * 1.15); else if (k == 2) lay(emerald, blue, side, d); else lay(deep, night, side, d * (0.35 + 0.75 * hh)); }   // 번진 얼룩. 물감이 고인 가장자리가 짙다
            double g0 = v - gy + 14 * (Soft2(x / 60, 4, 1700) - 0.5); if (g0 > 0) { lay(deep, night, side, Clamp(g0 / 5, 0, 1) * (0.3 + 0.3 * Math.Exp(-g0 / 4) + 0.45 * pool + Math.Min(0.25, g0 / 420))); double oc = Cloudy(x / 60, v / 26, 1800) - 0.4 - Math.Abs(q) / 700; if (oc > 0) lay(ochre, ochre, 0, Clamp(oc / 0.01, 0, 1) * (0.55 + 0.6 * Math.Exp(-oc / 0.015))); }
            double ra = xx + 9 * (Soft2(xx / 5, v0 / 5, 4100) - 0.5) + 26 * (Soft2(xx / 40, v0 / 40, 4130) - 0.5), rb = v0 + 9 * (Soft2(xx / 5, v0 / 5, 4160) - 0.5), ba = (ra * 0.87 + rb * 0.5) / 15, bb = (rb * 0.87 - ra * 0.5) / 46; int bj = (int)Math.Floor(ba), bi = (int)Math.Floor(bb + 0.5 * (bj & 1)); double dab = NOISE[(bi * 7919 + bj * 104729 + 5000) & 65535], dry = Soft2((xx * 0.87 + v0 * 0.5) / 2.2, (v0 * 0.87 - xx * 0.5) / 26, 4200), dose = 0.72 + 0.56 * dab; if (dab > 0.93) dose = 0.3 + 0.5 * dry; else dose *= 0.86 + 0.28 * dry; A *= dose * (1.06 - 0.12 * dab); B *= dose; C *= dose * (0.9 + 0.2 * dab); double bare_ = Unpainted(xx, v0); if (bare_ == 0 && v0 > SNIP && Math.Abs(xx) < 330) { double rich = Math.Exp(-(v0 - SNIP) / 80) * (xx < SNIPL || xx > SNIPR ? 0.35 : 1); lay(sap, aqua, side, rich * (0.6 + 0.9 * pool)); lay(emerald, teal, side, rich * 0.95 * Clamp((pool - 0.42) / 0.05, 0, 1)); } if (bare_ > 0) { double left_ = 1 - 0.97 * bare_; A *= left_; B *= left_; C *= left_; } double depth = (1 + 0.4 * side * (0.4 + 0.6 * hh)) * (1 - 0.3 * Clamp((v0 - gy) / 60, 0, 1)); A *= depth; B *= depth; C *= depth; double haze = 0.62 * Math.Exp(-(xx * xx / 24000 + (v0 - 262) * (v0 - 262) / 2600)); A *= 1 - haze; B *= 1 - haze; C *= 1 - haze; double ray = Clamp((Soft2((xx + v0 * 0.55) / 44, 3, 1900) - 0.52) * 3.2, 0, 1) * Clamp(1 - (v0 + 40) / 330, 0, 1), keep = 0.7 * (1 - 0.72 * glow) * (1 - 0.5 * ray) * (0.9 + 0.12 * NOISE[(i * 7919 + j * 104729) & 65535] + 0.16 * (Soft2(xx / 3.1, v0 / 3.1, 1950) - 0.5));
            px[j * iw + i] = Leafy(255 * Math.Exp(-A * keep), 253 * Math.Exp(-B * keep), 247 * Math.Exp(-C * keep), side); } });
        double U = u * scale / step, bx = (rx * scale + ox) / step, by = (ry * scale + oy) / step, cutRow = by + SNIP * U, cutA = bx + SNIPL * U, cutB = bx + 285 * U, left = (x0 - rx) / u - 20, right = (x0 + w - rx) / u + 20;
        Action<double, double, double, double, double, double[], double> leaf = (x, v, l, b, a, c, dens) => {   // 투명한 잎 자국: 밑색을 비추고 가장자리만 짙다
            double X = bx + x * U, Y = by + v * U, cs = Math.Cos(a), sn = Math.Sin(a); l *= U; b *= U; int R = (int)Math.Ceiling(l) + 1; if (X < -R || Y < -R || X > iw + R || Y > ih + R) return; var f0 = c.Select(k => Math.Exp(-k * dens)).ToArray(); var f1 = c.Select(k => Math.Exp(-k * dens * 1.9)).ToArray();
            for (int m = Math.Max(0, (int)Y - R); m <= Math.Min(ih - 1, (int)Y + R); m++) for (int n = Math.Max(0, (int)X - R); n <= Math.Min(iw - 1, (int)X + R); n++) { if (m < cutRow && n > cutA && n < cutB) continue; double dx = n - X, dy = m - Y, f = (dx * cs + dy * sn) / l, g = Math.Abs(dy * cs - dx * sn) / b; if (f * f >= 1) continue; double e = (1 - f * f) * (1 - 0.35 * f) - g; if (e <= 0) continue; double cover = Math.Min(1, e * b), rim = Clamp(1 - e * b / 1.3, 0, 1) * 0.8; int o = px[m * iw + n]; Func<int, int, int> mul = (ch, k) => (int)(ch * (1 + cover * (f0[k] + (f1[k] - f0[k]) * rim - 1))); px[m * iw + n] = -16777216 | mul(o >> 16 & 255, 0) << 16 | mul(o >> 8 & 255, 1) << 8 | mul(o & 255, 2); } };
        Action<double, double, double, double, double, double[], double> gouache = (x, v, l, b, a, c, al) => {   // 불투명한 물감으로 얹은 밝은 잎
            double X = bx + x * U, Y = by + v * U, cs = Math.Cos(a), sn = Math.Sin(a); l *= U; b *= U; int R = (int)Math.Ceiling(l) + 1; if (X < -R || Y < -R || X > iw + R || Y > ih + R) return;
            for (int m = Math.Max(0, (int)Y - R); m <= Math.Min(ih - 1, (int)Y + R); m++) for (int n = Math.Max(0, (int)X - R); n <= Math.Min(iw - 1, (int)X + R); n++) { if (m < cutRow && n > cutA && n < cutB) continue; double dx = n - X, dy = m - Y, f = (dx * cs + dy * sn) / l, g = Math.Abs(dy * cs - dx * sn) / b; if (f * f >= 1) continue; double e = (1 - f * f) * (1 - 0.35 * f) - g; if (e <= 0) continue; double z = al * Math.Min(1, e * b * 1.4) * (0.82 + 0.18 * f); int o = px[m * iw + n], pr = o >> 16 & 255, pg = o >> 8 & 255, pb = o & 255; px[m * iw + n] = -16777216 | (int)(pr + (c[0] - pr) * z) << 16 | (int)(pg + (c[1] - pg) * z) << 8 | (int)(pb + (c[2] - pb) * z); } };
        Func<string, double[]> raw = c => new[] { 1, 3, 5 }.Select(k => (double)Convert.ToInt32(c.Substring(k, 2), 16)).ToArray(); double[][] warm = { raw("#d5ee91"), raw("#c2ea69"), raw("#abbf41"), raw("#5dba4c"), raw("#299847") }, cool = { raw("#bce6cb"), raw("#75d3c8"), raw("#3f9a7e"), raw("#2d7b73"), raw("#294f47") };
        var lines = new List<double[]>(); for (int n = (int)Math.Floor(left / SPAN - 0.5); n <= (int)Math.Ceiling(right / SPAN + 0.5); n++) for (int k = 0; k < 92; k++) {   // 기둥과 가장자리를 타고 내린 잎 다발. 그늘을 번지게 깔고 그 위에 빛 받은 잎을 얹는다
            int sd = k % 2 == 0 ? -1 : 1, id = 30000 + k * 311; double q = sd * (430 - 285 * Math.Pow(Rnd(id), 1.1)), v = -310 + 575 * Rnd(id + 1), near = Clamp((v + 285) / 560, 0, 1), sp = 13 + 22 * Rnd(id + 2); int many = 14 + (int)(24 * Rnd(id + 3)); if (Math.Abs(q) < 215 && v < -120) many = many * 2 / 3; var shadow = sd < 0 && n <= 0 ? emerald : teal; var body = sd < 0 && n <= 0 ? deep : blue; var light = sd < 0 && n <= 0 ? warm : Rnd(id + 5) < 0.25 ? warm : cool;
            for (int m = 0; m < 5; m++) { double a = Rnd(id + 200 + m * 2) * 6.28, d = sp * 0.6 * Rnd(id + 201 + m * 2); leaf(n * SPAN + q + Math.Cos(a) * d, v + Math.Sin(a) * d * 0.6 + 3, sp * 0.75, sp * 0.5, a, m < 3 ? shadow : body, 0.13 + 0.16 * near); }
            for (int m = 0; m < many; m++) { double a = Rnd(id + 10 + m * 4) * 6.28, d = sp * Math.Sqrt(Rnd(id + 11 + m * 4)), dy = Math.Sin(a) * d * 0.72, x = n * SPAN + q + Math.Cos(a) * d * 1.3, y = v + dy, l = 3.6 + 4.6 * Rnd(id + 12 + m * 4), tn = PI / 2 + (Rnd(id + 13 + m * 4) - 0.5) * 2.6; int tone = (int)Clamp(1.6 + dy / sp * 2.2 + near * 1.3 + (Rnd(id + 210 + m) - 0.5) * 2.2, 0, 4); if (m % 3 == 0) leaf(x + 1.5, y + 2.5, l, l * 0.52, tn, body, 0.3 + 0.25 * near); gouache(x, y, l, l * 0.5, tn, light[tone], 0.7 + 0.25 * near); if (m % 7 == 0 && near > 0.15 || m % 3 == 0 && n == 0 && y < SNIP && x > SNIPL && x < 330) lines.Add(new[] { x, y, l, tn }); } }
        for (int k = 0; k < 420; k++) { double x = left + (right - left) * Rnd(k * 4 + 61000), v = gy - 12 + 92 * Rnd(k * 4 + 61001), q = fold(x), l = 2.4 + 4 * Rnd(k * 4 + 61002); if (Math.Abs(q) < 165 && Rnd(k * 4 + 61003) < 0.72) continue; var set = q < 0 && x < 430 ? warm : cool; gouache(x, v, l, l * 0.42, (Rnd(k + 63000) - 0.5) * 1.6, set[1 + (int)(3.99 * Rnd(k + 64000))], 0.75); }   // 바닥의 잔풀
        for (int k = 0; k < 90; k++) { double x = left + (right - left) * Rnd(k * 3 + 41000), v = (y0 - ry) / u + h / u * Rnd(k * 3 + 41001), l = 0.8 + 2.4 * Math.Pow(Rnd(k * 3 + 41002), 3); leaf(x, v, l, l, 0, fold(x) < 0 && x < 430 ? emerald : teal, 0.55); }   // 튄 물감 방울
        IntPtr img; fixed (int* s = px) img = Bmp(s, iw, ih, iw * 4); var was = now; Set(new M32(1, 0, 0, 1, 0, 0)); Image_(img, new F4(0, 0, iw * step, ih * step), new F4(0, 0, iw, ih)); Set(was); Marshal.Release(img);
        { IntPtr tooth = Tooth(); Rect(x0, y0, w, h, tooth); Marshal.Release(tooth); } Ruins(x0, w, gy, 1);
        Stroke(q => { foreach (var k in lines) { double cs = Math.Cos(k[3]) * k[2] * u, sn = Math.Sin(k[3]) * k[2] * u, x = rx + k[0] * u, y = ry + k[1] * u; q.End(false); q.M(x - cs, y - sn); q.L(x - cs * 0.3 - sn * 0.45, y - sn * 0.3 + cs * 0.45); q.L(x + cs, y + sn); q.L(x - cs * 0.3 + sn * 0.45, y - sn * 0.3 - cs * 0.45); q.L(x - cs, y - sn); } }, Ink("#264331a8"), 0.7, joined);
        Action<double, double, double, double, double, double, string, string> swirl = (a, b, turn, t0, t1, wide, c0, c1) => { double cs = Math.Cos(turn), sn = Math.Sin(turn); Func<double, double, F2> at = (g, m) => { double x = Math.Cos(g) * (a + m), y = Math.Sin(g) * (b + m); return new F2(rx + (x * cs - y * sn) * u, ry + (x * sn + y * cs) * u); }; F2 e0 = at(t0, 0), e1 = at(t1, 0); Fill(q => { for (int i = 0; i <= 40; i++) { double s = i / 40.0; F2 o = at(t0 + (t1 - t0) * s, wide * Math.Sin(PI * s)); q.L(o.x, o.y); } for (int i = 40; i >= 0; i--) { double s = i / 40.0; F2 o = at(t0 + (t1 - t0) * s, -wide * 0.35 * Math.Sin(PI * s)); q.L(o.x, o.y); } }, GradAt(e0.x, e0.y, e1.x, e1.y, new[] { c0, c1 })); };
        swirl(300, 256, 0.25, -2.75, -0.5, 9, "#26aa4eb8", "#e8f5d0d0"); swirl(292, 262, -0.5, -1.25, 0.7, 10, "#f8f8e8d8", "#349385b0"); swirl(312, 250, 0.45, 1.5, 3.6, 8, "#d5ee91c0", "#26aa4ea0"); swirl(330, 262, -0.8, 2.6, 4.4, 4, "#ffffffc0", "#ade782a0");
        Rubble(u);
        Action<double, double, double, double, double, double, string, string> blade = (x, v, dx, dv, bend, wide, c0, c1) => {   // 잉크 선을 두른 긴 잎
            var a = new List<F2>(); var b = new List<F2>(); var mid = new List<F2>(); for (int i = 0; i <= 12; i++) { double s = i / 12.0, px_ = 2 * s * (1 - s) * (dx * 0.25 + bend) + s * s * dx, py = 2 * s * (1 - s) * dv * 0.75 + s * s * dv, tx = 2 * (1 - 2 * s) * (dx * 0.25 + bend) + 2 * s * dx, ty = 2 * (1 - 2 * s) * dv * 0.75 + 2 * s * dv, len = Math.Sqrt(tx * tx + ty * ty) + 0.001, wd = wide * Math.Pow(1 - s, 0.75) * (0.55 + 1.5 * s * (1 - s) * 2); Func<double, F2> at = m => new F2(rx + (x + px_ - ty / len * m) * u, ry + (v + py + tx / len * m) * u); a.Add(at(wd)); b.Add(at(-wd)); mid.Add(at(wd * 0.12)); }
            b.Reverse(); var q = new List<double>(); foreach (var k in a) { q.Add(k.x); q.Add(k.y); } foreach (var k in b) { q.Add(k.x); q.Add(k.y); } var d = Lay(q.ToArray(), c0, c1, 0.97, new[] { rx + x * u, ry + v * u, rx + (x + dx) * u, ry + (v + dv) * u }); d.rag = 0.6; d.rim = 0.5; d.thin = 0.3; d.ink = Rgb("#20382b"); d.inkAl = 0.6; d.wide = 0.8 * u; var vein = new List<double>(); for (int i = 1; i < 11; i++) { vein.Add(mid[i].x); vein.Add(mid[i].y); } Line_(vein.ToArray(), "#f4f8d870", 1.0 * u); };
        for (int n = (int)Math.Floor(left / SPAN - 0.5); n <= (int)Math.Ceiling(right / SPAN + 0.5); n++) foreach (int sd in new[] { -1, 1 }) for (int k = 0; k < 11; k++) { double f = k / 10.0, x = n * SPAN + sd * (330 - 88 * Rnd(k * 7 + 51000 + sd)), tall = 80 + 175 * (1 - f) * (0.6 + 0.6 * Rnd(k * 7 + 51001 + sd)), dx = -sd * (30 + 110 * Rnd(k * 7 + 51002 + sd)) * (k % 4 == 3 ? -0.6 : 1), wd = 7 + 8 * Rnd(k * 7 + 51003 + sd); string c0 = sd < 0 && n <= 0 ? k % 3 == 0 ? "#56a548e8" : "#81b74ae8" : k % 3 == 0 ? "#0b4150f0" : "#2e6666f0", c1 = sd < 0 && n <= 0 ? k % 3 == 1 ? "#c2ea69e8" : "#c2ea69e8" : k % 3 == 1 ? "#75d3c8e8" : "#3eb4bae8"; blade(x, gy + 84, dx, -tall, sd * 18, wd, c0, c1); }
        Brush_(gy + 22);
        for (int i = 0; i < 46; i++) Dot(x0 + w * Rnd(i * 3 + 7001), y0 + h * Rnd(i * 3 + 7002), 0.8 + 1.5 * Rnd(i * 3 + 7003), Ink("#ffffffe0"));
        double[] fly = { -236, 150, 44, 0.6, 0.35, 236, 118, 34, -0.7, 0.6, 108, 262, 24, 0.5, 0.8, 640, -250, 60, 0.4, 0.3, 860, 120, 54, -0.5, 0.5, 1130, -330, 44, 0.6, 0.6, 1240, 210, 62, 0.3, 0.4, 520, 300, 46, -0.4, 0.5 }, white = { -36, -276, 20, 0.4, -196, -150, 18, 0.6, -58, 292, 20, -0.4, 244, 60, 18, 0.5, 740, -60, 26, 0.3, 1000, -190, 24, -0.5, 600, 90, 22, 0.6 };
        for (int i = 0; i < fly.Length; i += 5) Wing(rx + fly[i] * u, ry + fly[i + 1] * u, fly[i + 2] * u, fly[i + 3], false, fly[i + 4]); for (int i = 0; i < white.Length; i += 4) Wing(rx + white[i] * u, ry + white[i + 1] * u, white[i + 2] * u, white[i + 3], true);
        if (bare) Crest(u);
    }
    void Crest(double u) { Wing(rx - 128 * u, ry - 250 * u, 56 * u, -0.35, false); Rings(rx + 118 * u, ry - 262 * u, 21 * u, "#1a1a17", 0.92); }   // 창 위쪽의 나비와 고리. 선화 위에 놓인다
    IntPtr canvas;
    IntPtr Canvas() {   // 청록, 노랑, 분홍 망점이 각도를 달리해 겹친 결. 밝은 곳에서는 색점이, 어두운 곳에서는 밝은 실이 보인다. 커버에서 잰 간격 4.4픽셀과 각도 -17, 14, 45도를 32% 크기로 줄인 것
        if (canvas != IntPtr.Zero) return canvas; const int n = 204; var px = new int[n * n]; if (NOISE == null) Scene(1, 0, new int[1], j => { }, false); double[] cyan = Rgb("#0f8f62"), yellow = Rgb("#d9a514"), rose = Rgb("#8a5a46"), thread = Rgb("#fbffe6");
        const int q = 4, m4 = n * q; var wave = new double[m4]; for (int i = 0; i < m4; i++) wave[i] = Math.Cos(i * 2 * PI / m4);   // 픽셀 하나를 4 x 4로 나눠 그린 뒤 평균: 크게 그린 망점을 줄여서 본 것과 같다
        Func<int, int, int, int, double> dots = (x, y, a, b) => 0.5 * (wave[((a * x + b * y) % m4 + m4) % m4] + wave[((a * y - b * x) % m4 + m4) % m4]);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) {
            double v = 0, p = 1e-6, o = 1e-6, r = 1e-6, e = NOISE[(x * 31 + y * 7919) & 65535] - 0.5;
            for (int j = 0; j < q; j++) for (int i = 0; i < q; i++) { int X = x * q + i, Y = y * q + j; double c1 = dots(X, Y, 139, -44), c2 = dots(X, Y, 139, 35), c3 = dots(X, Y, 104, 104), P = Math.Max(0, c1 - 0.1), O = Math.Max(0, c2 - 0.2), R = Math.Max(0, c3 - 0.35); p += P; o += O; r += R; v += P * 0.62 + O * 0.5 + R * 0.3 - Math.Max(0, -c1 - 0.05) * 0.75 - Math.Max(0, -c2 - 0.3) * 0.3; }
            v = v / (q * q) * 2.2 + e * 0.3; var hue = new double[3]; for (int i = 0; i < 3; i++) hue[i] = (cyan[i] * p + yellow[i] * o + rose[i] * r) / (p + o + r); px[y * n + x] = v > 0 ? Pack(hue, Math.Min(0.5, v * 0.3)) : Pack(thread, Math.Min(0.5, -v * 0.34)); }
        fixed (int* s = px) canvas = BmpBrush(s, n, n * 4, Math.Max(1, Math.Floor(dp + 0.25)), 0, 0); V.F<SetI>(canvas, 8)(canvas, 1); V.F<SetI>(canvas, 9)(canvas, 1); return canvas;
    }
    IntPtr Tooth() {   // 종이의 오목한 곳에 고인 물감 알갱이
        int n = 240; var rnd = new Random(11); var px = new int[n * n]; double[] dark = Rgb("#2c4a2e"), pale = Rgb("#fffdf0"); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double e = rnd.NextDouble() - 0.5, c = Soft2(x / 2.4, y / 2.4, 8300) - 0.5, v = e * 0.4 + c * 0.75; px[y * n + x] = v < 0 ? Pack(dark, Math.Min(0.1, -v * 0.085)) : Pack(pale, Math.Min(0.34, v * 0.42)); }
        IntPtr b; fixed (int* s = px) b = BmpBrush(s, n, n * 4, 1 / scale, 0, 0); V.F<SetI>(b, 8)(b, 1); V.F<SetI>(b, 9)(b, 1); return b;
    }
    IntPtr paper;
    IntPtr Paper() {   // 오래된 종이의 결과 얼룩. 작은 그림 한 장을 이어 깐다
        if (paper != IntPtr.Zero) return paper; int n = 512; var px = new int[n * n]; double[] dark = Rgb("#8d8a62"), pale = Rgb("#ffffff"); if (NOISE == null) Scene(1, 0, new int[1], j => { }, false);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double e = Math.Min(1, Math.Min(Math.Min(x, n - 1 - x), Math.Min(y, n - 1 - y)) / 70.0), big = 0.5 + (Cloudy(x / 120.0, y / 120.0, 8100) - 0.5) * e, grain = NOISE[(x * 7 + y * 7919) & 65535] - 0.5, line = NOISE[(y * 131 + (x / 23) * 17) & 65535] - 0.5, spot = NOISE[(x / 3 * 3571 + y / 3 * 92821) & 65535] > 0.9965 ? 0.22 : 0, v = (big - 0.5) * 0.62 + grain * 0.085 + line * 0.05 - spot; px[y * n + x] = v < 0 ? Pack(dark, Math.Min(0.3, -v * 0.62)) : Pack(pale, Math.Min(0.4, v * 0.9)); }
        fixed (int* s = px) paper = BmpBrush(s, n, n * 4, 1 / scale, 0, 0); V.F<SetI>(paper, 8)(paper, 1); V.F<SetI>(paper, 9)(paper, 1); return paper;
    }
    void Bleed(List<double[]> all, double hw, double top, double foot) {   // 판 가장자리에서 안으로 번진 옅은 물감. 번진 끝이 조금 짙다
        int step = Rough ? 4 : 2, iw = (int)W / step + 2, ih = (int)H / step + 2; var px = new int[iw * ih];
        Scene(iw, ih, px, j => { double y = (j * step - oy) / scale; for (int i = 0; i < iw; i++) { double x = (i * step - ox) / scale; foreach (var f in all) { if (x < f[0] + 1 || x > f[2] - 1 || y < f[1] + 1 || y > f[3] - 1) continue; double ex = Math.Min(x - f[0], f[2] - x), ey = Math.Min(y - f[1], f[3] - y); if (ex * ex + ey * ey < 128) break; double d = Math.Min(ex, ey);
            if (f == all[0] && y < foot + 1) { double ax = Math.Abs(x - rx); double inn = y > top ? hw - ax : hw - Math.Sqrt(ax * ax + (y - top) * (y - top)); if (inn > -1.5) break; d = Math.Min(d, -inn); } if (d > 84) break;   // 물감이 닿지 않는 안쪽
            double n = Cloudy(x / 74, y / 74, 6100) + 0.25 * (Soft2(x / 9, y / 9, 6200) - 0.5), reach = 7 + 105 * Clamp(n - 0.4, 0, 1), s = reach - d; if (s <= 0) break; double a = Clamp(s / 1.6, 0, 1) * (0.07 + 0.13 * Math.Exp(-s / 2.4) + 0.12 * Clamp(1 - d / 16, 0, 1)); double m = Clamp(0.5 + (x - rx) / 420 + (Soft2(x / 210, y / 210, 6300) - 0.5) * 1.6, 0, 1); px[j * iw + i] = Pack(Mix(Rgb("#abbf41"), Rgb("#349385"), m), a); break; } } }, false);
        IntPtr img; fixed (int* s = px) img = Bmp(s, iw, ih, iw * 4); var was = now; Set(new M32(1, 0, 0, 1, 0, 0)); Image_(img, new F4(0, 0, iw * step, ih * step), new F4(0, 0, iw, ih)); Set(was); Marshal.Release(img);
    }
    void StageForest(double x0, double y0, double w, double h) {
        var had = new HashSet<string>(grads.Keys); ForestStage(x0, y0, w, h);
        foreach (var k in grads.Keys.Where(k => !had.Contains(k)).ToList()) { Marshal.Release(grads[k]); grads.Remove(k); }   // 바탕에 한 번 쓴 붓 수백 개를 들고 있지 않는다
    }
    IntPtr backRt, backBmp; double backX, backY, backK;
    void Behind(double x0, double y0, double w, double h) {   // 끄는 동안 쓰는 배경. 한 번 그린 그림을 턴테이블 자리에 맞춰 옮긴다
        if (backBmp == IntPtr.Zero) { IntPtr main = rt; V.Ok(V.F<MkCompat>(win, 12)(win, null, null, null, 0, out backRt)); V.Ok(V.F<MkOut>(backRt, 57)(backRt, out backBmp)); rt = backRt; V.F<Do0>(rt, 48)(rt); Clear("bg"); Base(); if (K == UMBRA) CityScene(x0, y0, w, h); else ForestScene(x0, y0, w, h); V.Ok(V.F<EndD>(rt, 49)(rt, null, null)); rt = main; backX = rx; backY = ry; backK = rk; }
        Set(new M32(1, 0, 0, 1, 0, 0)); var all = new F4(0, 0, W, H); Image_(backBmp, all, all);
        if (rx != backX || ry != backY || rk != backK) { double k = rk / backK, l = rx * scale + ox - (backX * scale + ox) * k, t = ry * scale + oy - (backY * scale + oy) * k; Image_(backBmp, new F4(l, t, l + W * k, t + H * k), all); }
        Base();
    }
    void ForestStage(double x0, double y0, double w, double h) {
        if (light) Behind(x0, y0, w, h); else ForestScene(x0, y0, w, h); if (bare) return;
        Rect(x0, y0, w, 52 - y0, Ink("#fbfaf4")); Rect(x0, y0, w, 51 - y0, Paper()); Rect(x0, 30, w, 21, Down_(30, 51, "#81b74a00", "#81b74a30")); Rect(x0, 51, w, 1.4, Ink("#475939")); if (NY > 0) { Rect(GM - 18, 57, x0 + w - GM + 18, NY - 6, Ink("#fbfaf4")); Rect(GM - 18, 51 + NY, x0 + w - GM + 18, 1.2, Ink("#475939")); }
        var sheets = new List<double[]>(); double ahw = 0, atop = 0, afoot = 0; var all = Frames(); double low = 0; foreach (var f in all) low = Math.Max(low, f[3]);
        for (int i = 0; i < 7; i++) {
            var f = new[] { all[i][0], all[i][1], all[i][2], low - all[i][3] < 12 ? low : all[i][3] };
            if (i > 0) { Shadow(Poly8(f[0], f[1] + 2, f[2], f[3] + 2, 8, 8, 8, 8), 4 * scale, "#20382b70"); IntPtr p = Shape(q => Notched(q, f[0], f[1], f[2], f[3], 10), true); Paint1(p, Ink("#fbfaf4")); Paint1(p, Paper()); Marshal.Release(p); Rim(f, 0, "#475939", 1.1); Rim(f, 3.2, "#96b69e90", 0.7); sheets.Add(f); continue; }
            double foot = 822 + LB, hw = LW / 2 + 12, top = 134 + Math.Sqrt(Math.Max(0, hw * hw - Math.Pow(rx - GL - 178, 2))) + 5; Action<Way, double> arch = (q, n) => { q.M(rx - hw + n, foot - n); q.L(rx + hw - n, foot - n); q.L(rx + hw - n, top); q.Back(rx, top, hw - n, 0, -PI); }; sheets.Insert(0, f); ahw = hw; atop = top; afoot = foot;
            IntPtr g = Shape(q => { q.M(f[0], f[1] + 10); Notched(q, f[0], f[1], f[2], f[3], 10); q.End(true); arch(q, 0); }, true); Paint1(g, Ink("#fbfaf4")); Paint1(g, Paper()); Marshal.Release(g); Rim(f, 0, "#475939", 1.1); Rim(f, 3.2, "#96b69e90", 0.7); Rect(f[0] + 10, f[1] + 1, f[2] - f[0] - 20, 30, Down_(f[1], f[1] + 31, "#81b74a10", "#81b74a00")); Rect(f[0] + 10, f[3] - 31, f[2] - f[0] - 20, 30, Down_(f[3] - 31, f[3], "#81b74a00", "#81b74a10"));
            Clip(f[0] + 5, 122, f[2] - f[0] - 10, top - 122, () => Ruins(x0, w, (foot - ry) / rk - 70, 0.5)); Crest(rk); g = Shape(q => arch(q, 0), true); Edge1(g, Ink("#475939"), 2); Marshal.Release(g); g = Shape(q => arch(q, 4), true); Edge1(g, Ink("#fdfbf3"), 5); Marshal.Release(g); g = Shape(q => arch(q, 7), true); Edge1(g, Ink("#475939"), 1); Marshal.Release(g);
            Wing(LR - 24, 112, 40, 0.3, false, 0.15);
        }
        Bleed(sheets, ahw, atop, afoot); for (int i = 2; i < 6; i++) { double a = all[i][0], b = all[i][1], c = all[i][2], d = low - all[i][3] < 12 ? low : all[i][3]; if (i != 3) PaperForest(a, b, c, d, i); Bough(c - 4, b + 7, PI - 0.04, Math.Min(92, (c - a) * 0.2), 19, i * 7); if (i == 3 && c - RANGEX > 300) Bough(c - 5, d - 14, PI + 0.2, Math.Min(170, c - RANGEX - 170), 30, 5); if (i == 2 && c - SUB[2] > 170) Bough(c - 5, d - 12, PI + 0.32, 74, 22, 9); }
    }

    static double[] NOISE; static double Soft2(double x, double y, int s) { int i = (int)Math.Floor(x), j = (int)Math.Floor(y); double u = x - i, v = y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); int a = i * 7919 + j * 104729 + s * 31, b = a + 104729; var n = NOISE; double p = n[a & 65535], q = n[a + 7919 & 65535], r = n[b & 65535], z = n[b + 7919 & 65535]; return (p + (q - p) * u) * (1 - v) + (r + (z - r) * u) * v; }
    int[] sceneWas; string sceneOf = "";
    void Scene(int iw, int ih, int[] px, Action<int> row, bool hold = true) {   // 여러 코어로 계산한다. 창 크기 신호가 끼어들면 그리던 그림이 사라지므로 신호를 받지 않고 기다린다
        string of = K + "/" + iw + "/" + W + "x" + H + "/" + rx + "/" + ry + "/" + rk; if (hold && of == sceneOf) { Array.Copy(sceneWas, px, px.Length); return; } if (NOISE == null) { var r = new Random(7); var n = new double[65536]; for (int i = 0; i < n.Length; i++) n[i] = r.NextDouble(); NOISE = n; }
        int next = -1, left = Math.Max(1, Environment.ProcessorCount - 1); var all = new System.Threading.Thread[left]; for (int i = 0; i < all.Length; i++) { all[i] = new System.Threading.Thread(() => { int j; while ((j = System.Threading.Interlocked.Increment(ref next)) < ih) row(j); System.Threading.Interlocked.Decrement(ref left); }); all[i].IsBackground = true; all[i].Start(); } while (System.Threading.Thread.VolatileRead(ref left) > 0) System.Threading.Thread.Sleep(1); if (hold) { sceneWas = (int[])px.Clone(); sceneOf = of; }
    }
    static double Cloudy(double x, double y, int s) { double v = 0, a = 0.5; for (int i = 0; i < 6; i++) { v += a * Soft2(x, y, s + i * 977); double q = x * 1.72 - y * 1.06; y = x * 1.06 + y * 1.72; x = q; a *= 0.5; } return v / 0.984; }

    // ---------- Dive: 둥근 화면으로 흘러나오는 노트 ----------
    // 기기의 발광판처럼 한 바퀴를 도는 무지개. 오른쪽에서 시계 방향으로 분홍, 보라, 파랑, 초록, 노랑, 주황
    static readonly double[] RAINAT = { 0, 0.09, 0.17, 0.26, 0.37, 0.48, 0.57, 0.66, 0.74, 0.8, 0.87, 0.94, 1 }; static readonly double[][] RAIN = new[] { "#ff1560", "#f010b0", "#a020f0", "#3a30ff", "#0a7cff", "#00c8e0", "#00d880", "#3fe030", "#c0f000", "#ffe000", "#ff9000", "#ff3a20", "#ff1560" }.Select(Rgb).ToArray();
    static double[] Rain(double t) { t -= Math.Floor(t); int i = 1; while (i < 12 && RAINAT[i] < t) i++; return Mix(RAIN[i - 1], RAIN[i], (t - RAINAT[i - 1]) / (RAINAT[i] - RAINAT[i - 1])); }
    static readonly double[][] LOGO = new[] { "#fd0285", "#ffd400", "#01a1e8" }.Select(Rgb).ToArray(); static double[] Logo(double u) { return LOGO[u < 0.2 ? 0 : u < 0.45 ? 1 : 2]; }
    void Turn(double a) {   // 무지개 붓을 가운데를 축으로 돌린다
        double k = scale * rk, h = Math.Ceiling(780 * k) / k / 2, c = Math.Cos(a), s = Math.Sin(a); var m = new M32(c / k, s / k, -s / k, c / k, CX - (c - s) * h, CY - (s + c) * h); V.F<SetM>(inkBrush, 5)(inkBrush, ref m);
    }
    double litTo;   // 발광판의 바깥 반지름
    void Lit(double al, double a, double z) {   // 안쪽 고리와 바깥 발광판을 같은 무지개로 한꺼번에 켠다
        if (z <= a || al <= 0) return; V.F<SetF>(inkBrush, 4)(inkBrush, (float)al); Action<double, double> ring = (r, w) => { if (z - a > 6.2831) Circle(r, inkBrush, w); else Stroke(p => p.Arc(CX, CY, r, a, z), inkBrush, w, IntPtr.Zero); };
        ring(239, 15); if (litTo > 281) Clip(CX - 286, CY - litTo, 572, 2 * litTo, () => ring((277 + litTo) / 2, litTo - 277));
    }
    void Spokes(double al) {   // 열두 칸으로 나누는 검은 살
        Clip(CX - 286, CY - 400, 572, 800, () => { Stroke(w => { for (int i = 0; i < 12; i++) { F2 p = Polar(i * PI / 6, 231), q = Polar(i * PI / 6, 247), r = Polar(i * PI / 6, 277), s = Polar(i * PI / 6, litTo); w.M(p.x, p.y); w.L(q.x, q.y); if (litTo > 281) { w.M(r.x, r.y); w.L(s.x, s.y); } } }, Ink("#050408", al), 3, IntPtr.Zero); if (litTo <= 281) return; double deep = litTo - 277;
            Stroke(w => { for (int i = 0; i < 72; i++) if (i % 6 != 0) { F2 p = Polar(i * PI / 36, 277), q = Polar(i * PI / 36, litTo); w.M(p.x, p.y); w.L(q.x, q.y); } }, Ink("#050408", 0.2 * al), 1, IntPtr.Zero); for (int i = 1; i < 4; i++) Circle(277 + deep * i / 4, Ink("#050408", 0.22 * al), 1);
            Circle(277 + deep * 0.1, Ink("#050408", 0.2 * al), deep * 0.2); Circle(277 + deep * 0.2, Ink("#050408", 0.11 * al), deep * 0.4); Circle(litTo - 2, Ink("#050408", 0.22 * al), 4);
        });
    }
    void RowDive(double x, double y, double w, double h, double ax, double ex, bool on, bool picked, bool over) {   // 곡 한 줄: 검은 번호 칸과 흰 판. 재생 중인 곡은 분홍, 검정, 노랑 세 면
        double e = x + w, c = y + h / 2; Action<string, double, double> band = (k, a, b) => Facet(k, a + 6, y, b + 6, y, b - 6, y + h, a - 6, y + h);
        if (!on) { Rect(x, y, 30, h, Across(x, x + 30, "#050408", "#4b4954")); Facet(picked ? "#a9e2ff" : over ? "#d9dce4" : "#ffffff", x + 30, y, e - 8, y, e, c, e - 8, y + h, x + 20, y + h); return; }
        Facet("#fd0285", x, y, ax - 2, y, ax - 14, y + h, x, y + h); band("#050408", ax - 8, ex - 8); Facet("#ffd400", ex - 2, y, e - 8, y, e, c, e - 8, y + h, ex - 14, y + h);
    }
    void StageDive(double x0, double y0, double w, double h) {   // 밝은 바탕에 로고처럼 큰 고리 셋, 그 위에 검은 판
        double X = x0 + w, Y = y0 + h; Rect(x0, y0, w, h, Ink("#e6e8ee")); double u = Math.Max(1, w / 1750); Ellipse(rx, ry, 640 * u, Ink("#ffd400"), 130 * u); Ellipse(rx, ry, 770 * u, Ink("#01a1e8"), 130 * u); Ellipse(rx, ry, 857 * u, Ink("#fd0285"), 44 * u); if (bare) return;
        Rect(x0, y0, w, 51 - y0, Ink("#0b0a0e"));  if (NY > 0) { Rect(GM - 18, 57, X - GM + 18, NY - 6, Ink("#0b0a0e")); }
        var all = Frames(); double low = 0; foreach (var f in all) low = Math.Max(low, f[3]);
        for (int i = 0; i < 7; i++) {
            double a = all[i][0], b = all[i][1], c = all[i][2], d = low - all[i][3] < 12 ? low : all[i][3]; Shadow(Poly8(a, b + 2, c, d + 2, 2, 2, 2, 2), 4 * scale, "#00000060"); Rect(a, b, c - a, d - b, Across(a, c, "#050408", "#17151b", "#232128")); 
            if (i > 0) continue;   // BEAT: 흰 테와 발광판. 글자에 닿지 않는 데까지만 커진다
            double ro = Math.Min(Math.Min(390 * rk, ry - b - 34), Math.Min(846 + LB - 18 - ry, Math.Sqrt(Math.Pow(rx - GL - 185, 2) + Math.Pow(ry - 124, 2)) - 5)), ri = 277 * rk, rim = Math.Min(38 * rk, (ro - ri) * 0.42), re = ro - rim; litTo = re / rk;
            Clip(a + 1, b, c - a - 2, d - b, () => {   // 게임기: 검은 몸체, 위의 흰 간판, 아래의 흰 옆판과 검은 조작부
                double foot = 822 + LB;
                Action<double, IntPtr> sign = (n, k) => Fill(q => { q.L(a + n, b); q.L(c - n, b); q.L(c - 11 - n, 236 - n * 2); q.L(a + 11 + n, 236 - n * 2); }, k); sign(0, Down_(b, 236, "#f3f4f7", "#edeff3", "#dbdee5")); sign(3.4, Ink("#17151c")); sign(5, Down_(b, 236, "#f3f4f7", "#edeff3", "#dee1e8"));
                foreach (int e in new[] { 1, -1 }) { double o = e > 0 ? a : c; Fill(q => { q.L(o, foot - 150); q.L(o + e * 14, foot - 138); q.L(o + e * 118, foot); q.L(o, foot); }, Down_(foot - 150, foot, "#f3f4f7", "#e3e5ec", "#d0d3db")); }
                IntPtr dark = Across(a, c, "#050408", "#17151b", "#232128"); Rect(a, foot, c - a, d - foot, dark); Rect(a, b, c - a, 4, dark); Rect(a, b, 2, d - b, dark); Rect(c - 2, b, 2, d - b, dark);
                Rect(a + 2, foot - 3.5, c - a - 4, 7, Ink("#fd0285", 0.16)); Rect(a + 2, foot - 1.2, c - a - 4, 2.4, Ink("#fd0285"));   // 조작부 가장자리의 분홍 선
                if (re <= ri + 4) return;
                for (int k = 6; k > 0; k--) Dot(rx + 0.5, ry + 1.5, ro + 6 + k * 1.5, Ink("#000000", 0.05)); Dot(rx, ry, ro + 6, dark);
                double at = re / ro, w_ = 1 - at; IntPtr tube = Radial(rx, ry, ro, new[] { 0, at, at + w_ * 0.12, at + w_ * 0.42, at + w_ * 0.62, at + w_ * 0.88, 1 }, "#a0a4af", "#a0a4af", "#ced2da", "#ffffff", "#f8f9fb", "#e1e4e9", "#c3c7cf"); Ellipse(rx, ry, ro - rim / 2, tube, rim); Marshal.Release(tube);   // 흰 테의 옅은 명암
                Ellipse(rx, ry, ro - rim / 2, Slant(rx - ro * 0.7, ry - ro * 0.7, rx + ro * 0.7, ry + ro * 0.7, "#ffffff28", "#ffffff00", "#1a1c3024"), rim);
                Stroke(g => { for (int k = 0; k < 8; k++) { double v = k * PI / 4 + PI / 8; g.M(rx + Math.Cos(v) * re, ry + Math.Sin(v) * re); g.L(rx + Math.Cos(v) * ro, ry + Math.Sin(v) * ro); } }, Ink("#7f8490"), 1.4, IntPtr.Zero);
            });
            Dot(rx, ry, ri, Across(a, c, "#050408", "#17151b", "#232128"));
        }
    }
    void Sector(double r0, double r1, double a, double z, string c, double al) { if (al > 0) Fill(w => { w.Arc(CX, CY, r1, a, z); w.Back(CX, CY, r0, z, a); }, Ink(c, al)); }
    void Lane(double whole) {   // 박자 선: 판정 고리가 차오르고, 지금 자리의 흰 칸에서 빛줄기가 나온다
        double top = -PI / 2; lines = whole * stay; Turn(-flow % 8 * PI / 4); Circle(239, Ink("#08060c", lines), 15.6); if (litTo > 281) Clip(CX - 286, CY - litTo, 572, 2 * litTo, () => Circle((277 + litTo) / 2, Ink("#08060c", lines), litTo - 277)); Lit(0.2 * lines, top, top + 2 * PI);
        foreach (var s in sweeps) { lines = whole * s.al; double from = s.from, end = s.end; if (beatGlow && end > from) foreach (var g in new[] { new[] { 34, 0.1 }, new[] { 25, 0.16 } }) { V.F<SetF>(inkBrush, 4)(inkBrush, (float)(g[1] * lines)); Stroke(p => p.Arc(CX, CY, 239, from, end), inkBrush, g[0], IntPtr.Zero); }
        if (s.past > 0.004 && 1.5 * PI - end > 0.004) { double was = lines; lines *= s.past; if (beatGlow) foreach (var g in new[] { new[] { 34, 0.1 }, new[] { 25, 0.16 } }) { V.F<SetF>(inkBrush, 4)(inkBrush, (float)(g[1] * lines)); Stroke(p => p.Arc(CX, CY, 239, end, 1.5 * PI), inkBrush, g[0], IntPtr.Zero); } Lit(lines, end, 1.5 * PI); lines = was; }
        Lit(lines, from, end); }
        lines = whole * stay; Spokes(lines); foreach (var s in sweeps) { lines = whole * s.al; double end = s.end, len = s.tail; if (litTo > 281) Clip(CX - 286, CY - litTo, 572, 2 * litTo, () => Sector(277, litTo, end - 0.055, end + 0.055, "#ffffff", lines));
        if (beatTail) for (int i = 0; i < 12 && len > 0.02; i++) Sector(137, 232, end - len * (i + 1) / 12, end - len * i / 12, i % 3 == 0 ? "#ffffff" : "#9fe4ff", 0.34 * (1 - i / 12.0) * (1 - i / 12.0) * lines);
        Sector(137, 232, end - 0.055, end + 0.055, "#ffffff", 0.5 * lines); Sector(229, 249, end - 0.055, end + 0.055, "#ffffff", lines); }
    }
}
