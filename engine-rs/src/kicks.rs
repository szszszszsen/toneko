//! 킥(베이스 드럼)이 울리는 시각과 세기를 찾는다. 화면의 박자 효과가 쓴다.
//!
//! 짧은 구간의 대역별 크기 변화를 작은 신경망 몇 개(kicks.net)에 넣어, 프레임마다 킥이 시작되는 순간인지 점수를 매긴다.
//! 신경망은 드럼 샘플을 베이스, 기타, 화음, 보컬 소리나 킥이 없는 음악 위에 무작위로 섞은 소리로 맞췄다.
use crate::analyze::{check, decoded, Quit, SR};
use crate::num::{self, dot32, hanning};
use crate::util::{both, share};
use crate::worker::Asked;
use realfft::RealFftPlanner;

const HOP: usize = 256;
const WIN: usize = 1024;
const N: usize = 2048;
const EDGES: [f64; 15] = [25., 62., 95., 130., 175., 230., 310., 420., 600., 900., 1400., 2200., 3500., 6000., 12000.];
const FINE: [f64; 7] = [30., 45., 60., 78., 98., 125., 160.];
const SIDE: [f64; 6] = [25., 130., 310., 900., 3500., 12000.];
const BANDS: usize = 14 + 6 + 5;
const SPANS: [(i32, i32); 12] = [(-10, -6), (-6, -3), (-3, -1), (-1, 0), (0, 1), (1, 2), (2, 3), (3, 5), (5, 8), (8, 12), (12, 18), (18, 26)]; // 앞뒤로 보는 프레임들
const SURE: f64 = 0.45;
const SIZES: [usize; 4] = [300, 64, 24, 1];

/// 프레임마다 대역들의 에너지. win: 창의 길이
fn powers(x: &[f32], win: usize, edges: &[f64], asked: &Asked) -> Result<Vec<Vec<f32>>, Quit> {
    let n = if win <= WIN { N } else { 2 * N };
    let w: Vec<f32> = hanning(win).iter().map(|v| *v as f32).collect();
    let cut: Vec<usize> = edges.iter().map(|e| (0..n / 2 + 1).position(|k| (k * SR) as f64 / n as f64 >= *e).unwrap()).collect();
    let (from, to) = (cut[0], cut[cut.len() - 1]);
    let few: Vec<[Vec<f32>; 2]> = if to < 32 { // 필요한 주파수가 몇 개뿐이면 FFT보다 직접 곱하는 쪽이 빠르다
        (from..to).map(|k| {
            let turn = |t: usize| std::f64::consts::TAU / n as f64 * (t * k) as f64;
            [(0..win).map(|t| turn(t).cos() as f32 * w[t]).collect(), (0..win).map(|t| turn(t).sin() as f32 * w[t]).collect()]
        }).collect()
    } else { vec![] };
    let go = RealFftPlanner::<f32>::new().plan_fft_forward(n);
    let (mut a, mut s, mut work) = (go.make_input_vec(), go.make_output_vec(), go.make_scratch_vec());
    let (mut fr, mut p, mut out) = (vec![0.0f32; win], vec![0.0f32; to], Vec::with_capacity(x.len() / HOP + 1));
    for i in 0..x.len() / HOP + 1 {
        if i % 512 == 0 {
            check(asked)?;
        }
        let at = (i * HOP) as i64 - (win / 2) as i64;
        let (b, e) = (at.max(0) as usize, ((at + win as i64).max(0) as usize).min(x.len()));
        fr.fill(0.0);
        if e > b {
            fr[(b as i64 - at) as usize..][..e - b].copy_from_slice(&x[b..e]);
        }
        if few.is_empty() {
            a.fill(0.0);
            for ((a, x), w) in a.iter_mut().zip(&fr).zip(&w) {
                *a = x * w;
            }
            let _ = go.process_with_scratch(&mut a, &mut s, &mut work);
            for (p, c) in p.iter_mut().zip(&s) {
                *p = c.re * c.re + c.im * c.im;
            }
        } else {
            for (p, [c, s]) in p[from..].iter_mut().zip(&few) {
                *p = dot32(&fr, c).powi(2) + dot32(&fr, s).powi(2);
            }
        }
        out.push(cut.windows(2).map(|c| p[c[0]..c[1]].iter().sum::<f32>() * (WIN as f32 / win as f32)).collect());
    }
    Ok(out)
}

