//! 곡 중간에 바뀌는 템포를 따라간다.
//!
//! beats.rs가 찾은 박자를 먼저 두고, 여기서 뚜렷한 변속이 보일 때만 고친 박자를 돌려준다.
//! 변속이 없으면 None을 돌려주므로 그런 곡의 결과는 달라지지 않는다.
use crate::beats::{self as b, cut, join, lay_beats, place, sharpen, Part, Sound, FPS2 as F};
use crate::num::{self, arange, argmax, autocorr, best_less, hanning, interp, least, left, mean, median, strengths, sum, turn, widest};
use std::f64::consts::{PI, TAU};

const FPS: f64 = F / 2.0;
const WIN: f64 = 8.0;
const ALIKE: f64 = 6.0; // 첫 박을 고를 때 앞 구간의 드럼 자리를 얼마나 따르는지
const CARRY: f64 = 12.0; // 마디가 끊기지 않고 이어지는 자리를 얼마나 따르는지
const HUSH: f64 = 0.5; // 박이 평소의 이만큼도 안 들리는 때가
const REST: usize = 4; // 이 시간(초)만큼 이어지면 조용한 곳으로 본다
const VAGUE: f64 = 1.5; // 조용한 곳에서 마디 이어짐을 따지는 정도
const CHORD: f64 = 0.3; // 베이스와 화음이 바뀌는 자리를 얼마나 따르는지
const CHANGE: f64 = 0.015; // 이보다 작은 차이는 같은 템포로 본다
const SURE: f64 = 3.0; // 이미 나뉘어 있던 구간의 첫 박은 점수 차이가 이보다 클 때만 옮긴다
const GAIN: f64 = 0.12; // 새 박이 이만큼은 더 잘 맞고
const LEAST: f64 = 0.35; // 이만큼은 맞아야 바꾼다

type Seg = (usize, usize, f64); // 처음, 끝(들어간다), BPM
type Score = (f64, f64); // 옛 박과 새 박이 타격에 맞는 정도

/// 60~240 BPM, 0.3% 간격
fn tempos() -> Vec<f64> {
    arange(0.0, 4f64.ln(), 0.003).iter().map(|v| 60.0 * v.exp()).collect()
}
/// 템포를 옮기는 데 드는 값. 조금씩 옮기면 싸고, 건너뛰면 비싸다. 3:2나 4:3은 리듬만 달라진 것일 때가 많아 더 비싸다
fn moves(g: &[f64]) -> Vec<Vec<f64>> {
    let k: Vec<f64> = g.iter().map(|v| v.log2()).collect();
    (0..k.len()).map(|i| (0..k.len()).map(|j| {
        let far = (k[i] - k[j]).abs();
        let mut cost = 1.5 + 2.0 * far;
        for r in [1.5, 0.75] {
            for q in [r, 1.0 / r, 2.0 * r, 0.5 / r] {
                if (far - f64::log2(q).abs()).abs() < 0.012 {
                    cost += 5.0;
                }
            }
        }
        if (far - 1.0).abs() < 0.012 {
            cost = 99.0;
        }
        let near = i.abs_diff(j);
        if near < 4 { cost.min(0.04 * near as f64) } else { cost }
    }).collect()).collect()
}
/// 1초마다 가장 그럴듯한 템포의 번호
fn curve(snd: &Sound, g: &[f64]) -> Option<Vec<usize>> {
    let n = (WIN * FPS) as usize;
    let e: Vec<f64> = snd.fine.chunks_exact(2).map(|p| p[0] + p[1]).collect();
    let (all, h) = (e.len() + n / 2 * 2, hanning(n));
    let x: Vec<Vec<f64>> = arange(0.0, snd.dur, 1.0).iter().map(|m| (m * FPS) as usize).filter(|i| i + n <= all).map(|i| (0..n).map(|k| {
        let at = (i + k) as i64 - (n / 2) as i64;
        if at >= 0 && (at as usize) < e.len() { e[at as usize] * h[k] } else { 0.0 }
    }).collect()).collect();
    let full: Vec<f64> = x.iter().map(|v| sum(v)).collect();
    let loud: Vec<f64> = full.iter().copied().filter(|v| *v > 0.0).collect();
    if x.len() < 24 || loud.is_empty() {
        return None;
    }
    let usual = median(&loud);
    let columns: Vec<Vec<f64>> = crate::util::share(3, g.len(), |part| { // 템포마다, 1초마다의 점수
        let mut table = vec![];
        part.map(|i| {
            let mut to = vec![0.0; x.len()];
            for k in b::COUNTS {
                strengths(&x, -TAU * k * g[i] / 60.0 / FPS, &mut table, &mut |n, v| to[n] += v);
            }
            for (v, f) in to.iter_mut().zip(&full) {
                *v = *v / (f + 1e-6) * (f / usual).min(1.0);
            }
            to
        }).collect::<Vec<_>>()
    }).concat();
    let row = |n: usize| -> Vec<f64> { columns.iter().map(|c| c[n]).collect() };
    let (cost, mut d, mut back) = (moves(g), row(0), vec![]);
    for n in 1..x.len() {
        let (row, best): (_, Vec<(usize, f64)>) = (row(n), cost.iter().map(|c| best_less(&d, c)).collect());
        d = best.iter().zip(&row).map(|(b, r)| b.1 + r).collect();
        back.push(best);
    }
    let mut p = vec![argmax(d.iter().copied())];
    for b in back.iter().rev() {
        p.push(b[p[p.len() - 1]].0);
    }
    p.reverse();
    Some(p)
}

