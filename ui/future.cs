// 특수 테마 WE ARE THE FUTURE. 흰 포스터 위의 굵은 분홍·보라 테, 가운데를 가로지르는 초록 띠, 흩어진 원과 점판. 그 위에 사진처럼 그린 보라 바이닐 한 장. 모두 코드로 그린다
using System; using System.Linq; using System.Collections.Generic; using System.Runtime.InteropServices;
unsafe partial class Full {
    const string GREENF = "#01af84", PURPLEF = "#601986", PINKF = "#e95098", YELLOWF = "#f7ee13", BROWNF = "#804e21", BLACKF = "#231815";

    // ---------- 글자: 가는 선과, 면을 채워 잘라낸 글자 ----------
    static List<double[]> GeoParts(char c, double h, out double wide) {   // 높이 1, 밑줄 0, 위는 -1. h는 선의 굵기. 소문자 o는 비스듬히 가른 O
        var o = new List<double[]>(); double q = PI / 2, t = h / 2; wide = 0.68; Action<double, double, double, double> R = (a, b, x, y) => o.Add(new[] { a, b, x, b, x, y, a, y }); Action<double[]> P = p => o.Add(p);
        Action<double, double, double, double, double, double> ring = (cx, cy, ro, ri, a, z) => { var p = new List<double>(); int n = 40; for (int i = 0; i <= n; i++) { double g = a + (z - a) * i / n; p.Add(cx + Math.Cos(g) * ro); p.Add(cy + Math.Sin(g) * ro); } if (ri > 0) for (int i = n; i >= 0; i--) { double g = a + (z - a) * i / n; p.Add(cx + Math.Cos(g) * ri); p.Add(cy + Math.Sin(g) * ri); } o.Add(p.ToArray()); };
        Action<double, double, double, double> S = (a, b, x, y) => { double dx = x - a, dy = y - b, l = Math.Sqrt(dx * dx + dy * dy), u = -dy / l * t, v = dx / l * t; P(new[] { a + u, b + v, x + u, y + v, x - u, y - v, a - u, b - v }); };   // 비스듬한 선
        switch (c) {
            case 'T': R(0, -1, 0.72, -1 + h); R(0.36 - t, -1, 0.36 + t, 0); wide = 0.72; break;
            case 'O': ring(0.5, -0.5, 0.51, 0.51 - h, 0, 2 * PI); wide = 1; break;
            case 'o': { double cut = Math.Asin(h * 0.5 / 0.51); ring(0.5, -0.5, 0.51, 0, PI / 4 + cut, PI / 4 + PI - cut); ring(0.5, -0.5, 0.51, 0, PI / 4 + PI + cut, PI / 4 + 2 * PI - cut); wide = 1; break; }   // 비스듬히 가른 원
            case 'N': P(new[] { 0, -1 + h * 2.2, 0.68 - 0.02, 0, 0, 0 }); P(new[] { -0.02, -1, 0.66, -1, 0.66, -h * 2.2 }); break;   // 두 세모
            case 'E': case 'F': case 'L': R(0, -1, h, 0); if (c != 'L') { R(0, -1, 0.66, -1 + h); R(0, -0.5 - t, 0.64, -0.5 + t); } if (c != 'F') R(0, -h, 0.67, 0); wide = c == 'L' ? 0.62 : 0.67; break;
            case 'K': R(0, -1, h, 0); S(h, -0.38, 0.62, -1 + t * 0.7); S(0.23, -0.6, 0.66, -t * 0.7); wide = 0.69; break;
            case 'P': case 'R': R(0, -1, h, 0); R(0, -1, 0.38, -1 + h); R(0, -0.44 - h, 0.38, -0.44); ring(0.38, -0.72, 0.28, 0.28 - h, -q, q); if (c == 'R') S(0.34, -0.46, 0.64, -t * 0.6); wide = 0.67; break;
            case 'B': R(0, -1, h, 0); P(new[] { h * 1.9, -1, 0.3, -1, 0.3, -0.49, h * 1.9, -0.49 }); P(new[] { h * 1.9, -0.51, 0.3, -0.51, 0.3, 0, h * 1.9, 0 }); ring(0.3, -0.745, 0.255, 0, -q, q); ring(0.3, -0.255, 0.255, 0, -q, q); wide = 0.56; break;
            case 'D': R(0, -1, h, 0); ring(h * 2, -0.5, 0.5, 0, -q, q); wide = 0.5 + h * 2; break;
            case 'G': ring(0.5, -0.5, 0.51, 0.51 - h, 0, 2 * PI - 0.75); R(0.52, -0.5, 1.01, -0.5 + h); wide = 1; break;
            case 'C': ring(0.5, -0.5, 0.51, 0.51 - h, 0.8, 2 * PI - 0.8); wide = 0.86; break;
            case 'A': P(new[] { 0.4, -1, 0.4 + 0.29, -0.28 - t, 0.11, -0.28 - t }); P(new[] { 0.09, -0.28 + t, 0.71, -0.28 + t, 0.8, 0, 0, 0 }); wide = 0.8; break;
            case 'Y': S(0.02, -1 + t * 0.6, 0.36, -0.45); S(0.7, -1 + t * 0.6, 0.36, -0.45); R(0.36 - t, -0.47, 0.36 + t, 0); wide = 0.72; break;
            case 'S': ring(0.3, -0.735, 0.265, 0.265 - h, q, 2 * PI - 0.35); ring(0.3, -0.265, 0.265, 0.265 - h, -q, PI - 0.35); wide = 0.58; break;
            case 'I': R(0, -1, h, 0); wide = h; break;
            case 'M': R(0, -1, h, 0); R(0.84 - h, -1, 0.84, 0); S(t, -1 + t, 0.42, -0.34); S(0.84 - t, -1 + t, 0.42, -0.34); wide = 0.84; break;
            case 'W': S(t, -1, 0.26, -t); S(0.26, -t, 0.5, -0.9); S(0.5, -0.9, 0.74, -t); S(0.74, -t, 1 - t, -1); wide = 1; break;
            case 'U': R(0, -1, h, -0.36); R(0.72 - h, -1, 0.72, -0.36); ring(0.36, -0.36, 0.36, 0.36 - h, 0, PI); wide = 0.72; break;
            case 'H': R(0, -1, h, 0); R(0.68 - h, -1, 0.68, 0); R(0, -0.5 - t, 0.68, -0.5 + t); break;
            case ' ': wide = 0.5; break;
            default: wide = -1; break;
        }
        foreach (var p in o) { double s = 0; int n = p.Length / 2; for (int i = 0; i < n; i++) { int k = (i + 1) % n; s += p[2 * i] * p[2 * k + 1] - p[2 * k] * p[2 * i + 1]; } if (s < 0) for (int i = 0; i < n / 2; i++) { int k = n - 1 - i; double x = p[2 * i], y = p[2 * i + 1]; p[2 * i] = p[2 * k]; p[2 * i + 1] = p[2 * k + 1]; p[2 * k] = x; p[2 * k + 1] = y; } }   // 겹친 조각이 서로 지우지 않게 도는 쪽을 맞춘다
        return o;
    }
    static double GeoWide(string s, double cap, double gap, double h) { double w = 0, one; foreach (char c in s) { GeoParts(c, h, out one); w += Math.Max(0, one) * cap + gap; } return w - gap; }
    void Geo(string s, double x, double y, double cap, double gap, double h, IntPtr br) {
        Fill(q => { double at = x, one; foreach (char c in s) { foreach (var p in GeoParts(c, h, out one)) { q.End(true); for (int i = 0; i < p.Length; i += 2) { double a = at + p[i] * cap, b = y + p[i + 1] * cap; if (i == 0) q.M(a, b); else q.L(a, b); } } GeoParts(c, h, out one); at += Math.Max(0, one) * cap + gap; } }, br);
    }

