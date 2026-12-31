// 맥판의 그리기. ui\*.cs는 모든 그리기를 V.F<함수꼴>(대상, 번호)로 부른다. Windows에서는 그것이 Direct2D와 DirectWrite의 함수고, 맥에서는 이 파일이 같은 일을 Skia로 한다.
// 그래서 화면 코드는 두 판이 똑같은 파일을 쓴다. 대상(IntPtr)은 진짜 주소가 아니라 아래 표의 번호다
using System; using System.Collections.Generic; using System.IO; using System.Runtime.InteropServices; using SkiaSharp; using Real = System.Runtime.InteropServices.Marshal; using HB = HarfBuzzSharp;

static class V {
    static class Of<T> { public static readonly T[] fn = new T[128]; }
    public static T F<T>(IntPtr o, int n) where T : class { return Of<T>.fn[n]; }
    public static void Put<T>(int n, T f) where T : class { Of<T>.fn[n] = f; }
    public static void Ok(int hr) { if (hr < 0) Real.ThrowExceptionForHR(hr); }
}

// 화면 코드의 Marshal은 이것이 된다. 표의 번호를 세고, 나머지는 그대로 넘긴다
static class Marshal {
    class Slot { public object o; public int n; }
    static readonly List<Slot> all = new List<Slot> { null }; static readonly Stack<int> free = new Stack<int>(); const long FIRST = 0x7e00000000000000;
    public static IntPtr Keep(object o) { int i; if (free.Count > 0) all[i = free.Pop()] = new Slot { o = o, n = 1 }; else { i = all.Count; all.Add(new Slot { o = o, n = 1 }); } return (IntPtr)(FIRST + i); }
    public static object Get(IntPtr p) { return all[(int)((long)p - FIRST)].o; }
    static bool Ours(IntPtr p) { return (long)p >= FIRST; }
    public static int AddRef(IntPtr p) { return Ours(p) ? ++all[(int)((long)p - FIRST)].n : Real.AddRef(p); }
    public static int Release(IntPtr p) {
        if (!Ours(p)) return Real.Release(p); int i = (int)((long)p - FIRST); var s = all[i]; if (--s.n > 0) return s.n;
        all[i] = null; free.Push(i); var d = s.o as IDisposable; if (d != null) d.Dispose(); return 0;
    }
    public static int Alive { get { return all.Count - 1 - free.Count; } }
    public static IntPtr GetComInterfaceForObject(object o, Type t) { return Keep(o); }
    public static IntPtr StringToHGlobalUni(string s) { return Real.StringToHGlobalUni(s); } public static void FreeHGlobal(IntPtr p) { Real.FreeHGlobal(p); }
    public static string PtrToStringUni(IntPtr p, int n) { return Real.PtrToStringUni(p, n); } public static object PtrToStructure(IntPtr p, Type t) { return Real.PtrToStructure(p, t); }
}

unsafe partial class Full {
    static class Sk {
        static T Of<T>(IntPtr p) where T : class { return Marshal.Get(p) as T; }
        static SKMatrix Mat(M32 m) { return new SKMatrix(m.a, m.c, m.e, m.b, m.d, m.f, 0, 0, 1); }
        static SKRect Box(F4 r) { return new SKRect(r.a, r.b, r.c, r.d); }
        static SKColorF Col(F4 c) { return new SKColorF(c.a, c.b, c.c, c.d); }

