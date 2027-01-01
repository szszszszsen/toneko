// 특수 테마 Umbra와 Unattended의 장식. 원판의 그림, 판의 빈자리에 놓는 무늬, 판 뒤의 옅은 무늬. 모두 코드로 그린다
using System; using System.Collections.Generic;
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
    void DiscForest() {   // 흰 종이 원판. 오른쪽 아래에 덩굴 한 줄기만 둔다
        Func<double, F2> at = d => { double r = 222 + 1.8 * Math.Sin(d / 7); return new F2(CX + Math.Cos(Deg(d)) * r, CY + Math.Sin(Deg(d)) * r); }; const double A = 168, Z = 104;
        Stroke(w => { for (double d = A; d >= Z; d -= 2) { F2 o = at(d); w.L(o.x, o.y); } }, Ink("#3f7f6c"), 1.1, joined); int i = 0;
        for (double d = A - 3; d >= Z; d -= 4.1, i++) { F2 o = at(d); double along = Deg(d) - PI / 2, l = 15.5 - 5 * (A - d) / (A - Z), g = d - 4.1 < Z ? along : along + (i % 2 == 0 ? 0.55 : -0.55); Blade(o.x, o.y, g, l, l * 0.24, Ink(new[] { "#6fbf9c", "#4fa79c", "#9bcf7f", "#3f9688", "#7cc5b6" }[i % 5])); }
    }
    void Moth(double x, double y, double s, double turn, string c) {   // 한 가지 색으로만 찍힌 나비
        double cs = Math.Cos(turn) * s / 100, sn = Math.Sin(turn) * s / 100; var br = Ink(c); foreach (double m in new[] { -0.72, 1.04 }) foreach (var g in new[] { new double[] { 2, 2, 12, -22, 34, -52, 62, -66, 72, -58, 64, -40, 60, -22, 48, -4, 24, 8 }, new double[] { 2, 3, 24, 6, 46, 8, 58, 22, 52, 36, 42, 50, 30, 44, 20, 50, 10, 30 } }) { var o = Smooth(g); Fill(w => { for (int i = 0; i < o.Length; i += 2) w.L(x + o[i] * m * cs - o[i + 1] * sn, y + o[i] * m * sn + o[i + 1] * cs); }, br); }
    }
    void Bough(double x, double y, double g, double len, double leaf, int seed) {   // 청록 잎가지. 가지는 조금씩 아래로 처지고 잎맥이 비친다
        var p = new List<double[]>(); double a = x, b = y, t = g, droop = Math.Cos(g) < 0 ? -1 : 1; int n = 20; for (int i = 0; i <= n; i++) { p.Add(new[] { a, b, t }); a += Math.Cos(t) * len / n; b += Math.Sin(t) * len / n; t += droop * 0.018; }
        Stroke(w => { foreach (var q in p) w.L(q[0], q[1]); }, Ink("#2f6f6a"), 1.2, joined); int many = Math.Max(3, (int)(len / (leaf * 0.62)));
        for (int i = 0; i <= many; i++) { var q = p[Math.Min(n, 2 + (n - 2) * i / many)]; double l = leaf * (0.75 + 0.4 * Rnd(seed + i)) * (i == many ? 1 : 1 - 0.25 * i / many), h = q[2] + (i == many ? 0 : (i % 2 == 0 ? 0.85 : -0.7)); string c = new[] { "#5fb5ae", "#3f9d98", "#8fd0c4", "#2f8a86" }[(seed + i * 3) % 4]; Blade(q[0], q[1], h, l, l * 0.17, Ink(c)); Line(q[0], q[1], q[0] + Math.Cos(h) * l * 0.8, q[1] + Math.Sin(h) * l * 0.8, Ink("#ffffff80"), 0.7); }
    }
    void PaperForest(double a, double b, double c, double d, int seed) {   // 흰 판 뒤에 물빛으로 비치는 큰 잎과 고리
        Clip(a + 5, b + 5, c - a - 10, d - b - 10, () => {
            double h = d - b; bool left = seed % 2 == 0; double x = left ? a + 26 : c - 26; for (int i = 0; i < 6; i++) { double l = Math.Min(190, h * (0.5 + 0.35 * Rnd(seed * 31 + i))); Blade(x + (left ? 1 : -1) * i * 17, d + 8, -PI / 2 + (left ? 1 : -1) * (-0.28 + i * 0.17), l, l * 0.085, Ink("#7fcabf24")); }
            double r = Math.Min(170, h * 0.62), ex = left ? c - r * 0.7 : a + r * 0.7; Ellipse(ex, b + h * 0.55, r, Ink("#8fcf9a26"), 5); Ellipse(ex + (left ? -1 : 1) * r * 0.5, b + h * 0.2, r * 0.66, Ink("#8fcf9a20"), 2.5); Moth(left ? c - 40 : a + 44, d - 34, 24, 0.4, "#8fd6d030");
        });
    }
}