/// 템포가 머무는 구간들
fn flats(p: &[usize], g: &[f64]) -> Vec<Seg> {
    let (mut out, mut i) = (vec![], 0);
    while i < p.len() {
        let mut j = i;
        while j + 1 < p.len() && p[j + 1].abs_diff(p[i]) <= 1 {
            j += 1;
        }
        if j - i >= 5 {
            out.push((i, j, g[median(&p[i..=j].iter().map(|v| *v as f64).collect::<Vec<_>>()) as usize]));
        }
        i = j + 1;
    }
    let out = merge(&out);
    let mut ends: Vec<f64> = out.iter().map(|s| s.2).collect();
    ends.push(g[p[p.len() - 1]]);
    let on_the_way = |i: usize| {
        let (a, b) = (ends[i] / ends[i - 1] - 1.0, ends[i + 1] / ends[i] - 1.0);
        out[i].1 - out[i].0 < 8 && a.abs().min(b.abs()) > CHANGE && a * b > 0.0
    };
    merge(&(0..out.len()).filter(|i| *i == 0 || !on_the_way(*i)).map(|i| out[i]).collect::<Vec<_>>()) // 서서히 바뀌는 도중에 잠깐 멈춘 듯한 곳은 뺀다
}
/// 이웃한 구간의 템포가 같으면 하나로
fn merge(out: &[Seg]) -> Vec<Seg> {
    let mut done: Vec<Seg> = vec![];
    for s in out {
        match done.last_mut() {
            Some(l) if (s.2 / l.2 - 1.0).abs() < CHANGE => {
                if s.1 - s.0 > l.1 - l.0 {
                    l.2 = s.2;
                }
                l.1 = s.1;
            }
            _ => done.push(*s),
        }
    }
    done
}
/// 절반이나 두 배로 세어 near에 가장 가깝게
fn count_like(bpm: f64, near: f64) -> f64 {
    least([bpm / 2.0, bpm, bpm * 2.0], |b| (b / near).ln().abs() + if b > 230.0 && 230.0 > near { 0.3 } else { 0.0 })
}
fn exact(snd: &Sound, a: f64, z: f64, bpm: f64) -> f64 {
    sharpen(cut(&snd.env, a, z, b::FPS), bpm * 0.99, bpm * 1.01, 0.06 * (40.0 / (z - a)).max(1.0))
}

/// a~z초를 bpm으로 셀 때 박마다의 타격이 가장 센 자리. (세기, 박 하나의 시각)
pub fn strike(snd: &Sound, a: f64, z: f64, bpm: f64) -> (f64, f64) {
    let i = ((a * F) as usize).saturating_sub(3).min(snd.fine.len());
    let e = widest(&snd.fine[i..((z * F) as usize + 3).clamp(i, snd.fine.len())]);
    let beat = 60.0 / bpm;
    let n = ((z - a) / beat) as i64 - 1;
    if n < 1 || e.is_empty() {
        return (0.0, a);
    }
    let at: Vec<f64> = arange(0.0, beat, 0.006).iter().map(|v| a + v).collect();
    let v: Vec<f64> = at.iter().map(|t| (0..n).map(|k| e[(((t + k as f64 * beat) * F) as usize - i).min(e.len() - 1)]).sum::<f64>() / n as f64).collect();
    let k = argmax(v.iter().copied());
    let near: Vec<f64> = (0..v.len()).filter(|j| v[*j] > 0.97 * v[k] && j.abs_diff(k) < 6).map(|j| at[j]).collect();
    (v[k], if near.is_empty() { at[k] } else { mean(&near) })
}
fn hardest(snd: &Sound, a: f64, z: f64, bpm: f64, ks: &[f64]) -> f64 {
    ks.iter().map(|k| strike(snd, a, z, bpm * k).0).fold(f64::NEG_INFINITY, f64::max)
}

/// 한 박이 셋으로 나뉘는 곡을 1.5배 빠른 템포로 센 것인가. 리듬이 네 박이 아니라 여섯 박의 간격으로 되풀이되고,
/// 2/3 템포의 박에 센 타격이 더 앉을 때만 그렇게 본다(보관함 448곡으로 정한 기준)
pub fn triplets(snd: &Sound, bpm: f64) -> bool {
    if snd.dur < 45.0 {
        return false;
    }
    let (unit, starts, w) = (30.0 / bpm, num::linspace(8.0, snd.dur - 34.0, 8), hanning(15)); // unit: 8분음표로 센 셋잇단음표
    let seen: Vec<[f64; 6]> = starts.iter().map(|a| {
        let e = num::blur(cut(&snd.fine, *a, a + 26.0, F), &w);
        let m = mean(&e);
        let e: Vec<f64> = e.iter().map(|v| v - m).collect();
        let r = autocorr(&e, (20.0 * unit * F) as usize);
        let n = e.len() as f64;
        [3.0, 4.0, 6.0, 8.0, 12.0, 16.0].map(|k| {
            let (p, q) = ((k * unit * F * 0.985) as usize, (k * unit * F * 1.015) as usize + 2);
            (p..q.min(r.len())).map(|i| r[i] / (n - i as f64) / (r[0] / n + 1e-9)).fold(f64::NEG_INFINITY, f64::max)
        })
    }).collect();
    let [r3, r4, r6, r8, r12, r16]: [f64; 6] = std::array::from_fn(|k| median(&seen.iter().map(|s| s[k]).collect::<Vec<_>>()));
    if r3 - r4 < 0.02 || r6.max(r12) - r8.max(r16) < 0.02 {
        return false;
    }
    let on = |a: f64, q: f64| hardest(snd, a, a + 20.0, q, &[0.992, 0.995, 0.998, 1.0, 1.002, 1.005, 1.008]);
    median(&starts.iter().map(|a| on(*a, bpm * 2.0 / 3.0) / (on(*a, bpm) + 1e-9)).collect::<Vec<_>>()) > 1.2
}

/// 새로 찾은 구간의 템포가 실제의 3:2나 4:3으로 잘못 센 값이면 맞는 템포, 아니면 None. 박마다의 타격 세기로 견준다.
/// 느린 박자는 원래 센 타격에만 앉기 쉬워 더 크게 나아야 한다(템포를 아는 곡들로 잰 기준)
fn recount(snd: &Sound, a: f64, z: f64, bpm: f64, near: f64) -> Option<f64> {
    if z - a < 12.0 {
        return None;
    }
    let on = |q: f64| hardest(snd, a, z, q, &[0.998, 0.999, 1.0, 1.001, 1.002]);
    let was = on(bpm) + 1e-9;
    let mut best = (f64::NEG_INFINITY, 0.0);
    for (r, need) in [(2.0 / 3.0, 1.4), (0.75, 1.4), (1.5, 1.15), (4.0 / 3.0, 1.15)] {
        let v = (on(bpm * r) / was / need, bpm * r);
        if v > best {
            best = v;
        }
    }
    (best.0 > 1.0).then(|| count_like(best.1, near))
}

/// a~z초에서 새 박이 옛 박보다 센 타격에 뚜렷이 더 앉는가
fn louder(snd: &Sound, new: &[f64], beats: &[f64], a: f64, z: f64) -> bool {
    let e = widest(cut(&snd.fine, a, z, F));
    if e.is_empty() {
        return false;
    }
    let on = |x: &[f64]| mean(&x.iter().filter(|x| **x > a && **x < z).map(|x| e[(((x - a) * F) as usize).min(e.len() - 1)]).collect::<Vec<_>>()) / (mean(&e) + 1e-9);
    on(new) > (1.5 * on(beats)).max(2.0)
}

