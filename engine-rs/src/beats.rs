//! 템포, 박자 위치, 마디 첫 박 찾기.
//!
//! 템포는 foobar2000 컴포넌트 foo_vis_s1_timebpm(s1tempo.h)의 전곡 분석을 옮긴 것이다:
//! 타격 곡선의 자기상관으로 대략의 템포를 고르고 1~16박 간격으로 정밀하게 맞춘다.
//! 컴포넌트에는 없는 부분(곡 전체 길이로 0.005 BPM까지 맞추기, 중간에 템포가 바뀌는 곡,
//! 박자 위치와 마디 첫 박)은 여기서 새로 구한다.
use crate::analyze::{freqs, stft, Quit};
use crate::num::{self, arange, argmax, autocorr, cumsum, every, hanning, interp, left, linspace, mean, right, strength, sum, turn};
use crate::turns;
use crate::util::round_to;
use crate::worker::Asked;
use std::f64::consts::{PI, TAU};

pub const SR: usize = 22050;
const HOP: usize = 128; // 템포용 타격 곡선 (1024점)
const HOP2: usize = 64; // 위치용 타격 곡선 (256점, 더 촘촘함)
pub const FPS: f64 = SR as f64 / HOP as f64;
pub const FPS2: f64 = SR as f64 / HOP2 as f64;
const BANDS: [(f64, f64); 4] = [(30., 150.), (150., 1500.), (1500., 5000.), (5000., 11000.)];
const RATIOS: [f64; 7] = [1., 2., 0.5, 1.5, 2. / 3., 0.75, 4. / 3.]; // 같은 템포를 다르게 센 것으로 보는 비율
/// 마디 첫 박 판정 가중치. 파일 길이로 첫 박을 확실히 알 수 있는 49곡으로 맞췄다.
/// 대역마다 [첫 박, 2·4박, 3박, 엇박]의 타격 세기 4개씩 16개 + 변화량 8개
const WEIGHTS: [f64; 24] = [0.188, 0.433, -0.065, 0.018, 0.081, 0.216, 0.411, 0.12, 0.13, 0.164, 0.176, 0.368, 0.083, -0.101, 0.013, 0.094, 0.212, 0.044, 0.327, 0.117, 0.045, 0.506, 0.43, -0.183];

/// (시작, 끝, BPM, 마디 첫 박 시각)
pub type Part = (f64, f64, f64, f64);
/// 마디 첫 박에서 시작하는 박 시각들, 템포가 고정인지, 대표 BPM, turns.rs가 고쳤는지
pub type Found = (Vec<f64>, bool, f64, bool);

/// 주변보다 솟은 만큼만
pub fn detrend(env: &[f64], fps: f64) -> Vec<f64> {
    let w = (0.15 * fps) as usize;
    let mut pre = vec![0.0];
    pre.extend(cumsum(env));
    env.iter().enumerate().map(|(i, v)| {
        let (a, b) = (i.saturating_sub(w), env.len().min(i + w + 1));
        (v - (pre[b] - pre[a]) / (b - a) as f64).max(0.0)
    }).collect()
}
/// 0초부터의 a~z초를 자른다
pub fn cut(v: &[f64], a: f64, z: f64, fps: f64) -> &[f64] {
    let n = v.len();
    let (i, j) = (((a * fps) as usize).min(n), ((z * fps).max(0.0) as usize).min(n));
    &v[i..j.max(i)]
}