        // ---------- 그릴 곳 ----------
        class Target : IDisposable {
            public SKSurface s; public SKCanvas c; public int w, h; public IntPtr hwnd; SKImage shot; public M32 m = new M32(1, 0, 0, 1, 0, 0); public SKBlendMode mix = SKBlendMode.SrcOver;
            public void Size(int w, int h) { this.w = Math.Max(1, w); this.h = Math.Max(1, h); if (shot != null) shot.Dispose(); shot = null; if (s != null) s.Dispose(); s = null; c = null; if (!Late) { s = Make(Info(this.w, this.h)); c = s.Canvas; } }
#if MAC
            bool Late { get { return hwnd != IntPtr.Zero && Mac.Direct; } }   // 창의 그림은 그릴 때마다 Metal에게 새로 받는다
            static SKSurface Make(SKImageInfo i) { return Mac.Surface(i); } void Take() { if (!Late) return; s = Mac.Begin(Info(w, h)); c = s.Canvas; } public void Give() { Mac.End(s); if (!Late) return; s.Dispose(); s = null; c = null; }
#else
            const bool Late = false; static SKSurface Make(SKImageInfo i) { return SKSurface.Create(i); } void Take() { }
#endif
            public SKImage Shot() { return shot ?? (shot = s.Snapshot()); }
            public void Start() { if (shot != null) shot.Dispose(); shot = null; Take(); c.ResetMatrix(); m = new M32(1, 0, 0, 1, 0, 0); }
            public void Back() { c.Restore(); Put(m); }   // Direct2D는 오려 내기를 끝내도 변환이 그대로다
            public void Put(M32 v) { m = v; if (c == null) return; var q = Mat(v); c.SetMatrix(ref q); }
            public void Dispose() { if (shot != null) shot.Dispose(); if (s != null) s.Dispose(); }
        }
        static SKImageInfo Info(int w, int h) { return new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul); }
        class Pic : IDisposable { public SKImage im; public Target of; public int w, h; public SKImage Now { get { return of != null ? of.Shot() : im; } } public void Dispose() { if (im != null) im.Dispose(); } }

        // ---------- 붓 ----------
        class Stops : IDisposable { public SKColorF[] c; public float[] at; public void Dispose() { } }
        class Brush : IDisposable {
            public int kind; public F4 color; public float opacity = 1; public M32 m = new M32(1, 0, 0, 1, 0, 0); public Stops st; public F2 a, b; public float rx, ry; public SKImage im; public int ex, ey;   // 0 한 색, 1 곧은 그라데이션, 2 둥근 그라데이션, 3 그림
            SKShader made; readonly SKPaint p = new SKPaint { IsAntialias = true, StrokeMiter = 10 };
            static SKShaderTileMode Tile(int v) { return v == 1 ? SKShaderTileMode.Repeat : v == 2 ? SKShaderTileMode.Mirror : SKShaderTileMode.Clamp; }
            public void Changed() { if (made != null) { p.Shader = null; made.Dispose(); made = null; } }
            SKShader Make() {
                var q = Mat(m); if (kind == 1) return SKShader.CreateLinearGradient(new SKPoint(a.x, a.y), new SKPoint(b.x, b.y), st.c, null, st.at, SKShaderTileMode.Clamp, q);
                if (kind == 3) return SKShader.CreateImage(im, Tile(ex), Tile(ey), new SKSamplingOptions(SKFilterMode.Linear), q);
                var o = Mat(new M32(rx, 0, 0, ry, a.x, a.y)); q = q.PreConcat(o); if (b.x == 0 && b.y == 0) return SKShader.CreateRadialGradient(new SKPoint(0, 0), 1, st.c, null, st.at, SKShaderTileMode.Clamp, q);
                return SKShader.CreateTwoPointConicalGradient(new SKPoint(b.x / rx, b.y / ry), 0, new SKPoint(0, 0), 1, st.c, null, st.at, SKShaderTileMode.Clamp, q);
            }
            public SKPaint Paint(Target t) {
                if (kind == 0) p.ColorF = new SKColorF(color.a, color.b, color.c, color.d * opacity); else { if (made == null) p.Shader = made = Make(); p.ColorF = new SKColorF(0, 0, 0, opacity); }
                p.BlendMode = t.mix; p.Style = SKPaintStyle.Fill; p.PathEffect = null; return p;
            }
            public SKPaint Line(Target t, float w, IntPtr style) {
                var q = Paint(t); q.Style = SKPaintStyle.Stroke; q.StrokeWidth = w; var s = style == IntPtr.Zero ? null : Of<Pen>(style); q.StrokeCap = s == null ? SKStrokeCap.Butt : s.cap; q.StrokeJoin = s == null ? SKStrokeJoin.Miter : s.join; if (s != null && s.dash != null) q.PathEffect = s.Dash(w); return q;
            }
            public void Dispose() { Changed(); p.Dispose(); if (im != null) im.Dispose(); }
        }
        class Pen : IDisposable {
            public SKStrokeCap cap; public SKStrokeJoin join; public float[] dash; float of; SKPathEffect made;
            public SKPathEffect Dash(float w) { if (made == null || of != w) { if (made != null) made.Dispose(); of = w; made = SKPathEffect.CreateDash(Array.ConvertAll(dash, v => v * w), 0); } return made; }
            public void Dispose() { if (made != null) made.Dispose(); }
        }