/// fine의 i~j번째 시각이 몇 번째 박인지
fn phases(beats: &[f64], i: usize, j: usize) -> Vec<f64> {
    let last = beats.len() - 1;
    let mut k = num::right(beats, i as f64 / F).max(1) - 1;
    (i..j).map(|n| {
        let t = n as f64 / F;
        while k < last && beats[k + 1] <= t {
            k += 1;
        }
        if t <= beats[0] { 0.0 } else if k == last { last as f64 } else { (t - beats[k]) / (beats[k + 1] - beats[k]) + k as f64 }
    }).collect()
}
/// e에 박 번호 q의 k배로 도는 각도를 곱해 더한 것
fn spun(e: &[f64], q: &[f64], k: f64) -> (f64, f64) {
    e.iter().zip(q).fold((0.0, 0.0), |(x, y), (e, q)| {
        if *e == 0.0 {
            return (x, y);
        }
        let (s, c) = (-TAU * k * q).sin_cos();
        (x + e * c, y + e * s)
    })
}
/// 격자에 타격이 맞는 정도를 2초마다 (4초 창)
fn fit(beats: &[f64], snd: &Sound, a: f64, z: f64) -> Vec<(f64, f64)> {
    arange(a.max(2.0), z.min(snd.dur - 2.0), 2.0).iter().map(|m| {
        let n = snd.fine.len();
        let (i, j) = ((((m - 2.0) * F) as usize).min(n), (((m + 2.0) * F) as usize).min(n));
        let (e, q) = (&snd.fine[i..j], phases(beats, i, j));
        let c = |k: f64| spun(e, &q, k).0;
        (c(4.0).max(0.0) + c(2.0).abs() + c(1.0).abs(), sum(e))
    }).collect()
}
fn near_fit(beats: &[f64], snd: &Sound, a: f64, z: f64) -> f64 {
    let v = fit(beats, snd, a, z);
    if v.is_empty() { 0.0 } else { v.iter().map(|v| v.0).sum::<f64>() / (v.iter().map(|v| v.1).sum::<f64>() + 1e-9) }
}

/// 마디를 16칸으로 접은 대역마다의 타격 세기
fn pattern(snd: &Sound, a: f64, z: f64, bpm: f64, t0: f64) -> Vec<[f64; 16]> {
    let step = 15.0 / bpm;
    let n: Vec<i64> = (((a - t0) / step).ceil() as i64..((z - t0) / step) as i64).collect();
    let st: Vec<f64> = n.iter().map(|n| t0 + *n as f64 * step).collect();
    snd.hits.iter().map(|(v, fps)| {
        let (mut all, mut many) = ([0.0; 16], [0.0; 16]);
        for (n, h) in n.iter().zip(b::folded(v, *fps, &st)) {
            all[n.rem_euclid(16) as usize] += h;
            many[n.rem_euclid(16) as usize] += 1.0;
        }
        let q: [f64; 16] = std::array::from_fn(|k| if many[k] > 0.0 { all[k] / many[k] } else { 0.0 });
        let m = mean(&q);
        let size = q.iter().map(|v| (v - m) * (v - m)).sum::<f64>().sqrt() + 1e-9;
        q.map(|v| (v - m) / size)
    }).collect()
}
/// 드럼 자리가 닮은 정도를 now를 한 칸씩 당겨 가며
fn alike(was: &[[f64; 16]], now: &[[f64; 16]]) -> [f64; 16] {
    std::array::from_fn(|k| ALIKE * was.iter().zip(now).map(|(w, n)| (0..16).map(|i| w[i] * n[(i + k) % 16]).sum::<f64>()).sum::<f64>() / was.len() as f64)
}

/// lo~hi초의 (시각들, 타격)
fn span<'a>(snd: &'a Sound, lo: f64, hi: f64) -> (Vec<f64>, &'a [f64]) {
    let n = snd.fine.len();
    let i = ((lo.max(0.0) * F) as usize).min(n);
    let j = ((hi.max(0.0) * F) as usize).clamp(i, n);
    ((i..j).map(|k| k as f64 / F).collect(), &snd.fine[i..j])
}
/// old 격자에 맞는 정도에서 new 격자에 맞는 정도를 뺀 것의 누적합. (BPM, 기준 시각)
fn rivals(t: &[f64], e: &[f64], old: (f64, f64), new: (f64, f64)) -> Vec<f64> {
    let on = |t: f64, g: (f64, f64)| {
        let a = 4.0 * PI * (t - g.1) * g.0 / 60.0;
        (2.0 * a).cos() + a.cos()
    };
    num::cumsum(&t.iter().zip(e).map(|(t, e)| if *e == 0.0 { 0.0 } else { e * (on(*t, old) - on(*t, new)) }).collect::<Vec<_>>())
}
/// old 격자에서 new 격자로 넘어가는 때
fn border(snd: &Sound, lo: f64, hi: f64, old: (f64, f64), new: (f64, f64)) -> f64 {
    let (t, e) = span(snd, lo, hi);
    t.get(argmax(rivals(&t, e, old, new))).copied().unwrap_or(hi)
}

/// 앞 구간의 마디가 끊기지 않고 이어지려면 새 구간의 첫 박이 16칸 가운데 어디여야 하는지의 점수. 바뀌는 때가 타격과 어긋난 만큼 깎는다
fn carry(snd: &Sound, lo: f64, hi: f64, bpm: f64, t0: f64, before: Part) -> [f64; 16] {
    let mut out = [-2.0f64; 16];
    let (t, e) = span(snd, (lo - 4.0).max(0.0), hi + 4.0);
    if t.len() > 1 {
        let d = rivals(&t, e, (before.2, before.3), (bpm, t0));
        let (from, to, top) = (t[0], t[t.len() - 1], num::max(&d));
        let (bar, step) = (240.0 / before.2, 15.0 / bpm);
        let usual = sum(e) / (to - from) * bar + 1e-9;
        for count in arange(((from - before.3) / bar * 4.0).ceil(), (to - before.3) / bar * 4.0, 1.0) {
            let at = before.3 + count * bar / 4.0; // 마디 첫 박에서 바뀔 때가 많지만, 마디 중간의 박에서 바뀌기도 한다
            let (loss, m, k) = ((top - interp(at, &t, &d)) / usual, (count as i64).rem_euclid(4), (at - t0) / step);
            let n = k.round_ties_even();
            let to = &mut out[(n as i64 - 4 * m).rem_euclid(16) as usize];
            *to = to.max(-loss - 2.0 * (k - n).abs() - if m > 0 { 0.3 } else { 0.0 });
        }
    }
    out.map(|v| (CARRY * v).max(-8.0))
}

