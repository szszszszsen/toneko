// 특수 테마 Umbra와 Unattended의 장식. 원판의 그림, 판의 빈자리에 놓는 무늬, 판 뒤의 옅은 무늬. 모두 코드로 그린다
using System.Linq;
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
unsafe partial class Full {
    // 원판의 장식은 세 선(반지름 152, 180, 208)이 지나지 않는 고리 158~174, 186~202, 214~230 안에만 둔다. 각은 도, 12시가 0이고 시계 방향
    static double Deg(double d) { return (d - 90) * PI / 180; }
    // ---------- Umbra ----------
    void Plus(double x, double y, double step, int cols, int rows, string c) { double r = step * 0.27; Stroke(q => { for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++) { double a = x + i * step, b = y + j * step; q.M(a - r, b); q.L(a + r, b); q.M(a, b - r); q.L(a, b + r); } }, Ink(c), 1, IntPtr.Zero); }
    void Specks(double x, double y, double step, double n, int cols, int rows, string c) { var br = Ink(c); for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++) if (rows < 5 || !(j == rows - 1 && i < cols / 4 || j == 0 && i >= cols - cols / 5)) Rect(x + i * step, y + j * step, n, n, br); }
    void Hoops(double x, double y, double r, string c) { for (int i = -1; i <= 1; i++) Ellipse(x, y + i * r * 0.38, r, Ink(c), 1); }   // 겹친 원 셋
    void Halftone(double x, double y, double w, double h, string c, bool back) {   // 망점이 커지며 까맣게 차오르는 띠
        double n = 3; int cols = (int)(w / n), rows = (int)(h / n); w = cols * n; h = rows * n; var br = Ink(c); for (int i = 0; i < cols; i++) { double t = (i + 0.5) / cols; if (back) t = 1 - t; double s = n * Math.Min(1, 0.12 + 1.15 * t); if (s >= n) { Rect(x + i * n, y, n + 0.2, h, br); continue; } for (int j = 0; j < rows; j++) Rect(x + i * n + (n - s) / 2, y + j * n + (n - s) / 2, s, s, br); } Frame(x, y, w, h, br, 0.8);
    }
    void Bars(double x, double y, double w, double h, int seed, string c) { var br = Ink(c); double at = 0; for (int i = 0; at < w - 1; i++) { double b = new[] { 1.5, 3, 4.5, 7.5 }[(int)(Rnd(seed + i * 2) * 3.99)]; b = Math.Min(b, w - at); Rect(x + at, y, b, h, br); at += b + (Rnd(seed + i * 2 + 1) < 0.7 ? 1.5 : 3); } }
    void Globe(double x, double y, double w, double h, string c) { var br = Ink(c); Stroke(q => { for (int i = 0; i <= 5; i++) { double s = i / 5.0; q.End(false); for (int m = 0; m <= 28; m++) { double g = m * PI / 14, cs = Math.Cos(g), sn = Math.Sin(g); q.L(x + w / 2 * s * Math.Sign(cs) * Math.Pow(Math.Abs(cs), 0.7), y + h / 2 * Math.Sign(sn) * Math.Pow(Math.Abs(sn), 0.7)); } } q.End(false); q.M(x - w / 2, y); q.L(x + w / 2, y); }, br, 0.8, IntPtr.Zero); }
    void Tall3(double x, double y, double w, double h, string c) { Stroke(q => { for (int i = 0; i < 3; i++) { double a = x + i * w * 1.14; q.End(false); q.M(a, y); q.L(a + w, y); q.L(a + w, y + h); q.L(a, y + h); q.L(a, y); q.L(a + w, y + h); q.End(false); q.M(a + w, y); q.L(a, y + h); } }, Ink(c), 0.9, IntPtr.Zero); }   // X가 든 좁은 네모 셋
    static readonly string[] TALLY = { "", "/", "//", "///", "/L", "L", "L/" };
    double Tally(int n, double x, double y, double h, string c) {   // 비스듬한 막대로 적은 번호. 너비를 돌려준다. x는 왼쪽, y는 아래
        double at = x, t = h * 0.34; foreach (char k in TALLY[n]) { double a = at, r = a + h * 0.95; Facet(c, a, y, a, y - t, r - t, y - h, r, y - h, r, y - h + t, a + t, y); if (k == 'L') { Facet(c, a, y, a + t * 0.9, y - t * 0.9, a + h * 1.05, y - t * 0.9, a + h * 1.05, y); at += h * 0.85; } else at += h * 0.55; } return at - x + h * 0.45;
    }
    void DiscUmbra() {   // 검은 원판에는 가는 눈금과 작은 십자만 둔다
        string c = "#dfe8ee"; Func<double, double, F2> at = (r, d) => new F2(CX + Math.Cos(Deg(d)) * r, CY + Math.Sin(Deg(d)) * r);
        Stroke(w => { for (int i = 0; i < 5; i++) foreach (double b in new[] { 80.0, 260 }) { double d = b + i * 5; F2 o = at(194, d); w.End(false); w.M(o.x - 2.6, o.y); w.L(o.x + 2.6, o.y); w.End(false); w.M(o.x, o.y - 2.6); w.L(o.x, o.y + 2.6); } }, Ink(c, 0.42), 0.9, IntPtr.Zero);   // 십자
        Stroke(w => { for (int i = 0; i < 60; i++) { double d = i * 6; bool tall = i % 5 == 0; F2 p = at(tall ? 160 : 164, d), q = at(tall ? 172 : 168, d); w.End(false); w.M(p.x, p.y); w.L(q.x, q.y); } }, Ink(c, 0.3), 0.9, IntPtr.Zero);   // 가는 눈금
    }
    void PaperUmbra(double a, double b, double c, double d, int seed) {   // 흰 판 뒤의 옅은 네모 타일과 모서리의 원호
        Clip(a + 4, b + 4, c - a - 8, d - b - 8, () => {
            double n = 34; for (int j = 0; b + 4 + j * n < d; j++) for (int i = 0; a + 4 + i * n < c; i++) if (Soft2(i / 1.7, j / 1.4, 500 + seed) + 0.3 * Rnd(seed * 977 + i * 31 + j * 67) > 0.72) Rect(a + 4 + i * n, b + 4 + j * n, n, n, Ink("#cddbe640"));
            for (int i = 0; i < 4; i++) Ellipse(seed % 2 == 0 ? c - 6 : a + 6, d + 34 + i * 17, 118, Ink("#0b0d1016"), 1);
        });
    }
    void StripUmbra(double a, double c, double y, double h, int kind) {   // 숫자 줄의 오른쪽 빈자리. 자리가 모자라면 오른쪽 것부터만 놓는다
        string k = "#0b0d10"; double x = c; Func<double, bool> room = w => { if (x - w < a) return false; x -= w; return true; }; double gap = 15;
        if (kind == 1) { if (room(40)) { Globe(x + 20, y + h / 2, 38, h * 0.62, k); x -= gap; } if (room(104)) { Bars(x, y + 2, 104, h - 4, 33, k); x -= gap; } if (room(50)) { Specks(x, y + 5, 4.4, 2, 12, 5, k); x -= gap; } if (room(72)) { Halftone(x, y + 5, 72, h - 10, k, false); x -= gap; } if (room(26)) Plus(x + 3, y + h / 2 - 9, 9, 3, 3, k); }
        else { if (room(33)) { Tall3(x, y + 1, 10, h - 2, k); x -= gap; } if (room(24)) Plus(x + 3, y + h / 2 - 9, 9, 3, 3, k); }
    }
    void SkyUmbra(double a, double b, double c) {   // BEAT 판에서 원판 둘레의 하늘과 어둠에 놓는 것
        double u = Math.Max(0.7, rk), t = b + 66 * u; Hoops(c - 48 * u, t + 10 * u, 27 * u, "#0b0d10c0"); Tall3(c - 118 * u, b + 34 * u, 9 * u, 27 * u, "#0b0d10c0");
        double y = ry - 176 * u; Halftone(a + 1, y, 58 * u, 15 * u, INK_, true); Specks(a + 12, y + 27 * u, 10 * u, 1.6, 4, 3, "#0b0d10c0");
        Plus(a + 14, ry + 194 * u, 12 * u, 3, 3, "#eef3f7d0"); Bars(c - 74 * u, ry + 212 * u, 58 * u, 13 * u, 71, "#eef3f7d8"); Crossed(c - 26 * u, ry + 184 * u, 11 * u, 1, "#eef3f7d0");
    }

    // ---------- Unattended ----------
    void Blade(double x, double y, double g, double len, double fat, IntPtr br) {   // 끝이 뾰족한 긴 잎
        double cs = Math.Cos(g), sn = Math.Sin(g); Fill(w => { for (int s = 1; s >= -1; s -= 2) for (int i = 0; i <= 14; i++) { double t = s > 0 ? i / 14.0 : 1 - i / 14.0, v = s * fat * Math.Sin(PI * Math.Pow(t, 0.72)) + len * 0.07 * Math.Sin(PI * t), px = x + (cs * t * len - sn * v), py = y + (sn * t * len + cs * v); w.L(px, py); } }, br);
    }
    void WashForest() { double n = Math.Ceiling(2 * 250 * rk * scale); if (vinyl == IntPtr.Zero || !Rough && vinylN != n) { Drop(ref vinyl); vinylN = n; vinyl = Wash((int)n); } Image_(vinyl, new F4(CX - 250, CY - 250, CX + 250, CY + 250), new F4(0, 0, vinylN, vinylN)); }
    IntPtr Wash(int n) {   // 종이 원판의 바깥 가장자리에 스민 옅은 수채 물감 한 겹. 판의 모양과 홈은 그대로 비친다. 한 번 계산해 두고 쓴다
        var px = new int[n * n]; double k = 500.0 / n; double[] lime = Rgb("#a5c83a"), leaf = Rgb("#55ad52"), teal = Rgb("#2a9a8c"), ochre = Rgb("#e3a92e");
        Scene(n, n, px, j => {
            for (int i = 0; i < n; i++) {
                double x = (i + 0.5) * k - 250, y = (j + 0.5) * k - 250, r = Math.Sqrt(x * x + y * y); if (r > 247 || r < 129) continue;
                double wx = x + 15 * (Soft2(x / 34, y / 34, 9001) - 0.5) + 5 * (Soft2(x / 8, y / 8, 9002) - 0.5), wy = y + 15 * (Soft2(x / 34, y / 34, 9003) - 0.5) + 5 * (Soft2(x / 8, y / 8, 9004) - 0.5), R = Math.Sqrt(wx * wx + wy * wy);
                double reach = R - 234 + 190 * Clamp(Cloudy(wx / 120, wy / 120, 9020) - 0.34, 0, 1), d = reach < -1 ? 0 : Clamp(reach / 3 + 0.4, 0, 1) * (0.1 + 0.15 * Clamp(reach / 45, 0, 1) + 0.11 * Math.Exp(-Math.Max(0, reach) / 3.2));   // 바깥에서 안으로 한 번만 스민 물감. 번진 끝만 살짝 짙고 안쪽은 종이 그대로다
                double tooth = Soft2(x / 1.5, y / 1.5, 9060) - 0.5 + 0.7 * (Soft2(x / 3.4, y / 3.4, 9061) - 0.5); d = Clamp(d * (1 + 0.5 * tooth), 0, 0.6);
                double hue = Clamp(0.47 + (x * 0.85 + y * 0.3) / 350 + (Cloudy(x / 140, y / 140, 9070) - 0.5) * 1.5, 0, 1), warm = Clamp((Cloudy(x / 90, y / 90, 9080) - 0.56) * 5, 0, 0.75) * Clamp(1.2 - hue * 1.3, 0, 1);
                px[j * n + i] = Pack(Mix(hue < 0.5 ? Mix(lime, leaf, hue * 2) : Mix(leaf, teal, hue * 2 - 1), ochre, warm), d * Clamp((246 - r) / k + 0.5, 0, 1) * Clamp((r - 129) / 3, 0, 1));
            }
        }, false);
        IntPtr im; fixed (int* p = px) im = Bmp(p, n, n, n * 4); return im;
    }
    void DiscForest() {   // 흰 종이 원판. 오른쪽 아래에 덩굴 한 줄기만 둔다
        Func<double, F2> at = d => { double r = 222 + 1.8 * Math.Sin(d / 7); return new F2(CX + Math.Cos(Deg(d)) * r, CY + Math.Sin(Deg(d)) * r); }; const double A = 168, Z = 104;
        Stroke(w => { for (double d = A; d >= Z; d -= 2) { F2 o = at(d); w.L(o.x, o.y); } }, Ink("#4d7b4d"), 1.1, joined); int i = 0;
        for (double d = A - 3; d >= Z; d -= 4.1, i++) { F2 o = at(d); double along = Deg(d) - PI / 2, l = 15.5 - 5 * (A - d) / (A - Z), g = d - 4.1 < Z ? along : along + (i % 2 == 0 ? 0.55 : -0.55); Blade(o.x, o.y, g, l, l * 0.24, Ink(new[] { "#81b74a", "#49ac78", "#abbf41", "#39966a", "#8bc493" }[i % 5])); }
    }
    void Moth(double x, double y, double s, double turn, string c) {   // 한 가지 색으로만 찍힌 나비
        double cs = Math.Cos(turn) * s / 100, sn = Math.Sin(turn) * s / 100; var br = Ink(c); foreach (double m in new[] { -0.72, 1.04 }) foreach (var g in new[] { new double[] { 2, 2, 12, -22, 34, -52, 62, -66, 72, -58, 64, -40, 60, -22, 48, -4, 24, 8 }, new double[] { 2, 3, 24, 6, 46, 8, 58, 22, 52, 36, 42, 50, 30, 44, 20, 50, 10, 30 } }) { var o = Smooth(g); Fill(w => { for (int i = 0; i < o.Length; i += 2) w.L(x + o[i] * m * cs - o[i + 1] * sn, y + o[i] * m * sn + o[i + 1] * cs); }, br); }
    }
    void Bough(double x, double y, double g, double len, double leaf, int seed) {   // 청록 잎가지. 가지는 조금씩 아래로 처지고 잎맥이 비친다
        var p = new List<double[]>(); double a = x, b = y, t = g, droop = Math.Cos(g) < 0 ? -1 : 1; int n = 20; for (int i = 0; i <= n; i++) { p.Add(new[] { a, b, t }); a += Math.Cos(t) * len / n; b += Math.Sin(t) * len / n; t += droop * 0.018; }
        Stroke(w => { foreach (var q in p) w.L(q[0], q[1]); }, Ink("#286054"), 1.2, joined); int many = Math.Max(3, (int)(len / (leaf * 0.62)));
        for (int i = 0; i <= many; i++) { var q = p[Math.Min(n, 2 + (n - 2) * i / many)]; double l = leaf * (0.75 + 0.4 * Rnd(seed + i)) * (i == many ? 1 : 1 - 0.25 * i / many), h = q[2] + (i == many ? 0 : (i % 2 == 0 ? 0.85 : -0.7)); string c = new[] { "#3aa49f", "#2d7b73", "#96b69e", "#2e6666" }[(seed + i * 3) % 4]; Blade(q[0], q[1], h, l, l * 0.17, Ink(c)); Line(q[0], q[1], q[0] + Math.Cos(h) * l * 0.8, q[1] + Math.Sin(h) * l * 0.8, Ink("#ffffff80"), 0.7); }
    }
    const int RINGED = 4;   // 고리 무늬를 비치게 둘 판은 하나뿐이다
    void Thorn(double x, double y, double r, double g, double len, string c) {   // 고리 바깥으로 휘어 나온 작은 가시
        Func<double, double, F2> at = (a, d) => new F2(x + Math.Cos(a) * (r + d), y + Math.Sin(a) * (r + d)); double w = len * 0.42 / r; F2 p = at(g - w, -0.6), q = at(g + w, -0.6), t = at(g + w * 2.6, len * 0.62), m0 = at(g + w * 0.7, len * 0.42), m1 = at(g + w * 1.5, len * 0.16); Facet(c, p.x, p.y, m0.x, m0.y, t.x, t.y, m1.x, m1.y, q.x, q.y);
    }
    void Rings(double x, double y, double r, string c, double al) {   // 굵기가 변하는 큰 고리와, 오른쪽 위에 겹친 가는 작은 고리
        string ink = c + ((int)(al * 255)).ToString("x2"); Action<double, double, double, double, double, double> ring = (a, b, q, thin, fat, heavy) => { IntPtr g = Shape(w => { for (int s = 0; s < 2; s++) { for (int i = 0; i <= 96; i++) { double e = (s == 0 ? i : 96 - i) * PI / 48, d = s == 0 ? q : q - thin - fat * Math.Pow(0.5 + 0.5 * Math.Cos(e - heavy), 2.2); w.L(a + Math.Cos(e) * d, b + Math.Sin(e) * d); } } }, true); Paint1(g, Ink(ink)); Marshal.Release(g); };
        ring(x, y, r, Math.Max(0.5, r * 0.012), r * 0.13, 2.75); ring(x + r * 0.63, y - r * 0.4, r * 0.66, Math.Max(0.45, r * 0.01), r * 0.05, -0.5); foreach (double g in new[] { 3.5, 2.2 }) Thorn(x, y, r, g, r * 0.17, ink); foreach (double g in new[] { -1.9, -0.25 }) Thorn(x + r * 0.63, y - r * 0.4, r * 0.66, g, r * 0.13, ink);
    }
    void PaperForest(double a, double b, double c, double d, int seed) {   // 흰 판 뒤에 물빛으로 비치는 큰 잎과 고리
        Clip(a + 5, b + 5, c - a - 10, d - b - 10, () => {
            double h = d - b; bool left = seed % 2 == 0; double x = left ? a + 26 : c - 26; for (int i = 0; i < 6; i++) { double l = Math.Min(190, h * (0.5 + 0.35 * Rnd(seed * 31 + i))); Blade(x + (left ? 1 : -1) * i * 17, d + 8, -PI / 2 + (left ? 1 : -1) * (-0.28 + i * 0.17), l, l * 0.085, Ink("#83d68624")); }
            double r = Math.Min(170, h * 0.62), ex = left ? c - r * 0.7 : a + r * 0.7; if (seed == RINGED) Rings(ex, b + h * 0.58, r * 0.72, "#6a9b77", 0.14); Moth(left ? c - 40 : a + 44, d - 34, 24, 0.4, "#cb995f30");
        });
    }

    // ---------- 두 테마의 이름 글자 ----------
    static double[] Curl(double[] p, double[] wide) {   // 점을 지나는 곡선에 굵기를 준 획. 점은 x, y, 굵기는 점마다 하나
        int n = wide.Length, D = 12; var a = new List<double>(); var b = new List<double>(); Func<int, int, double> g = (i, c) => p[Math.Max(0, Math.Min(n - 1, i)) * 2 + c];
        for (int i = 0; i < n - 1; i++) for (int k = 0; k < D + (i == n - 2 ? 1 : 0); k++) { double s = (double)k / D; var o = new double[2]; var v = new double[2]; for (int c = 0; c < 2; c++) { double q0 = g(i - 1, c), q1 = g(i, c), q2 = g(i + 1, c), q3 = g(i + 2, c), e1 = q2 - q0, e2 = 2 * q0 - 5 * q1 + 4 * q2 - q3, e3 = 3 * q1 - q0 - 3 * q2 + q3; o[c] = 0.5 * (2 * q1 + e1 * s + e2 * s * s + e3 * s * s * s); v[c] = e1 + 2 * e2 * s + 3 * e3 * s * s; }
            double l = Math.Sqrt(v[0] * v[0] + v[1] * v[1]) + 1e-6, h = (wide[i] + (wide[i + 1] - wide[i]) * s * s * (3 - 2 * s)) / 2; a.Add(o[0] - v[1] / l * h); a.Add(o[1] + v[0] / l * h); b.Add(o[0] + v[1] / l * h); b.Add(o[1] - v[0] / l * h); }
        for (int i = b.Count - 2; i >= 0; i -= 2) { a.Add(b[i]); a.Add(b[i + 1]); } return a.ToArray();
    }
    static double[] Bowl(double x, double y, double rx0, double ry0, double ix, double iy, double tilt) {   // 굵기가 다른 둥근 글자. 안쪽 타원만 기운다
        var o = new List<double>(); for (int i = 0; i <= 72; i++) { double g = i * PI / 36; o.Add(x + Math.Cos(g) * rx0); o.Add(y + Math.Sin(g) * ry0); } double cs = Math.Cos(tilt), sn = Math.Sin(tilt); for (int i = 72; i >= 0; i--) { double g = i * PI / 36, a = Math.Cos(g) * ix, b = Math.Sin(g) * iy; o.Add(x + a * cs - b * sn); o.Add(y + a * sn + b * cs); } return o.ToArray();
    }
    static double[][] NameForest() {   // 가는 세리프와 덩굴처럼 말린 획
        var p = new List<double[]>(); Action<double, double, double> stem = (x, top, w) => p.Add(new[] { x - w * 0.62, top + 3, x + w * 0.5, top - 2.5, x + w * 0.44, top + 14, x + w * 0.44, -7, x + w * 0.62, -2.2, x + w * 1.15, 0, x - w * 1.15, 0, x - w * 0.62, -2.2, x - w * 0.44, -7, x - w * 0.44, top + 14 });
        p.Add(Curl(new double[] { -9, -55, -16, -57, -18, -66, -7, -73, 12, -71, 34, -66, 53, -66, 68, -74 }, new[] { 2.6, 1.4, 1.4, 2.2, 4.4, 5.2, 3.2, 0.8 })); stem(29, -66, 8.4);
        p.Add(Bowl(84, -22.5, 24, 23.5, 17, 22, -0.28)); stem(123, -44, 7.6); p.Add(Curl(new double[] { 125, -31, 133, -41, 144, -44, 153, -37, 155.5, -22, 155.5, -7 }, new[] { 1, 1.8, 4.4, 6.8, 7.4, 6.8 })); p.Add(new[] { 152.2, -9, 158.8, -9, 160, -2.2, 164, 0, 147, 0, 151, -2.2 });
        p.Add(Curl(new double[] { 208, -25, 205, -38, 192, -45, 176, -39, 170, -23, 176, -6, 191, 0, 204, -5, 210, -13 }, new[] { 6.4, 5.6, 2, 4.6, 7.8, 6, 3.2, 1.8, 0.8 })); p.Add(Curl(new double[] { 171, -24, 190, -25.5, 210, -25 }, new[] { 1.4, 1.5, 1.8 }));
        stem(232, -77, 7.8); p.Add(Curl(new double[] { 234, -20, 246, -32, 257, -42, 265, -43 }, new[] { 1.2, 1.6, 3.4, 1.4 })); p.Add(Curl(new double[] { 243, -30, 253, -14, 265, 3, 284, 15, 308, 15, 320, 5, 314, -2, 308, 3 }, new[] { 2.4, 7, 6.6, 4.6, 2.8, 1.8, 1.4, 2.2 }));
        p.Add(Bowl(293, -22.5, 24, 23.5, 17, 22, -0.28)); return Sunny(p, 151);
    }
    static double[][] NameUmbra() {   // 옆으로 넓은 검은 세리프. 가는 선과 굵은 덩어리, 픽셀로 부서진 e
        var p = new List<double[]>(); Action<double, double, double> foot = (a, b, y) => p.Add(new[] { a, y, b, y, b, y + 2.6, a, y + 2.6 });
        p.Add(new double[] { 0, -48, 66, -48, 66, -29, 63, -29, 58, -38, 45, -41.5, 45, 0, 24, 0, 24, -38, 6, -36, 0, -40 }); foot(15, 54, -2.6);
        p.Add(Bowl(98, -20.5, 30, 21.5, 9.5, 19.5, -0.16)); p.Add(new double[] { 133, -41, 160, -41, 160, 0, 140, 0, 140, -37.5, 133, -38.4 }); foot(132, 167, -2.6); p.Add(new double[] { 158, -29, 166, -38, 177, -42, 189, -40, 196, -33, 198, -25, 198, 0, 178, 0, 178, -28, 175, -35, 168, -34, 158, -23 }); foot(171, 206, -2.6);
        const double Q = 3.5; for (int j = 0; j < 12; j++) for (int i = -3; i < 21; i++) { double x = 212 + i * Q, y = -42 + j * Q, a = x + Q / 2 - 239, b = y + Q / 2 + 20.5, r = a * a / (29.0 * 29) + b * b / (21.5 * 21.5), q = a * a / (9.5 * 9.5) + b * b / (18.5 * 18.5); bool ink = r < 1 && q > 1 && !(a > 4 && b > 2 && b < 11) || Math.Abs(b) < 2 && Math.Abs(a) < 27, drop = Rnd(i * 37 + j * 101 + 7) < (a > 6 || b > 10 ? 0.2 : 0.05), stray = r > 1 && r < 1.7 && a * a > 200 && Rnd(i * 53 + j * 71 + 3) > 0.86; if (ink && !drop || stray) p.Add(new[] { x, y, x + Q + 0.05, y, x + Q + 0.05, y + Q + 0.05, x, y + Q + 0.05 }); }
        p.Add(new double[] { 277, -60, 304, -60, 304, 0, 284, 0, 284, -56.5, 277, -57.4 }); foot(276, 311, -2.6); p.Add(new double[] { 303, -17, 329, -40, 332, -40, 303, -13 }); foot(320, 343, -41); p.Add(new double[] { 311, -23, 325, -35, 351, 0, 327, 0 }); foot(320, 357, -2.6);
        p.Add(Bowl(390, -20.5, 30, 21.5, 9.5, 19.5, -0.16)); foreach (int i in new[] { 0, 1, 2 }) p.Add(new[] { 384.0 + i * 7, 12 + 0.0, 388 + i * 7, 12, 382 + i * 7, 21, 378 + i * 7, 21 }); return Sunny(p, 210);
    }
    static double[][] Sunny(List<double[]> p, double mid) {   // 겹친 곳이 비지 않게 도는 방향을 맞추고 가운데로 옮긴다
        return p.Select(g => { double area = 0; int n = g.Length / 2; for (int i = 0, j = n - 1; i < n; j = i++) area += g[j * 2] * g[i * 2 + 1] - g[i * 2] * g[j * 2 + 1]; var o = new double[g.Length]; for (int i = 0; i < n; i++) { int s = area < 0 ? n - 1 - i : i; o[i * 2] = g[s * 2] - mid; o[i * 2 + 1] = g[s * 2 + 1]; } return o; }).ToArray();
    }
    IntPtr nameGeo; int nameOf;
    void Name_(string ink, string accent, double k) {   // 가운데에 놓는 이름. 글자 모양은 한 번만 만든다
        if (nameOf != K) { if (nameGeo != IntPtr.Zero) Marshal.Release(nameGeo); var all = K == FOREST ? NameForest() : NameUmbra(); nameGeo = Shape(w => { foreach (var g in all) { w.M(g[0], g[1]); for (int i = 2; i < g.Length; i += 2) w.L(g[i], g[i + 1]); w.End(true); } }, true); nameOf = K; }
        var was = now; double dy = K == FOREST ? 46 : 20; Set(new M32(was.a * k, was.b * k, was.c * k, was.d * k, was.e + was.c * dy, was.f + was.d * dy));
        if (K == FOREST) { Rings(-8, -122, 33, ink, 1); Leaf(4, -89, 0.5, 20, "#26aa4e"); Leaf(1, -89, 2.5, 17, "#81b74a"); }
        else { var tilt = now; double c = Math.Cos(-0.42), s = Math.Sin(-0.42); for (int i = 0; i < 2; i++) Stroke(w => { for (int j = 0; j <= 90; j++) { double g = j * PI / 45, a = Math.Cos(g) * (i == 0 ? 176 : 128), b = Math.Sin(g) * (i == 0 ? 50 : 40); w.L(a * c - b * s + (i == 0 ? 0 : 26), a * s + b * c - 22 - i * 6); } }, Ink(accent), 1.1, joined); }
        Paint1(nameGeo, Ink(ink)); if (K == FOREST) { Leaf(118, -42, -2.2, 15, "#81b74a"); Leaf(119, -43, -0.9, 17, "#26aa4e"); Leaf(-115, -28, 0.6, 14, "#26aa4e"); Leaf(-118, -24, 2.3, 12, "#81b74a"); }
        Set(was);
    }
}