        // ---------- 도형 ----------
        class Geo : IDisposable { public SKPathBuilder b = new SKPathBuilder(); public SKPath p; public void Dispose() { if (b != null) b.Dispose(); if (p != null) p.Dispose(); } }

        // ---------- 글꼴 ----------
        class Family { public string name; }
        class Match_ { public SKTypeface t; }
        class Face_ {
            public SKTypeface t; HB.Font hb; SKFont unit; readonly Dictionary<float, SKFont> sizes = new Dictionary<float, SKFont>(); public ushort[] fm;
            public static SKFont Make(SKTypeface t, float size) { return new SKFont(t, size, 1, 0) { Subpixel = true, Hinting = SKFontHinting.None, Edging = SKFontEdging.Antialias, LinearMetrics = true, BaselineSnap = false }; }
            public SKFont At(float size) { SKFont f; if (sizes.TryGetValue(size, out f)) return f; if (sizes.Count > 60) { foreach (var q in sizes.Values) q.Dispose(); sizes.Clear(); } return sizes[size] = Make(t, size); }
            public SKFont Unit { get { return unit ?? (unit = Make(t, t.UnitsPerEm)); } }
            public HB.Font Hb { get {
                if (hb == null) { int no; using (var s = t.OpenStream(out no)) { int n = (int)s.Length; IntPtr d = Real.AllocHGlobal(n); s.Read(d, n); using (var b = new HB.Blob(d, n, HB.MemoryMode.ReadOnly, () => Real.FreeHGlobal(d))) using (var f = new HB.Face(b, no)) { f.UnitsPerEm = t.UnitsPerEm; hb = new HB.Font(f); hb.SetScale(t.UnitsPerEm, t.UnitsPerEm); hb.SetFunctionsOpenType(); } } }
                return hb; } }
            static int U(byte[] b, int i) { return b == null || i + 1 >= b.Length ? 0 : b[i] << 8 | b[i + 1]; } static int I(byte[] b, int i) { return (short)U(b, i); }
            static uint Tag(string s) { return (uint)(s[0] << 24 | s[1] << 16 | s[2] << 8 | s[3]); }
            // 글꼴에 적힌 줄 높이. DirectWrite와 같은 규칙으로 고른다
            public ushort[] Fm() {
                if (fm != null) return fm; byte[] o, h; if (!t.TryGetTableData(Tag("OS/2"), out o)) o = null; if (!t.TryGetTableData(Tag("hhea"), out h)) h = null; int up = I(h, 4), down = -I(h, 6), gap = I(h, 8), x = U(o, 0) >= 2 ? I(o, 86) : 0;
                if (o != null && (U(o, 62) & 128) != 0) { up = I(o, 68); down = -I(o, 70); gap = I(o, 72); } else if (o != null && U(o, 74) + U(o, 76) > 0) { int a = U(o, 74), d = U(o, 76); gap = Math.Max(0, gap - (a + d - up - down)); up = a; down = d; }
                if (x <= 0) using (var q = Unit.GetGlyphPath(Unit.GetGlyph('x'))) if (q != null) x = (int)Math.Round(-q.TightBounds.Top); fm = new ushort[16]; fm[0] = (ushort)t.UnitsPerEm; fm[1] = (ushort)up; fm[2] = (ushort)down; fm[3] = (ushort)gap; fm[5] = (ushort)x; return fm;
            }
            public float Wide(ushort g) { ushort* q = stackalloc ushort[1]; q[0] = g; return Unit.GetGlyphWidths((IntPtr)q, 2, SKTextEncoding.GlyphId, null)[0]; }
            // 글자를 놓는다. 글자 쌍의 간격은 HarfBuzz가 정하고, 글자 폭은 Skia가 아는 값을 쓴다(굵기를 고른 가변 글꼴도 맞게)
            string last; bool lastPlain; HB.GlyphInfo[] ids; HB.GlyphPosition[] at;
            public int Place(string s, bool plain, out HB.GlyphInfo[] g, out HB.GlyphPosition[] p) {
                if (last != s || lastPlain != plain) using (var b = new HB.Buffer()) { b.AddUtf16(s); b.GuessSegmentProperties(); b.Direction = HB.Direction.LeftToRight; var f = Hb; f.Shape(b, plain ? NOLIG : NOTHING); ids = b.GlyphInfos; at = b.GlyphPositions; last = s; lastPlain = plain; for (int i = 0; i < ids.Length; i++) at[i].XAdvance += (int)Math.Round(Wide((ushort)ids[i].Codepoint)) - f.GetHorizontalGlyphAdvance(ids[i].Codepoint); }
                g = ids; p = at; return ids.Length;
            }
            static readonly HB.Feature[] NOTHING = { }, NOLIG = { HB.Feature.Parse("-liga"), HB.Feature.Parse("-clig") };
        }
        [StructLayout(LayoutKind.Sequential)] struct RunBuf { public ushort* id; public F2* at; public void* text, cluster; }
        [DllImport("libSkiaSharp", CallingConvention = CallingConvention.Cdecl)] static extern void sk_textblob_builder_alloc_run_pos(IntPtr b, IntPtr font, int n, IntPtr bounds, out RunBuf r);