// ---------- 템포 ----------
fn component_tempo(env: &[f64]) -> f64 {
    let past = |v: &[f64], x: f64| if x > v.len() as f64 - 1.0 { 0.0 } else { num::at(v, x) };
    let e = detrend(env, FPS);
    let n = (e.len() / 2).min((4.0 * 60.0 * FPS / 90.0 + 3.0) as usize) + 2;
    let r: Vec<f64> = autocorr(&e, n).iter().enumerate().map(|(i, v)| v / (e.len() as f64 - i as f64)).collect();
    let b = arange(90.0, 286.01, 0.25);
    let coarse = b[argmax(b.iter().map(|b| {
        let lag = 60.0 * FPS / b;
        let comb = (1..5).map(|k| past(&r, lag * k as f64)).sum::<f64>() / 4.0 + 0.5 * past(&r, lag / 2.0);
        comb * if *b < 120.0 { 0.6 } else if *b > 240.0 { 0.35 } else { 1.0 }
    }))];
    let m = mean(env);
    let ac = autocorr(&env.iter().map(|v| v - m).collect::<Vec<_>>(), env.len().min((16.0 * 60.0 * FPS / (coarse - 2.0)) as usize + 3));
    let t = |i: usize| coarse + (i as f64 - 200.0) * 0.01;
    t(argmax((0..401).map(|i| [1.0, 2.0, 4.0, 8.0, 16.0].iter().map(|k| past(&ac, k * 60.0 / t(i) * FPS)).sum::<f64>())))
}
/// 각 템포의 격자에 타격이 모이는 정도
pub fn pulse(e: &[f64], fps: f64, bpms: &[f64], ks: &[f64]) -> Vec<f64> {
    let all = sum(e) + 1e-9;
    bpms.iter().map(|b| ks.iter().map(|k| strength(e, 0.0, -TAU * k * b / 60.0 / fps)).sum::<f64>() / all).collect()
}
pub const COUNTS: [f64; 3] = [1.0, 2.0, 4.0];
/// from~to BPM에서 가장 잘 맞는 템포. 정수로도 거의 같으면 정수로. near: 정수로 볼 거리
pub fn sharpen(env: &[f64], from: f64, to: f64, near: f64) -> f64 {
    let (e, f) = (detrend(env, FPS), arange(from, to, 0.005));
    let s = pulse(&e, FPS, &f, &COUNTS);
    let best = f[argmax(s.iter().copied())];
    let whole = best.round_ties_even();
    let r = pulse(&e, FPS, &[whole], &COUNTS)[0] / (num::max(&s) + 1e-9);
    if r > 0.985 || (whole - best).abs() < near && r > 0.96 { whole } else { round_to(best, 3) }
}
fn fit_bpm(env: &[f64]) -> f64 {
    let b = component_tempo(env);
    sharpen(env, b - 0.3, b + 0.3, 0.06)
}
/// [(시작 초, 끝 초)]. 템포가 오래 바뀌는 곳에서만 나눈다
fn tempo_parts(env: &[f64]) -> Vec<(f64, f64)> {
    let (e, dur, win, hop) = (detrend(env, FPS), env.len() as f64 / FPS, 16.0, 4.0);
    let starts = arange(0.0, dur - win, hop);
    if starts.len() < 8 {
        return vec![(0.0, dur)];
    }
    let part = |v: &'_ [f64], a: f64| cut(v, a, a + win, FPS).to_vec();
    let mut cands: Vec<f64> = vec![];
    for b in std::iter::once(component_tempo(env)).chain(starts.iter().step_by(2).filter(|a| sum(&part(&e, **a)) > 0.0).map(|a| component_tempo(&part(env, *a)))) {
        if !cands.iter().any(|c| RATIOS.iter().any(|r| (b / (c * r) - 1.0).abs() < 0.005)) { // 비율만 다른 것은 같은 템포로 본다
            cands.push(b);
        }
    }
    if cands.len() == 1 {
        return vec![(0.0, dur)];
    }
    let loud: Vec<f64> = starts.iter().map(|a| sum(&part(&e, *a))).collect();
    let usual = num::median(&loud);
    let score: Vec<Vec<f64>> = starts.iter().zip(&loud).map(|(a, l)| {
        let here = part(&e, *a);
        cands.iter().map(|c| num::max(&pulse(&here, FPS, &RATIOS.map(|r| c * r), &COUNTS)) * (l / usual).min(1.0)).collect()
    }).collect();
    let (stay, mut d, mut back) = (2.5, score[0].clone(), vec![]);
    for s in &score[1..] {
        let j = argmax(d.iter().copied());
        let to = d[j] - stay;
        back.push(d.iter().enumerate().map(|(k, v)| if *v >= to { k } else { j }).collect::<Vec<_>>());
        for (v, s) in d.iter_mut().zip(s) {
            *v = v.max(to) + s;
        }
    }
    let mut path = vec![argmax(d.iter().copied())];
    for b in back.iter().rev() {
        path.push(b[path[path.len() - 1]]);
    }
    path.reverse();
    let mut edges = vec![0.0];
    edges.extend((1..path.len()).filter(|i| path[*i] != path[i - 1]).map(|i| starts[i] + win / 2.0 - hop / 2.0));
    edges.push(dur);
    edges.windows(2).map(|e| (e[0], e[1])).collect()
}