/// 좌우 신호 -> (look()이 쓰는 누적합 [프레임][대역], 저음의 크기). 대역의 크기(log2)는 가운데(좌우 평균), 가운데의 저음을 촘촘히, 양옆(좌우 차이) 순서.
/// 주변 몇 초의 전체 크기를 기준으로 해서 곡의 음량과 상관없다
fn levels(y: &[Vec<f32>], asked: &Asked) -> Result<(Vec<[f64; BANDS]>, Vec<f64>), Quit> {
    let mix = |k: f32| -> Vec<f32> { y[0].iter().zip(&y[1]).map(|(a, b)| (a + k * b) / 2.0).collect() };
    let mid = mix(1.0);
    let ((fine, side), p) = both(|| both(|| powers(&mid, 3072, &FINE, asked), || powers(&mix(-1.0), WIN, &SIDE, asked)), || powers(&mid, WIN, &EDGES, asked));
    let (p, fine, side) = (p?, fine?, side?);
    let n = p.len();
    let total: Vec<f32> = p.iter().map(|v| v.iter().sum()).collect();
    let k = (n / 43).max(1); // 0.25초마다의 최댓값
    let (mut blocks, mut at) = (vec![], 0);
    for i in 0..k {
        let to = at + n / k + (i < n % k) as usize;
        blocks.push(total[at..to].iter().fold(0.0f32, |a, b| a.max(*b)) as f64);
        at = to;
    }
    let near = num::smooth(&blocks, &[1.0 / 25.0; 25]);
    let place: Vec<f64> = (0..k).map(|i| (i as f64 + 0.5) * n as f64 / k as f64).collect();
    let floor = num::max(&blocks) * 1e-3;
    let refs: Vec<f64> = (0..n).map(|i| num::interp(i as f64, &place, &near).max(floor) + 1e-9).collect();
    let row = |i: usize| -> [f64; BANDS] {
        let mut o = [0.0; BANDS];
        for (o, v) in o.iter_mut().zip(p[i].iter().chain(&fine[i]).chain(&side[i])) {
            *o = ((*v as f64 / refs[i] + 2f64.powi(-14)) as f32).log2() as f64;
        }
        o
    };
    let (mut c, mut s) = (vec![[0.0; BANDS]], [0.0; BANDS]);
    for i in -10..n as i64 + 26 { // 앞뒤로 끝값을 덧댄다
        for (s, v) in s.iter_mut().zip(row(i.clamp(0, n as i64 - 1) as usize)) {
            *s += v;
        }
        c.push(s);
    }
    Ok((c, (0..n).map(|i| (p[i][..4].iter().sum::<f32>() as f64 / refs[i]).sqrt()).collect()))
}

/// 프레임 at에서 신경망에 넣을 값
fn look(c: &[[f64; BANDS]], at: usize, to: &mut [f32]) {
    for ((a, b), to) in SPANS.iter().zip(to.chunks_exact_mut(BANDS)) {
        let (p, q) = (&c[(at as i32 + 10 + a) as usize], &c[(at as i32 + 10 + b) as usize]);
        for k in 0..BANDS {
            to[k] = ((q[k] - p[k]) / (b - a) as f64) as f32;
        }
    }
}

struct Net {
    mean: Vec<f32>,
    std: Vec<f32>,
    layers: Vec<(usize, Vec<f32>, Vec<f32>)>, // 나가는 값의 수, 가중치, 더하는 값
}
fn half_float(b: [u8; 2]) -> f32 {
    let v = u16::from_le_bytes(b) as u32;
    let (sign, e, m) = (if v >> 15 == 1 { -1.0 } else { 1.0 }, (v >> 10 & 31) as i32, (v & 1023) as f32);
    sign * if e == 0 { m * 2f32.powi(-24) } else { (1024.0 + m) * 2f32.powi(e - 25) }
}
fn nets() -> Vec<Net> {
    let all: Vec<f32> = include_bytes!("kicks.net").chunks_exact(2).map(|b| half_float([b[0], b[1]])).collect();
    let mut at = 0;
    let mut take = |n: usize| {
        at += n;
        all[at - n..at].to_vec()
    };
    (0..3).map(|_| Net { mean: take(SIZES[0]), std: take(SIZES[0]), layers: SIZES.windows(2).map(|s| (s[1], take(s[0] * s[1]), take(s[1]))).collect() }).collect()
}

crate::fast! {
fn add(y: &mut [f32], w: &[f32], x: &[f32]) {
    let b = y.len();
    for (x, w) in x.iter().zip(w.chunks_exact(b)) {
        if *x != 0.0 {
            for (y, w) in y.iter_mut().zip(w) {
                *y += x * w;
            }
        }
    }
}
}
/// 프레임마다 킥이 시작될 가능성(0~1). 신경망들의 판단을 평균한다
fn score(c: &[[f64; BANDS]], nets: &[Net], asked: &Asked) -> Result<Vec<f64>, Quit> {
    Ok(share(3, c.len() - 37, |part| score_part(c, part, nets, asked)).into_iter().collect::<Result<Vec<_>, _>>()?.concat())
}
fn score_part(c: &[[f64; BANDS]], part: std::ops::Range<usize>, nets: &[Net], asked: &Asked) -> Result<Vec<f64>, Quit> {
    let (mut seen, mut out) = (vec![0.0; SIZES[0]], Vec::with_capacity(part.len()));
    for i in part {
        if i % 1024 == 0 {
            check(asked)?;
        }
        look(c, i, &mut seen);
        let mut all = 0.0f32;
        for n in nets {
            let mut x: Vec<f32> = seen.iter().zip(&n.mean).zip(&n.std).map(|((v, m), s)| (v - m) / s).collect();
            for (k, (_, w, start)) in n.layers.iter().enumerate() {
                let mut y = start.clone();
                add(&mut y, w, &x);
                if k + 1 < n.layers.len() {
                    y.iter_mut().for_each(|v| *v = v.max(0.0));
                }
                x = y;
            }
            all += x[0].clamp(-30.0, 30.0) / nets.len() as f32;
        }
        out.push((1.0 / (1.0 + (-all).exp())) as f64);
    }
    Ok(out)
}