        static int Out(object o, out IntPtr r) { r = Marshal.Keep(o); return 0; }
        static string opened; static readonly Dictionary<string, SKTypeface> fonts = new Dictionary<string, SKTypeface>();
        static SKTypeface Open(string path, int no) { SKTypeface t; string k = path + "|" + no; if (!fonts.TryGetValue(k, out t)) fonts[k] = t = SKTypeface.FromFile(path, no); return t; }

        public static readonly bool Ready = Start();
        static bool Start() {
            // 만들기
            V.Put<MkHwnd>(14, (IntPtr o, ref RtProps a, ref HwndProps b, out IntPtr r) => { var t = new Target { hwnd = b.hwnd }; t.Size(b.w, b.h); return Out(t, out r); });
            V.Put<MkStyle>(11, (IntPtr o, ref Style s, float* d, int n, out IntPtr r) => { var p = new Pen { cap = (SKStrokeCap)(s.start == 1 ? 2 : s.start == 2 ? 1 : 0), join = s.join == 1 ? SKStrokeJoin.Bevel : s.join == 2 ? SKStrokeJoin.Round : SKStrokeJoin.Miter }; if (n > 0) { p.dash = new float[n]; for (int i = 0; i < n; i++) p.dash[i] = d[i]; } return Out(p, out r); });
            V.Put<MkCompat>(12, (IntPtr o, void* size, void* px, void* fmt, int opt, out IntPtr r) => { var w = Of<Target>(o); var t = new Target(); t.Size(w.w, w.h); return Out(t, out r); });
            V.Put<MkCompat2>(12, (IntPtr o, F2* size, void* px, void* fmt, int opt, out IntPtr r) => { var w = Of<Target>(o); var t = new Target(); if (size == null) t.Size(w.w, w.h); else t.Size((int)Math.Ceiling(size->x), (int)Math.Ceiling(size->y)); return Out(t, out r); });
            V.Put<MkBmp>(4, (IntPtr o, long size, void* data, int pitch, ref BmpProps p, out IntPtr r) => { int w = (int)size, h = (int)(size >> 32); return Out(new Pic { im = SKImage.FromPixelCopy(Info(w, h), (IntPtr)data, pitch), w = w, h = h }, out r); });
            V.Put<CopyMem>(10, (IntPtr o, void* area, void* px, int pitch) => { var b = Of<Pic>(o); b.im.Dispose(); b.im = SKImage.FromPixelCopy(Info(b.w, b.h), (IntPtr)px, pitch); return 0; });
            V.Put<MkSolid>(8, (IntPtr o, ref F4 c, void* p, out IntPtr r) => Out(new Brush { color = c }, out r));
            V.Put<MkStops>(9, (IntPtr o, Stop* s, int n, int gamma, int extend, out IntPtr r) => { var t = new Stops { c = new SKColorF[n], at = new float[n] }; for (int i = 0; i < n; i++) { t.c[i] = Col(s[i].c); t.at[i] = s[i].at; } return Out(t, out r); });
            V.Put<MkLinear>(10, (IntPtr o, ref Two p, void* b, IntPtr stops, out IntPtr r) => Out(new Brush { kind = 1, a = p.a, b = p.b, st = Of<Stops>(stops) }, out r));
            V.Put<MkRadial>(11, (IntPtr o, void* p, void* b, IntPtr stops, out IntPtr r) => { var f = (float*)p; return Out(new Brush { kind = 2, a = new F2(f[0], f[1]), b = new F2(f[2], f[3]), rx = f[4], ry = f[5], st = Of<Stops>(stops) }, out r); });
            V.Put<MkBmpBrush>(7, (IntPtr o, IntPtr b, ref BrushProps p, void* q, out IntPtr r) => Out(new Brush { kind = 3, im = Of<Pic>(b).Now.Subset(Of<Pic>(b).Now.Info.Rect), ex = p.ex, ey = p.ey }, out r));
            V.Put<MkOut>(10, (IntPtr o, out IntPtr r) => { var g = new Geo(); g.b.FillType = SKPathFillType.EvenOdd; return Out(g, out r); });
            V.Put<MkOut>(17, (IntPtr o, out IntPtr r) => { Marshal.AddRef(o); r = o; return 0; });
            V.Put<MkOut>(57, (IntPtr o, out IntPtr r) => { var t = Of<Target>(o); return Out(new Pic { of = t, w = t.w, h = t.h }, out r); });
            V.Put<Query>(0, (IntPtr o, ref Guid id, out IntPtr r) => { Marshal.AddRef(o); r = o; return 0; });
            
#if MAC
            V.Put<GetDev>(73, (IntPtr o, out IntPtr d) => { d = Marshal.Keep(new object()); }); V.Put<ClearRes>(7, (o, ms) => Mac.Tidy(ms));
#else
            V.Put<GetDev>(73, (IntPtr o, out IntPtr d) => { d = IntPtr.Zero; });
#endif
            V.Put<Resz>(58, (IntPtr o, ref System.Drawing.Size s) => { Of<Target>(o).Size(s.Width, s.Height); return 0; });

            // 붓과 도형의 값
            V.Put<SetF>(4, (IntPtr o, float v) => { Of<Brush>(o).opacity = v; });
            V.Put<SetM>(5, (IntPtr o, ref M32 m) => { var b = Of<Brush>(o); b.m = m; b.Changed(); });
            V.Put<SetC>(8, (IntPtr o, ref F4 c) => { Of<Brush>(o).color = c; });
            V.Put<SetI>(3, (IntPtr o, int v) => { Of<Geo>(o).b.FillType = v == 1 ? SKPathFillType.Winding : SKPathFillType.EvenOdd; });
            V.Put<SetI>(8, (IntPtr o, int v) => { var q = Marshal.Get(o); var g = q as Geo; if (g != null) { if (v == 1) g.b.Close(); } else { var b = (Brush)q; b.ex = v; b.Changed(); } });
            V.Put<SetI>(9, (IntPtr o, int v) => { var b = Of<Brush>(o); b.ey = v; b.Changed(); });
            V.Put<Begin>(5, (IntPtr o, F2 p, int kind) => Of<Geo>(o).b.MoveTo(p.x, p.y));
            V.Put<AddL>(10, (IntPtr o, F2 p) => Of<Geo>(o).b.LineTo(p.x, p.y));
            V.Put<AddLs>(6, (IntPtr o, F2* p, int n) => { var b = Of<Geo>(o).b; for (int i = 0; i < n; i++) b.LineTo(p[i].x, p[i].y); });
            V.Put<AddA>(14, (IntPtr o, ref Arc a) => Of<Geo>(o).b.ArcTo(a.size.x, a.size.y, a.angle, a.large == 1 ? SKPathArcSize.Large : SKPathArcSize.Small, a.sweep == 1 ? SKPathDirection.Clockwise : SKPathDirection.CounterClockwise, a.to.x, a.to.y));
            V.Put<Hr0>(9, o => { var g = Of<Geo>(o); g.p = g.b.Detach(); g.b.Dispose(); g.b = null; return 0; });

            // 그리기
            V.Put<Do0>(48, o => Of<Target>(o).Start());
            V.Put<EndD>(49, (IntPtr o, void* a, void* b) => { var t = Of<Target>(o); if (t.hwnd != IntPtr.Zero) Present(t); return 0; });
            V.Put<SetM>(30, (IntPtr o, ref M32 m) => Of<Target>(o).Put(m));
            V.Put<SetC>(47, (IntPtr o, ref F4 c) => Of<Target>(o).c.Clear(new SKColorF(c.a, c.b, c.c, c.d)));
            V.Put<SetI>(34, (o, v) => { }); V.Put<SetP>(36, (o, p) => { }); V.Put<SetI>(78, (o, v) => { Of<Target>(o).mix = v == 3 ? SKBlendMode.Plus : v == 2 ? SKBlendMode.Darken : SKBlendMode.SrcOver; });
            V.Put<PushClip>(45, (IntPtr o, ref F4 r, int aa) => { var t = Of<Target>(o); t.c.Save(); t.c.ClipRect(Box(r), SKClipOperation.Intersect, aa == 0); });
            V.Put<Do0>(46, o => Of<Target>(o).Back());
            V.Put<PushL>(40, (IntPtr o, ref LayerP p, IntPtr layer) => {
                var t = Of<Target>(o); t.c.Save(); if (p.mask != IntPtr.Zero) { t.c.ClipPath(Of<Geo>(p.mask).p, SKClipOperation.Intersect, p.aa == 0); }
                t.c.ClipRect(Box(p.bounds), SKClipOperation.Intersect, false); using (var q = new SKPaint { ColorF = new SKColorF(0, 0, 0, p.opacity) }) t.c.SaveLayer(q); });
            V.Put<Do0>(41, o => { var t = Of<Target>(o); t.c.Restore(); t.Back(); });
            V.Put<DLine>(15, (o, a, b, br, w, st) => { var t = Of<Target>(o); t.c.DrawLine(a.x, a.y, b.x, b.y, Of<Brush>(br).Line(t, w, st)); });
            V.Put<DRect>(16, (IntPtr o, ref F4 r, IntPtr br, float w, IntPtr st) => { var t = Of<Target>(o); t.c.DrawRect(Box(r), Of<Brush>(br).Line(t, w, st)); });
            V.Put<FRect>(17, (IntPtr o, ref F4 r, IntPtr br) => { var t = Of<Target>(o); t.c.DrawRect(Box(r), Of<Brush>(br).Paint(t)); });
            V.Put<DRect>(20, (IntPtr o, ref F4 r, IntPtr br, float w, IntPtr st) => { var t = Of<Target>(o); t.c.DrawOval(r.a, r.b, r.c, r.d, Of<Brush>(br).Line(t, w, st)); });
            V.Put<FRect>(21, (IntPtr o, ref F4 r, IntPtr br) => { var t = Of<Target>(o); t.c.DrawOval(r.a, r.b, r.c, r.d, Of<Brush>(br).Paint(t)); });
            V.Put<DRound>(18, (IntPtr o, ref RR r, IntPtr br, float w, IntPtr st) => { var t = Of<Target>(o); t.c.DrawRoundRect(Box(r.r), r.x, r.y, Of<Brush>(br).Line(t, w, st)); });
            V.Put<FRound>(19, (IntPtr o, ref RR r, IntPtr br) => { var t = Of<Target>(o); t.c.DrawRoundRect(Box(r.r), r.x, r.y, Of<Brush>(br).Paint(t)); });
            V.Put<DGeo>(22, (o, geo, br, w, st) => { var t = Of<Target>(o); t.c.DrawPath(Of<Geo>(geo).p, Of<Brush>(br).Line(t, w, st)); });
            V.Put<FGeo>(23, (o, geo, br, op) => { var t = Of<Target>(o); t.c.DrawPath(Of<Geo>(geo).p, Of<Brush>(br).Paint(t)); });
            var plain = new SKPaint { IsAntialias = true };
            V.Put<DBmp>(26, (IntPtr o, IntPtr b, ref F4 to, float a, int mode, F4* from) => {
                var t = Of<Target>(o); var p = Of<Pic>(b); plain.ColorF = new SKColorF(0, 0, 0, a); plain.BlendMode = t.mix; var how = new SKSamplingOptions(mode == 0 ? SKFilterMode.Nearest : SKFilterMode.Linear); if (from == null) t.c.DrawImage(p.Now, Box(to), how, plain); else t.c.DrawImage(p.Now, Box(*from), Box(to), how, plain); });
            V.Put<DGlyphs>(29, (IntPtr o, F2 at, ref Run r, IntPtr br, int measuring) => {
                if (r.count == 0) return; var t = Of<Target>(o); var f = Of<Face_>(r.face).At(r.size); var off = (F2*)r.offsets; RunBuf b;
                using (var q = new SKTextBlobBuilder()) { sk_textblob_builder_alloc_run_pos(q.Handle, f.Handle, r.count, IntPtr.Zero, out b); float x = 0; for (int i = 0; i < r.count; i++) { b.id[i] = r.glyphs[i]; b.at[i] = new F2(off == null ? x : x + off[i].x, off == null ? 0 : -off[i].y); x += r.advances[i]; } using (var blob = q.Build()) if (blob != null) t.c.DrawText(blob, at.x, at.y, Of<Brush>(br).Paint(t)); }
                GC.KeepAlive(f); });

            // 글꼴
            V.Put<GetColl>(3, (IntPtr o, out IntPtr r, int check) => Out(new object(), out r));
            V.Put<FindFam>(5, (IntPtr o, string name, out int i, out int ok) => { opened = name; i = 0; using (var t = SKTypeface.FromFamilyName(name)) ok = t != null && t.FamilyName.StartsWith(name) ? 1 : 0; return 0; });
            V.Put<GetFam>(4, (IntPtr o, int i, out IntPtr r) => Out(new Family { name = opened }, out r));
            V.Put<Match>(7, (IntPtr o, int weight, int stretch, int style, out IntPtr r) => Out(new Match_ { t = SKTypeface.FromFamilyName(Of<Family>(o).name, weight, stretch, SKFontStyleSlant.Upright) }, out r));
            V.Put<MkOut>(13, (IntPtr o, out IntPtr r) => Out(new Face_ { t = Of<Match_>(o).t }, out r));
            V.Put<MkFile>(7, (IntPtr o, string path, void* time, out IntPtr r) => Out(path, out r));
            V.Put<MkFace>(9, (IntPtr o, int type, int n, ref IntPtr files, int index, int sim, out IntPtr r) => Out(new Face_ { t = Open(Of<string>(files), index) }, out r));
            V.Put<MkParams>(12, (IntPtr o, float gamma, float contrast, float level, int geometry, int mode, out IntPtr r) => Out(new object(), out r));
            V.Put<Glyphs>(11, (IntPtr o, uint* code, int n, ushort* g) => { var f = Of<Face_>(o).Unit; for (int i = 0; i < n; i++) g[i] = f.GetGlyph((int)code[i]); return 0; });
            V.Put<GetFm>(8, (IntPtr o, ushort* m) => { var q = Of<Face_>(o).Fm(); for (int i = 0; i < 8; i++) m[i] = q[i]; });
            V.Put<GetGm>(10, (IntPtr o, ushort* g, int n, GM_* m, int side) => { var f = Of<Face_>(o); for (int i = 0; i < n; i++) m[i].adv = (uint)Math.Round(f.Wide(g[i])); return 0; });
            V.Put<OutlineOf>(14, (IntPtr o, float em, ushort* g, float* adv, F2* off, int n, int side, int rtl, IntPtr sink) => {
                var f = Of<Face_>(o).At(em); var b = Of<Geo>(sink).b; b.FillType = SKPathFillType.Winding; float x = 0; for (int i = 0; i < n; i++) { using (var p = f.GetGlyphPath(g[i])) if (p != null) b.AddPath(p, x, 0, SKPathAddMode.Append); x += adv[i]; } return 0; });
            V.Put<MkOut>(21, (IntPtr o, out IntPtr r) => Out(new object(), out r));
            V.Put<Analyze>(3, (IntPtr o, IntPtr src, int at, int n, IntPtr sink) => { var s = new Script(); Of<Ask>(sink).SetScript(at, n, ref s); return 0; });
            V.Put<GetGlyphs_>(7, (IntPtr o, char* s, int n, IntPtr face, int side, int rtl, ref Script sc, char* locale, void* num, void* f, void* fl, int fr, int max, ushort* map, ushort* tp, ushort* g, ushort* gp, out int count) => {
                HB.GlyphInfo[] a; HB.GlyphPosition[] p; count = Of<Face_>(face).Place(new string(s, 0, n), fr > 0, out a, out p); if (count > max) return unchecked((int)0x8007007A); for (int i = 0; i < count; i++) g[i] = (ushort)a[i].Codepoint; if (n > 0) tp[0] = (ushort)(fr > 0 ? 1 : 0); return 0; });
            V.Put<GetPlaces>(8, (IntPtr o, char* s, ushort* map, ushort* tp, int n, ushort* g, ushort* gp, int gn, IntPtr face, float em, int side, int rtl, ref Script sc, char* locale, void* f, void* fl, int fr, float* adv, F2* off) => {
                HB.GlyphInfo[] a; HB.GlyphPosition[] p; var w = Of<Face_>(face); int k = w.Place(new string(s, 0, n), n > 0 && tp[0] == 1, out a, out p); double u = em / w.t.UnitsPerEm; for (int i = 0; i < Math.Min(k, gn); i++) { adv[i] = (float)(p[i].XAdvance * u); off[i] = new F2(p[i].XOffset * u, p[i].YOffset * u); } return 0; });
            return true;
        }

#if TRY_ON_WINDOWS   // 이 PC에서 Direct2D 화면과 견줄 때만
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("gdi32.dll")] static extern int SetDIBitsToDevice(IntPtr dc, int x, int y, int w, int h, int sx, int sy, int first, int lines, IntPtr bits, int* head, int use);
        static void Present(Target t) { using (var m = t.s.PeekPixels()) { int* h = stackalloc int[10]; h[0] = 40; h[1] = t.w; h[2] = -t.h; h[3] = 1 | 32 << 16; for (int i = 4; i < 10; i++) h[i] = 0; IntPtr dc = GetDC(t.hwnd); SetDIBitsToDevice(dc, 0, 0, t.w, t.h, 0, 0, 0, t.h, m.GetPixels(), h, 0); ReleaseDC(t.hwnd, dc); } }
#endif
#if MAC
        static void Present(Target t) { t.Give(); }
        public static void Save(IntPtr o, string path) { using (var im = Of<Target>(o).s.Snapshot()) using (var d = im.Encode(SKEncodedImageFormat.Png, 100)) using (var f = File.Create(path)) d.SaveTo(f); }
#endif
        public static int Factory(out IntPtr f) { return Ready ? Out(new object(), out f) : Out(null, out f); }
    }
}