// ---------- 박자 위치와 마디 첫 박 ----------
pub struct Change {
    pub sums: Vec<Vec<f64>>, // 줄마다의 누적합
    w: usize,
    cosine: bool,
}
/// 위치 판정에 쓰는 곡선들. 곡마다 한 번만 만든다
pub struct Sound {
    pub env: Vec<f64>,
    pub hits: Vec<(Vec<f64>, f64)>,
    pub fine: Vec<f64>,
    big_t: Vec<f64>,
    pub changes: Vec<Change>,
    first: f64,
    pub dur: f64,
}
/// 프레임이 지나며 커진 만큼을 대역마다 평균한다. spans: 대역마다의 칸들
fn rises(x: &[f32], n: usize, hop: usize, spans: &[(usize, usize)], asked: &Asked) -> Result<Vec<Vec<f64>>, Quit> {
    let (mut was, mut v, mut out) = (vec![0.0f32; n / 2 + 1], vec![0.0f32; n / 2 + 1], vec![vec![]; spans.len()]);
    stft(x, n, hop, asked, |i, m| {
        for ((v, w), m) in v.iter_mut().zip(&mut was).zip(m) {
            let now = (100.0 * m).ln_1p();
            *v = if i == 0 { 0.0 } else { (now - *w).max(0.0) };
            *w = now;
        }
        for (o, (a, b)) in out.iter_mut().zip(spans) {
            o.push((v[*a..*b].iter().sum::<f32>() / (b - a) as f32) as f64);
        }
    })?;
    Ok(out)
}
impl Sound {
    pub fn new(x: &[f32], asked: &Asked) -> Result<Sound, Quit> {
        let span = |f: &[f64], (lo, hi): (f64, f64)| (left(f, lo), left(f, hi));
        let (f1, f2, f3) = (freqs(256, SR), freqs(1024, SR), freqs(4096, SR));
        let (mid, small) = crate::util::both(|| rises(x, 1024, HOP, &[(0, 513), span(&f2, BANDS[0])], asked), || rises(x, 256, HOP2, &[(0, 129), span(&f1, BANDS[1]), span(&f1, BANDS[2]), span(&f1, BANDS[3])], asked));
        let (mut mid, small) = (mid?, small?);
        crate::util::clock("  rises");
        let mut hits = vec![(detrend(&mid[1], FPS), FPS)];
        hits.extend(small[1..].iter().map(|v| (detrend(v, FPS2), FPS2)));
        let ed = num::geomspace(30.0, 10500.0, 17);
        let bands: Vec<(usize, usize)> = ed.windows(2).map(|e| span(&f3, (e[0], e[1].max(e[0] + 6.0)))).collect();
        let notes: Vec<(usize, usize)> = (left(&f3, 45.0)..left(&f3, 2000.0)).map(|k| (k, (if f3[k] < 180.0 { 12 } else { 0 }) + ((69.0 + 12.0 * (f3[k] / 440.0).log2()).round_ties_even() as i64).rem_euclid(12) as usize)).collect();
        let (mut tone, mut tint) = (vec![vec![0.0]; 24], vec![vec![0.0]; 16]); // 화음 12, 저음 12, 음색 16. 모두 누적합
        let mut tint32 = [0.0f32; 16];
        stft(x, 4096, 512, asked, |_, m| {
            let mut now = [0.0f64; 24];
            for (k, to) in &notes {
                now[*to] += m[*k].sqrt() as f64;
            }
            for (t, v) in tone.iter_mut().zip(now) {
                t.push(t[t.len() - 1] + v);
            }
            for (((a, b), s), t) in bands.iter().zip(&mut tint32).zip(&mut tint) {
                *s += (30.0 * (m[*a..*b].iter().sum::<f32>() / (b - a) as f32)).ln_1p();
                t.push(*s as f64);
            }
        })?;
        crate::util::clock("  tone, tint");
        let n = tint[0].len() - 1;
        let bass = tone.split_off(12);
        let change = |sums: &Vec<Vec<f64>>, w: usize, cosine: bool| Change { sums: sums.clone(), w, cosine };
        let changes = vec![change(&tone, 4, true), change(&tone, 8, true), change(&tone, 16, true), change(&bass, 4, true), change(&bass, 8, true), change(&tint, 8, false), change(&tint, 16, false), change(&tint, 64, false)];
        let mut a: Vec<f32> = x.iter().map(|v| v.abs()).collect();
        let floor = 0.003 * (num::percentile32(&mut a, 99.0) / 0.3).max(1.0);
        let first = x.iter().position(|v| v.abs() > floor).unwrap_or(0) as f64 / SR as f64;
        Ok(Sound { env: mid.swap_remove(0), hits, fine: detrend(&small[0], FPS2), big_t: (0..n).map(|i| (i * 512) as f64 / SR as f64).collect(), changes, first, dur: x.len() as f64 / SR as f64 })
    }
}

/// t0부터 16분음표 간격(step) 칸 16개가 각각 마디 첫 박일 점수
pub fn bar_scores(snd: &Sound, t0: f64, step: f64, end: f64) -> Option<[f64; 16]> {
    let n = (end - t0) / step;
    if n < 160.0 {
        return None;
    }
    let n = n as usize;
    let st: Vec<f64> = (0..n).map(|i| t0 + i as f64 * step).collect();
    let mut rows: Vec<[f64; 16]> = vec![];
    for (v, fps) in &snd.hits {
        let p = folded(v, *fps, &st);
        let p: [f64; 16] = std::array::from_fn(|k| every(&p, k, 16));
        let g = |k: usize, i: usize| p[(i + k) % 16];
        rows.push(p);
        rows.push(std::array::from_fn(|i| (g(4, i) + g(12, i)) / 2.0));
        rows.push(std::array::from_fn(|i| g(8, i)));
        rows.push(std::array::from_fn(|i| (g(2, i) + g(6, i) + g(10, i) + g(14, i)) / 4.0));
    }
    let mut idx: Vec<usize> = st.iter().map(|t| left(&snd.big_t, *t)).collect();
    idx.push(left(&snd.big_t, st[n - 1] + step));
    let most = snd.big_t.len();
    let spans: Vec<(usize, usize)> = idx.windows(2).map(|w| {
        let b = w[1].max(w[0] + 1).min(most);
        (w[0].min(b - 1), b)
    }).collect();
    for ch in &snd.changes { // 앞뒤 w칸의 화음·저음·음색 차이가 8마디 주기로 모이는 자리
        let c: Vec<Vec<f64>> = ch.sums.iter().map(|m| {
            let mut s = vec![0.0];
            s.extend(cumsum(&spans.iter().map(|(a, b)| (m[*b] - m[*a]) / (b - a) as f64).collect::<Vec<_>>()));
            s
        }).collect();
        let (w, k) = (ch.w, ch.w as f64);
        let mut v = vec![0.0; n];
        for j in w..n.saturating_sub(w) {
            let (mut pq, mut pp, mut qq, mut far) = (0.0, 0.0, 0.0, 0.0);
            for c in &c {
                let (p, q) = ((c[j] - c[j - w]) / k, (c[j + w] - c[j]) / k);
                pq += p * q;
                pp += p * p;
                qq += q * q;
                far += (p - q) * (p - q);
            }
            v[j] = if ch.cosine { 1.0 - pq / (pp.sqrt() * qq.sqrt() + 1e-6) } else { (far / c.len() as f64).sqrt() };
        }
        let f: Vec<f64> = (0..128).map(|k| every(&v, k, 128)).collect();
        rows.push(std::array::from_fn(|i| (0..8).map(|b| f[b * 16 + i]).fold(f64::NEG_INFINITY, f64::max)));
    }
    let mut out = [0.0; 16];
    for (w, r) in WEIGHTS.iter().zip(&rows) {
        let m = mean(r);
        let std = mean(&r.map(|x| (x - m).powi(2))).sqrt() + 1e-6;
        for (o, x) in out.iter_mut().zip(r) {
            *o += w * ((x - m) / std);
        }
    }
    Some(out)
}
/// 시각 st마다의 타격 세기. 곡 평균의 몇 배인지 (6까지)
pub fn folded(v: &[f64], fps: f64, st: &[f64]) -> Vec<f64> {
    let (w, last) = ((0.02 * fps) as i64 + 1, v.len() as i64 - 1);
    let h: Vec<f64> = st.iter().map(|t| {
        let i = (t * fps).round_ties_even() as i64;
        (i - w..=i + w).map(|k| v[k.clamp(0, last) as usize]).fold(f64::NEG_INFINITY, f64::max)
    }).collect();
    let m = mean(&h) + 1e-9;
    h.iter().map(|x| (x / m).min(6.0)).collect()
}

