//! 분석에 쓰는 계산들. 이름과 규칙(반올림, 끝값, 같은 값일 때의 차례)은 numpy와 같다
use realfft::num_complex::Complex;
use realfft::RealFftPlanner;

/// a부터 b 앞까지 s 간격
pub fn arange(a: f64, b: f64, s: f64) -> Vec<f64> {
    let (n, d) = (((b - a) / s).ceil().max(0.0) as usize, (a + s) - a);
    (0..n).map(|i| a + i as f64 * d).collect()
}
/// a부터 b까지(b도 들어간다) n개
pub fn linspace(a: f64, b: f64, n: usize) -> Vec<f64> {
    let d = (b - a) / (n.max(2) - 1) as f64;
    (0..n).map(|i| if i > 0 && i == n - 1 { b } else { a + i as f64 * d }).collect()
}
/// a부터 b까지 같은 비율로 n개
pub fn geomspace(a: f64, b: f64, n: usize) -> Vec<f64> {
    let (x, y) = (a.log10(), b.log10());
    linspace(x, y, n).into_iter().enumerate().map(|(i, v)| if i == 0 { a } else if i == n - 1 { b } else { 10f64.powf(v) }).collect()
}
/// 가장 큰 값의 자리. 같으면 앞의 것
pub fn argmax<T: PartialOrd + Copy>(v: impl IntoIterator<Item = T>) -> usize {
    let mut it = v.into_iter().enumerate();
    let Some((mut at, mut best)) = it.next() else { return 0 };
    for (i, x) in it {
        if x > best {
            (at, best) = (i, x);
        }
    }
    at
}
pub fn max(v: &[f64]) -> f64 {
    v.iter().copied().fold(f64::NEG_INFINITY, f64::max)
}
pub fn sum(v: &[f64]) -> f64 {
    v.iter().sum()
}
pub fn mean(v: &[f64]) -> f64 {
    sum(v) / v.len() as f64
}
/// n마다 하나씩 k부터 뽑은 것의 평균. 없으면 0
pub fn every(v: &[f64], k: usize, n: usize) -> f64 {
    if v.len() <= k {
        return 0.0;
    }
    v[k..].iter().step_by(n).sum::<f64>() / (v.len() - k).div_ceil(n) as f64
}
/// 소수 n자리로 (np.round)
pub fn round(x: f64, n: i32) -> f64 {
    let p = 10f64.powi(n);
    (x * p).round_ties_even() / p
}
/// x가 들어갈 자리. 같은 값이 있으면 그 앞
pub fn left(v: &[f64], x: f64) -> usize {
    v.partition_point(|a| *a < x)
}
/// x가 들어갈 자리. 같은 값이 있으면 그 뒤
pub fn right(v: &[f64], x: f64) -> usize {
    v.partition_point(|a| *a <= x)
}
pub fn cumsum(v: &[f64]) -> Vec<f64> {
    let mut s = 0.0;
    v.iter().map(|x| { s += x; s }).collect()
}
/// np.interp. xp는 커지는 차례
pub fn interp(x: f64, xp: &[f64], fp: &[f64]) -> f64 {
    let n = right(xp, x);
    if n == 0 {
        return fp[0];
    }
    let j = n - 1;
    if j == xp.len() - 1 || xp[j] == x {
        return fp[j];
    }
    (fp[j + 1] - fp[j]) / (xp[j + 1] - xp[j]) * (x - xp[j]) + fp[j]
}
/// xp가 0, 1, 2...일 때
pub fn at(v: &[f64], x: f64) -> f64 {
    grid(v, 1.0, x)
}
/// xp가 0, 1/rate, 2/rate...일 때
pub fn grid(v: &[f64], rate: f64, x: f64) -> f64 {
    if x <= 0.0 {
        return v[0];
    }
    let last = v.len() - 1;
    let mut j = ((x * rate) as usize).min(last);
    while j > 0 && j as f64 / rate > x {
        j -= 1;
    }
    while j < last && (j + 1) as f64 / rate <= x {
        j += 1;
    }
    if j == last {
        return v[last];
    }
    let (a, b) = (j as f64 / rate, (j + 1) as f64 / rate);
    (v[j + 1] - v[j]) / (b - a) * (x - a) + v[j]
}
pub fn median(v: &[f64]) -> f64 {
    let mut v = v.to_vec();
    v.sort_unstable_by(f64::total_cmp);
    let n = v.len();
    if n == 0 { f64::NAN } else if n % 2 == 1 { v[n / 2] } else { (v[n / 2 - 1] + v[n / 2]) / 2.0 }
}
pub fn median32(v: &mut [f32]) -> f32 {
    let n = v.len();
    if n == 0 {
        return f32::NAN;
    }
    let (low, mid, _) = v.select_nth_unstable_by(n / 2, f32::total_cmp);
    let b = *mid;
    if n % 2 == 1 { b } else { (low.iter().copied().fold(f32::NEG_INFINITY, f32::max) + b) / 2.0 }
}
/// np.percentile (float64)
pub fn percentile(v: &[f64], q: f64) -> f64 {
    let mut v = v.to_vec();
    v.sort_unstable_by(f64::total_cmp);
    let x = (v.len() - 1) as f64 * (q / 100.0);
    let (i, t) = (x.floor() as usize, x - x.floor());
    let (a, b) = (v[i], v[(i + 1).min(v.len() - 1)]);
    if t >= 0.5 { b - (b - a) * (1.0 - t) } else { a + (b - a) * t }
}
/// np.percentile (float32). 자리도 float32로 센다. v의 차례가 바뀐다
pub fn percentile32(v: &mut [f32], q: f32) -> f32 {
    let last = v.len() - 1;
    let x = last as f32 * (q / 100.0);
    let (i, t) = ((x.floor() as usize).min(last), x - x.floor());
    let (_, a, rest) = v.select_nth_unstable_by(i, f32::total_cmp);
    let a = *a;
    let b = rest.iter().copied().fold(f32::INFINITY, f32::min);
    let b = if b.is_finite() { b } else { a };
    if t >= 0.5 { b - (b - a) * (1.0 - t) } else { a + (b - a) * t }
}
/// 양 끝이 0인 종 모양 창 (np.hanning)
pub fn hanning(n: usize) -> Vec<f64> {
    (0..n).map(|i| 0.5 - 0.5 * (std::f64::consts::TAU * i as f64 / (n - 1) as f64).cos()).collect()
}
/// 끝을 거울처럼 접어 보는 자리
pub fn mirror(i: i64, n: usize) -> usize {
    let m = i.rem_euclid(2 * n as i64) as usize;
    if m < n { m } else { 2 * n - 1 - m }
}
/// 양 끝 값을 n개씩 늘린 뒤 창 w로 다듬는다. w는 2n+1개, 앞뒤가 같은 창
pub fn smooth(v: &[f64], w: &[f64]) -> Vec<f64> {
    let (h, last) = (w.len() as i64 / 2, v.len() as i64 - 1);
    (0..v.len() as i64).map(|i| w.iter().enumerate().map(|(k, w)| w * v[(i + k as i64 - h).clamp(0, last) as usize]).sum()).collect()
}
/// 이웃 3칸까지의 가장 큰 값. 끝은 반대쪽 끝과 이어진 것으로 본다
pub fn widest(e: &[f64]) -> Vec<f64> {
    let n = e.len() as i64;
    (0..n).map(|i| (-3..4).map(|d| e[(i + d).rem_euclid(n) as usize]).fold(f64::NEG_INFINITY, f64::max)).collect()
}
/// np.convolve(v, w, "same"). w는 홀수 개, 앞뒤가 같은 창
pub fn blur(v: &[f64], w: &[f64]) -> Vec<f64> {
    let (h, n) = (w.len() as i64 / 2, v.len() as i64);
    (0..n).map(|i| w.iter().enumerate().filter_map(|(k, w)| { let j = i + k as i64 - h; (j >= 0 && j < n).then(|| w * v[j as usize]) }).sum()).collect()
}