/// 바뀌는 때를 끼고 어느 템포의 박도 한동안 들리지 않는가. 그동안은 어느 박에서 바뀌었는지 알 수 없다
fn hushed(snd: &Sound, at: f64, bpm: f64, t0: f64, before: Part) -> bool {
    let on = |bpm: f64, t0: f64, a: f64, z: f64| {
        let (a, w) = (a.max(0.0), -8.0 * PI * bpm / 60.0);
        let e = cut(&snd.fine, a, z.min(snd.dur), F);
        let (x, y) = turn(e, w * ((a * F) as usize as f64 / F - t0), w / F);
        x.hypot(y) / (sum(e) + 1e-9)
    };
    let was = on(before.2, before.3, before.0.max(at - 40.0), at) + 1e-9;
    let now = on(bpm, t0, at, at + 40.0) + 1e-9;
    let still = |m: f64| 2.0 < m && m < snd.dur - 2.0 && (on(before.2, before.3, m - 2.0, m + 2.0) / was).max(on(bpm, t0, m - 2.0, m + 2.0) / now) < HUSH;
    let Some(mid) = [0.0, -1.0, 1.0, -2.0, 2.0].iter().map(|d| at + d).find(|m| still(*m)) else { return false };
    let side = |s: f64| (1..=2 * REST).find(|k| !still(mid + s * *k as f64 / 2.0)).unwrap_or(2 * REST + 1) - 1;
    side(-1.0) + side(1.0) >= 2 * REST
}

/// t0부터 16칸이 각각 마디 첫 박일 점수. 드럼과 화음에, 베이스와 화음이 앞뒤 두 박 사이에서 바뀌는 자리를 더해 본다
fn first_beats(snd: &Sound, t0: f64, bpm: f64, z: f64) -> [f64; 16] {
    let mut out = b::bar_scores(snd, t0, 15.0 / bpm, z).unwrap_or([0.0; 16]);
    let (beat, hop) = (60.0 / bpm, 512.0 / b::SR as f64);
    for ch in [&snd.changes[0], &snd.changes[3]] {
        let sums: Vec<Vec<f64>> = ch.sums.iter().map(|m| {
            let mut s = vec![0.0];
            s.extend(num::cumsum(&m.windows(2).map(|w| (w[1] - w[0]).max(0.0).ln_1p()).collect::<Vec<_>>()));
            s
        }).collect();
        let last = sums[0].len() - 1;
        let at = |q: f64| ((q / hop).round_ties_even().max(0.0) as usize).min(last);
        for m in 0..4 {
            let n = ((z - t0) / beat - 0.25).max(0.0) as usize;
            if n < 16 {
                continue;
            }
            let mut d: Vec<f64> = (0..n).map(|i| {
                let q = t0 + m as f64 * beat / 4.0 + i as f64 * beat;
                let (a, b, c, e) = (at(q - 2.0 * beat), at(q - 0.05 * beat), at(q + 0.1 * beat), at(q + 2.0 * beat));
                let (mut pq, mut pp, mut qq) = (0.0, 0.0, 0.0);
                for s in &sums {
                    let (p, q) = ((s[b] - s[a]) / (b.max(a + 1) - a) as f64, (s[e] - s[c]) / (e.max(c + 1) - c) as f64);
                    pq += p * q;
                    pp += p * p;
                    qq += q * q;
                }
                1.0 - pq / (pp.sqrt() * qq.sqrt() + 1e-9)
            }).collect();
            let usual = mean(&d) + 1e-9;
            d.iter_mut().for_each(|v| *v = (*v / usual).min(6.0));
            let v: [f64; 4] = std::array::from_fn(|i| mean(&d.iter().skip(i).step_by(4).copied().collect::<Vec<_>>()));
            let (all, mid) = (mean(&d), mean(&v));
            let std = mean(&d.iter().map(|x| (x - all) * (x - all)).collect::<Vec<_>>()).sqrt();
            for i in 0..4 {
                out[m + 4 * i] += CHORD * ((v[i] - mid) / (std / (n as f64 / 4.0).sqrt() + 1e-9)).clamp(-3.0, 3.0);
            }
        }
    }
    out
}

/// 템포가 바뀐 구간의 마디 첫 박과, 같은 박에서 마디 첫 박만 다른 네 자리의 (점수, 시각). got: 앞의 구간들.
/// 드럼 자리가 앞과 닮고, 마디가 끊기지 않는 자리를 고른다. at: 서서히 바뀌는 동안 이어서 센 마디 첫 박의 시각
fn seat(snd: &Sound, a: f64, z: f64, bpm: f64, got: &[Part], at: Option<f64>) -> (f64, Vec<(f64, f64)>) {
    let (t0, step) = (place(snd, a, z, bpm, false), 15.0 / bpm);
    let mut score = first_beats(snd, t0, bpm, z);
    let mut like = got[0]; // 앞의 구간들과 드럼 자리가 닮은 쪽을 높게 본다
    for g in got {
        if g.1 - g.0 > like.1 - like.0 {
            like = *g;
        }
    }
    let same = alike(&pattern(snd, like.0.max(like.1 - 40.0), like.1, like.2, like.3), &pattern(snd, a, z.min(a + 40.0), bpm, t0));
    let last = got[got.len() - 1];
    let on: [f64; 16] = match at {
        None => carry(snd, last.1, a, bpm, t0, last),
        Some(at) => std::array::from_fn(|i| -CARRY * (((t0 - at) / step + i as f64 + 8.0).rem_euclid(16.0) - 8.0).abs() / 4.0),
    };
    for i in 0..16 {
        score[i] += same[i] + on[i];
    }
    let k = argmax(score);
    (t0 + k as f64 * step, (0..4).map(|m| (score[(k + 4 * m) % 16], t0 + (k + 4 * m) as f64 * step)).collect())
}