/// a~z초 구간의 (박 길이, 마디 첫 박 시각)
fn fit_part(snd: &Sound, a: f64, z: f64, opening: bool, near: Option<f64>) -> (f64, f64) {
    let mut bpm = fit_bpm(cut(&snd.env, a, z, FPS));
    if let Some(n) = near { // 뒤 구간은 앞 구간과 가까운 쪽으로 센다 (219 대신 109.5)
        bpm = num::least([bpm, bpm / 2.0], |b| (b / n).ln().abs());
    }
    (bpm, place(snd, a, z, bpm, opening))
}
/// 템포를 아는 구간의 마디 첫 박 시각
pub fn place(snd: &Sound, a: f64, z: f64, bpm: f64, opening: bool) -> f64 {
    let (slot, score) = seats(snd, a, z, bpm, opening);
    slot[argmax(score)]
}
/// 16칸의 시각과, 거기가 마디 첫 박일 점수
pub fn seats(snd: &Sound, a: f64, z: f64, bpm: f64, opening: bool) -> ([f64; 16], [f64; 16]) {
    let (step, e, from) = (15.0 / bpm, cut(&snd.fine, a, z, FPS2), ((a * FPS2) as usize) as f64 / FPS2);
    let (x, y) = turn(e, -TAU * from / step, -TAU / step / FPS2);
    let ph = -y.atan2(x) / TAU * step; // 16분음표 격자의 위치
    let t0 = ph + ((a - 0.012 - ph) / step).ceil() * step;
    let slot: [f64; 16] = std::array::from_fn(|i| t0 + i as f64 * step);
    let mut score = bar_scores(snd, t0, step, z).unwrap_or_else(|| {
        let v: Vec<f64> = arange(t0, z, step).iter().map(|t| num::grid(e, FPS2, t - from)).collect();
        let m = mean(&v) + 1e-9;
        std::array::from_fn(|i| every(&v, i % 4, 4) / m)
    });
    if opening { // 마디 첫 박이 0초이거나 첫 소리가 나는 순간인 곡이 많다
        let bar = 16.0 * step;
        for (s, t) in score.iter_mut().zip(slot) {
            let near = |x: f64, w: f64| (-(((t - x + bar / 2.0).rem_euclid(bar) - bar / 2.0) / w).powi(2)).exp();
            *s += 4.0 * near(0.0, 0.01) + 1.5 * near(snd.first, 0.015) + near(snd.first, 0.035);
            if z == snd.dur { // 작업 프로그램에서 마디에 맞춰 잘라 낸 파일은 끝도 마디 경계다
                *s += 4.0 * near(z, 0.008);
            }
        }
    }
    (slot, score)
}

// 마디 첫 박을 곡 전체에서 다시 볼 때의 무게. 손으로 고친 34곡과 고치지 않은 323곡으로 맞췄다
const OPENING: [f64; 3] = [0.7, 0.9, 0.6]; // 0초, 첫 소리, 파일 끝
const FAR: f64 = 0.72; // 4마디 창의 경계
const NEAR: f64 = 0.9; // 2마디 창의 경계
const LAID: f64 = 0.75; // 8마디 간격(평균)
const PEAK: f64 = 0.25; // 8마디 간격(꼭대기)
const MARGIN: f64 = 0.7; // 이만큼은 더 나아야 자리를 옮긴다

