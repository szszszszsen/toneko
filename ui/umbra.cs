// 특수 테마 Umbra. 검은 창틀 안의 옅은 청회색 도시: 망점이 낀 하늘, 흐린 건물, 흰 난간, 깨진 픽셀이 섞인 굵은 세리프 글자. 모두 코드로 그린다
using System; using System.Linq; using System.Collections.Generic; using System.Runtime.InteropServices;
unsafe partial class Full {
    const string INK_ = "#0b0d10";

    // ---------- 제목 글자: 굵은 기둥과 머리카락처럼 가는 가로획 ----------
    static List<double[]> FatParts(char c, double h, out double wide) {   // 높이 1, 밑줄 0, 위는 -1. h는 가는 획의 굵기
        var o = new List<double[]>(); Action<double, double, double, double> R = (a, b, x, y) => o.Add(new[] { a, b, x, b, x, y, a, y }); Action<double[]> P = p => o.Add(p);
        Action<double, double, double, double, double, double, double, double> moon = (cx, cy, ro, so, ri, si, a, z) => { var p = new List<double>(); for (int i = 0; i <= 32; i++) { double g = a + (z - a) * i / 32; p.Add(cx + Math.Cos(g) * ro); p.Add(cy + Math.Sin(g) * so); } for (int i = 32; i >= 0; i--) { double g = a + (z - a) * i / 32; p.Add(cx + Math.Cos(g) * ri); p.Add(cy + Math.Sin(g) * si); } o.Add(p.ToArray()); };
        Action<double, double> stem = (x, half) => { R(x - half, -1, x + half, 0); }; double q = PI / 2; wide = 0.9;
        switch (c) {
            case 'A': P(new[] { 0.09, 0, 0.09 + h * 1.2, 0, 0.5, -0.94, 0.44, -1 }); P(new[] { 0.4, -1, 0.56, -1, 0.95, 0, 0.66, 0 }); R(0.22, -0.36, 0.72, -0.36 + h); R(0, -h, 0.26, 0); R(0.56, -h, 1.02, 0); wide = 1.02; break;
            case 'B': stem(0.23, 0.13); R(0, -1, 0.5, -1 + h); R(0, -h, 0.5, 0); R(0.3, -0.52, 0.5, -0.52 + h); moon(0.46, -0.74, 0.36, 0.26, 0.12, 0.26 - h, -q, q); moon(0.48, -0.26, 0.42, 0.26, 0.15, 0.26 - h, -q, q); wide = 0.92; break;
            case 'D': stem(0.23, 0.13); R(0, -1, 0.46, -1 + h); R(0, -h, 0.46, 0); moon(0.44, -0.5, 0.52, 0.5, 0.24, 0.5 - h, -q, q); wide = 0.98; break;
            case 'E': case 'L': stem(0.23, 0.13); R(0, -h, 0.78, 0); P(new[] { 0.8, 0, 0.74, 0, 0.5, -h * 0.9, 0.76, -0.34, 0.8, -0.34 }); if (c == 'L') { R(0, -1, 0.46, -1 + h); wide = 0.82; break; } R(0, -1, 0.74, -1 + h); P(new[] { 0.76, -1, 0.7, -1, 0.48, -1 + h * 0.9, 0.72, -0.68, 0.76, -0.68 }); R(0.3, -0.52, 0.56, -0.52 + h); P(new[] { 0.58, -0.68, 0.58, -0.3, 0.54, -0.3, 0.46, -0.5, 0.54, -0.68 }); wide = 0.84; break;
            case 'I': stem(0.25, 0.13); R(0, -1, 0.5, -1 + h); R(0, -h, 0.5, 0); wide = 0.5; break;
            case 'M': R(0.1, -1, 0.1 + h * 1.2, 0); R(0, -h, 0.26, 0); R(0, -1, 0.3, -1 + h); P(new[] { 0.08, -1, 0.35, -1, 0.68, -0.2, 0.57, 0 }); P(new[] { 0.57, 0, 0.62, 0, 0.94, -0.86, 0.88, -1 }); R(0.86, -1, 1.12, 0); R(0.76, -h, 1.22, 0); R(0.86, -1, 1.22, -1 + h); wide = 1.22; break;
            case 'N': R(0.1, -1, 0.1 + h * 1.2, 0); R(0, -h, 0.26, 0); R(0, -1, 0.3, -1 + h); P(new[] { 0.08, -1, 0.37, -1, 0.88, -0.12, 0.88, 0, 0.72, 0 }); R(0.88 - h * 1.2, -1, 0.88, 0); R(0.72, -1, 1.0, -1 + h); wide = 1.0; break;
            case 'O': moon(0.48, -0.5, 0.48, 0.51, 0.2, 0.51 - h, 0, 2 * PI); wide = 0.96; break;
            case 'C': case 'G': moon(0.48, -0.5, 0.48, 0.51, 0.2, 0.51 - h, q, 3 * q); moon(0.48, -0.5, 0.36, 0.51, 0.34, 0.51 - h, -q, -0.5); moon(0.48, -0.5, 0.36, 0.51, 0.34, 0.51 - h, 0.5, q); P(new[] { 0.86, -1, 0.86, -0.64, 0.82, -0.64, 0.68, -0.88, 0.82, -1 }); if (c == 'G') { R(0.62, -0.42, 0.88, 0); R(0.48, -0.42, 0.98, -0.42 + h); wide = 0.98; } else { P(new[] { 0.86, -0.3, 0.8, -0.12, 0.7, -0.1, 0.82, -0.3 }); wide = 0.9; } break;
            case 'P': case 'R': stem(0.23, 0.13); R(0, -1, 0.5, -1 + h); R(0, -h, 0.46, 0); moon(0.46, -0.73, 0.42, 0.27, 0.16, 0.27 - h, -q, q); R(0.3, -0.46 - h, 0.5, -0.46); wide = 0.88; if (c == 'R') { P(new[] { 0.38, -0.47, 0.64, -0.47, 0.84, -0.1, 0.99, -h, 0.99, 0, 0.66, 0 }); wide = 0.99; } break;
            case 'S': {
                var m = new List<double>(); for (int i = 0; i <= 24; i++) { double g = -0.35 - (1.5 * PI - 0.35) * i / 24; m.Add(0.41 + Math.Cos(g) * 0.24); m.Add(-0.745 + Math.Sin(g) * 0.235); } for (int i = 1; i <= 24; i++) { double g = -q + (1.5 * PI - 0.35) * i / 24; m.Add(0.41 + Math.Cos(g) * 0.27); m.Add(-0.27 + Math.Sin(g) * 0.24); }
                int n = m.Count / 2; var a = new List<double>(); var b = new List<double>(); for (int i = 0; i < n; i++) { int u = Math.Max(0, i - 1), v = Math.Min(n - 1, i + 1); double dx = m[2 * v] - m[2 * u], dy = m[2 * v + 1] - m[2 * u + 1], l = Math.Sqrt(dx * dx + dy * dy) + 1e-9, s = (double)i / (n - 1) - 0.5, t = (h + 0.21 * Math.Exp(-s * s / 0.028)) / 2; a.Add(m[2 * i] - dy / l * t); a.Add(m[2 * i + 1] + dx / l * t); b.Insert(0, m[2 * i + 1] - dx / l * t); b.Insert(0, m[2 * i] + dy / l * t); }
                a.AddRange(b); o.Add(a.ToArray()); P(new[] { 0.72, -1, 0.72, -0.66, 0.68, -0.66, 0.54, -0.9, 0.68, -1 }); P(new[] { 0.08, 0, 0.08, -0.36, 0.12, -0.36, 0.28, -0.1, 0.12, 0 }); wide = 0.78; break;
            }
            case 'T': stem(0.45, 0.13); R(0, -1, 0.9, -1 + h); R(0.22, -h, 0.68, 0); P(new[] { 0, -1, 0.06, -1, 0.3, -1 + h * 0.9, 0.04, -0.66, 0, -0.66 }); P(new[] { 0.9, -1, 0.84, -1, 0.6, -1 + h * 0.9, 0.86, -0.66, 0.9, -0.66 }); break;
            case 'Y': P(new[] { 0.07, -1, 0.37, -1, 0.63, -0.42, 0.37, -0.42 }); P(new[] { 0.52, -0.42, 0.58, -0.36, 0.86, -1, 0.8, -1 }); R(0.37, -0.45, 0.63, 0); R(0.24, -h, 0.76, 0); R(0, -1, 0.44, -1 + h); R(0.7, -1, 0.96, -1 + h); wide = 0.96; break;
            case 'K': stem(0.23, 0.13); R(0, -1, 0.46, -1 + h); R(0, -h, 0.46, 0); P(new[] { 0.34, -0.42, 0.34, -0.36, 0.84, -1, 0.78, -1 }); P(new[] { 0.42, -0.56, 0.56, -0.68, 0.98, 0, 0.68, 0 }); R(0.68, -1, 0.94, -1 + h); R(0.58, -h, 1.04, 0); wide = 1.04; break;
            case ' ': wide = 0.4; break;
            default: wide = -1; break;
        }
        foreach (var p in o) { double s = 0; int n = p.Length / 2; for (int i = 0; i < n; i++) { int k = (i + 1) % n; s += p[2 * i] * p[2 * k + 1] - p[2 * k] * p[2 * i + 1]; } if (s < 0) for (int i = 0; i < n / 2; i++) { int k = n - 1 - i; double x = p[2 * i], y = p[2 * i + 1]; p[2 * i] = p[2 * k]; p[2 * i + 1] = p[2 * k + 1]; p[2 * k] = x; p[2 * k + 1] = y; } }   // 겹친 조각이 서로 지우지 않게 도는 쪽을 맞춘다
        return o;
    }
    static double FatWide(string s, double cap, double gap) { double w = 0, one; foreach (char c in s) { FatParts(c, 0.05, out one); if (one < 0) return -1; w += one * cap + gap; } return w - gap; }
    void Fat(string s, double x, double y, double cap, double kx, double gap, double hair, IntPtr br) {   // kx가 음수면 좌우로 뒤집힌 글자
        Fill(q => { double at = 0, one; foreach (char c in s) { foreach (var p in FatParts(c, hair, out one)) { q.End(true); for (int i = 0; i < p.Length; i += 2) { double a = x + (at + p[i] * cap) * kx, b = y + p[i + 1] * cap; if (i == 0) q.M(a, b); else q.L(a, b); } } FatParts(c, hair, out one); at += one * cap + gap; } }, br);
    }

