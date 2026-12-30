// 설정 창의 DSP 쪽: 7밴드 이퀄라이저, crossfeed, 좌우 폭, 피크 처리. 소리는 엔진(dsp.cs)이 바꾸고, 여기서는 값을 고르고 실제 곡선을 그린다
using System; using System.Linq; using System.Collections.Generic; using System.Threading.Tasks; using System.Windows.Forms; using Eq = TonekoNative.Eq;
unsafe partial class Full {
    static readonly string[] BANDS = { "60", "150", "400", "1k", "2.4k", "6k", "15k" }, PEAKS = { "off", "limiter", "clipper" }, PEAKNAME = { "Off", "Limiter", "Clipper" };
    static readonly string[] PEAKNOTE = { "Peaks above 0 dB are left alone and may distort.", "Smoothly turns down the volume where peaks would pass 0 dB.", "Cuts the tops of peaks near 0 dB. Punchier, with slight distortion." };
    static readonly string[] FEEDS = { "off", "light", "strong" }, FEEDNAME = { "Off", "Light", "Strong" }, FEEDNOTE = { "For headphones. Blends a little of each side into the other." };
    static readonly string[] SHAPES = { "Flat", "Warm Blanket", "Street Punch", "Club Night", "Full Middle", "String Bite", "Clear Window", "Sparkle", "Airy", "Lean and Bright", "Final Polish", "Silk", "Open Lows", "Firm Lows" };
    static readonly double[][] SHAPEOF = { new double[7],
        new[] { 2.3, 2.8, 0.8, -0.5, 0, -0.1, 0.2 }, new[] { 1.9, 1.4, 2.8, 0.9, 0.1, 1.1, -0.2 }, new[] { 2.4, 2.2, 0.3, 0.6, 0.9, 0.6, 1.5 }, new[] { -0.9, -0.5, 1.3, 0.2, 0.9, 1.6, 2 }, new[] { 0, 0, -0.5, -2, 0.5, 1.5, 2 },
        new[] { -0.2, -0.7, -1.6, -1.1, 0.5, 2.4, 0.8 }, new[] { 0, -0.1, 0, -0.6, 0.1, 0.3, 2.4 }, new[] { -1.3, -0.8, 0.8, 0.3, 0, 0, 1.9 }, new[] { -2, -2, -1, -0.3, 0, 0, 1.3 }, new[] { 0.2, 1.6, 2, -0.2, 0.6, 0, 0.8 },
        new[] { -1.6, -2, 0.8, 0.4, 0.4, -0.8, 1.6 }, new[] { -0.9, -2, -1.5, -0.5, -0.3, 0.1, 0.3 }, new[] { -0.6, -1.4, -2, -0.6, 0, 0, 0 } };
    bool EqOn { get { return set.B("eq"); } }
    double[] Gains { get { var r = new double[7]; var l = set.L("eqGains"); if (l != null) for (int i = 0; i < 7 && i < l.Count; i++) if (l[i] is double) r[i] = Clamp((double)l[i], -12, 12); return r; } }
    double Band(int i) { return i < 0 ? Clamp(set.N("eqPre"), -12, 12) : Gains[i]; }   // -1은 preamp
    double Wide_ { get { return Clamp(set.N("width", 100), 0, 150); } } void SetWide(double v) { v = Clamp(Math.Floor(v / 5 + 0.5) * 5, 0, 150); if (v == Wide_) return; set["width"] = v; SaveSoon(); }
    double Hard_ { get { return Clamp(set.N("clipHard"), 0, 100); } } void SetHard(double v) { v = Clamp(Math.Floor(v / 5 + 0.5) * 5, 0, 100); if (v == Hard_) return; set["clipHard"] = v; SaveSoon(); }
    string ShapeName { get { var g = Gains; int i = Array.FindIndex(SHAPEOF, s => s.SequenceEqual(g)); return i < 0 ? "Custom" : SHAPES[i]; } }
    object[][] ShapeOpts() { var r = SHAPES.Select(s => O(s, s)).ToList(); if (ShapeName == "Custom") r.Add(O("Custom", "Custom")); return r.ToArray(); }
    void PickShape(string s) { int i = Array.IndexOf(SHAPES, s); if (i < 0) return; set["eqGains"] = SHAPEOF[i].Select(v => (object)v).ToList(); set["eqPre"] = -Math.Max(0, SHAPEOF[i].Max()); SaveSoon(); }
    void SetBand(int i, double v) { v = Clamp(Math.Floor(v * 2 + 0.5) / 2, -12, 12); if (Band(i) == v) return; if (i < 0) set["eqPre"] = v; else { var g = Gains; g[i] = v; set["eqGains"] = g.Select(q => (object)q).ToList(); } SaveSoon(); }
    void BandKey(int i, int step) { double v = Band(i) * 2; SetBand(i, (step > 0 ? Math.Floor(v + 1e-6) + 1 : Math.Ceiling(v - 1e-6) - 1) / 2); }
    void ResetDsp() { set["eq"] = false; set["peak"] = "off"; set["truePeak"] = true; set["clipHard"] = 0.0; set["crossfeed"] = "off"; set["width"] = 100.0; set.Remove("eqGains"); set.Remove("eqPre"); set["rackOn"] = false; }   // 랙에 넣어 둔 플러그인과 폴더는 그대로 둔다