/// 16분음표 칸마다 앞뒤 1·2·4마디의 소리가 얼마나 다른지. sums: 줄마다의 누적합
fn borders(sums: &[Vec<f64>], cosine: bool, t0: f64, step: f64, dur: f64) -> [Vec<f64>; 3] {
    let most = sums[0].len() - 1;
    let at = |t: f64| (t * SR as f64 / 512.0).round_ties_even().clamp(0.0, most as f64) as usize;
    [1.0, 2.0, 4.0].map(|w| (0..((dur - t0) / step) as usize).map(|i| {
        let (t, far) = (t0 + i as f64 * step, w * 16.0 * step);
        if t - far <= -4.0 * step || t + far >= dur + 4.0 * step {
            return 0.0;
        }
        let (a, b, c, d) = (at(t - far), at(t - 0.02), at(t + 0.02), at(t + far));
        let (mut pq, mut pp, mut qq, mut gap) = (0.0, 0.0, 0.0, 0.0);
        for s in sums {
            let (p, q) = ((s[b] - s[a]) / b.saturating_sub(a).max(1) as f64, (s[d] - s[c]) / d.saturating_sub(c).max(1) as f64);
            pq += p * q;
            pp += p * p;
            qq += q * q;
            gap += (p - q) * (p - q);
        }
        if cosine { 1.0 - pq / (pp.sqrt() * qq.sqrt() + 1e-6) } else { (gap / sums.len() as f64).sqrt() }
    }).collect())
}
/// 소리가 가장 크게 바뀌는 자리들(16곳까지)이 마디의 몇째 칸에 놓이는지. 칸마다 0~2
fn votes(rows: &[&Vec<f64>]) -> [f64; 16] {
    let tops: Vec<f64> = rows.iter().map(|r| num::max(r) + 1e-9).collect();
    let v: Vec<f64> = (0..rows[0].len()).map(|i| rows.iter().zip(&tops).map(|(r, t)| r[i] / t).sum()).collect();
    let (mut rest, mut out, floor) = (v.clone(), [0.0; 16], 0.35 * num::max(&v));
    for _ in 0..16 {
        let k = argmax(rest.iter().copied());
        if rest[k] < floor {
            break;
        }
        let a = k.saturating_sub(14);
        out[(a + argmax(v[a..(k + 15).min(v.len())].iter().copied())) % 16] += 1.0;
        let to = (k + 49).min(v.len());
        rest[k.saturating_sub(48)..to].fill(0.0);
    }
    out.map(|n: f64| n.min(6.0) / 3.0)
}
fn spread(v: &[f64]) -> f64 {
    let m = mean(v);
    mean(&v.iter().map(|x| (x - m).powi(2)).collect::<Vec<_>>()).sqrt()
}
/// 박 자리의 경계 세기를 8마디(32박) 간격으로 모아, 마디 안 네 박 가운데 어디에서 큰지. tops: 앞뒤 두 마디에서 가장 큰 자리만
fn eights(rows: &[&Vec<f64>], off: usize, tops: bool) -> [f64; 16] {
    let mut x = [0.0; 32];
    for r in rows {
        let v: Vec<f64> = r.iter().skip(off).step_by(4).copied().collect();
        let std = spread(&v) + 1e-9;
        let v: Vec<f64> = (0..v.len()).map(|i| if tops && v[i] < num::max(&v[i.saturating_sub(8)..(i + 9).min(v.len())]) { 0.0 } else { v[i] / std }).collect();
        for (k, x) in x.iter_mut().enumerate() {
            *x += every(&v, k, 32);
        }
    }
    let m: [f64; 4] = std::array::from_fn(|k| (0..8).map(|b| x[b * 4 + k]).fold(f64::NEG_INFINITY, f64::max));
    let (mid, std) = (mean(&m), spread(&x) + 1e-9);
    std::array::from_fn(|i| if i % 4 == off { (m[i / 4] - mid) / std } else { 0.0 })
}
/// 템포가 한결같은 곡의 마디 첫 박(was)을, 소리가 크게 바뀌는 자리가 8마디마다 온다는 것까지 넣어 다시 고른다.
/// 곡의 시작과 끝에 맞는 자리는 조금 덜 믿는다. 뚜렷이 낫지 않으면 그대로 둔다
fn reseat(snd: &Sound, bpm: f64, was: f64) -> f64 {
    let step = 15.0 / bpm;
    let (slot, old) = seats(snd, 0.0, snd.dur, bpm, true);
    let pick = argmax(old);
    let Some(mut score) = bar_scores(snd, slot[0], step, snd.dur) else { return was };
    if was != slot[pick] {
        return was;
    }
    let redo = |sums: &[Vec<f64>], f: &dyn Fn(&[f64]) -> Vec<f64>| -> Vec<Vec<f64>> { // 누적합을 풀어 줄마다 다듬고 다시 쌓는다
        sums.iter().map(|s| {
            let mut to = vec![0.0];
            to.extend(cumsum(&f(&s.windows(2).map(|w| w[1] - w[0]).collect::<Vec<_>>())));
            to
        }).collect()
    };
    let even = |v: &[f64]| { let (m, s) = (mean(v), spread(v) + 1e-3); v.iter().map(|x| (x - m) / s).collect() };
    let soft = |v: &[f64]| v.iter().map(|x| x.max(0.0).ln_1p()).collect();
    let look = |k: usize, cosine: bool| borders(&redo(&snd.changes[k].sums, if cosine { &soft } else { &even }), cosine, slot[0], step, snd.dur);
    let (tint, chroma, bass) = (look(5, false), look(0, true), look(3, true));
    let (far, near2) = (votes(&[&tint[2], &chroma[2], &bass[2]]), votes(&[&tint[1], &bass[1]]));
    let (laid, peak) = (eights(&[&tint[0], &bass[0]], pick % 4, false), eights(&[&tint[0]], pick % 4, true));
    let bar = 16.0 * step;
    for (i, s) in score.iter_mut().enumerate() {
        let near = |x: f64, w: f64| (-(((slot[i] - x + bar / 2.0).rem_euclid(bar) - bar / 2.0) / w).powi(2)).exp();
        *s += OPENING[0] * 4.0 * near(0.0, 0.01) + OPENING[1] * (1.5 * near(snd.first, 0.015) + near(snd.first, 0.035)) + OPENING[2] * 4.0 * near(snd.dur, 0.008);
        *s += FAR * far[i] + NEAR * near2[i] + LAID * laid[i] + PEAK * peak[i];
    }
    let new = argmax(score);
    if score[new] - score[pick] > MARGIN { slot[new] } else { was }
}