crate::fast! {
/// e[n]에 각도 a+n*d의 (코사인, 사인)을 곱해 더한 것
pub fn turn(e: &[f64], a: f64, d: f64) -> (f64, f64) {
    const L: usize = 8;
    let (rs, rc) = (d * L as f64).sin_cos();
    let (mut x, mut y) = ([0.0; L], [0.0; L]);
    for (b, block) in e.chunks(512).enumerate() { // 곱해 가며 돌린 각도의 오차가 쌓이지 않게 512개마다 새로 잡는다
        let (mut s, mut c) = ([0.0; L], [0.0; L]);
        for l in 0..L {
            (s[l], c[l]) = (a + (b * 512 + l) as f64 * d).sin_cos();
        }
        let mut parts = block.chunks_exact(L);
        for p in &mut parts {
            for l in 0..L {
                x[l] += p[l] * c[l];
                y[l] += p[l] * s[l];
                let t = c[l] * rc - s[l] * rs;
                s[l] = s[l] * rc + c[l] * rs;
                c[l] = t;
            }
        }
        for (l, v) in parts.remainder().iter().enumerate() {
            x[l] += v * c[l];
            y[l] += v * s[l];
        }
    }
    (x.iter().sum(), y.iter().sum())
}
}
crate::fast! {
/// 길이가 같은 여러 신호의 strength(e, 0, d)를 한꺼번에. 도는 각도를 한 번만 구한다. table은 자리를 거듭 쓰려고 받는다
pub fn strengths(all: &[Vec<f64>], d: f64, table: &mut Vec<[f64; 16]>, f: &mut dyn FnMut(usize, f64)) {
    const L: usize = 8;
    let Some(n) = all.first().map(Vec::len) else { return };
    let (rs, rc) = (d * L as f64).sin_cos();
    table.clear();
    for b in 0..n.div_ceil(512) {
        let (mut s, mut c) = ([0.0; L], [0.0; L]);
        for l in 0..L {
            (s[l], c[l]) = ((b * 512 + l) as f64 * d).sin_cos();
        }
        for _ in 0..((n - b * 512).min(512)).div_ceil(L) {
            let mut t = [0.0; 16];
            t[..L].copy_from_slice(&c);
            t[L..].copy_from_slice(&s);
            table.push(t);
            for l in 0..L {
                let t = c[l] * rc - s[l] * rs;
                s[l] = s[l] * rc + c[l] * rs;
                c[l] = t;
            }
        }
    }
    for (i, e) in all.iter().enumerate() {
        let (mut x, mut y) = ([0.0; L], [0.0; L]);
        let mut parts = e.chunks_exact(L);
        for (p, t) in (&mut parts).zip(table.iter()) {
            for l in 0..L {
                x[l] += p[l] * t[l];
                y[l] += p[l] * t[L + l];
            }
        }
        if let (rest @ [_, ..], Some(t)) = (parts.remainder(), table.last()) {
            for (l, v) in rest.iter().enumerate() {
                x[l] += v * t[l];
                y[l] += v * t[L + l];
            }
        }
        f(i, x.iter().sum::<f64>().hypot(y.iter().sum::<f64>()));
    }
}
}
crate::fast! {
/// d[j] - c[j]가 가장 큰 (자리, 값). 같으면 앞의 것
pub fn best_less(d: &[f64], c: &[f64]) -> (usize, f64) {
    const L: usize = 8;
    let mut m = [f64::NEG_INFINITY; L];
    let (p, q) = (d.chunks_exact(L), c.chunks_exact(L));
    let rest = p.remainder().iter().zip(q.remainder()).map(|(d, c)| d - c).fold(f64::NEG_INFINITY, |m, v| if v > m { v } else { m });
    for (d, c) in p.zip(q) {
        for l in 0..L {
            let v = d[l] - c[l];
            m[l] = if v > m[l] { v } else { m[l] };
        }
    }
    let top = m.iter().fold(rest, |m, v| if *v > m { *v } else { m });
    if top == f64::NEG_INFINITY {
        return (0, top);
    }
    (d.iter().zip(c).position(|(d, c)| d - c == top).unwrap_or(0), top)
}
}
/// turn의 크기
pub fn strength(e: &[f64], a: f64, d: f64) -> f64 {
    let (x, y) = turn(e, a, d);
    x.hypot(y)
}
crate::fast! {
pub fn dot32(a: &[f32], b: &[f32]) -> f32 {
    const L: usize = 16;
    let mut s = [0.0f32; L];
    let (p, q) = (a.chunks_exact(L), b.chunks_exact(L));
    let rest: f32 = p.remainder().iter().zip(q.remainder()).map(|(x, y)| x * y).sum();
    for (x, y) in p.zip(q) {
        for l in 0..L {
            s[l] += x[l] * y[l];
        }
    }
    s.iter().sum::<f32>() + rest
}
}