/// 구간들의 마디 첫 박을 한꺼번에 정한다. 드럼과 화음으로 본 첫 박의 점수, 이웃 구간끼리 드럼 자리가 닮은 정도,
/// 바뀌는 때에 마디가 끊기지 않고 이어지는 정도를 모두 더해 가장 큰 짝을 고른다. 지금 자리보다 뚜렷하게 나을 때만 옮긴다.
/// spans: 이웃한 구간마다 바뀌는 때가 있을 (처음, 끝)
fn settle(snd: &Sound, parts: &[Part], spans: &[(f64, f64)]) -> Option<Vec<Part>> {
    let alone: Vec<[f64; 16]> = parts.iter().enumerate().map(|(i, (a, z, bpm, t0))| {
        if i > 0 {
            return first_beats(snd, *t0, *bpm, *z);
        }
        let (slot, s) = b::seats(snd, *a, *z, *bpm, true); // 곡의 시작에 맞는 자리까지 본다
        let r = ((t0 - slot[0]) * bpm / 15.0).round_ties_even() as i64;
        std::array::from_fn(|k| s[(k as i64 + r).rem_euclid(16) as usize])
    }).collect();
    let links: Vec<Vec<[f64; 16]>> = parts.windows(2).zip(spans).map(|(w, (lo, hi))| {
        let ((a, z, b, t), (a1, z1, bpm, t0)) = (w[0], w[1]);
        let at = border(snd, *lo, *hi, (b, t), (bpm, t0));
        let hush = hushed(snd, at, bpm, t0, (a, z, b, t));
        let like = alike(&pattern(snd, a.max(z - 40.0), z, b, t), &pattern(snd, a1, z1.min(a1 + 40.0), bpm, t0));
        (0..16).map(|j| {
            let mut on = carry(snd, at, at, bpm, t0, (a, z, b, t + j as f64 * 15.0 / b));
            if hush { // 박의 자리만 따르고, 그 가운데 어느 박이 마디 첫 박인지는 조금만 따른다
                let top: [f64; 4] = std::array::from_fn(|k| (0..4).map(|m| on[k + 4 * m]).fold(f64::NEG_INFINITY, f64::max));
                on = std::array::from_fn(|i| on[i].max(top[i % 4] - VAGUE));
            }
            std::array::from_fn(|i| like[(i + 16 - j) % 16] + on[i])
        }).collect()
    }).collect();
    let (mut d, mut back) = (alone[0], vec![]);
    for (s, c) in alone[1..].iter().zip(&links) {
        let from: [usize; 16] = std::array::from_fn(|i| argmax((0..16).map(|j| d[j] + c[j][i])));
        d = std::array::from_fn(|i| d[from[i]] + c[from[i]][i] + s[i]);
        back.push(from);
    }
    let now = alone.iter().map(|s| s[0]).sum::<f64>() + links.iter().map(|c| c[0][0]).sum::<f64>();
    if num::max(&d) < now + SURE {
        return None;
    }
    let mut k = vec![argmax(d)];
    for b in back.iter().rev() {
        k.push(b[k[k.len() - 1]]);
    }
    Some(parts.iter().zip(k.iter().rev()).map(|((a, z, b, t), j)| (*a, *z, *b, t + (((j + 8) % 16) as f64 - 8.0) * 15.0 / b)).collect())
}

/// 구간들을 실제로 바뀌는 자리에서 이은 박
fn relay(snd: &Sound, parts: &[Part], spans: &[(f64, f64)]) -> Vec<f64> {
    let mut out = lay_beats(&parts[..1]);
    for (w, (lo, hi)) in parts.windows(2).zip(spans) {
        let ((_, _, b, t), (_, z, bpm, t0)) = (w[0], w[1]);
        let at = border(snd, *lo, *hi, (b, t), (bpm, t0));
        let end = out[out.len() - 1];
        out.retain(|x| *x <= at + 1.0);
        out.extend(arange(end + 60.0 / b, at + 1.0, 60.0 / b));
        out = sew(&out, b, at, z, bpm, t0);
    }
    out
}

/// 첫 구간의 템포를 다시 쟀을 때, 처음 찾은 격자 old의 마디 첫 박에 가장 가까운 16분음표 자리. 템포만 다듬고 박 자리는 뒤집지 않는다
fn keep(t0: f64, bpm: f64, hi: f64, old: Option<Part>) -> f64 {
    let Some(old) = old else { return t0 };
    let (step, bar) = (15.0 / bpm, 240.0 / old.2);
    let mid = old.3 + ((hi.min(old.1) / 2.0 - old.3) / bar).round_ties_even() * bar; // 구간 가운데쯤의 마디 첫 박
    let at = mid - ((mid - t0) / (240.0 / bpm)).round_ties_even() * 240.0 / bpm;
    t0 + ((at - t0) / step).round_ties_even() * step
}
/// a~z초의 타격이 이 격자의 16분음표 자리에 앉는가. 앞뒤가 밀린 구간에 옛 기준 시각을 그대로 쓰지 않게 한다
fn sits(snd: &Sound, a: f64, z: f64, bpm: f64, t0: f64) -> bool {
    let w = -8.0 * PI * bpm / 60.0;
    let (x, y) = turn(cut(&snd.fine, a, z, F), w * ((a * F) as usize as f64 / F - t0), w / F);
    x > 0.8 * x.hypot(y)
}

