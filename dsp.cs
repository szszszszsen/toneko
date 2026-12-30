// 소리 다듬기: 7밴드 이퀄라이저, 좌우 섞기(crossfeed)와 좌우 폭, 피크 처리(리미터 또는 클리퍼). 이 순서로 지난다. 출력부(output.cs)가 장치로 보내기 직전에 쓰고, 화면은 Eq로 곡선을 그린다.
// 모두 꺼져 있으면 Dsp.On이 false라 소리가 이곳을 거치지 않는다. 켜져 있어도 앞을 미리 읽어 처리하므로 소리가 늦어지지 않는다.
using System;
using System.Globalization;

namespace TonekoNative {

public static class Eq {
    public const int N = 7;
    public static readonly double[] HZ = { 60, 150, 400, 1000, 2400, 6000, 15000 };
    static readonly double[] MID = { 95, 150, 400, 1000, 2400, 6000, 9500 };  // 필터의 가운데. 양 끝은 선반 모양이라 옆 밴드와의 사이에 둔다
    // 밴드 하나(gain dB)의 계수: g, k, m0, m1, m2 (상태 변수 필터)
    public static void Shape(int i, double gain, double rate, out double g, out double k, out double m0, out double m1, out double m2) {
        double a = Math.Pow(10, gain / 40); g = Math.Tan(Math.PI * MID[i] / rate); m0 = 1;
        if (i == 0) { g /= Math.Sqrt(a); k = 1.3; m1 = k * (a - 1); m2 = a * a - 1; }
        else if (i == N - 1) { g *= Math.Sqrt(a); k = 1.3; m0 = a * a; m1 = k * (1 - a) * a; m2 = 1 - a * a; }
        else { k = 1 / (1.05 * a); m1 = k * (a * a - 1); m2 = 0; }
    }
    public static bool Fits(int i, double rate) { return MID[i] < rate * 0.45; }
    static double One(int i, double gain, double hz, double rate) {
        if (gain == 0 || !Fits(i, rate)) return 0;
        double g, k, m0, m1, m2; Shape(i, gain, rate, out g, out k, out m0, out m1, out m2);
        double w = Math.Tan(Math.PI * Math.Min(hz, rate * 0.499) / rate) / g, re = 1 - w * w, im = k * w, d = re * re + im * im;  // H = m0 + (m1 s + m2) / (s² + k s + 1), s = jw
        double x = m0 + (m2 * re + m1 * w * im) / d, y = (m1 * w * re - m2 * im) / d;
        return 10 * Math.Log10(Math.Max(1e-12, x * x + y * y));
    }
    // 필터 값이 gains일 때 이 주파수에서 실제로 커지는 양(dB)
    public static double At(double[] gains, double hz, double rate) { double s = 0; for (int i = 0; i < N; i++) s += One(i, gains[i], hz, rate); return s; }
    // 이웃 밴드끼리 겹치므로, 각 밴드의 가운데 주파수에서 바라는 만큼 커지는 필터 값을 찾는다
    public static double[] Solve(double[] want, double rate) {
        var g = new double[N]; bool any = false; foreach (var v in want) any |= v != 0; if (!any) return g;
        var m = new double[N, N * 2];
        for (int r = 0; r < N; r++) { for (int c = 0; c < N; c++) m[r, c] = One(c, 6, Math.Min(HZ[r], rate * 0.45), rate) / 6; if (!Fits(r, rate)) m[r, r] = 1; m[r, N + r] = 1; }
        for (int c = 0; c < N; c++) {  // 역행렬
            int p = c; for (int r = c + 1; r < N; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[p, c])) p = r;
            for (int j = 0; j < 2 * N; j++) { double t = m[c, j]; m[c, j] = m[p, j]; m[p, j] = t; }
            double d = m[c, c]; for (int j = 0; j < 2 * N; j++) m[c, j] /= d;
            for (int r = 0; r < N; r++) if (r != c) { double f = m[r, c]; for (int j = 0; j < 2 * N; j++) m[r, j] -= f * m[c, j]; }
        }
        for (int round = 0; round < 12; round++) {
            var miss = new double[N]; double worst = 0; for (int r = 0; r < N; r++) { miss[r] = Fits(r, rate) ? want[r] - At(g, HZ[r], rate) : 0; worst = Math.Max(worst, Math.Abs(miss[r])); }
            if (worst < 0.01) break;
            for (int r = 0; r < N; r++) { double s = 0; for (int c = 0; c < N; c++) s += m[r, N + c] * miss[c]; g[r] = Math.Max(-24, Math.Min(24, g[r] + s)); }
        }
        return g;
    }
}