/// 한 곡 안의 킥은 대개 같은 소리다. 점수가 높은 후보들과 얼마나 닮았는지(-1~1). 견줄 것이 모자라면 None
fn alike(c: &[[f64; BANDS]], at: &[usize], s: &[f64], net: &Net) -> Option<Vec<f64>> {
    let mut good: Vec<usize> = (0..s.len()).collect();
    good.sort_by(|a, b| s[*b].total_cmp(&s[*a]));
    good.truncate(3.max((s.iter().filter(|v| **v > 0.5).count() as f64 * 0.6) as usize));
    good.retain(|i| s[*i] > 0.5);
    if good.len() < 4 {
        return None;
    }
    let mut seen = vec![0.0; SIZES[0]];
    let x: Vec<Vec<f32>> = at.iter().map(|i| {
        look(c, *i, &mut seen);
        let mut v: Vec<f32> = (3..9).flat_map(|a| (0..9).map(move |b| a * BANDS + b)).map(|k| (seen[k] - net.mean[k]) / net.std[k]).collect();
        let mean = v.iter().sum::<f32>() / v.len() as f32;
        v.iter_mut().for_each(|x| *x -= mean);
        let size = v.iter().map(|x| x * x).sum::<f32>().sqrt() + 1e-9;
        v.iter_mut().for_each(|x| *x /= size);
        v
    }).collect();
    let good: Vec<usize> = num::linspace(0.0, good.len() as f64 - 1.0, good.len().min(200)).iter().map(|i| good[*i as usize]).collect();
    let half = (good.len() / 2).max(1);
    Some(x.iter().enumerate().map(|(i, v)| { // 가장 닮은 절반과의 평균. 자기 자신은 뺀다
        let mut near: Vec<f32> = good.iter().map(|g| if *g == i { -2.0 } else { dot32(v, &x[*g]) }).collect();
        near.sort_unstable_by(|a, b| b.total_cmp(a));
        near[..half].iter().sum::<f32>() as f64 / half as f64
    }).collect())
}

/// 점수의 봉우리 -> [시각, 세기, 시각, 세기, ...]
fn pick(s: &[f64], low: &[f64], c: &[[f64; BANDS]], net: &Net) -> Vec<f32> {
    let s = num::blur(s, &[0.25, 0.5, 0.25]);
    let n = s.len();
    let all: Vec<usize> = (0..n).filter(|i| s[*i] >= 0.12 && s[i.saturating_sub(9)..(i + 10).min(n)].iter().all(|v| s[*i] >= *v)).collect();
    let mut at: Vec<usize> = all.iter().enumerate().filter(|(k, a)| *k == 0 || **a - all[k - 1] > 9).map(|v| *v.1).collect();
    if !at.is_empty() {
        let here: Vec<f64> = at.iter().map(|i| s[*i]).collect();
        let mut p: Vec<f64> = here.iter().map(|v| (v / (1.0 - v + 1e-6)).ln()).collect();
        if let Some(same) = alike(c, &at, &here, net) {
            p = p.iter().zip(same).map(|(p, s)| 1.74 * p + 5.0 * s - 2.0).collect();
        }
        let mut sure = p.iter().map(|p| *p > (SURE / (1.0 - SURE)).ln());
        at.retain(|_| sure.next().unwrap());
    }
    if at.is_empty() {
        return vec![];
    }
    let hit: Vec<f64> = at.iter().map(|i| num::max(&low[*i..(i + 8).min(low.len())])).collect();
    let most = num::percentile(&hit, 90.0) + 1e-9;
    at.iter().zip(&hit).flat_map(|(a, h)| [((a * HOP) as f64 / SR as f64) as f32, (h / most).clamp(0.4, 1.0) as f32]).collect()
}

pub fn find(path: &str, asked: &Asked) -> Result<Vec<f32>, Quit> {
    let y = decoded(path, asked)?;
    crate::util::clock("decode");
    let (c, low) = levels(&y, asked)?;
    crate::util::clock("levels");
    let w = nets();
    let s = score(&c, &w, asked)?;
    crate::util::clock("score");
    Ok(pick(&s, &low, &c, &w[0]))
}