/// 앞뒤로 얼마나 밀려야 스스로와 닮는지 (앞의 n칸)
pub fn autocorr(z: &[f64], n: usize) -> Vec<f64> {
    let size = z.len() + n;
    let m = [1usize, 3, 5, 9, 15, 25, 27, 45, 75, 81, 125].iter().map(|k| k << (size as f64 / *k as f64).log2().ceil().max(0.0) as u32).min().unwrap(); // 빨리 계산되는 길이
    let mut p = RealFftPlanner::<f64>::new();
    let (go, back) = (p.plan_fft_forward(m), p.plan_fft_inverse(m));
    let (mut a, mut s) = (go.make_input_vec(), go.make_output_vec());
    a[..z.len()].copy_from_slice(z);
    let _ = go.process(&mut a, &mut s);
    for c in &mut s {
        *c = Complex::new(c.norm_sqr(), 0.0);
    }
    let _ = back.process(&mut s, &mut a);
    a.truncate(n);
    a.iter().map(|v| v / m as f64).collect()
}

/// 큰 값이 앞에 오는 비교. 여러 후보 가운데 key가 가장 작은 것 (같으면 앞의 것)
pub fn least(v: impl IntoIterator<Item = f64>, key: impl Fn(f64) -> f64) -> f64 {
    let mut out = (f64::INFINITY, f64::NAN);
    for x in v {
        let k = key(x);
        if k < out.0 || out.1.is_nan() {
            out = (k, x);
        }
    }
    out.1
}