    // ---------- 무늬 ----------
    void Bits(double x, double y, double n, string c, string map) { int i = 0, j = 0; foreach (char k in map) { if (k == '/') { j++; i = 0; continue; } if (k == '#') Rect(x + i * n, y + j * n, n, n, Ink(c)); i++; } }   // 픽셀 조각
    void Slashes(double x, double y, double s, string c) { for (int i = 0; i < 3; i++) { double t = y + i * s * 0.34; Facet(c, x, t, x + s * 0.22, t, x + s, t + s * 0.32, x + s, t + s * 0.5, x + s * 0.78, t + s * 0.5, x, t + s * 0.18); } }   // 비스듬한 막대 셋
    void Xs(double x, double y, double s, string c) { Stroke(q => { for (int i = 0; i < 3; i++) { double a = x + i * s * 1.35; q.M(a, y); q.L(a + s, y + s); q.M(a + s, y); q.L(a, y + s); } }, Ink(c), 0.9, IntPtr.Zero); }

    void HeadUmbra(string no, string name, double x, double y, double z) {
        double cap = 12.8, r = x + 36 + FatWide(name, cap, 1.7) + 12; double[] f = Frames().Where(q => q[0] <= x && q[2] > x && q[1] < y).OrderBy(q => -q[1]).First(); double t = f[1], s = (y + 8 - t) / 5;   // 검은 이름표. 오른쪽 끝이 픽셀로 흩어진다
        Rect(f[0], t, r - f[0], s * 5, Ink(INK_)); Bits(r - 0.3, t, s, INK_, "##.#/#.#./###.#/#.#./.#.."); Txt(no, x, y, 13.5, Ink("#ff5560"), false, 0, 0, 23); Fat(name, x + 36, y, cap, 1, 1.7, 0.09, Ink("#ffffff")); if (no == "01") z = r + 60; double end = no == "01" ? z : z - 34; if (end > r + 40) { Rect(r + 30, y - 6, end - r - 30, 1, Across(r + 30, end, "#0b0d10a0", "#0b0d1030")); Tally(no[1] - 48, end + 7, y - 0.5, 10, INK_); }
    }