    // ---------- 무늬 ----------
    void Hatch(double x, double y, double r, string c) {   // 비스듬한 줄로 채운 원
        double s = Math.Max(2.2, r / 3.4); Fill(q => { double k = Math.Sqrt(0.5); for (double d = -r + s * 0.2; d < r; d += s) { double e = Math.Min(r, d + s * 0.56); q.End(true); for (int i = 0; i <= 4; i++) { double m = d + (e - d) * i / 4, l = Math.Sqrt(Math.Max(0, r * r - m * m)); double a = x + (m + l) * k, b = y + (m - l) * k; if (i == 0) q.M(a, b); else q.L(a, b); } for (int i = 4; i >= 0; i--) { double m = d + (e - d) * i / 4, l = Math.Sqrt(Math.Max(0, r * r - m * m)); q.L(x + (m - l) * k, y + (m + l) * k); } } }, Ink(c));
    }
    void Spot(double x, double y, double r, char kind, string c) { if (kind == '#') Hatch(x, y, r, c); else if (kind == 'o') Ellipse(x, y, r * 0.86, Ink(c), r * 0.28); else Dot(x, y, r, Ink(c)); }
    void Pegs(double x, double y, int cols, int rows, double step, double r, string c) { for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++) Dot(x + i * step, y + j * step, r, Ink(c)); }   // 점판
    void Stick(double x, double y, double l, double w, string c) { Line(x, y, x + l, y - l, Ink(c), w); }

    void HeadFuture(string no, string name, double x, double y) {   // 초록 바탕이 흰 판의 귀를 파고든 자리에 흰 글자
        double px = 16.5, r = x + 32 + Wide(name, px, false, 1.3, 8) + 15; double[] f = Frames().Where(q => q[0] <= x && q[2] > x && q[1] < y).OrderBy(q => -q[1]).First(); double a = no == "06" ? -ox / scale : f[0], t = f[1];
        Rect(a, t - 0.6, r - a, y + 9 - t, Ink(GREENF)); Txt(no + ".", x, y, px, Ink("#ffffff"), false, 0.6, 0, 8); Txt(name, x + 32, y, px, Ink("#ffffff"), false, 1.3, 0, 8);
    }

    // ---------- 포스터 ----------
    void StageFuture(double x0, double y0, double w, double h) { var had = new HashSet<string>(grads.Keys); FutureStage(x0, y0, w, h); foreach (var k in grads.Keys.Where(k => !had.Contains(k)).ToList()) { Marshal.Release(grads[k]); grads.Remove(k); } }
    static readonly string[] SPOTS = {   // 가로(원판 가운데에서), 세로, 모양, 색. 마지막이 R이면 오른쪽 끝에서 잰다
        "-262 -215 * #f7ee13", "-262 -160 # #8a8482", "-262 -105 * #804e21", "238 -215 * #e95098", "262 -270 # #601986", "-200 -270 o #e95098", "262 -160 * #601986", "262 -105 o #e95098",
        "-262 105 o #601986", "-262 160 * #f7ee13", "-210 215 # #804e21", "-262 262 * #231815", "-150 272 * #e95098", "262 105 * #f7ee13", "150 272 # #231815", "262 262 o #231815", "262 328 * #f7ee13", "-262 328 # #e95098",
        "380 -215 * #f7ee13", "470 -160 # #01af84", "560 -270 * #601986", "660 -105 o #e95098", "760 -215 * #e95098", "860 -270 # #804e21", "420 105 # #e95098", "520 215 * #804e21", "640 272 * #231815", "760 160 * #601986", "880 105 o #231815",
        "-70 -215 * #804e21 R", "-70 -105 # #e95098 R", "-150 -160 * #f7ee13 R", "-70 105 * #601986 R", "-70 215 # #231815 R", "-140 272 * #f7ee13 R", "-200 -300 # #601986 R", "-260 160 o #01af84 R" };
    void Poster(double x0, double y0, double w, double h) {
        double u = rk, X = x0 + w, l = rx - 262 * u, r = X - (l - x0), t = 15 * u; Rect(x0, y0, w, h, Ink("#ffffff")); Action<double, double, string> box = (a, b, c) => Frame(l, ry + a * u, r - l, (b - a) * u, Ink(c), t); box(-215, -105, PINKF); box(105, 215, PURPLEF);
        for (int i = 0; i < 2; i++) { double at = i == 0 ? rx + 170 * u : X - 330 * u; if (i == 0 || at > rx + 420 * u) Pegs(at, ry + 92 * u, 9, 15, 13 * u, 4.2 * u, GREENF); } Rect(x0, ry - 76 * u, w, 152 * u, Ink(GREENF));
        Stick(rx - 246 * u, ry - 222 * u, 46 * u, 4 * u, YELLOWF); Stick(rx - 250 * u, ry + 268 * u, 54 * u, 4 * u, BROWNF); Stick(X - 190 * u, ry - 190 * u, 52 * u, 4 * u, YELLOWF); Stick(X - 120 * u, ry + 300 * u, 54 * u, 4 * u, BROWNF);
        foreach (var s in SPOTS) { var q = s.Split(' '); double a = double.Parse(q[0], inv), b = double.Parse(q[1], inv); bool far = q.Length > 4; if (!far && a > 300 && rx + a * u > X - 300 * u || far && X + a * u < rx + 330 * u || !bare && ry + (b + 20) * u > 808 + LB) continue; Spot((far ? X : rx) + a * u, ry + b * u, 15 * u, q[2][0], q[3]); }
        for (double y = ry + 400 * u, n = 0; y < y0 + h; y += 66 * u, n++) for (double x = l, k = 0; x < X; x += 66 * u, k++) { int i = (int)(n * 37 + k * 11); if (Rnd(i + 3) < 0.2 && (bare || y + 20 * u < 808 + LB) && (y > 160 || x > LR + 40)) Spot(x, y, 15 * u, "*#*o"[(int)(Rnd(i + 9) * 4)], new[] { YELLOWF, PINKF, PURPLEF, BROWNF, GREENF, BLACKF }[(int)(Rnd(i + 21) * 6)]); }
        for (double y = ry - 346 * u, n = 0; y > y0; y -= 66 * u, n++) for (double x = l, k = 0; x < X; x += 66 * u, k++) { int i = (int)(n * 41 + k * 13 + 500); if (Rnd(i + 3) < 0.2 && (bare || y + 20 * u < 808 + LB) && (y > 160 || x > LR + 40)) Spot(x, y, 15 * u, "*#*o"[(int)(Rnd(i + 9) * 4)], new[] { YELLOWF, PINKF, PURPLEF, BROWNF, GREENF, BLACKF }[(int)(Rnd(i + 21) * 6)]); }
    }
    void FutureStage(double x0, double y0, double w, double h) {
        if (bare) { Cover_(x0, y0, w, h); return; } Poster(x0, y0, w, h); double X = x0 + w; var all = Frames(); double low = 0, foot = 822 + LB; foreach (var f in all) low = Math.Max(low, f[3]);
        Rect(all[0][2], y0, X - all[0][2], h, Ink(GREENF)); Rect(x0, foot - 12, w, y0 + h - foot + 12, Ink(GREENF)); Rect(x0, y0, w, 52 - y0, Ink("#ffffff")); Rect(x0, 50, w, 3, Ink(GREENF)); if (NY > 0) { Rect(GM - 18, 57, X - GM + 18, NY - 6, Ink("#ffffff")); Rect(GM - 18, 50 + NY, X - GM + 18, 3, Ink(GREENF)); }
        for (int i = 0; i < 7; i++) { double a = all[i][0], b = i == 0 ? foot : all[i][1], c = all[i][2], d = low - all[i][3] < 12 ? low : all[i][3]; Rect(a, b, c - a, d - b, Ink("bg")); }   // 초록 바탕 위의 테두리 없는 흰 판
    }
    // ---------- 이름 ----------
    const double WORDW = 5.725;   // 글자 높이를 1로 본 이름의 폭
    void WordFuture(double x, double y, double c) {   // 왼쪽 아래와 글자 높이. 선 굵기 0.074, T·N·E·K의 폭은 모두 0.66, O는 온전한 원. 글자 사이는 둥근 글자 옆까지 모두 0.205. N은 면을 채우고 글자 선 굵기의 사선으로 가른다. 마지막 O는 꽉 찬 원
        const double h = 0.074; IntPtr b = Ink("#ffffff"); double at = x; Action<double[]> P = p => Fill(q => { for (int i = 0; i < p.Length; i += 2) q.L(at + p[i] * c, y + p[i + 1] * c); }, b);
        P(new[] { 0, -1, 0.66, -1, 0.66, -1 + h, 0.33 + h / 2, -1 + h, 0.33 + h / 2, 0, 0.33 - h / 2, 0, 0.33 - h / 2, -1 + h, 0, -1 + h }); at += 0.865 * c;
        Ellipse(at + 0.515 * c, y - 0.5 * c, (0.515 - h / 2) * c, b, h * c); at += 1.235 * c;
        double n = 0.66, g = h * Math.Sqrt(n * n + 1) / (2 * n); P(new[] { 0, g - 1, 0, 0, n - n * g, 0 }); P(new[] { n * g, -1, n, -1, n, -g }); at += 0.865 * c;
        P(new[] { 0, -1, 0.66, -1, 0.66, -1 + h, h, -1 + h, h, -0.5 - h / 2, 0.64, -0.5 - h / 2, 0.64, -0.5 + h / 2, h, -0.5 + h / 2, h, -h, 0.66, -h, 0.66, 0, 0, 0 }); at += 0.865 * c;
        double e = h * Math.Sqrt(0.5 * 0.5 + 0.55 * 0.55) / 0.5, v = 0.5 * h / (0.66 - e); P(new[] { 0, -1, h, -1, h, -0.5 - v, 0.66 - e, -1, 0.66, -1, e, -0.5, 0.66, 0, 0.66 - e, 0, h, -0.5 + v, h, 0, 0, 0 }); at += 0.865 * c;
        Dot(at + 0.515 * c, y - 0.5 * c, 0.515 * c, b);
    }
    double boxU, boxW; void BoxFuture(double w, double h) { double c = Math.Min(w * 0.8 / (WORDW + 0.22), h * 0.18); boxW = (WORDW + 0.22) * c / 2; boxU = 1.22 * c / 152; }   // 로딩 화면의 초록 상자. 이름이 네 변에 꽉 찬다
    void Cover_(double x0, double y0, double w, double h) {   // 로딩 화면: 앨범 표지의 짜임 그대로 가운데에 세운다
        BoxFuture(w, h); double u = boxU, cx = x0 + w / 2, cy = y0 + h / 2, l = cx - boxW, r = cx + boxW, t = 17 * u; Rect(x0, y0, w, h, Ink("#ffffff"));
        for (int j = -12; j <= 12; j++) for (int i = -30; i <= 30; i++) { double x = cx + i * 72 * u, y = cy + j * 72 * u; if (x < x0 - 20 * u || x > x0 + w + 20 * u || y < y0 - 20 * u || y > y0 + h + 20 * u || Math.Abs(x - cx) < boxW + 40 * u && Math.Abs(y - cy) < 290 * u) continue; int s = i * 37 + j * 101 + 4000; if (Rnd(s) < 0.17) Spot(x, y, 16 * u, "*#*o"[(int)(Rnd(s + 9) * 4)], new[] { YELLOWF, PINKF, PURPLEF, BROWNF, GREENF, BLACKF }[(int)(Rnd(s + 21) * 6)]); }
        Frame(l + t / 2, cy - 262 * u, r - l - t, 140 * u, Ink(PINKF), t); Frame(l + t / 2, cy + 142 * u, r - l - t, 140 * u, Ink(PURPLEF), t); Pegs(r - 250 * u, cy + 166 * u, 11, 12, 13.5 * u, 4.4 * u, GREENF);
        Stick(l + boxW * 1.06, cy - 232 * u, 58 * u, 4.5 * u, YELLOWF); Stick(l + 24 * u, cy + 322 * u, 76 * u, 4.5 * u, BROWNF);
        foreach (var s in new[] { "0.1 -288 * #f7ee13", "0.05 -192 # #8a8482", "0 -104 * #804e21", "0.62 -288 * #e95098", "0.93 -192 * #601986", "1 -254 # #e95098", "0.72 -112 o #e95098", "0.1 112 o #601986", "0.03 210 * #f7ee13", "0.17 210 # #804e21", "0.1 306 * #e95098", "0.38 306 # #231815", "0.72 212 * #f7ee13", "0.93 112 o #231815", "0.97 306 * #601986", "-0.02 306 * #231815" }) { var q = s.Split(' '); Spot(l + double.Parse(q[0], inv) * 2 * boxW, cy + double.Parse(q[1], inv) * u, 16 * u, q[2][0], q[3]); }
        Rect(l, cy - 76 * u, r - l, 152 * u, Ink(GREENF));
    }
    void TitleFuture() {
        var was = now; Base(); double x0 = -ox / scale, y0 = -oy / scale, w = W / scale, h = H / scale; BoxFuture(w, h); double u = boxU, c = 152 * u / 1.22, cx = x0 + w / 2, cy = y0 + h / 2; WordFuture(cx - WORDW * c / 2, cy + c / 2, c);
        string s = "WE ARE THE FUTURE"; double c2 = 14 * u, g2 = 14 * u, w2 = GeoWide(s, c2, g2, 0.17); Geo(s, cx - w2 / 2, cy + 108 * u, c2, g2, 0.17, Ink(GREENF)); Set(was);
    }
    void LabelFuture() { Dot(0, 0, 124.5 / 0.78, Ink(GREENF)); double c = 46; WordFuture(-WORDW * c / 2, c / 2, c); }   // 커버가 없는 곡: 초록 라벨 위의 이름

    // ---------- 보라 바이닐 ----------
    IntPtr vinyl; double vinylN; const double VR = 250;
    void DiscFuture() {   // 사진처럼 빛이 도는 반투명한 판. 한 번 계산해 두고 쓴다
        IntPtr sh = Radial(CX + 7, CY + 13, 270, new[] { 0, 0.86, 0.93, 1 }, "#1a0c2480", "#1a0c2478", "#1a0c2430", "#1a0c2400"); Dot(CX + 7, CY + 13, 270, sh); Marshal.Release(sh);
        double n = Math.Ceiling(2 * VR * rk * scale); if (vinyl == IntPtr.Zero || !Rough && vinylN != n) { Drop(ref vinyl); vinylN = n; vinyl = Vinyl((int)n); } Image_(vinyl, new F4(CX - VR, CY - VR, CX + VR, CY + VR), new F4(0, 0, vinylN, vinylN));
    }
    IntPtr Vinyl(int n) {
        var px = new int[n * n]; double k = 2 * VR / n; double[] deep = Rgb("#3c0c5a"), body = Rgb("#6a1d94"), glow = Rgb("#a24cc9"), white = { 255, 240, 255 };
        Scene(n, n, px, j => {
            for (int i = 0; i < n; i++) {
                double x = (i + 0.5) * k - VR, y = (j + 0.5) * k - VR, r = Math.Sqrt(x * x + y * y), edge = Clamp((246 - r) / k + 0.5, 0, 1); if (edge <= 0) continue; double g = Math.Atan2(y, x);
                bool gap = r > 167 && r < 170.5 || r > 199 && r < 202 || r > 226.5 || r < 141; double ridge = gap ? 0 : Soft2(r * 1.9, 3.3, 611) - 0.5, loud = gap ? 0.3 : 0.55 + 0.45 * Soft2(r / 7, 1.7, 612);
                double wob = 0.05 * (Soft2(r / 9, 8.1, 613) - 0.5), a = Math.Cos(g + 2.28 + wob), b = Math.Cos(g + 0.72 - wob); double s1 = Math.Pow(Math.Abs(a), 26), s2 = Math.Pow(Math.Abs(b), 90), s3 = Math.Pow(Math.Abs(a), 5);   // 홈에 걸린 빛은 가운데를 지나는 부채꼴이 된다
                double thin = Clamp((r - 120) / 126, 0, 1), side = 0.5 - 0.5 * (x + y) / 348; var c = Mix(deep, body, Clamp(0.35 + 0.5 * side + 0.25 * thin, 0, 1)); c = Mix(c, glow, Clamp(0.1 + 0.5 * s3 * loud + 0.18 * ridge, 0, 1)); c = Mix(c, white, Clamp((0.34 * s1 + 0.2 * s2) * loud * (1 + 0.7 * ridge), 0, 1));
                if (r > 240) { double e = (r - 240) / 6, lit = Math.Max(0, Math.Cos(g + 2.28)), back = Math.Max(0, -Math.Cos(g + 2.28)); c = Mix(c, white, Clamp(Math.Sin(e * PI) * (0.14 + 0.62 * lit * lit + 0.3 * back * back), 0, 1)); c = Mix(c, deep, Clamp((e - 0.72) * 2.4, 0, 0.7)); }   // 둥글린 테두리
                px[j * n + i] = Pack(c, edge);
            }
        }, false);
        fixed (int* p = px) return Bmp(p, n, n, n * 4);
    }

    // ---------- 단추 ----------
    string KeyFuture(double half, bool main, bool picked, bool hot, bool off, bool top, bool fix) {   // 테두리 없는 아이콘. 재생과 고른 것만 납작한 원 위에 놓인다
        hot = hot && !off; double r = main ? 19 : top || fix ? 14 : 17; if (main) Dot(0, 0, r, Ink(hot ? "#019a74" : GREENF)); else if (picked) Dot(0, 0, r, Ink(PURPLEF)); else if (hot) Dot(0, 0, r, Ink("node")); return main || picked ? "#ffffff" : off ? null : BLACKF;
    }
}