unsafe class Dsp {
    const int OFF = 0, LIMITER = 1, CLIPPER = 2, BLOCK = 4;  // BLOCK: 값이 바뀌는 동안 이 프레임 수마다 필터를 고친다
    const int HALF = 16;             // 클리퍼의 필터가 앞뒤로 보는 표본 수
    const double SHARP = 2, TOP = 0.9943; // 리미터: 사이 값을 구하는 필터의 모양, 넘지 않게 할 값(-0.05 dB. 재는 방식마다 조금씩 다른 만큼 남긴다)
    const double KNEE = 100.0 / 128; // 클리퍼: 여기까지는 그대로 두고, 넘는 만큼 0dB를 향해 점점 눌러 둥글린다. 단단하게(hard) 할수록 이 자리가 0dB로 올라가고, 끝까지 가면 0dB에서 그대로 자른다
    double knee = KNEE, kneeTo = KNEE;
    readonly int rate, ahead, mask;
    public bool On; public int Ahead { get { return ahead; } }
    long at = -1, fed, thin = -1;    // 다음에 내놓을 프레임, 다음에 읽을 프레임, 소리가 모자라 무음을 넣기 시작한 자리
    readonly float[] past;           // 이퀄라이저까지 지난 소리
    // 이퀄라이저
    readonly double[] want = new double[Eq.N + 1], cur = new double[Eq.N + 1], step = new double[Eq.N + 1];  // 마지막은 preamp
    readonly double[] c1 = new double[Eq.N], c2 = new double[Eq.N], c3 = new double[Eq.N], m0 = new double[Eq.N], m1 = new double[Eq.N], m2 = new double[Eq.N];
    readonly double[] s1 = new double[Eq.N * 2], s2 = new double[Eq.N * 2]; readonly int[] live = new int[Eq.N];
    int lives, left, count, idle; double pre = 1; bool eq;
    // 좌우. 가운데 소리(좌우의 평균)는 두고 차이만 다룬다. feed: 차이의 저음을 줄이는 양(반대쪽 귀로 살짝 늦게 섞이는 것과 같다), wide: 차이의 배율
    static readonly double[] FEED = { 0, 0.45, 0.7 }; double feed, wide = 1, feedTo, wideTo = 1, feedStep, wideStep, low; int turning; readonly double pole; bool side;
    // 피크 처리. 바꿀 때는 세 가지를 섞어 넘어간다
    int mode; readonly double[] mix = { 1, 0, 0 }; int warm; readonly double turn;
    // 화면이 보고 있을 때만 재는, 줄거나 깎인 정도. least: 마지막으로 가져간 뒤로 가장 작았던 배율, seen: 앞으로 잴 프레임 수
    double least = 1; int seen; public double Took() { double v = least; least = 1; seen = rate / 2; return v >= 1 ? 0 : -20 * Math.Log10(Math.Max(v, 1e-3)); }
    // 리미터: 앞으로 올 가장 큰 값을 미리 보고, 그에 맞춰 부드럽게 줄인다(Limit). truth: 표본 사이에서 솟는 true peak까지 볼지
    readonly int box; readonly Limit limit; bool truth = true; double l1, l2, r1, r2;  // 바로 앞의 사이 값 두 개씩
    // 표본 사이의 값. up은 클리퍼, look은 높은 음역까지 놓치지 않게 덜 둥글린 것으로 리미터가 쓴다. 클리퍼: 표본 사이까지 촘촘히 보고 깎는다. 깎인 만큼만 걸러서 빼므로 깎이지 않는 소리는 그대로다
    readonly int over; readonly double[] up, look, down; readonly float[] shaved; long last = long.MinValue / 2;
    readonly double[] line; int lineAt, loud; readonly double quiet;  // 최근 표본 2*HALF개를 두 번 이어 적어 끊김 없이 읽는다. quiet: 이보다 작으면 사이 값도 문턱을 넘지 못한다