    // ---------- 도시 ----------
    // 무너진 도시를 픽셀마다 계산한다. 가까운 건물부터 먼 건물까지 차례로 겹치고, 멀수록 안개에 묻힌다. 밝기만 셈하고 색은 마지막에 한 벌로 입힌다
    static readonly double[] FARZ = { 0.05, 0.09, 0.15, 0.22, 0.32, 0.46, 0.66, 0.9, 1.2, 1.6, 2.05, 2.6 }, CELLW = { 310, 250, 205, 160, 130, 104, 84, 70, 57, 47, 40, 34 }, TALL = { 165, 175, 125, 118, 150, 178, 206, 232, 252, 268, 280, 290 }, BASE = { 300, 185, 92, 26, 12, 8, 8, 8, 8, 8, 8, 8 };
    static double Band(double t, double a, double b, double p) { return Clamp((t - a) / p + 0.5, 0, 1) - Clamp((t - b) / p + 0.5, 0, 1); }
    static double Chance(int s) { var n = NOISE; return n[(s * 40503 ^ s >> 7) & 65535]; }
    static double Spire(double v, double k) {   // 큰 탑의 반폭
        double t = (v + 385 * k) / k; if (t < 0) return -1; double[] st = { 0, 1.5, 34, 4, 36, 13, 66, 15, 70, 27, 108, 30, 113, 47, 168, 50, 176, 68, 330, 74, 340, 98, 900, 116 }; for (int i = 2; i < st.Length; i += 2) if (t < st[i]) return (st[i - 1] + (st[i + 1] - st[i - 1]) * (t - st[i - 2]) / (st[i] - st[i - 2])) * k; return 116 * k;
    }
    static double Ruin(double x, double v, double gv, double q) {   // 한 점의 밝기 0~1. q는 화면 한 픽셀의 크기
        double rough = Soft2(x / 5, 2, 401), heap = gv + 262 - 58 * Math.Pow(Soft2(x / 88, 1, 400), 1.6) - 20 * Soft2(x / 19, 3, 402) - 7 * rough, acc = 0, left = 1, high = Clamp((gv - v) / 420, 0, 1.4);
        if (v > heap - q) {   // 앞의 잔해 더미
            double e = Clamp((v - heap) / q, 0, 1), f = 0.6 * Soft2(x / 7, v / 5, 410) + 0.4 * Soft2(x / 2.4, v / 2, 411), g = 0.6 * Soft2((x + 1.6) / 7, (v - 1.6) / 5, 410) + 0.4 * Soft2((x + 1.6) / 2.4, (v - 1.6) / 2, 411), big = Soft2(x / 38, v / 22, 412), l = 0.2 + 0.18 * big + (f - g) * 1.25 + 0.16 * Math.Exp(-(v - heap) / 5); l = Clamp(l, 0.03, 0.72) * (1 - 0.35 * Clamp((v - heap) / 160, 0, 1)); acc = e * l; left = 1 - e; if (left < 0.02) return acc;
        }
        double mist = Cloudy(x / 210, v / 74, 420), ground = Math.Min(1, Math.Exp(-(gv - v) / 105));
        for (int l = 0; l < 12 && left > 0.02; l++) {
            if (l == 9) foreach (double at in new[] { 0.0, 1480, -1300 }) {   // 구름까지 솟은 탑
                double kk = at == 0 ? 1 : 0.72, dx = x - at, hw = Spire(v - (at == 0 ? 0 : 60), kk); if (hw < 0) continue; double cx = Math.Floor(dx / 7), cy = Math.Floor(v / 7), mid = (cx + 0.5) * 7, torn = Clamp((Soft2(cy / 9, at, 434) - 0.36) * 3, 0, 1) * Math.Min(1, hw / 34), odd = Chance((int)cx * 613 + (int)cy * 7331 + 5000000); double c = Clamp((hw - Math.Abs(dx)) / q + 0.5, 0, 1);
                if (mid > hw * 0.42) { if (mid < hw) { if (odd < torn * 0.95 * (mid / hw - 0.42) / 0.58) continue; } else { if (odd > torn * 0.62 * Math.Exp(-(mid - hw) / 22)) continue; c = 1; double off = Math.Min(1, (mid - hw) / 60); acc += left * (0.42 + 0.3 * off) * (0.85 - 0.5 * off); left *= 0.15 + 0.5 * off; continue; } }   // 오른쪽이 네모 픽셀로 흩어진다
                else if (mid < -hw * 0.8 && odd < torn * 0.5) continue; if (c <= 0) continue;
                double nx = dx / hw, s = 0.36 + 0.34 * Clamp(nx * 1.4 + 0.5, 0, 1); s *= 0.86 + 0.24 * Band(dx / 9 - Math.Floor(dx / 9), 0.25, 0.75, Math.Max(0.12, q / 9)); s *= 0.9 + 0.2 * Band(v / 23 - Math.Floor(v / 23), 0.08, 0.86, 0.06); s *= 0.72 + 0.5 * Soft2(dx / 13, v / 58, 432); if (Soft2(cx / 2.6, cy / 2.2, 433) > 0.8) s *= odd < 0.5 ? 0.5 : 0.7; double fade = 0.4 * (1 - 0.6 * ground) * (0.75 + 0.5 * (1 - mist)); s = s * fade + (0.74 + 0.14 * mist) * (1 - fade); acc += left * c * s; left *= 1 - c;
            }
            double cw = CELLW[l], p = x / cw + l * 17.31, fl = Math.Floor(p); int id = l * 5171 + (int)fl * 97 + 200000; double wd = 0.58 + 0.42 * Chance(id), lo = (1 - wd) * Chance(id + 1), g = (p - fl - lo) / wd, qx = q / (cw * wd); double side = Clamp(g / qx + 0.5, 0, 1) * Clamp((1 - g) / qx + 0.5, 0, 1); if (side <= 0) continue;
            double rise = TALL[l] * (0.3 + 0.95 * Math.Pow(Chance(id + 2), 1.5)) * (0.55 + 0.85 * Soft2(fl * cw / 230, l, 440)), ruin = Chance(id + 4), fh = cw * 0.082, shape = Chance(id + 3); if (shape < 0.32 && (g < 0.24 || g > 0.72)) rise *= 0.74; else if (shape > 0.86 && g > 0.4) rise *= 0.86;
            if (ruin > 0.3) { double bite = 0.6 * Soft2(Math.Floor(g * 13) / 3.1, 7, id & 1023) + 0.4 * Chance(id + 60 + (int)(g * 13)); rise -= TALL[l] * 0.55 * ruin * Math.Max(0, bite - 0.47); }
            double top = gv + BASE[l] - rise, dv = v - top; if (ruin <= 0.3 && Chance(id + 7) < 0.5) { double m = g - 0.3 - 0.4 * Chance(id + 8); if (Math.Abs(m) < qx * 0.6 && dv > -fh * 2.4 && dv < 0) { acc += left * 0.45 * 0.5; left *= 0.55; } }   // 옥상의 안테나
            double cover = side * Clamp(dv / q + 0.5, 0, 1); if (cover <= 0) continue; int nw = 7 + (int)(6 * Chance(id + 9)); double wx = g * nw, wy = dv / fh; int ix = (int)wx, iy = (int)Math.Floor(wy); wx -= ix; wy -= iy; double px = Math.Max(0.03, qx * nw), py = Math.Max(0.03, q / fh), lum; double corner = 0.22 + 0.5 * Chance(id + 5); bool lit = g > corner;
            double open = ruin > 0.45 ? 0.66 * Soft2(ix / 2.7, iy / 2.3, id & 2047) + 0.34 * Chance(id + ix * 71 + iy * 907) - (0.48 + 0.55 * dv / Math.Max(20, rise)) : -1;
            if (open > 0) {   // 벽이 뜯겨 층과 기둥만 남은 자리. 그 사이로 뒤가 보인다
                double bone = Math.Max(Band(wy, 0, 0.2, py), Band(wx, 0, 0.2, px)), deep = open < 0.05 ? 1 : 0.35; cover *= Math.Max(bone, deep * 0.75); lum = 0.16 + 0.2 * bone * (lit ? 1.3 : 0.8);
            } else {
                double wall = (lit ? 0.72 : 0.4) + 0.14 * (Chance(id + 6) - 0.5), hole = Chance(id + 6) < 0.34 ? Band(wy, 0.34, 0.8, py) : Band(wx, 0.2, 0.8, px) * Band(wy, 0.28, 0.82, py), r = Chance(id * 3 + ix * 17 + iy * 131), glass = r < 0.34 ? 0.05 : r < 0.84 ? 0.16 + 0.16 * r : lit ? 0.86 : 0.55; lum = wall + (glass - wall) * hole * 0.86;
                lum *= 0.72 + 0.34 * Soft2(x / (cw * 0.03), v / (cw * 0.5), 450) + 0.24 * Soft2(x / (cw * 0.13), v / (cw * 0.11), 451); if (dv < fh * 0.24) lum += 0.12; if (lit && g < corner + 0.02) lum += 0.06; lum *= 0.8 + 0.2 * Clamp(1 - dv / rise, 0, 1);
            }
            double see = Math.Exp(-FARZ[l] * 1.02) * (1 - (l < 4 ? 0.9 * Math.Min(1, Math.Exp(-(gv + BASE[l] - v) / 62)) * (0.5 + 0.8 * mist) : 0.72 * ground * (0.4 + 0.9 * mist) * Math.Min(1, 0.35 + FARZ[l]))); lum = Clamp(lum, 0, 1) * see + (0.7 + 0.2 * mist + 0.05 * high) * (1 - see); acc += left * cover * lum; left *= 1 - cover;
        }
        if (left > 0.02) {   // 하늘. 두꺼운 구름과 지평선의 빛
            double wx = x + 60 * (Soft2(x / 160, v / 80, 460) - 0.5), n = Cloudy(wx / 260, v / 96, 461), n2 = Cloudy((wx + 14) / 260, (v - 12) / 96, 461), t = Clamp((v + 420) / 620, 0, 1), s = 0.63 + 0.26 * t + (n - 0.5) * 0.62 * (1 - 0.55 * t) + (n - n2) * 1.5 * (1 - 0.5 * t) + 0.2 * Math.Exp(-(x * x / 90000 + (v - 40) * (v - 40) / 40000)); acc += left * Clamp(s, 0.3, 1);
        }
        foreach (double at in new[] { -214.0, 620, 1190 }) {   // 피어오르는 연기
            double t = gv - 60 - v; if (t < 0 || t > 520) continue; double wide = 9 + t * 0.17, dx = x - at - t * 0.3 - 26 * (Soft2(t / 70, at, 470) - 0.5); if (Math.Abs(dx) > wide * 2.4) continue; double thick = Math.Exp(-dx * dx / (wide * wide)) * Clamp((Cloudy(dx / 42, t / 60, 471) - 0.33) * 3.4, 0, 1) * Clamp(t / 40, 0, 1) * Clamp(1 - t / 520, 0, 1); acc += (0.36 + 0.4 * Clamp(dx / wide * 0.5 + 0.5, 0, 1) - acc) * thick * 0.72;
        }
        return acc;
    }
    static double Broken(double x, double v, double gv, double q) {   // 풍경을 옆으로 밀린 조각과 굵은 픽셀로 깨뜨린다
        double r = Math.Floor(v / 26), c = Math.Floor(x / 330); int id = (int)r * 1291 + (int)c * 37 + 9000000; if (Chance(id) < 0.3) { double y = v - r * 26, a = 16 * Chance(id + 1), e = x - c * 330, b = 150 * Chance(id + 2); if (y > a && y < a + 1.6 + 8 * Chance(id + 3) && e > b && e < b + 70 + 150 * Chance(id + 4)) x += (Chance(id + 5) - 0.5) * 120; }
        double pc = Math.Floor(x / 250), pr = Math.Floor(v / 130); id = (int)pr * 7717 + (int)pc * 53 + 7000000; if (v > -20 && Chance(id) < 0.36) { double n = Chance(id + 1) < 0.5 ? 8 : 11, cx = Math.Floor(x / n), cy = Math.Floor(v / n), mx = pc * 250 + 60 + 130 * Chance(id + 2), my = pr * 130 + 35 + 60 * Chance(id + 3), dx = ((cx + 0.5) * n - mx) / 62, dy = ((cy + 0.5) * n - my) / 34, near = 1 - Math.Sqrt(dx * dx + dy * dy); double o = Chance((int)cx * 389 + (int)cy * 6151 + 3000000); if (o < near * 0.9) { double z = Chance((int)cx * 97 + (int)cy * 3331 + 4000000); return Ruin((cx + 0.5) * n + (z - 0.5) * 46, (cy + 0.5) * n, gv, n) * (z < 0.3 ? 0.62 : 1); } }
        return Ruin(x, v, gv, q);
    }
    static readonly double[] SLAB = { -330, -236, 138, 900, 262, 330, -118, -92, 268, 330, 20, 44, 252, 330, 178, 900, 210, 330, 216, 900 };   // 검은 판: 왼쪽, 오른쪽, 위, 아래. 덩어리는 작게 두고 둘레의 잔 조각이 보이게 한다
    static double Apart(double x, double v, double right, double foot, int some) {   // 검은 판까지의 거리. 안쪽은 음수
        double d = Math.Min(right - x, foot - v); for (int i = 0; i < some; i += 4) { double dx = Math.Max(SLAB[i] - x, x - SLAB[i + 1]), dy = Math.Max(SLAB[i + 2] - v, v - SLAB[i + 3]), e = dx > 0 && dy > 0 ? Math.Sqrt(dx * dx + dy * dy) : Math.Max(dx, dy); if (e < d) d = e; } double nx = Math.Abs(x) - 240; if (some > 0 && nx * nx + v * v < 4900) d += 2.2 * (70 - Math.Sqrt(nx * nx + v * v)); return d;
    }
    static bool Black_(double x, double v, double right, double foot, int some) {   // 검은 판 안인가. 가장자리는 덩어리로 뜯기고, 멀어질수록 잘고 드문 조각이 된다
        double d = Apart(x, v, right, foot, some); if (d > 95) return false; if (d < -45) return true;
        double n = 9; double cx = (Math.Floor(x / n) + 0.5) * n, cy = (Math.Floor(v / n) + 0.5) * n; if (Apart(cx, cy, right, foot, some) > 26) { n = 4.5; cx = (Math.Floor(x / n) + 0.5) * n; cy = (Math.Floor(v / n) + 0.5) * n; }
        d = Apart(cx, cy, right, foot, some); double clump = Soft2(cx / 46, cy / 30, 480), fine = Chance((int)Math.Floor(cx / n) * 421 + (int)Math.Floor(cy / n) * 7331 + 6100000); return d < 150 * (clump - 0.47) + 34 * (fine - 0.62) && (d < 8 || fine > 0.3 + d / 130);
    }
    static int[] toneOf; static int Tone(double v) {   // 밝기를 청회색 한 벌로
        if (toneOf == null) { double[] at = { 0, 0.16, 0.38, 0.6, 0.8, 1 }; var c = new[] { "#070c12", "#1f2f3d", "#4e687d", "#8ca9bd", "#c9dbe7", "#f8fbfd" }.Select(Rgb).ToArray(); var o = new int[1024]; for (int i = 0; i < o.Length; i++) { double x = i / 1023.0; int k = 1; while (k < 5 && at[k] < x) k++; o[i] = Pack(Mix(c[k - 1], c[k], (x - at[k - 1]) / (at[k] - at[k - 1])), 1); } toneOf = o; }
        return toneOf[(int)(Clamp(v, 0, 1) * 1023)];
    }
    void CityScene(double x0, double y0, double w, double h) {
        int st = hurry ? 3 : 1, iw = ((int)W + st - 1) / st, ih = ((int)H + st - 1) / st; var px = new int[iw * ih]; double u = rk, gv = (822 + LB - ry) / u - 22, q = st / (scale * u), right = (x0 + w * 0.955 - rx) / u, low = (y0 + h * 0.94 - ry) / u; Tone(0); int some = bare ? 0 : SLAB.Length;
        Scene(iw, ih, px, j => { double v = (((j + 0.5) * st - oy) / scale - ry) / u; for (int i = 0; i < iw; i++) { double x = (((i + 0.5) * st - ox) / scale - rx) / u, l = Broken(x, v, gv, q); if (Black_(x, v, right, low, some)) { int g = (int)(10 + 34 * Clamp(l, 0, 1) * Clamp(l, 0, 1)); px[j * iw + i] = -16777216 | g << 16 | g << 8 | g + 2; continue; } l = l + (l - 0.5) * 0.12 + 0.028 * (NOISE[(i * 7919 + j * 104729) & 65535] - 0.5); px[j * iw + i] = Tone(l); } }, false);
        IntPtr img; fixed (int* s = px) img = Bmp(s, iw, ih, iw * 4); var was = now; Set(new M32(1, 0, 0, 1, 0, 0)); Image_(img, new F4(0, 0, iw * st, ih * st), new F4(0, 0, iw, ih)); Set(was); Marshal.Release(img);
        foreach (var e in new[] { new[] { -182.0, -46, 13 }, new[] { 206.0, -92, 15 }, new[] { 176.0, -34, 10 }, new[] { 560.0, -120, 14 }, new[] { 980.0, -60, 12 } }) Lampglow(rx + e[0] * u, ry + (gv - 60 + e[1]) * u, e[2] * u);
    }
    void Crossed(double x, double y, double s, int n, string c) { Stroke(p => { for (int i = 0; i < n; i++) { double a = x + i * s * 1.12; p.End(false); p.M(a, y); p.L(a + s, y); p.L(a + s, y + s * 1.25); p.L(a, y + s * 1.25); p.L(a, y); p.L(a + s, y + s * 1.25); p.End(false); p.M(a + s, y); p.L(a, y + s * 1.25); } }, Ink(c), 1.1, IntPtr.Zero); }   // X가 든 네모
    void Lampglow(double x, double y, double r) { IntPtr k = Radial(x, y, r, new[] { 0, 0.14, 0.42, 1 }, "#ff4a55c0", "#ff3d4a60", "#ff5a6420", "#ff5a6400"); Dot(x, y, r, k); Marshal.Release(k); }
    void Town(double a, double b, double c, double foot) {   // BEAT 판에서 그림 위에 얹는 활자와 선
        double w = c - a, u = Math.Max(0.7, rk); foreach (var e in new[] { new[] { 0.0, -230 }, new[] { 230.0, 0 }, new[] { 0.0, 230 }, new[] { -230.0, 0 } }) { double r = 30 * u; IntPtr m = Radial(rx + e[0] * rk, ry + e[1] * rk, r, new[] { 0, 0.4, 1 }, "#eef3f7e0", "#eef3f7a8", "#eef3f700"); Dot(rx + e[0] * rk, ry + e[1] * rk, r, m); Marshal.Release(m); }   // 숫자 뒤의 옅은 안개
        foreach (var e in new[] { new[] { 392.0, 196, -0.62 }, new[] { 432.0, 150, -0.98 } }) Stroke(q => { double cs = Math.Cos(e[2]), sn = Math.Sin(e[2]); for (int i = 0; i <= 120; i++) { double t = i * PI / 60, x = Math.Cos(t) * e[0] * u, y = Math.Sin(t) * e[1] * u; q.L(rx + x * cs - y * sn, ry + x * sn + y * cs); } }, Ink(INK_, 0.8), 1, joined);
        double line = foot; foot -= Math.Max(4, Math.Min(12 * u, (foot - ry - 286 * rk) * 0.18)); Rect(a, foot, w, line - foot, Ink(INK_)); double cap = Math.Max(16, Math.Min(76 * u, foot - ry - 286 * rk)), one = FatWide("TONEKO", 1, 0) * cap, k = (w + 40 * u) / one; int many = k <= 1.9 ? 1 : (int)Math.Ceiling(k / 1.6); string word = string.Join(" ", Enumerable.Repeat("TONEKO", many)); double over = (many > 1 ? 14 : 20) * u; double kx = -(w + 2 * over) / (FatWide(word, 1, 0) * cap); double floor = foot - cap * 1.12; Rect(a, floor - cap * 0.5, w, cap * 0.5, Down_(floor - cap * 0.5, floor, "#e6eef400", "#e6eef4f0")); Rect(a, floor, w, foot - floor, Ink("#e6eef4f0"));   // 밝은 바닥과 난간의 빗긴 그림자
        Clip(a, floor, w, foot - floor, () => { for (int i = -9; i <= 9; i++) { double top = rx + i * 26 * u, end = rx + i * 47 * u, wide = 3.4 * u; Fill(q => { q.L(top, floor); q.L(top + wide, floor); q.L(end + wide * 1.9, foot); q.L(end, foot); }, Ink("#7f9cb280")); } }); double[] cut = { 0, 0, 0.24, 11, 0.33, 0, 0.62, -14, 0.72, 0, 1.04, 0 };   // 가로로 찢겨 어긋난 큰 글자
        for (int i = 0; i + 3 < cut.Length; i += 2) { double t0 = Math.Round((foot + 2 - cap * (1.02 - cut[i])) * scale) / scale, t1 = Math.Round((foot + 2 - cap * (1.02 - cut[i + 2])) * scale) / scale, off = cut[i + 1] * u; Clip(a, t0, w, t1 - t0, () => Fat(word, c + over + off, foot + 2, cap, kx, 0, 0.055, Ink(INK_))); if (off != 0) Rect(a + w * (0.12 + 0.3 * Rnd(i + 70)), t1 - 1, w * 0.34, 1, Ink(INK_)); }
        Slashes(a + 7, ry + 138 * u, 25 * u, "#eef3f7"); SkyUmbra(a, b, c);
    }
    void StageUmbra(double x0, double y0, double w, double h) {
        var had = new HashSet<string>(grads.Keys); UmbraStage(x0, y0, w, h); foreach (var k in grads.Keys.Where(k => !had.Contains(k)).ToList()) { Marshal.Release(grads[k]); grads.Remove(k); }
    }
    void UmbraStage(double x0, double y0, double w, double h) {
        double X = x0 + w; if (light) Behind(x0, y0, w, h); else CityScene(x0, y0, w, h); if (bare) return;
        Rect(x0, y0, w, 52 - y0, Ink("bg")); Rect(x0, 51, w, 1.6, Ink(INK_)); if (NY > 0) { Rect(GM - 18, 57, X - GM + 18, NY - 6, Ink("bg")); Rect(GM - 18, 51 + NY, X - GM + 18, 1.4, Ink(INK_)); }
        var all = Frames(); double low = 0; foreach (var f in all) low = Math.Max(low, f[3]);
        for (int i = 0; i < 7; i++) {
            double a = all[i][0], b = all[i][1], c = all[i][2], d = low - all[i][3] < 12 ? low : all[i][3], foot = 822 + LB, from = i == 0 ? foot : b; if (i > 0) Shadow(new[] { a, b + 2, c, b + 2, c, d + 2, a, d + 2 }, 4 * scale, "#05090e90"); Rect(a, from, c - a, d - from, Ink("bg"));
            if (i == 1 || i == 2 || i == 4 || i == 5) PaperUmbra(a, b, c, d, i); if (i == 3 && c - RANGEX > 230) StripUmbra(RANGEX + 160, c - 16, d - 41, 28, 1); if (i == 2) StripUmbra(SUB[2] + 96, c - 16, d - 41, 28, 2); if (i == 0) { Rect(a, b, c - a, 78, Down_(b, b + 78, "#eef3f7d8", "#eef3f7a0", "#eef3f700")); Clip(a, b, c - a, foot - b, () => Town(a, b, c, foot)); Rect(a, foot - 1, c - a, 2, Ink(INK_)); double e = Math.Round(ry - 190 * rk); Bits(c - 18, e, 6, INK_, "#.#/.#./..#"); Bits(c, e, 6, "#eef3f7", ".#/#./.#"); }
            Frame(a, b, c - a, d - b, Ink(INK_), 1.2); if (i > 0) Frame(a + 3.5, b + 3.5, c - a - 7, d - b - 7, Ink("#0b0d1028"), 1);
            if (i == 2 || i == 3 || i == 5) { double n = 5; Bits(c - 3 * n, i == 3 ? b : d - 3 * n, n, INK_, i == 3 ? "#.#/.#./..#" : "..#/.#./#.#"); Bits(c, i == 3 ? b + n : d - 2 * n, n, "#eef3f7", "#"); }
        }
    }
    void PlateUmbra() { Rect(-158, -146, 316, 292, Ink("bg")); Frame(-152, -140, 304, 280, Ink("#0b0d1050"), 1); Slashes(-172, -20, 26, "#eef3f7"); Bits(140, 104, 9, INK_, "#./.#"); Bits(158, 113, 9, "#eef3f7", "#./.#"); Xs(-150, -164, 7, "#eef3f7"); Xs(126, 156, 7, "#eef3f7"); }

    // ---------- 단추 ----------
    string KeyUmbra(double half, bool main, bool picked, bool hot, bool off, bool top, bool fix) {
        double w = main ? 19 : top ? 16 : fix ? Math.Min(half, 15) : 17, h = top || fix ? 13 : main ? 19 : 16; hot = hot && !off; if (fix && !hot) return off ? null : INK_; bool lit = main || picked;
        Rect(-w, -h, w * 2, h * 2, Ink(lit ? hot ? "#24313c" : INK_ : hot ? "#c3d6e4" : "#f9fbfd")); if (!lit) Frame(-w + 0.5, -h + 0.5, w * 2 - 1, h * 2 - 1, Ink(INK_, off ? 0.35 : 1), 1); if (main) { Rect(w - 4, -h, 4, 4, Ink("bg")); Rect(w - 8, -h + 4, 4, 4, Ink("#e89a1c")); } return lit ? "#ffffff" : INK_;
    }
}