    string curveOf; double[] curve; const int DOTS = 106;
    static double HzAt(double band) { int i = (int)Math.Max(0, Math.Min(5, Math.Floor(band))); return Eq.HZ[i] * Math.Pow(Eq.HZ[i + 1] / Eq.HZ[i], band - i); }   // 손잡이 간격에 맞춘 주파수
    double[] Curve(double from, double to) {
        var g = Gains; string key = string.Join(",", g) + "|" + to; if (key == curveOf) return curve; var f = Eq.Solve(g, 48000); var r = new double[DOTS]; for (int i = 0; i < DOTS; i++) r[i] = Clamp(Eq.At(f, Clamp(HzAt(from + (to - from) * i / (DOTS - 1)), 15, 21500), 48000), -13.5, 13.5); curveOf = key; return curve = r;
    }
    static string Db(double v) { return v > 0 ? "+" + v.ToString("0.0", inv) : v < 0 ? "−" + (-v).ToString("0.0", inv) : "0.0"; }
    double EqBox(double y, double l, double w, bool draw) {   // 이퀄라이저 그림과 손잡이. 높이를 돌려준다
        const double HIGH = 202; if (!draw) return HIGH; bool on = EqOn; double was = alpha, gap = (w - 172) / 6, top = Math.Floor(y), zero = top + 78; Func<int, double> X = i => l + (i < 0 ? 66 : Math.Floor(150 + gap * i)); if (!on) alpha *= 0.4;
        foreach (int v in new[] { 12, 0, -12 }) { double q = zero - v * 5; IntPtr c = Ink(v == 0 ? "line" : "faint"); Rect(l + 36, q, 60, 1, c); Rect(l + 122, q, w - 122, 1, c); string s = v > 0 ? "+12" : v < 0 ? "−12" : "0"; Word(s, l + 26, q - 8, 17, 11, MF, Ink("gray"), 2); }
        for (int i = -1; i < 7; i++) Rect(X(i), zero - 60, 1, 121, Ink("line"));
        double x0 = l + 122, x1 = l + w; var g = Curve((122 - 150) / gap, (w - 150) / gap); Func<int, double> px_ = i => x0 + (x1 - x0) * i / (DOTS - 1), py_ = i => zero + 0.5 - g[i] * 5;
        Fill(q => { q.L(x0, zero + 0.5); for (int i = 0; i < DOTS; i++) q.L(px_(i), py_(i)); q.L(x1, zero + 0.5); }, Ink("pink", 0.14)); Stroke(q => { q.M(x0, py_(0)); for (int i = 1; i < DOTS; i++) q.L(px_(i), py_(i)); }, Ink("pink"), 2, joined);
        for (int i = -1; i < 7; i++) {
            int b = i; double v = Band(i), cx = X(i) + 0.5, cy = zero + 0.5 - v * 5, vy = top + 154; string id = "band-" + i; if (i < 0 && v != 0) Rect(cx - 1, Math.Min(cy, zero + 0.5), 2, Math.Abs(v) * 5, Ink("pink"));
            alpha = was; Dot(cx, cy, 7, Ink("bg")); if (!on) alpha *= 0.4; Dot(cx, cy, 7, Ink("pink")); { double keep = alpha; alpha = was; Dot(cx, cy, 5, Ink("bg")); alpha = keep; } if (on) Ringed(id, cx - 7, cy - 7, 14, 14, 7);
            bool hot = on && v != 0 && Hot(cx - 27, vy, 54, 19) && uy >= pageY && uy < pageY + dlg.view; Word(Db(v), cx, vy, 19, 13, MF, Ink(hot ? "mark" : "ink"), 1); Word(i < 0 ? "Preamp" : BANDS[i], cx, top + 173, 17.25, 11.5, MF, Ink("gray"), 1); if (!on) continue;
            wids.Add(new Wid { id = id, kind = 'v', x = cx - 27, y = top + 6, w = 54, h = 146, page = true, act = () => SetBand(b, (zero + 0.5 - uy) / 5) }); wids.Add(new Wid { id = "zero-" + i, kind = 'z', x = cx - 27, y = vy, w = 54, h = 19, page = true, act = () => SetBand(b, 0) });
        }
        alpha = was; Rect(l, top + HIGH - 1, w, 1, Ink("faint")); return HIGH;
    }
    double DspRows(double y, double l, double w, bool draw) {
        double from = y; y += EqBox(y, l, w, draw); y += ThreeRow(y, l, w, draw, "crossfeed", "Crossfeed", FEEDS, FEEDNAME, FEEDNOTE, true); y += WideRow(y, l, w, draw); y += RackRows(y, l, w, draw); y += ThreeRow(y, l, w, draw, "peak", "Peak control", PEAKS, PEAKNAME, PEAKNOTE, true); string peak = set.S("peak"); if (peak == "limiter") y += TrueRow(y, l, w, draw); else if (peak == "clipper") y += HardRow(y, l, w, draw); if (peak == "limiter" || peak == "clipper") y += LessRow(y, l, w, draw, peak); return y + FolderRows(y, l, w, draw) - from;
    }
    double TrueRow(double y, double l, double w, bool draw) {   // 리미터를 골랐을 때: true peak까지 막을지
        double h = 19.5 + 34.5; if (!draw) return h + 23; double t = y + 11, cx = l + w - 21, cy = Math.Floor(t + (h - 18) / 2 + 0.5); bool on = set.B("truePeak", true); RowText("True peak limiting", "The limiter also catches peaks that rise between samples.", l, t, w);
        if (on) { Round_(cx, cy, 18, 18, 2, Ink("pink")); Stroke(q => { q.M(cx + 3.8, cy + 10); q.L(cx + 7.6, cy + 13.2); q.L(cx + 14.2, cy + 4); }, Ink(dark ? "#3b3b3b" : "#ffffff"), 2.3, IntPtr.Zero); } else { Round_(cx, cy, 18, 18, 2, Ink(dark ? "#858585" : "#767676")); Round_(cx + 1, cy + 1, 16, 16, 1.5, Ink(dark ? "#3b3b3b" : "#ffffff")); }
        Ringed("set-truePeak", cx, cy, 18, 18, 2); wids.Add(new Wid { id = "set-truePeak", kind = 'c', x = l, y = y, w = w, h = h + 22, page = true, act = () => Setting("truePeak", !on) }); Rect(l, Math.Floor(y + h + 22 + 0.5), w, 1, Ink("faint")); return h + 23;
    }
    double HardRow(double y, double l, double w, bool draw) {   // 클리퍼를 골랐을 때: 얼마나 둥글게 깎을지. 숫자를 누르면 처음의 Soft
        double h = 19.5 + 34.5; if (!draw) return h + 23; double t = y + 11, v = Hard_, a = l + w - 243, len = 180, cy = Math.Floor(t + h / 2) + 0.5, x = a + len * v / 100, vx = l + w - 48; RowText("Knee", "Soft starts rounding below 0 dB. Hard cuts only at 0 dB.", l, t, w);
        Rect(a, cy - 0.5, len, 1, Ink("line")); Rect(a, cy - 1, x - a, 2, Ink("pink")); Dot(x, cy, 7, Ink("pink")); Dot(x, cy, 5, Ink("bg")); Ringed("clipHard", x - 7, cy - 7, 14, 14, 7); bool hot = v != 0 && Hot(vx, cy - 10, 48, 20) && uy >= pageY && uy < pageY + dlg.view; Word(v == 0 ? "Soft" : v == 100 ? "Hard" : v.ToString("0", inv) + "%", l + w, Math.Floor(cy - 9.5), 19, 13, MF, Ink(hot ? "mark" : "ink"), 2);
        wids.Add(new Wid { id = "clipHard", kind = 'v', x = a - 8, y = cy - 13, w = len + 16, h = 26, page = true, act = () => SetHard((ux - a) / len * 100) }); wids.Add(new Wid { id = "zero-clipHard", kind = 'z', x = vx, y = cy - 10, w = 48, h = 20, page = true, act = () => SetHard(0) }); Rect(l, Math.Floor(y + h + 22 + 0.5), w, 1, Ink("faint")); return h + 23;
    }
    double lessAt, lessNow, lessTop, lessTopAt, lessDrawn; bool lessAsk;
    double LessRow(double y, double l, double w, bool draw, string peak) {   // 지금 얼마나 줄고 있는지. 이 줄이 화면에 보이고 재생 중일 때만 1초에 스무 번 묻는다
        double h = 19.5 + 34.5; if (!draw) return h + 23; if (y + h < pageY || y > pageY + dlg.view) return h + 23; double t = y + 11, now = Ms(), a = l + w - 250, len = 180, cy = Math.Floor(t + h / 2), dt = Math.Min(200, now - lessDrawn) / 1000; lessDrawn = now;
        if (!paused && !lessAsk && now >= lessAt) { lessAt = now + 50; Forget(TakeLess()); } lessNow = Math.Max(0, lessNow - 24 * dt); if (lessNow < 0.05) lessNow = 0; if (now > lessTopAt + 1500) lessTop = lessNow; Func<double, double> X = v => len * Math.Min(1, v / 12);
        RowText("Reduction", peak == "limiter" ? "How much the limiter is turning the sound down now." : "How much is being cut off the peaks now.", l, t, w); Rect(a, cy - 3, len, 6, Ink("faint")); if (lessNow > 0) Rect(a, cy - 3, X(lessNow), 6, Ink("pink")); if (lessTop > 0) Rect(a + Math.Max(0, X(lessTop) - 2), cy - 5, 2, 10, Ink("ink"));
        for (int i = 0; i <= 12; i += 3) Rect(a + Math.Min(len - 1, Math.Floor(X(i))), cy + 6, 1, 3, Ink("line")); Word(Db(-Math.Round(lessTop, 1)) + " dB", l + w, cy - 9.5, 19, 13, MF, Ink("ink"), 2); Rect(l, Math.Floor(y + h + 22 + 0.5), w, 1, Ink("faint")); return h + 23;
    }
    void RowText(string name, string note, double l, double t, double w) { Word(name, l, t, 19.5, 13, MF, Ink("ink")); var notes = Wrap(note, w - 16 - 250, 11.5, MF); for (int i = 0; i < notes.Count; i++) Word(notes[i], l, t + 19.5 + 17.25 * i, 17.25, 11.5, MF, Ink("gray")); }
    double WideRow(double y, double l, double w, bool draw) {   // 좌우 폭. 막대는 0~150%, 숫자를 누르면 100%
        double h = 19.5 + 34.5; if (!draw) return h + 23; double t = y + 11, v = Wide_, a = l + w - 243, len = 180, cy = Math.Floor(t + h / 2) + 0.5, x = a + len * v / 150, one = Math.Floor(a + len / 1.5) + 0.5; var notes = Wrap("0% is mono, 100% is the original. Wider can push peaks past 0 dB.", w - 16 - 250, 11.5, MF);
        Word("Stereo width", l, t, 19.5, 13, MF, Ink("ink")); for (int i = 0; i < notes.Count; i++) Word(notes[i], l, t + 19.5 + 17.25 * i, 17.25, 11.5, MF, Ink("gray"));
        Rect(a, cy - 0.5, len, 1, Ink("line")); Rect(one - 0.5, cy - 5, 1, 10, Ink("line")); Rect(Math.Min(x, one), cy - 1, Math.Abs(x - one), 2, Ink("pink")); Dot(x, cy, 7, Ink("pink")); Dot(x, cy, 5, Ink("bg")); Ringed("width", x - 7, cy - 7, 14, 14, 7);
        double vx = l + w - 48; bool hot = v != 100 && Hot(vx, cy - 10, 48, 20) && uy >= pageY && uy < pageY + dlg.view; Word(v.ToString("0", inv) + "%", l + w, Math.Floor(cy - 9.5), 19, 13, MF, Ink(hot ? "mark" : "ink"), 2);
        wids.Add(new Wid { id = "width", kind = 'v', x = a - 8, y = cy - 13, w = len + 16, h = 26, page = true, act = () => SetWide((ux - a) / len * 150) }); wids.Add(new Wid { id = "zero-width", kind = 'z', x = vx, y = cy - 10, w = 48, h = 20, page = true, act = () => SetWide(100) });
        Rect(l, Math.Floor(y + h + 22 + 0.5), w, 1, Ink("faint")); return h + 23;
    }
    double ThreeRow(double y, double l, double w, bool draw, string key, string name, string[] vals, string[] names, string[] noteOf, bool line) {   // 셋 중 하나를 고르는 줄
        int at = Math.Max(0, Array.IndexOf(vals, set.S(key))); double sh = LineOf(0, 13) + 16, th = 19.5 + 34.5, h = Math.Max(th, sh), all = h + (line ? 23 : 22); if (!draw) return all;   // 설명이 한 줄이어도 높이는 두 줄로 같게
        var notes = Wrap(noteOf[Math.Min(at, noteOf.Length - 1)], w - 16 - 250, 11.5, MF); double t = y + 11, sx = l + w - 250, sy = Math.Floor(t + (h - sh) / 2 + 0.5); if (line) Rect(l, Math.Floor(y + h + 22 + 0.5), w, 1, Ink("faint")); Word(name, l, t, 19.5, 13, MF, Ink("ink")); for (int i = 0; i < notes.Count; i++) Word(notes[i], l, t + 19.5 + 17.25 * i, 17.25, 11.5, MF, Ink("gray"));
        if (K != 0) { for (int i = 0; i < 3; i++) { int n = i; Btn(key + "-" + i, names[i], sx + 1 + (Math.Round(248 * i / 3.0) + Math.Round(248 * (i + 1) / 3.0)) / 2 - 39, sy, 78, sh, i == at, () => Setting(key, vals[n]), false, true); } return all; }
        Round_(sx, sy, 250, sh, 5, Ink("line")); Round_(sx + 1, sy + 1, 248, sh - 2, 4, Ink("bg"));
        for (int i = 0; i < 3; i++) { int n = i; double a = sx + 1 + Math.Round(248 * i / 3.0), b = sx + 1 + Math.Round(248 * (i + 1) / 3.0); bool hot = Hot(a, sy, b - a, sh) && uy >= pageY && uy < pageY + dlg.view; if (i == at || hot) Clip(a, sy + 1, b - a, sh - 2, () => Round_(sx + 1, sy + 1, 248, sh - 2, 4, Ink(n == at ? "fill" : "node"))); Word(names[i], (a + b) / 2, sy, sh, 13, MF, Ink(i == at ? "on" : "ink"), 1); Ringed(key + "-" + i, a, sy + 1, b - a, sh - 2, 4); wids.Add(new Wid { id = key + "-" + i, kind = 'b', x = a, y = sy, w = b - a, h = sh, page = true, act = () => Setting(key, vals[n]) }); }
        return all;
    }
}