/// 고정된 격자에 실제 타격이 맞는 정도. 1에 가까우면 기계적인 박자, 낮으면 사람이 연주한 박자
fn steadiness(snd: &Sound, parts: &[Part]) -> f64 {
    let (mut got, mut want) = (0.0, 0.0);
    for (a, z, bpm, t0) in parts {
        for s in arange(*a, z - 8.0, 8.0) {
            let e = cut(&snd.fine, s, s + 8.0, FPS2);
            if sum(e) <= 0.0 {
                continue;
            }
            let from = (s * FPS2) as usize as f64 / FPS2 - t0;
            let c = |b: f64, k: f64| turn(e, -TAU * k * b / 60.0 * from, -TAU * k * b / 60.0 / FPS2);
            want += linspace(0.96, 1.04, 33).iter().map(|f| COUNTS.iter().map(|k| { let (x, y) = c(bpm * f, *k); x.hypot(y) }).sum::<f64>()).fold(f64::NEG_INFINITY, f64::max);
            got += c(*bpm, 4.0).0.max(0.0) + c(*bpm, 2.0).0.abs() + c(*bpm, 1.0).0.abs();
        }
    }
    got / (want + 1e-9)
}

/// 자동으로 찾은 박(base)에 사용자의 보정 (첫 박 위치, 템포 배율)을 적용한다.
/// 첫 박 위치는 base의 박 번호, 템포는 2의 거듭제곱(-1이면 절반, 1이면 두 배).
/// 0초 이전의 마디 첫 박에서 시작해 곡 끝을 덮는 마디까지 돌려준다
pub fn refit(base: &[f64], dur: f64, (first, power): (f64, i32)) -> Vec<f64> {
    if base.len() < 2 {
        return vec![];
    }
    let (step, last) = (2f64.powi(-power), base.len() - 1);
    let (a, z) = (base[1] - base[0], base[last] - base[last - 1]);
    let reach = (base[0].max(0.0) / a).ceil() as i64 + 32; // 앞뒤로 넉넉히 늘려 두고 필요한 만큼 자른다
    let after = ((dur - base[last]).max(0.0) / z).ceil() as i64 + 32;
    let mut wide: Vec<f64> = (1..=reach).rev().map(|k| base[0] - a * k as f64).collect();
    wide.extend(base);
    wide.extend((1..=after).map(|k| base[last] + z * k as f64));
    let n = arange(((-reach as f64 - first) / (4.0 * step)).ceil() * 4.0, ((last as i64 + after) as f64 - first) / step + 1e-9, 1.0);
    let beats: Vec<f64> = n.iter().map(|n| num::at(&wide, first + n * step + reach as f64)).collect();
    let bars: Vec<f64> = beats.iter().step_by(4).copied().collect();
    let i = right(&bars, 0.0).max(1) - 1;
    let j = left(&bars, dur).max(i + 1);
    beats[i * 4..(j * 4 + 1).min(beats.len())].to_vec()
}

fn find_parts(snd: &Sound) -> Vec<Part> {
    let mut parts: Vec<Part> = vec![];
    for (a, z) in tempo_parts(&snd.env) {
        let Some((a0, _, bpm, t0)) = parts.last().copied() else {
            let (b, t) = fit_part(snd, a, z, true, None);
            parts.push((a, z, b, t));
            continue;
        };
        let (b, t) = fit_part(snd, a, z, false, Some(bpm));
        if steadiness(snd, &[(a, z, b, t)]) > (steadiness(snd, &[(a, z, bpm, t0)]) + 0.2).max(0.7) {
            parts.push((a, z, b, t));
        } else { // 새 템포가 뚜렷하지 않으면 나누지 않는다
            *parts.last_mut().unwrap() = (a0, z, bpm, t0);
        }
    }
    if parts.len() == 1 {
        let (b, t) = fit_part(snd, 0.0, snd.dur, true, None);
        parts = vec![(0.0, snd.dur, b, t)];
    }
    parts
}