/// a초에 start박이던 것을 rate(시각마다의 BPM)로 이어 z초까지 센다. before(그 앞의 박 시각들)에서의 타격 버릇과 견주어 어긋남을 없앤 (시각, 박 번호)
fn glide(snd: &Sound, a: f64, z: f64, rate: impl Fn(f64) -> f64, start: f64, before: &[f64]) -> (Vec<f64>, Vec<f64>) {
    let (t, e) = span(snd, a, z);
    if t.is_empty() {
        return (vec![a], vec![start]);
    }
    let (n, w, mut at) = (t.len(), (4.0 * F) as usize, 0.0);
    let mut ph: Vec<f64> = t.iter().map(|t| {
        let v = start + at / F;
        at += rate(*t) / 60.0;
        v
    }).collect();
    let j = ((a * F) as usize).min(snd.fine.len());
    let i = (((a - 24.0).max(before[0]).max(0.0) * F) as usize).min(j);
    let (was, old) = (phases(before, i, j), &snd.fine[i..j]);
    let (mids, h, half) = ((0..n).step_by((F / 2.0) as usize).collect::<Vec<_>>(), hanning(w), (w / 2) as i64);
    let off: Vec<f64> = (-75..76).map(|v| v as f64 * 0.02).collect(); // 어긋난 박
    let mut good = vec![vec![0.0; off.len()]; mids.len()];
    for k in b::COUNTS {
        let habit = spun(old, &was, k);
        let all = sum(old) + 1e-9;
        let habit = (habit.0 / all, habit.1 / all);
        let u: Vec<(f64, f64)> = e.iter().zip(&ph).map(|(e, p)| {
            let (s, c) = (-TAU * k * p).sin_cos();
            (e * c, e * s)
        }).collect();
        for (m, good) in mids.iter().zip(&mut good) {
            let (mut x, mut y, mut total) = (0.0, 0.0, 1e-6);
            for (q, h) in h.iter().enumerate() {
                let p = *m as i64 + q as i64 - half;
                if p >= 0 && (p as usize) < n {
                    x += u[p as usize].0 * h;
                    y += u[p as usize].1 * h;
                    total += e[p as usize] * h;
                }
            }
            // c * 켤레(habit)를 어긋난 만큼 돌린 것의 실수부
            let (re, im) = ((x * habit.0 + y * habit.1) / total, (y * habit.0 - x * habit.1) / total);
            for (g, o) in good.iter_mut().zip(&off) {
                let (s, c) = (-TAU * k * o).sin_cos();
                *g += re * c - im * s;
            }
        }
    }
    let mut d: Vec<f64> = off.iter().map(|o| if *o == 0.0 { 0.0 } else { -1e9 }).collect();
    let mut back = vec![];
    for g in &good {
        let best: Vec<(i64, f64)> = (0..off.len() as i64).map(|x| {
            let v = |s: i64| (if (0..off.len() as i64).contains(&(x - s)) { d[(x - s) as usize] } else { -1e9 }) - 0.012 * (s * s) as f64;
            let s = argmax((-3..4).map(v)) as i64 - 3;
            (s, v(s))
        }).collect();
        d = best.iter().zip(g).map(|(b, g)| b.1 + g).collect();
        back.push(best);
    }
    let mut q = vec![argmax(d.iter().copied()) as i64];
    for b in back[1..].iter().rev() {
        let now = q[q.len() - 1];
        q.push((now - b[now as usize].0).clamp(0, off.len() as i64 - 1));
    }
    let w = hanning(9);
    let all = sum(&w);
    let path = num::smooth(&q.iter().rev().map(|i| off[*i as usize]).collect::<Vec<_>>(), &w[1..8].iter().map(|v| v / all).collect::<Vec<_>>());
    let spots: Vec<f64> = mids.iter().map(|m| *m as f64).collect();
    let mut top = f64::NEG_INFINITY;
    for (i, p) in ph.iter_mut().enumerate() {
        top = top.max(*p + interp(i as f64, &spots, &path) - path[0]);
        *p = top;
    }
    (t, ph)
}

/// 박 out을 a초부터 템포 곡선 p를 따라 z초까지 이어 센다. (박 시각들, 시각, 박 번호)
fn slide(snd: &Sound, out: &[f64], p: &[f64], a: f64, z: f64, bpm: f64) -> (Vec<f64>, Vec<f64>, Vec<f64>) {
    let k = left(out, a).max(1) - 1;
    let beat = if k + 1 < out.len() { out[k + 1] - out[k] } else { 60.0 / bpm };
    let smooth = num::smooth(&p.iter().map(|q| count_like(*q, bpm)).collect::<Vec<_>>(), &[0.2; 5]);
    let (t, ph) = glide(snd, a, z, |x| num::at(&smooth, x), k as f64 + (a - out[k]) / beat, &out[..(k + 2).min(out.len())]);
    let mut all = out[..=k].to_vec();
    all.extend((k + 1..(ph[ph.len() - 1] as usize + 1).max(k + 1)).map(|n| interp(n as f64, &ph, &t)));
    (all, t, ph)
}