    public Dsp(int rate) {
        this.rate = rate; box = Math.Max(HALF, (int)(rate * Limit.LOOK / 2000)) + 1; ahead = 2 * (box - 1) + HALF; turn = 50.0 / rate; pole = 1 - Math.Exp(-2 * Math.PI * 700 / rate);
        int size = 256; while (size < ahead + 4 * HALF) size *= 2; mask = size - 1; past = new float[size * 2];
        limit = new Limit(rate, box);
        over = rate < 80000 ? 4 : rate < 160000 ? 2 : 1; shaved = new float[size * over * 2];
        up = Between(8); look = Between(SHARP); down = new double[2 * HALF * over + 1];
        
        double all = 0; for (int k = 0; k < down.Length; k++) all += down[k] = Sinc((double)(k - HALF * over) / over, 8); for (int k = 0; k < down.Length; k++) down[k] /= all;
        line = new double[8 * HALF]; double most = 1; for (int j = 0; j < over; j++) { double s = 0; double z = 0; for (int k = 0; k < 2 * HALF; k++) { s += Math.Abs(up[j * 2 * HALF + k]); z += Math.Abs(look[j * 2 * HALF + k]); } most = Math.Max(most, Math.Max(s, z)); } quiet = KNEE / most * 0.999;
    }
    static double Bessel(double x) { double s = 1, t = 1; for (int k = 1; k < 40; k++) { t *= x / (2 * k) * x / (2 * k); s += t; } return s; }
    double[] Between(double beta) { var t = new double[over * 2 * HALF]; for (int j = 0; j < over; j++) { double s = 0; for (int k = 0; k < 2 * HALF; k++) s += t[j * 2 * HALF + k] = Sinc(k - HALF + 1 - (double)j / over, beta); for (int k = 0; k < 2 * HALF; k++) t[j * 2 * HALF + k] /= s; } return t; }
    static double Sinc(double x, double beta) { double r = x / HALF; if (Math.Abs(r) >= 1) return 0; return (x == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x)) * Bessel(beta * Math.Sqrt(1 - r * r)) / Bessel(beta); }

    // filters: 밴드 값을 Eq.Solve로 푼 것. cross: 0 끔, 1 약하게, 2 강하게. width: 좌우 폭(1이 원래)
    public void Set(int mode, double pre, double[] g, int cross, double width, bool truth, double hard) {
        this.truth = truth; kneeTo = KNEE + (1 - KNEE) * hard;         feedTo = FEED[cross]; wideTo = width; turning = rate / 20; feedStep = (feedTo - feed) / turning; wideStep = (wideTo - wide) / turning; if (feedStep == 0 && wideStep == 0) turning = 0;
        for (int i = 0; i < Eq.N; i++) want[i] = Eq.Fits(i, rate) ? g[i] : 0; want[Eq.N] = pre;
        left = rate / 20 / BLOCK; bool same = true; for (int i = 0; i <= Eq.N; i++) { step[i] = (want[i] - cur[i]) / left; same &= step[i] == 0; } if (same) left = 0;
        if (mode != this.mode) { if (mode != OFF && mix[mode] == 0) { warm = ahead + 1 + 4 * HALF; if (mode == LIMITER) Calm(); if (mix[LIMITER] == 0 && mix[CLIPPER] == 0) { Array.Clear(line, 0, line.Length); loud = 0; } } this.mode = mode; }
        Look();
    }
    void Look() { eq = left > 0; for (int i = 0; i <= Eq.N; i++) eq |= cur[i] != 0; side = turning > 0 || feed != 0 || wide != 1; On |= eq || side || mode != OFF || mix[OFF] < 1; }   // 끄는 것은 Next에서, 미리 읽어 둔 소리까지 다 나간 뒤에
    // 소리가 나기 전에는 서서히 바꿀 것 없이 바로 그 값으로
    public void Snap() {
        at = -1; for (int i = 0; i <= Eq.N; i++) cur[i] = want[i]; left = 0; warm = 0; feed = feedTo; wide = wideTo; turning = 0; knee = kneeTo; for (int i = 0; i < 3; i++) mix[i] = i == mode ? 1 : 0; Tune(); On = false; Look();
    }
    void Calm() { limit.Calm(); l1 = l2 = r1 = r2 = 0; }
    void Start(long rd, float[] ring, int cap, long wr) {
        Array.Clear(past, 0, past.Length); Array.Clear(shaved, 0, shaved.Length); Array.Clear(s1, 0, s1.Length); Array.Clear(s2, 0, s2.Length); Array.Clear(line, 0, line.Length); loud = 0; low = 0; last = long.MinValue / 2; Calm(); Tune();
        at = fed = rd; thin = -1; count = 0; for (int i = 0; i < ahead; i++) Feed(ring, cap, wr);
    }
    void Tune() {
        lives = 0; pre = Math.Pow(10, cur[Eq.N] / 20);
        for (int i = 0; i < Eq.N; i++) {
            if (cur[i] == 0 && want[i] == 0) { s1[2 * i] = s1[2 * i + 1] = s2[2 * i] = s2[2 * i + 1] = 0; continue; }
            double g, k; Eq.Shape(i, cur[i], rate, out g, out k, out m0[i], out m1[i], out m2[i]); c1[i] = 1 / (1 + g * (g + k)); c2[i] = g * c1[i]; c3[i] = g * c2[i]; live[lives++] = i;
        }
    }
    void Feed(float[] ring, int cap, long wr) {  // 한 프레임을 더 읽어 이퀄라이저, 리미터의 앞보기, 클리퍼의 깎기까지
        double l = 0, r = 0;
        if (fed < wr) { int k = (int)(fed % cap) * 2; l = ring[k]; r = ring[k + 1]; } else if (thin < 0) thin = wr;
        if (!(Math.Abs(l) < 1e4)) l = 0; if (!(Math.Abs(r) < 1e4)) r = 0;  // 깨진 음원의 NaN이나 무한대가 필터에 남지 않게
        if (eq) {
            if (++count >= (left > 0 ? BLOCK : 32)) {
                count = 0;
                if (left > 0) { left--; for (int i = 0; i <= Eq.N; i++) cur[i] = left == 0 ? want[i] : cur[i] + step[i]; Tune(); if (left == 0) Look(); }
                for (int i = 0; i < s1.Length; i++) { if (Math.Abs(s1[i]) < 1e-15) s1[i] = 0; if (Math.Abs(s2[i]) < 1e-15) s2[i] = 0; }  // 너무 작은 값은 계산이 느려진다
            }
            l *= pre; r *= pre;
            for (int n = 0; n < lives; n++) {
                int i = live[n], a = 2 * i, b = a + 1; double v3 = l - s2[a], v1 = c1[i] * s1[a] + c2[i] * v3, v2 = s2[a] + c2[i] * s1[a] + c3[i] * v3; s1[a] = 2 * v1 - s1[a]; s2[a] = 2 * v2 - s2[a]; l = m0[i] * l + m1[i] * v1 + m2[i] * v2;
                v3 = r - s2[b]; v1 = c1[i] * s1[b] + c2[i] * v3; v2 = s2[b] + c2[i] * s1[b] + c3[i] * v3; s1[b] = 2 * v1 - s1[b]; s2[b] = 2 * v2 - s2[b]; r = m0[i] * r + m1[i] * v1 + m2[i] * v2;
            }
        }
        if (side) {
            if (turning > 0) { turning--; feed = turning == 0 ? feedTo : feed + feedStep; wide = turning == 0 ? wideTo : wide + wideStep; if (turning == 0) Look(); }
            double mid = (l + r) / 2, dif = (l - r) / 2; low += pole * (dif - low); if (Math.Abs(low) < 1e-15) low = 0; dif = wide * (dif - feed * low); l = mid + dif; r = mid - dif;
        }
        int w = (int)(fed & mask) * 2; past[w] = (float)l; past[w + 1] = (float)r;
        bool lim = mode == LIMITER || mix[LIMITER] > 0, clip = mode == CLIPPER || mix[CLIPPER] > 0;
        if (lim || clip) {
            int q = 2 * lineAt, e = q + 4 * HALF; fixed (double* p = line) { p[q] = p[e] = past[w]; p[q + 1] = p[e + 1] = past[w + 1]; } if (++lineAt == 2 * HALF) lineAt = 0;
            if (Math.Abs(past[w]) > quiet || Math.Abs(past[w + 1]) > quiet) loud = 2 * HALF; else if (loud > 0) loud--; if (lim) { double a = 0, b = 0; if (loud > 0) True(out a, out b); double top = truth ? TOP : 1; limit.Push(a > top ? 20 * Math.Log10(a / top) : 0, b > top ? 20 * Math.Log10(b / top) : 0); } if (clip) Shave(fed - HALF);
        }
        fed++;
    }
    // HALF 프레임 앞의 표본과 그다음 표본 사이에서 가장 큰 값. 사이 값들 중 솟은 곳은 포물선으로 이어 꼭대기를 찾는다
    void True(out double left, out double right) {
        left = right = 0;
        fixed (double* p0 = &line[2 * lineAt], u0 = look)
            for (int j = 0; j < (truth ? over : 1); j++) {
                double l = 0, r = 0;
                if (j == 0) { l = p0[2 * HALF - 2]; r = p0[2 * HALF - 1]; } else { double* p = p0, u = u0 + j * 2 * HALF; for (int k = 0; k < 2 * HALF; k += 2, p += 4) { l += p[0] * u[k] + p[2] * u[k + 1]; r += p[1] * u[k] + p[3] * u[k + 1]; } }
                if (truth) { left = Math.Max(left, Top(l2, l1, l)); right = Math.Max(right, Top(r2, r1, r)); } else { left = Math.Abs(l); right = Math.Abs(r); } l2 = l1; l1 = l; r2 = r1; r1 = r;
            }
    }
    static double Top(double a, double b, double c) {  // 이웃한 세 값의 꼭대기
        if (b < 0) { a = -a; b = -b; c = -c; } if (b < a || b < c) return b; double bend = a - 2 * b + c; return bend < 0 ? b - (a - c) * (a - c) / (8 * bend) : b;
    }
    double Round(double x) { double a = Math.Abs(x); if (a <= knee) return 0; double y = knee > 0.9999 ? 1 : 1 - (1 - knee) * Math.Exp(-(a - knee) / (1 - knee)); return x > 0 ? y - a : a - y; }  // 깎이는 양
    void Shave(long c) {  // c와 c+1 사이의 값들. 표본 수가 2의 거듭제곱이라 자리는 & 로 찾는다
        if (knee != kneeTo) { double s = 20 * (1 - KNEE) / rate; knee = Math.Abs(kneeTo - knee) <= s ? kneeTo : knee + (kneeTo > knee ? s : -s); }   // 바꿀 때 뚝 끊기지 않게
        int size = shaved.Length / 2 - 1, w = (int)((c * over) & size) * 2;
        fixed (double* p0 = &line[2 * lineAt], u0 = up) fixed (float* o = &shaved[w])
            for (int j = 0; j < over; j++) {
                double l = 0, r = 0;
                if (loud > 0) {
                    if (j == 0) { l = p0[2 * HALF - 2]; r = p0[2 * HALF - 1]; } else { double* p = p0, u = u0 + j * 2 * HALF; for (int k = 0; k < 2 * HALF; k += 2, p += 4) { l += p[0] * u[k] + p[2] * u[k + 1]; r += p[1] * u[k] + p[3] * u[k + 1]; } }
                    l = Round(l); r = Round(r); if (l != 0 || r != 0) last = c * over + j;
                }
                o[2 * j] = (float)l; o[2 * j + 1] = (float)r;
            }
    }
    // ring의 rd번째 프레임을 처리한 값
    public void Next(float[] ring, int cap, long rd, long wr, out float left_, out float right_) {
        if (at != rd || thin >= 0 && wr > thin) Start(rd, ring, cap, wr);  // 처음이거나, 소리가 모자랐다가 다시 들어왔다
        Feed(ring, cap, wr); at++;
        if (warm > 0) warm--;
        else if (mix[mode] < 1) { double was = mix[mode], now = Math.Min(1, was + turn); for (int i = 0; i < 3; i++) mix[i] = i == mode ? now : now == 1 ? 0 : mix[i] * (1 - now) / (1 - was); }
        if (seen > 0) seen--;
        int q = (int)(rd & mask) * 2; double l = past[q], r = past[q + 1], outL = l * mix[OFF], outR = r * mix[OFF];
        if (mix[LIMITER] > 0) { outL += l * limit.L * mix[LIMITER]; outR += r * limit.R * mix[LIMITER]; if (seen > 0) least = Math.Min(least, Math.Min(limit.L, limit.R)); }
        if (mix[CLIPPER] > 0) {
            double a = l, b = r;
            if (last >= (rd - HALF) * over) { long n = (rd - HALF) * over; int size = shaved.Length / 2 - 1, w = (int)(n & size); fixed (float* o = shaved) fixed (double* d = down) for (int k = 0; k < down.Length; k++) { a += o[2 * w] * d[k]; b += o[2 * w + 1] * d[k]; w = (w + 1) & size; } a = Math.Max(-1, Math.Min(1, a)); b = Math.Max(-1, Math.Min(1, b)); if (seen > 0) { if (Math.Abs(l) > knee) least = Math.Min(least, Math.Abs(a / l)); if (Math.Abs(r) > knee) least = Math.Min(least, Math.Abs(b / r)); } }
            outL += a * mix[CLIPPER]; outR += b * mix[CLIPPER];
        }
        if (mode == LIMITER && mix[LIMITER] == 1) { outL = Math.Max(-1, Math.Min(1, outL)); outR = Math.Max(-1, Math.Min(1, outR)); }  // 계산의 끝자리 오차
        left_ = (float)outL; right_ = (float)outR;
        if (mode != OFF || mix[OFF] < 1 || eq || side) idle = 0; else if (++idle > ahead + 1) { On = false; idle = 0; }
    }
    // "방식,preamp,밴드 일곱 개,crossfeed,폭,true peak,클리퍼의 단단함(0~1)". 밴드 값이 모두 0이면 이퀄라이저는 꺼진 것과 같다
    public static void Parse(string s, out int mode, out double pre, out double[] gains, out int cross, out double width, out bool truth, out double hard) {
        var p = s.Split(','); mode = int.Parse(p[0]); pre = double.Parse(p[1], CultureInfo.InvariantCulture); gains = new double[Eq.N]; for (int i = 0; i < Eq.N; i++) gains[i] = double.Parse(p[2 + i], CultureInfo.InvariantCulture); cross = int.Parse(p[9]); width = double.Parse(p[10], CultureInfo.InvariantCulture); truth = p.Length < 12 || p[11] != "0"; hard = p.Length < 13 ? 0 : Math.Max(0, Math.Min(1, double.Parse(p[12], CultureInfo.InvariantCulture)));
    }
}