/// x: 22050Hz 모노
pub fn track(x: &[f32], asked: &Asked) -> Result<Found, Quit> {
    let snd = Sound::new(x, asked)?;
    crate::util::clock("  sound");
    let parts = find_parts(&snd);
    crate::util::clock("  parts");
    let steady = steadiness(&snd, &parts);
    crate::util::clock("  steadiness");
    let mut main = parts[0];
    for p in &parts {
        if p.1 - p.0 > main.1 - main.0 {
            main = *p;
        }
    }
    let main = main.2;
    if parts.len() == 1 && turns::triplets(&snd, main) {
        let (beats, bpm) = lay_triplets(x, &snd, main * 2.0 / 3.0, asked)?;
        return Ok((beats, false, bpm, true));
    }
    // 연주처럼 템포가 조금씩 흔들리는지 본다. 정수 BPM에 딱 맞으면 기계 박자일 가능성이 높다
    if steady < (if main == main.round_ties_even() { 0.5 } else { 0.66 }) && snd.dur > 24.0 {
        let (real, flat) = straighten(x, &snd, main, &COUNTS, 2.0);
        let snd2 = Sound::new(&flat, asked)?;
        let (b, t) = fit_part(&snd2, 0.0, snd2.dur, true, None);
        let part = (0.0, snd2.dur, b, t);
        if steadiness(&snd2, &[part]) > steady + 0.12 {
            return Ok((bend(&lay_beats(&[part]), &real), false, b, false));
        }
    }
    crate::util::clock("  straighten");
    let beats = lay_beats(&parts);
    crate::analyze::check(asked)?;
    Ok(match turns::follow(&snd, &parts, &beats) { // 구간 몇 개로 다 말할 수 없는 변속. 없으면 위의 결과 그대로다
        Some(b) => (b, false, main, true),
        None if parts.len() == 1 => {
            let (a, z, bpm, t0) = parts[0];
            (lay_beats(&[(a, z, bpm, reseat(&snd, bpm, t0))]), true, main, false)
        }
        None => (beats, false, main, false),
    })
}

pub fn lay_beats(parts: &[Part]) -> Vec<f64> {
    let mut beats = vec![];
    for (i, (a, z, bpm, t0)) in parts.iter().enumerate() {
        let beat = 60.0 / bpm;
        if i == 0 {
            let t0 = t0 - (t0.max(0.0) / (4.0 * beat) - 1e-3).ceil() * 4.0 * beat; // 0초 이전의 마디 첫 박부터
            beats = arange(t0, z + 1e-6, beat);
        } else {
            beats = join(&beats, parts[i - 1].2, *a, *z, *bpm, *t0);
        }
    }
    beats
}
/// last BPM으로 놓은 beats에 a초부터 새 템포를 잇는다
pub fn join(beats: &[f64], last: f64, a: f64, z: f64, bpm: f64, t0: f64) -> Vec<f64> {
    let (beat, old) = (60.0 / bpm, 60.0 / last);
    let t0 = t0 - ((t0 - a) / (4.0 * beat)).round_ties_even() * 4.0 * beat; // 경계에서 가장 가까운 새 템포의 마디 첫 박
    let kept: Vec<f64> = beats.iter().copied().filter(|b| *b < t0 - old / 2.0).collect();
    let mut out = vec![];
    if !kept.is_empty() {
        let keep = ((kept.len() - 1) / 4 * 4).saturating_sub(4); // 이음매의 한두 마디만 살짝 늘이거나 줄인다
        let n = ((t0 - kept[keep]) / old / 4.0).round_ties_even().max(1.0) * 4.0;
        out.extend(&kept[..keep]);
        out.extend((0..n as usize).map(|i| kept[keep] + i as f64 * ((t0 - kept[keep]) / n)));
    }
    out.extend(arange(t0, z + 1e-6, beat));
    out
}

/// 셋잇단 곡의 박 시각들과 BPM. 흔들리는 연주일 수 있어 일정하게 편 음원에서 박을 놓고 원래 시각으로 되돌린다
fn lay_triplets(x: &[f32], snd: &Sound, bpm: f64, asked: &Asked) -> Result<(Vec<f64>, f64), Quit> {
    const KS: [f64; 3] = [1.0, 3.0, 6.0];
    let (real, flat) = straighten(x, snd, bpm, &KS, 3.0);
    let even = Sound::new(&flat, asked)?;
    let f = arange(bpm * 0.995, bpm * 1.005, 0.005);
    let bpm = f[argmax(pulse(&detrend(&even.env, FPS), FPS, &f, &KS))];
    let beat = 60.0 / bpm;
    let t0 = turns::strike(&even, 2.0, even.dur - 8.0, bpm).1.rem_euclid(beat);
    let k = bar_scores(&even, t0, beat / 4.0, even.dur).map_or(0, |s| argmax(s.iter().step_by(4).copied()));
    Ok((bend(&lay_beats(&[(0.0, even.dur, bpm, t0 + k as f64 * beat)]), &real), bpm))
}

/// 편 음원에서의 박을 원래 음원의 시각으로
fn bend(beats: &[f64], real: &[f64]) -> Vec<f64> {
    let last = (real.len() - 1) as f64 / SR as f64;
    beats.iter().map(|b| if *b < 0.0 { real[0] + b } else if *b > last { real[real.len() - 1] + b - last } else { num::grid(real, SR as f64, *b) }).collect()
}