struct Built {
    beats: Vec<f64>,
    glides: bool, // 서서히 바뀌는 곳이 있다
    parts: Vec<Part>,
    known: Vec<usize>, // 이미 맞게 찾았던 구간들
    swung: Vec<usize>, // 스윙이라 박의 타격에 바로 맞춘 구간들
}
/// flats()의 구간들 사이를, 한 번에 바뀌는 것과 서서히 바뀌는 것 가운데 타격에 더 맞는 쪽으로 이어 박을 놓는다.
/// p: 1초마다의 템포, tail: 끝에서 점점 느려지거나 빨라진다
fn build(snd: &Sound, p: &[f64], segs: &[Seg], tail: bool, old: &[Part]) -> Built {
    let (mut got, mut near, mut glides, mut known, mut swung) = (Vec::<Part>::new(), None, false, vec![], vec![]);
    let mut ranks: Vec<Vec<(f64, f64)>> = vec![];
    for (i, (a, z, b)) in segs.iter().enumerate() {
        let lo = if i > 0 { *a as f64 } else { 0.0 };
        let hi = if i == segs.len() - 1 && z + 4 >= p.len() { snd.dur } else { *z as f64 };
        let was = old.iter().copied().find(|q| q.1.min(hi) - q.0.max(lo) > 0.5 * (hi - lo) && (count_like(*b, q.2) / q.2 - 1.0).abs() < 0.004);
        let same = got.iter().copied().find(|g| (count_like(*b, g.2) / g.2 - 1.0).abs() < 0.004);
        let (mut other, mut rank) = (None, vec![]);
        let bpm = match was {
            Some(r) if r.0 > lo - 8.0 && r.1 < hi + 8.0 => r.2, // 이미 맞게 찾은 구간은 그 값을 그대로 쓴다
            _ => { // 다른 템포까지 섞어서 잰 값일 수 있어 이 구간만으로 다시 잰다
                let bpm = was.map_or_else(|| count_like(*b, near.unwrap_or(old[0].2)), |r| r.2);
                if let (Some(near), None, None) = (near, was, same) {
                    other = recount(snd, lo, hi, bpm, near);
                }
                let bpm = exact(snd, lo, hi, other.unwrap_or(bpm));
                same.map(|s| s.2).filter(|s| (bpm / s - 1.0).abs() < 0.002).unwrap_or(bpm) // 처음 템포로 돌아왔다
            }
        };
        let mut t0 = match was {
            Some(r) if (i == 0 || (r.0 - lo).abs() < 8.0) && sits(snd, lo, hi, bpm, r.3) => {
                known.push(i);
                r.3
            }
            _ if i > 0 => {
                let (t, r) = seat(snd, lo, hi, bpm, &got, None);
                rank = r;
                t
            }
            _ => keep(place(snd, lo, hi, bpm, true), bpm, hi, was),
        };
        if other.is_some() { // 스윙이면 16분음표로 맞춘 자리가 밀리므로 박의 타격에 바로 맞춘다
            swung.push(i);
            let (at, beat) = (strike(snd, lo, hi, bpm).1, 60.0 / bpm);
            let on_beat = |q: f64| at + ((q - at) / beat).round_ties_even() * beat;
            t0 = on_beat(t0);
            rank.iter_mut().for_each(|r| r.1 = on_beat(r.1));
        }
        got.push((lo, hi, bpm, t0));
        ranks.push(rank);
        near = Some(bpm);
    }
    let mut out = lay_beats(&[(0.0, got[0].1, got[0].2, got[0].3)]);
    for i in 0..got.len() - 1 {
        let ((_, _, bpm, t0), (_, nz, nb, mut nt)) = (got[i], got[i + 1]);
        let (j0, j1) = (segs[i].1 as f64, segs[i + 1].0 as f64);
        let at = border(snd, j0 - 3.0, j1 + 3.0, (bpm, t0), (nb, nt));
        let mut long = out.clone();
        long.extend(arange(out[out.len() - 1] + 60.0 / bpm, at + 1.0, 60.0 / bpm));
        if ranks[i + 1].is_empty() {
            ranks[i + 1].push((0.0, nt));
        }
        let mut tries: Vec<_> = ranks[i + 1].iter().map(|(s, q)| {
            let new = sew(&long, bpm, at, nz, nb, *q);
            (s + 20.0 * near_fit(&new, snd, at - 5.0, at + 5.0), *q, new)
        }).collect();
        let best = argmax(tries.iter().map(|w| w.0)); // 이음매에서 박이 가장 덜 눌리는 마디 첫 박
        let (_, on, step) = tries.swap_remove(best);
        nt = on;
        let mut pick = None;
        if j1 - j0 >= 4.0 {
            let (soft, t, ph) = slide(snd, &out, p, (j0 - 2.0).max(0.0), (j1 + 2.0).min(snd.dur), bpm);
            if let Some(bar) = arange((ph[0] / 4.0).ceil() * 4.0, ph[ph.len() - 1], 4.0).last() { // 이어서 센 마디에 다음 구간의 격자를 맞춘다
                let (at, beat, end) = (interp(*bar, &ph, &t), 60.0 / nb, nz.min(j1 + 8.0));
                let mut fits = near_fit(&step, snd, j0 - 2.0, end) + 0.06;
                let tries = if known.contains(&(i + 1)) { // 이미 맞게 찾은 구간의 자리를 먼저 보고, 이어서 센 마디와 반 박씩 어긋나면 그쪽도 본다
                    vec![nt, nt + ((at - nt) / (beat / 2.0)).round_ties_even() * beat / 2.0]
                } else {
                    vec![seat(snd, j1, nz, nb, &got[..=i], Some(at)).0]
                };
                for on in tries {
                    let on = on + ((at - on) / (4.0 * beat)).round_ties_even() * 4.0 * beat;
                    let mut s = soft[..(*bar as usize).min(soft.len())].to_vec();
                    s.extend(arange(on, nz + 1e-6, beat));
                    let v = near_fit(&s, snd, j0 - 2.0, end);
                    if apart(&s) && v > fits {
                        fits = v + 0.02;
                        pick = Some((s, on));
                    }
                }
            }
        }
        out = match pick {
            Some((s, on)) => {
                (nt, glides) = (on, true);
                s
            }
            None => step,
        };
        (got[i + 1].2, got[i + 1].3) = (nb, nt);
    }
    if tail {
        out = slide(snd, &out, p, (segs[segs.len() - 1].1 as f64 - 2.0).max(0.0), snd.dur, got[got.len() - 1].2).0;
        glides = true;
    }
    lengthen(&mut out, snd.dur);
    Built { beats: out, glides, parts: got, known, swung }
}
/// 곡 끝까지 마지막 간격으로 늘린다
fn lengthen(out: &mut Vec<f64>, dur: f64) {
    let n = out.len();
    if n > 1 && out[n - 1] < dur {
        let last = out[n - 1] - out[n - 2];
        out.extend(arange(out[n - 1] + last, dur + 1e-6, last));
    }
}
/// 박들이 모두 0.1초 넘게 떨어져 있는가
fn apart(b: &[f64]) -> bool {
    b.windows(2).all(|w| w[1] - w[0] > 0.1)
}

/// 박을 센 순서가 맞아떨어지면 바뀌는 그 자리에서 바로 새 템포로 넘어가고, 아니면 이음매의 마디를 늘이거나 줄여 잇는다
fn sew(beats: &[f64], last: f64, at: f64, z: f64, bpm: f64, t0: f64) -> Vec<f64> {
    let (beat, pos) = (60.0 / bpm, left(beats, at));
    let mut best: Option<(f64, usize, f64)> = None;
    for j in pos.saturating_sub(3).max(4)..(pos + 2).min(beats.len()) {
        let (want, m) = (beats[j - 1] + (60.0 / last + beat) / 2.0, (j % 4) as f64);
        let first = t0 + (m + 4.0 * ((want - t0 - m * beat) / (4.0 * beat)).round_ties_even()) * beat; // j번째 박이 될 새 격자의 자리
        let gap = (first - want).abs() / beat;
        let v = gap + 0.05 * (first - at).abs() / beat;
        if gap < 0.2 && best.is_none_or(|b| v < b.0) {
            best = Some((v, j, first));
        }
    }
    let Some((_, j, first)) = best else { return join(beats, last, at, z, bpm, t0) };
    let mut out = beats[..j].to_vec();
    out.extend(arange(first, z + 1e-6, beat));
    out
}

/// better()의 값 v로 보아 변속이 뚜렷한가. 옆 템포와 딱 3:2나 4:3이면 리듬만 바뀐 것일 때가 많아 훨씬 뚜렷해야 한다.
/// 5:4는 옛 박에도 타격이 여전히 잘 맞을 때만 그렇게 본다
fn clear(v: Score, bpm: f64, near: &[f64]) -> bool {
    let ratios = [1.5, 2.0 / 3.0, 0.75, 4.0 / 3.0, 1.25, 0.8];
    let ratios = if v.0 > 0.35 { &ratios[..] } else { &ratios[..4] };
    let same = near.iter().any(|b| ratios.iter().any(|r| [0.5, 1.0, 2.0].iter().any(|k| (bpm * k / (b * r) - 1.0).abs() < 0.008)));
    v.1 >= (v.0 + if same { 0.4 } else { GAIN }).max(LEAST) || !same && v.1 > 0.33 && v.1 > v.0 + 0.18
}