// 리미터가 줄일 양(dB)을 두 단계로 정한다. 느린 단계는 계속 큰 소리를 천천히 따라가서, 저음의 물결 하나하나에 흔들려 찌그러지지 않는다.
// 빠른 단계는 느린 단계가 못 막은 짧은 피크만 미리 보고 부드럽게 줄였다 금방 돌아온다. 그래서 피크 하나 때문에 뒤의 소리까지 작아지지 않는다.
// 넘는 소리가 없으면 줄일 양이 정확히 0이라 표본 값을 건드리지 않는다.
class Limit {
    // 재면서 정한 값. ATTACK, RELEASE: 느린 단계가 따라가고 돌아오는 시간, HOLD: 피크를 붙들고 보는 길이(저음의 몇 물결을 덮는다), SOFT: 느린 단계의 모서리를 다듬는 시간, BACK: 빠른 단계가 돌아오는 시간, LOOK: 미리 보는 길이 (ms). LINK: 짧은 피크를 줄일 때 좌우를 묶는 정도. 느린 단계는 늘 함께 줄여 소리의 자리가 움직이지 않는다
    public const double ATTACK = 30, RELEASE = 900, HOLD = 80, SOFT = 4, BACK = 25, LINK = 0.75, LOOK = 10;
    readonly int box, ahead, hold, mask; readonly Slide slow; readonly Fast[] fast; readonly double[] past; readonly double up, down, smooth; double env, soft; long t; int still; public double L = 1, R = 1;
    public Limit(int rate, int box) {   // 2 * (box - 1)만큼 앞을 본다
        this.box = box; ahead = 2 * (box - 1); hold = (int)(rate * HOLD / 1000); slow = new Slide(hold); double back = Math.Exp(-1000 / (BACK * rate)); fast = new[] { new Fast(box, back), new Fast(box, back) };
        int n = 1; while (n <= ahead) n *= 2; past = new double[n]; mask = n - 1; up = 1 - Math.Exp(-1000 / (ATTACK * rate)); down = 1 - Math.Exp(-1000 / (RELEASE * rate)); smooth = 1 - Math.Exp(-1000 / (SOFT * rate));
    }
    public void Calm() { slow.Clear(); fast[0].Clear(); fast[1].Clear(); Array.Clear(past, 0, past.Length); env = soft = 0; still = 0; L = R = 1; }
    // a, b: 새 자리의 왼쪽과 오른쪽이 넘은 양(dB). L, R은 2 * (box - 1) 프레임 앞자리에 곱할 값이 된다
    public void Push(double a, double b) {
        if (a > 0 || b > 0) still = hold + 2 * ahead; else if (still == 0) return; else if (env == 0 && soft == 0 && fast[0].Rest && fast[1].Rest) still--;
        t++; double big = Math.Max(a, b), h = slow.Push(t, big, hold); env += (h > env ? up : down) * (h - env); soft += smooth * (env - soft); if (h == 0 && env < 1e-5 && soft < 1e-5) env = soft = 0;
        past[t & mask] = soft; double was = past[(t - ahead) & mask]; L = Gain(was + fast[0].Push(t, a + (big - a) * LINK - soft)); R = Gain(was + fast[1].Push(t, b + (big - b) * LINK - soft)); if (still == 0) L = R = 1;
    }
    static double Gain(double db) { return db <= 0 ? 1 : Math.Exp(db * -0.11512925464970229); }
}
class Slide {   // 최근 len개 가운데 가장 큰 값
    readonly double[] v; readonly long[] at; readonly int mask; int head, tail;
    public Slide(int len) { int n = 2; while (n < len + 2) n *= 2; v = new double[n]; at = new long[n]; mask = n - 1; }
    public double Push(long t, double x, int len) { while (tail != head && v[(tail - 1) & mask] <= x) tail = (tail - 1) & mask; v[tail] = x; at[tail] = t; tail = (tail + 1) & mask; while (at[head] <= t - len) head = (head + 1) & mask; return v[head]; }
    public void Clear() { head = tail = 0; }
}
class Fast {   // 한 채널의 빠른 단계. 평균을 두 번 내어 세모꼴로 부드럽게 한다
    readonly int box; readonly Slide top; readonly double back; readonly double[] one, two; double env, sum1, sum2; int some1, some2; public bool Rest { get { return some2 == 0 && env == 0; } }
    public Fast(int box, double back) { this.box = box; this.back = back; top = new Slide(2 * box); one = new double[box]; two = new double[box]; }
    public void Clear() { top.Clear(); Array.Clear(one, 0, box); Array.Clear(two, 0, box); env = sum1 = sum2 = 0; some1 = some2 = 0; }
    public double Push(long t, double x) {
        double most = top.Push(t, Math.Max(0, x), 2 * box); env *= back; if (env < 1e-5) env = 0; if (most > env) env = most; int k = (int)(t % box);
        double old = one[k]; one[k] = env; if (old != 0) some1--; if (env != 0) some1++; sum1 = some1 == 0 ? 0 : sum1 + env - old; double mean = sum1 / box;
        old = two[k]; two[k] = mean; if (old != 0) some2--; if (mean != 0) some2++; sum2 = some2 == 0 ? 0 : sum2 + mean - old; return sum2 / box;
    }
}
}