/// 흔들리는 템포를 일정하게 편 음원. (편 음원의 각 샘플이 원래 몇 초였는지, 편 음원)
fn straighten(x: &[f32], snd: &Sound, bpm: f64, ks: &[f64], unit: f64) -> (Vec<f64>, Vec<f32>) {
    let (e, n, win) = (&snd.fine, snd.fine.len(), (8.0 * FPS2) as usize);
    let last = (n - 1) as f64 / FPS2;
    let (mids, rates, hann) = (arange(0.0, last, 1.0), linspace(0.92, 1.08, 65), hanning(win));
    let from = |m: f64| (m * FPS2) as usize as i64 - (win / 2) as i64;
    let cuts: Vec<Vec<f64>> = mids.iter().map(|m| (0..win).map(|i| {
        let k = from(*m) + i as i64;
        if k >= 0 && k < n as i64 { e[k as usize] * hann[i] } else { 0.0 }
    }).collect()).collect();
    let score: Vec<Vec<f64>> = cuts.iter().map(|c| {
        let all = sum(c) + 1e-9;
        rates.iter().map(|r| ks.iter().map(|k| strength(c, 0.0, -TAU * k * bpm / 60.0 * r / FPS2)).sum::<f64>() / all).collect()
    }).collect();
    // 이웃한 1초 사이에는 템포가 조금만 바뀐다고 보고 가장 그럴듯한 곡선을 고른다
    let (mut d, mut back) = (score[0].clone(), vec![]);
    for row in &score[1..] {
        let best: Vec<(usize, f64)> = (0..65).map(|i| {
            let v = |j: usize| d[j] - 0.12 * (i as f64 - j as f64).abs();
            let j = argmax((0..65).map(v));
            (j, v(j))
        }).collect();
        d = best.iter().zip(row).map(|(b, r)| b.1 + r).collect();
        back.push(best);
    }
    let mut path = vec![argmax(d.iter().copied())];
    for b in back.iter().rev() {
        path.push(b[path[path.len() - 1]].0);
    }
    let rate = num::smooth(&path.iter().rev().map(|p| rates[*p]).collect::<Vec<_>>(), &[0.2; 5]);
    let mut flat = Vec::with_capacity(n);
    let mut at = 0.0;
    for i in 0..n {
        flat.push(at / FPS2);
        at += interp(i as f64 / FPS2, &mids, &rate);
    }
    // 남은 어긋남은 8분음표(셋잇단 곡은 셋잇단음표) 위치를 이어서 따라가며 없앤다
    let turn = TAU * unit * bpm / 60.0;
    let w = &hanning(11)[1..10];
    for _ in 0..2 {
        let c: Vec<(f64, f64)> = mids.iter().zip(&cuts).map(|(m, c)| c.iter().enumerate().fold((0.0, 0.0), |(x, y), (i, v)| {
            if *v == 0.0 {
                return (x, y);
            }
            let (s, c) = (-turn * flat[(from(*m) + i as i64).clamp(0, n as i64 - 1) as usize]).sin_cos();
            (x + v * c, y + v * s)
        })).collect();
        let (re, im) = (num::smooth(&c.iter().map(|c| c.0).collect::<Vec<_>>(), w), num::smooth(&c.iter().map(|c| c.1).collect::<Vec<_>>(), w));
        let off: Vec<f64> = unwrap(&re.iter().zip(&im).map(|(x, y)| y.atan2(*x)).collect::<Vec<_>>()).iter().map(|a| a / turn).collect();
        let mut top = f64::NEG_INFINITY;
        for (i, f) in flat.iter_mut().enumerate() {
            top = top.max(*f + interp(i as f64 / FPS2, &mids, &off));
            *f = top;
        }
    }
    let start = flat[0];
    flat.iter_mut().for_each(|f| *f -= start);
    let (mut real, mut j) = (Vec::with_capacity(x.len()), 0);
    for i in 0..(flat[n - 1] * SR as f64) as usize {
        let g = i as f64 / SR as f64;
        while j + 1 < n && flat[j + 1] <= g {
            j += 1;
        }
        let t = j as f64 / FPS2;
        real.push(if j + 1 == n || flat[j] == g { t } else { ((j + 1) as f64 / FPS2 - t) / (flat[j + 1] - flat[j]) * (g - flat[j]) + t });
    }
    let end = x.len() - 1;
    let out = real.iter().map(|r| {
        let p = r * SR as f64;
        let j = (p as usize).min(end);
        if j == end { x[end] } else { ((x[j + 1] - x[j]) as f64 * (p - j as f64) + x[j] as f64) as f32 }
    }).collect();
    (real, out)
}
/// 한 바퀴를 넘어 튀는 각도를 이어 편다
fn unwrap(p: &[f64]) -> Vec<f64> {
    let mut add = 0.0;
    p.iter().enumerate().map(|(i, v)| {
        if i > 0 {
            let d = v - p[i - 1];
            if d.abs() >= PI {
                let mut m = (d + PI).rem_euclid(TAU) - PI;
                if m == -PI && d > 0.0 {
                    m = PI;
                }
                add += m - d;
            }
        }
        v + add
    }).collect()
}