/// 두 박과, 그 박이 타격에 맞는 정도(fit)
struct Pair<'a> {
    old: (&'a [f64], &'a [(f64, f64)]),
    new: (&'a [f64], Vec<(f64, f64)>),
}
impl Pair<'_> {
    /// a~z초에서 새 박이 옛 박보다 타격에 더 맞는 정도. 두 박이 같은 곳은 빼고 본다
    fn better(&self, a: f64, z: f64, least: usize) -> Option<Score> {
        let gaps = |b: &[f64]| b.windows(2).map(|w| 60.0 / (w[1] - w[0])).collect::<Vec<_>>();
        let (x, y) = (gaps(self.old.0), gaps(self.new.0));
        let (mut n, mut was, mut now) = (0, (0.0, 1e-9), (0.0, 1e-9));
        for (i, (p, q)) in self.old.1.iter().zip(&self.new.1).enumerate() {
            let t = 2.0 + 2.0 * i as f64;
            if t >= a && t <= z && (interp(t, &self.new.0[1..], &y) / interp(t, &self.old.0[1..], &x) - 1.0).abs() > 0.004 {
                n += 1;
                was = (was.0 + p.0, was.1 + p.1);
                now = (now.0 + q.0, now.1 + q.1);
            }
        }
        (n >= least).then(|| (was.0 / was.1, now.0 / now.1))
    }
}

struct Turned {
    beats: Vec<f64>,
    glides: bool,
    parts: Vec<Part>,
    spans: Vec<(f64, f64)>,
}
/// 템포 곡선 path에서 old에 없는 변속을 찾는다
fn search(snd: &Sound, old: &[Part], beats: &[f64], path: &[usize], g: &[f64]) -> Option<Turned> {
    let p: Vec<f64> = path.iter().map(|q| g[*q]).collect();
    let (mut segs, mut x, mut open_end) = (flats(path, g), None, true);
    while !segs.is_empty() && segs.len() <= 14 {
        let end = segs[segs.len() - 1];
        let tail = open_end && end.1 + 7 < path.len() && path[path.len() - 1].abs_diff(path[end.1]) as f64 * 0.003 > 0.03;
        if segs.len() == 1 && !tail {
            return None;
        }
        let x = x.get_or_insert_with(|| fit(beats, snd, 0.0, 1e9));
        let made = build(snd, &p, &segs, tail, old);
        if !apart(&made.beats) {
            return None;
        }
        let pair = Pair { old: (beats, x), new: (&made.beats, fit(&made.beats, snd, 0.0, 1e9)) };
        let mut weak: Option<(f64, usize)> = None; // 새로 찾은 구간마다 따로 확인하고, 뚜렷하지 않은 것부터 하나씩 뺀다
        for (i, q) in made.parts.iter().enumerate() {
            // 새로 찾은 것이 아니거나, 16분음표에 앉지 않는 스윙(아래의 점수로는 가릴 수 없다)
            if made.known.contains(&i) || made.swung.contains(&i) && louder(snd, &made.beats, beats, q.0, q.1) {
                continue;
            }
            let Some(v) = pair.better(q.0, q.1, (((q.1 - q.0) / 6.0) as usize).clamp(1, 3)) else { continue };
            let side: Vec<Part> = [i.checked_sub(1), Some(i + 1)].iter().flatten().filter_map(|k| made.parts.get(*k).copied()).collect();
            // 옆 템포로 셌을 때와 벌어지는 박 수
            let gap = side.iter().map(|s| (if s.0 < q.0 { q.1 - s.1 } else { s.0 - q.0 }) * (q.2 - count_like(s.2, q.2)).abs() / 60.0).fold(f64::INFINITY, f64::min);
            // 한 박도 벌어지지 않는 짧은 변속은 잠깐 흔들린 것과 가리기 어려워 더 뚜렷해야 한다
            if (gap < 1.0 && v.1 < v.0 + 0.25 || !clear(v, q.2, &side.iter().map(|s| s.2).collect::<Vec<_>>())) && weak.is_none_or(|w| v.1 - v.0 < w.0) {
                weak = Some((v.1 - v.0, i));
            }
        }
        if let (Some((_, i)), true) = (weak, segs.len() > 1) {
            if i == segs.len() - 1 && [1.5, 0.75, 1.25, 0.8].iter().any(|q| [0.5, 1.0, 2.0].iter().any(|k| (segs[i].2 / segs[i - 1].2 / (q * k) - 1.0).abs() < 0.012)) {
                open_end = false; // 리듬만 바뀐 끝을 서서히 바뀌는 끝으로 다시 잡지 않는다
            }
            segs.remove(i);
            segs = merge(&segs);
            continue;
        }
        let v = pair.better(0.0, snd.dur, 2)?;
        if !clear(v, 1.0, &[]) && made.swung.is_empty() {
            return None;
        }
        drop(pair);
        return Some(Turned { beats: made.beats, glides: made.glides, parts: made.parts, spans: segs.windows(2).map(|w| (w[0].1 as f64 - 3.0, w[1].0 as f64 + 3.0)).collect() });
    }
    None
}

/// old: beats::find_parts의 구간들, beats: 그것으로 놓은 박. 더 잘 맞는 박을 찾으면 그 시각들
pub fn follow(snd: &Sound, old: &[Part], beats: &[f64]) -> Option<Vec<f64>> {
    let g = tempos();
    let path = curve(snd, &g)?;
    let found = search(snd, old, beats, &path, &g);
    let (parts, spans) = match &found {
        Some(f) if f.glides => return found.map(|f| f.beats), // 서서히 바뀌는 곳은 박을 이어서 세었다
        Some(f) => (f.parts.clone(), f.spans.clone()),
        None => {
            let (segs, mut spans) = (flats(&path, &g), vec![]);
            for q in &old[1..] { // 템포 곡선에서 같은 때에 바뀌는 곳을 찾아 자리를 좁힌다. 서서히 바뀌면 이렇게 이을 수 없다
                let far = |w: &&[Seg]| ((w[0].1 + w[1].0) as f64 / 2.0 - q.0).abs();
                match segs.windows(2).min_by(|a, b| far(a).total_cmp(&far(b))) {
                    Some(w) if far(&w) <= 8.0 => {
                        if w[1].0 - w[0].1 >= 7 {
                            return None;
                        }
                        spans.push((w[0].1 as f64 - 3.0, w[1].0 as f64 + 3.0));
                    }
                    _ => spans.push((q.0 - 8.0, q.0 + 8.0)),
                }
            }
            (old.to_vec(), spans)
        }
    };
    if parts.len() > 1 {
        if let Some(moved) = settle(snd, &parts, &spans) {
            let mut out = relay(snd, &moved, &spans);
            if apart(&out) {
                lengthen(&mut out, snd.dur);
                return Some(out);
            }
        }
    }
    found.map(|f| f.beats)
}
