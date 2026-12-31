//! 장치로 나가기 직전의 소리: 미리 받아 두는 통(ring)과 소리 다듬기(이퀄라이저, 좌우, 피크 처리).
//! Windows판의 output.cs(장치를 다루지 않는 부분)와 dsp.cs를 그대로 옮긴 것이다. 맥에서 쓴다. 한쪽을 고치면 다른 쪽도 고치고 --test sound로 견준다.
//! 이펙트 랙이 켜져 있으면 ahead.rs가 앞서 처리해 둔 소리를 쓴다.
#![allow(clippy::needless_range_loop, clippy::too_many_arguments)]
use crate::util::lock;
use std::f64::consts::PI;
use std::sync::{Arc, Condvar, Mutex};
use std::time::{Duration, Instant};

// ---------- 이퀄라이저 ----------
const N: usize = 7;
const HZ: [f64; N] = [60.0, 150.0, 400.0, 1000.0, 2400.0, 6000.0, 15000.0];
const MID: [f64; N] = [95.0, 150.0, 400.0, 1000.0, 2400.0, 6000.0, 9500.0]; // 필터의 가운데. 양 끝은 선반 모양이라 옆 밴드와의 사이에 둔다

/// 밴드 하나(gain dB)의 계수: g, k, m0, m1, m2 (상태 변수 필터)
fn band(i: usize, gain: f64, rate: f64) -> [f64; 5] {
    let a = 10f64.powf(gain / 40.0);
    let g = (PI * MID[i] / rate).tan();
    if i == 0 {
        [g / a.sqrt(), 1.3, 1.0, 1.3 * (a - 1.0), a * a - 1.0]
    } else if i == N - 1 {
        [g * a.sqrt(), 1.3, a * a, 1.3 * (1.0 - a) * a, 1.0 - a * a]
    } else {
        let k = 1.0 / (1.05 * a);
        [g, k, 1.0, k * (a * a - 1.0), 0.0]
    }
}
fn fits(i: usize, rate: f64) -> bool {
    MID[i] < rate * 0.45
}
fn one(i: usize, gain: f64, hz: f64, rate: f64) -> f64 {
    if gain == 0.0 || !fits(i, rate) {
        return 0.0;
    }
    let [g, k, m0, m1, m2] = band(i, gain, rate);
    let w = (PI * hz.min(rate * 0.499) / rate).tan() / g;
    let (re, im) = (1.0 - w * w, k * w);
    let d = re * re + im * im;
    let (x, y) = (m0 + (m2 * re + m1 * w * im) / d, (m1 * w * re - m2 * im) / d);
    10.0 * (x * x + y * y).max(1e-12).log10()
}
fn at(gains: &[f64; N], hz: f64, rate: f64) -> f64 {
    (0..N).map(|i| one(i, gains[i], hz, rate)).sum()
}
/// 이웃 밴드끼리 겹치므로, 각 밴드의 가운데 주파수에서 바라는 만큼 커지는 필터 값을 찾는다
fn solve(want: &[f64; N], rate: f64) -> [f64; N] {
    let mut g = [0.0; N];
    if want.iter().all(|v| *v == 0.0) {
        return g;
    }
    let mut m = [[0.0; N * 2]; N];
    for r in 0..N {
        for c in 0..N {
            m[r][c] = one(c, 6.0, HZ[r].min(rate * 0.45), rate) / 6.0;
        }
        if !fits(r, rate) {
            m[r][r] = 1.0;
        }
        m[r][N + r] = 1.0;
    }
    for c in 0..N { // 역행렬
        let mut p = c;
        for r in c + 1..N {
            if m[r][c].abs() > m[p][c].abs() {
                p = r;
            }
        }
        m.swap(c, p);
        let d = m[c][c];
        for v in &mut m[c] {
            *v /= d;
        }
        let row = m[c];
        for (r, to) in m.iter_mut().enumerate() {
            if r != c {
                let f = to[c];
                for (v, x) in to.iter_mut().zip(&row) {
                    *v -= f * x;
                }
            }
        }
    }
    for _ in 0..12 {
        let (mut miss, mut worst) = ([0.0; N], 0f64);
        for r in 0..N {
            miss[r] = if fits(r, rate) { want[r] - at(&g, HZ[r], rate) } else { 0.0 };
            worst = worst.max(miss[r].abs());
        }
        if worst < 0.01 {
            break;
        }
        for r in 0..N {
            let s: f64 = (0..N).map(|c| m[r][N + c] * miss[c]).sum();
            g[r] = (g[r] + s).clamp(-24.0, 24.0);
        }
    }
    g
}

// ---------- 리미터 ----------
/// 최근 len개 가운데 가장 큰 값
struct Slide {
    v: Vec<(f64, i64)>,
    mask: usize,
    head: usize,
    tail: usize,
}
impl Slide {
    fn new(len: usize) -> Slide {
        let n = (len + 2).next_power_of_two();
        Slide { v: vec![(0.0, 0); n], mask: n - 1, head: 0, tail: 0 }
    }
    fn push(&mut self, t: i64, x: f64, len: i64) -> f64 {
        while self.tail != self.head && self.v[self.tail.wrapping_sub(1) & self.mask].0 <= x {
            self.tail = self.tail.wrapping_sub(1) & self.mask;
        }
        self.v[self.tail] = (x, t);
        self.tail = (self.tail + 1) & self.mask;
        while self.v[self.head].1 <= t - len {
            self.head = (self.head + 1) & self.mask;
        }
        self.v[self.head].0
    }
}
/// 한 채널의 빠른 단계. 평균을 두 번 내어 세모꼴로 부드럽게 한다
struct Fast {
    len: usize,
    top: Slide,
    back: f64,
    one: Vec<f64>,
    two: Vec<f64>,
    env: f64,
    sum1: f64,
    sum2: f64,
    some1: usize,
    some2: usize,
}
impl Fast {
    fn new(len: usize, back: f64) -> Fast {
        Fast { len, top: Slide::new(2 * len), back, one: vec![0.0; len], two: vec![0.0; len], env: 0.0, sum1: 0.0, sum2: 0.0, some1: 0, some2: 0 }
    }
    fn rest(&self) -> bool {
        self.some2 == 0 && self.env == 0.0
    }
    fn clear(&mut self) {
        (self.top.head, self.top.tail) = (0, 0);
        self.one.fill(0.0);
        self.two.fill(0.0);
        (self.env, self.sum1, self.sum2, self.some1, self.some2) = (0.0, 0.0, 0.0, 0, 0);
    }
    fn push(&mut self, t: i64, x: f64) -> f64 {
        let most = self.top.push(t, x.max(0.0), 2 * self.len as i64);
        self.env *= self.back;
        if self.env < 1e-5 {
            self.env = 0.0;
        }
        if most > self.env {
            self.env = most;
        }
        let k = (t % self.len as i64) as usize;
        let old = std::mem::replace(&mut self.one[k], self.env);
        self.some1 = self.some1 + (self.env != 0.0) as usize - (old != 0.0) as usize;
        self.sum1 = if self.some1 == 0 { 0.0 } else { self.sum1 + self.env - old };
        let mean = self.sum1 / self.len as f64;
        let old = std::mem::replace(&mut self.two[k], mean);
        self.some2 = self.some2 + (mean != 0.0) as usize - (old != 0.0) as usize;
        self.sum2 = if self.some2 == 0 { 0.0 } else { self.sum2 + mean - old };
        self.sum2 / self.len as f64
    }
}
/// 줄일 양(dB)을 두 단계로 정한다. 값들의 뜻은 dsp.cs의 Limit에 있다
struct Limit {
    ahead: i64,
    hold: i64,
    mask: i64,
    slow: Slide,
    fast: [Fast; 2],
    past: Vec<f64>,
    up: f64,
    down: f64,
    smooth: f64,
    env: f64,
    soft: f64,
    t: i64,
    still: i64,
    l: f64,
    r: f64,
}
impl Limit {
    fn new(rate: u32, len: usize) -> Limit {
        let r = rate as f64;
        let ahead = 2 * (len - 1);
        let hold = (r * 80.0 / 1000.0) as usize;
        let back = (-1000.0 / (25.0 * r)).exp();
        let n = (ahead + 1).next_power_of_two();
        let pole = |ms: f64| 1.0 - (-1000.0 / (ms * r)).exp();
        Limit { ahead: ahead as i64, hold: hold as i64, mask: n as i64 - 1, slow: Slide::new(hold), fast: [Fast::new(len, back), Fast::new(len, back)], past: vec![0.0; n], up: pole(30.0), down: pole(900.0), smooth: pole(4.0), env: 0.0, soft: 0.0, t: 0, still: 0, l: 1.0, r: 1.0 }
    }
    fn calm(&mut self) {
        (self.slow.head, self.slow.tail) = (0, 0);
        self.fast.iter_mut().for_each(Fast::clear);
        self.past.fill(0.0);
        (self.env, self.soft, self.still, self.l, self.r) = (0.0, 0.0, 0, 1.0, 1.0);
    }
    fn push(&mut self, a: f64, b: f64) {
        const LINK: f64 = 0.75;
        if a > 0.0 || b > 0.0 {
            self.still = self.hold + 2 * self.ahead;
        } else if self.still == 0 {
            return;
        } else if self.env == 0.0 && self.soft == 0.0 && self.fast[0].rest() && self.fast[1].rest() {
            self.still -= 1;
        }
        self.t += 1;
        let t = self.t;
        let big = a.max(b);
        let h = self.slow.push(t, big, self.hold);
        self.env += (if h > self.env { self.up } else { self.down }) * (h - self.env);
        self.soft += self.smooth * (self.env - self.soft);
        if h == 0.0 && self.env < 1e-5 && self.soft < 1e-5 {
            (self.env, self.soft) = (0.0, 0.0);
        }
        self.past[(t & self.mask) as usize] = self.soft;
        let was = self.past[((t - self.ahead) & self.mask) as usize];
        let gain = |db: f64| if db <= 0.0 { 1.0 } else { (db * -0.11512925464970229).exp() };
        self.l = gain(was + self.fast[0].push(t, a + (big - a) * LINK - self.soft));
        self.r = gain(was + self.fast[1].push(t, b + (big - b) * LINK - self.soft));
        if self.still == 0 {
            (self.l, self.r) = (1.0, 1.0);
        }
    }
}

// ---------- 소리 다듬기 ----------
const OFF: usize = 0;
const LIMITER: usize = 1;
const CLIPPER: usize = 2;
const BLOCK: i32 = 4;
const HALF: usize = 16;
const TOP: f64 = 0.9943;
const KNEE: f64 = 100.0 / 128.0;
const FEED: [f64; 3] = [0.0, 0.45, 0.7];
const LONG_AGO: i64 = i64::MIN / 2;

/// "방식,preamp,밴드 일곱 개,crossfeed,폭,true peak,클리퍼의 단단함(0~1)"
#[derive(Clone)]
pub struct Asked {
    mode: usize,
    pre: f64,
    gains: [f64; N],
    cross: usize,
    width: f64,
    truth: bool,
    hard: f64,
}
impl Asked {
    /// 이 가운데 피크 처리만, 또는 피크 처리만 뺀 것
    pub fn only(&self, peak: bool) -> Asked {
        if peak { Asked { pre: 0.0, gains: [0.0; N], cross: 0, width: 1.0, ..self.clone() } } else { Asked { mode: OFF, truth: true, hard: 0.0, ..self.clone() } }
    }
    fn parse(s: &str) -> Option<Asked> {
        let p: Vec<f64> = s.split(',').map(|v| v.trim().parse().ok()).collect::<Option<_>>()?;
        if p.len() < 11 || p.iter().any(|v| !v.is_finite()) {
            return None;
        }
        Some(Asked { mode: (p[0] as usize).min(2), pre: p[1], gains: std::array::from_fn(|i| p[2 + i]), cross: (p[9] as usize).min(2), width: p[10], truth: p.get(11) != Some(&0.0), hard: p.get(12).map_or(0.0, |v| v.clamp(0.0, 1.0)) })
    }
}

pub struct Dsp {
    rate: u32,
    pub ahead: usize,
    mask: i64,
    pub on: bool,
    at: i64,
    fed: i64,
    thin: i64,
    past: Vec<f32>,
    want: [f64; N + 1],
    cur: [f64; N + 1],
    step: [f64; N + 1],
    c: [[f64; 6]; N], // c1, c2, c3, m0, m1, m2
    s1: [[f64; 2]; N],
    s2: [[f64; 2]; N],
    live: [bool; N],
    left: i32,
    count: i32,
    idle: usize,
    pre: f64,
    eq: bool,
    feed: f64,
    wide: f64,
    feed_to: f64,
    wide_to: f64,
    feed_step: f64,
    wide_step: f64,
    low: f64,
    turning: i32,
    pole: f64,
    side: bool,
    mode: usize,
    mix: [f64; 3],
    warm: usize,
    turn: f64,
    least: f64,
    seen: u32,
    limit: Limit,
    truth: bool,
    l1: f64,
    l2: f64,
    r1: f64,
    r2: f64,
    over: usize,
    up: Vec<f64>,
    look: Vec<f64>,
    down: Vec<f64>,
    shaved: Vec<f32>,
    last: i64,
    line: [f64; 8 * HALF],
    line_at: usize,
    loud: usize,
    quiet: f64,
    knee: f64,
    knee_to: f64,
}
fn bessel(x: f64) -> f64 {
    let (mut s, mut t) = (1.0, 1.0);
    for k in 1..40 {
        t = t * (x / (2 * k) as f64 * x / (2 * k) as f64);
        s += t;
    }
    s
}
fn sinc(x: f64, beta: f64) -> f64 {
    let r = x / HALF as f64;
    if r.abs() >= 1.0 {
        return 0.0;
    }
    (if x == 0.0 { 1.0 } else { (PI * x).sin() / (PI * x) }) * bessel(beta * (1.0 - r * r).sqrt()) / bessel(beta)
}
/// 이웃한 세 값의 꼭대기
fn top(mut a: f64, mut b: f64, mut c: f64) -> f64 {
    if b < 0.0 {
        (a, b, c) = (-a, -b, -c);
    }
    if b < a || b < c {
        return b;
    }
    let bend = a - 2.0 * b + c;
    if bend < 0.0 { b - (a - c) * (a - c) / (8.0 * bend) } else { b }
}
/// 최근 표본들(좌우 번갈아)에 필터를 곱한 값
#[inline(always)]
fn between(p: &[f64], u: &[f64]) -> (f64, f64) {
    let (mut l, mut r) = (0.0, 0.0);
    for (p, u) in p[..4 * HALF].chunks_exact(4).zip(u[..2 * HALF].chunks_exact(2)) {
        l += p[0] * u[0] + p[2] * u[1];
        r += p[1] * u[0] + p[3] * u[1];
    }
    (l, r)
}

/// 통에서 읽을 소리
pub struct Ring<'a> {
    pub a: &'a [f32],
    pub cap: i64,
    pub wr: i64,
}
impl Ring<'_> {
    pub fn get(&self, at: i64) -> (f32, f32) {
        let k = (at % self.cap) as usize * 2;
        (self.a[k], self.a[k + 1])
    }
}

impl Dsp {
    pub fn new(rate: u32) -> Dsp {
        let r = rate as f64;
        let len = HALF.max((r * 10.0 / 2000.0) as usize) + 1;
        let ahead = 2 * (len - 1) + HALF;
        let mut size = 256;
        while size < ahead + 4 * HALF {
            size *= 2;
        }
        let over = if rate < 80000 { 4 } else if rate < 160000 { 2 } else { 1 };
        let table = |beta: f64| {
            let mut t = vec![0.0; over * 2 * HALF];
            for j in 0..over {
                let mut s = 0.0;
                for k in 0..2 * HALF {
                    let v = sinc(k as f64 - HALF as f64 + 1.0 - j as f64 / over as f64, beta);
                    t[j * 2 * HALF + k] = v;
                    s += v;
                }
                for k in 0..2 * HALF {
                    t[j * 2 * HALF + k] /= s;
                }
            }
            t
        };
        let (up, look) = (table(8.0), table(2.0));
        let mut down: Vec<f64> = (0..2 * HALF * over + 1).map(|k| sinc((k as f64 - (HALF * over) as f64) / over as f64, 8.0)).collect();
        let all: f64 = down.iter().sum();
        down.iter_mut().for_each(|v| *v /= all);
        let most = up.chunks(2 * HALF).chain(look.chunks(2 * HALF)).map(|c| c.iter().map(|v| v.abs()).sum::<f64>()).fold(1.0, f64::max);
        Dsp {
            rate, ahead, mask: size as i64 - 1, on: false, at: -1, fed: 0, thin: -1, past: vec![0.0; size * 2], want: [0.0; N + 1], cur: [0.0; N + 1], step: [0.0; N + 1], c: [[0.0; 6]; N], s1: [[0.0; 2]; N], s2: [[0.0; 2]; N], live: [false; N],
            left: 0, count: 0, idle: 0, pre: 1.0, eq: false, feed: 0.0, wide: 1.0, feed_to: 0.0, wide_to: 1.0, feed_step: 0.0, wide_step: 0.0, low: 0.0, turning: 0, pole: 1.0 - (-2.0 * PI * 700.0 / r).exp(), side: false,
            mode: OFF, mix: [1.0, 0.0, 0.0], warm: 0, turn: 50.0 / r, least: 1.0, seen: 0, limit: Limit::new(rate, len), truth: true, l1: 0.0, l2: 0.0, r1: 0.0, r2: 0.0, over, up, look, down, shaved: vec![0.0; size * over * 2], last: LONG_AGO,
            line: [0.0; 8 * HALF], line_at: 0, loud: 0, quiet: KNEE / most * 0.999, knee: KNEE, knee_to: KNEE,
        }
    }
    fn took(&mut self) -> f64 {
        let v = std::mem::replace(&mut self.least, 1.0);
        self.seen = self.rate / 2;
        if v >= 1.0 { 0.0 } else { -20.0 * v.max(1e-3).log10() }
    }
    /// a.gains: 밴드 값을 solve로 푼 것
    pub fn set(&mut self, a: &Asked) {
        let r = self.rate as i32;
        self.truth = a.truth;
        self.knee_to = KNEE + (1.0 - KNEE) * a.hard;
        (self.feed_to, self.wide_to, self.turning) = (FEED[a.cross], a.width, r / 20);
        self.feed_step = (self.feed_to - self.feed) / self.turning as f64;
        self.wide_step = (self.wide_to - self.wide) / self.turning as f64;
        if self.feed_step == 0.0 && self.wide_step == 0.0 {
            self.turning = 0;
        }
        for i in 0..N {
            self.want[i] = if fits(i, r as f64) { a.gains[i] } else { 0.0 };
        }
        self.want[N] = a.pre;
        self.left = r / 20 / BLOCK;
        for i in 0..=N {
            self.step[i] = (self.want[i] - self.cur[i]) / self.left as f64;
        }
        if self.step.iter().all(|s| *s == 0.0) {
            self.left = 0;
        }
        if a.mode != self.mode {
            if a.mode != OFF && self.mix[a.mode] == 0.0 {
                self.warm = self.ahead + 1 + 4 * HALF;
                if a.mode == LIMITER {
                    self.calm();
                }
                if self.mix[LIMITER] == 0.0 && self.mix[CLIPPER] == 0.0 {
                    self.line.fill(0.0);
                    self.loud = 0;
                }
            }
            self.mode = a.mode;
        }
        self.see();
    }
    /// 켜져 있어야 하는지. 끄는 것은 next에서, 미리 읽어 둔 소리까지 다 나간 뒤에
    fn see(&mut self) {
        self.eq = self.left > 0 || self.cur.iter().any(|c| *c != 0.0);
        self.side = self.turning > 0 || self.feed != 0.0 || self.wide != 1.0;
        self.on |= self.eq || self.side || self.mode != OFF || self.mix[OFF] < 1.0;
    }
    /// 소리가 나기 전에는 서서히 바꿀 것 없이 바로 그 값으로
    pub fn snap(&mut self) {
        (self.at, self.cur, self.left, self.warm) = (-1, self.want, 0, 0);
        (self.feed, self.wide, self.turning, self.knee) = (self.feed_to, self.wide_to, 0, self.knee_to);
        self.mix = [0.0; 3];
        self.mix[self.mode] = 1.0;
        self.tune();
        self.on = false;
        self.see();
    }
    fn calm(&mut self) {
        self.limit.calm();
        (self.l1, self.l2, self.r1, self.r2) = (0.0, 0.0, 0.0, 0.0);
    }
    fn start(&mut self, rd: i64, ring: &Ring) {
        self.past.fill(0.0);
        self.shaved.fill(0.0);
        (self.s1, self.s2) = ([[0.0; 2]; N], [[0.0; 2]; N]);
        self.line.fill(0.0);
        (self.loud, self.low, self.last) = (0, 0.0, LONG_AGO);
        self.calm();
        self.tune();
        (self.at, self.fed, self.thin, self.count) = (rd, rd, -1, 0);
        for _ in 0..self.ahead {
            self.feed(ring);
        }
    }
    fn tune(&mut self) {
        self.pre = 10f64.powf(self.cur[N] / 20.0);
        for i in 0..N {
            self.live[i] = self.cur[i] != 0.0 || self.want[i] != 0.0;
            if !self.live[i] {
                (self.s1[i], self.s2[i]) = ([0.0; 2], [0.0; 2]);
                continue;
            }
            let [g, k, m0, m1, m2] = band(i, self.cur[i], self.rate as f64);
            let c1 = 1.0 / (1.0 + g * (g + k));
            let c2 = g * c1;
            self.c[i] = [c1, c2, g * c2, m0, m1, m2];
        }
    }
    /// 한 프레임을 더 읽어 이퀄라이저, 리미터의 앞보기, 클리퍼의 깎기까지
    fn feed(&mut self, ring: &Ring) {
        let (mut l, mut r) = (0.0, 0.0);
        if self.fed < ring.wr {
            let v = ring.get(self.fed);
            (l, r) = (v.0 as f64, v.1 as f64);
        } else if self.thin < 0 {
            self.thin = ring.wr;
        }
        for v in [&mut l, &mut r] { // 깨진 음원의 NaN이나 무한대가 필터에 남지 않게
            if v.is_nan() || v.abs() >= 1e4 {
                *v = 0.0;
            }
        }
        if self.eq {
            self.count += 1;
            if self.count >= if self.left > 0 { BLOCK } else { 32 } {
                self.count = 0;
                if self.left > 0 {
                    self.left -= 1;
                    for i in 0..=N {
                        self.cur[i] = if self.left == 0 { self.want[i] } else { self.cur[i] + self.step[i] };
                    }
                    self.tune();
                    if self.left == 0 {
                        self.see();
                    }
                }
                for v in self.s1.iter_mut().chain(&mut self.s2).flatten() { // 너무 작은 값은 계산이 느려진다
                    if v.abs() < 1e-15 {
                        *v = 0.0;
                    }
                }
            }
            l *= self.pre;
            r *= self.pre;
            for i in 0..N {
                if self.live[i] {
                    let [c1, c2, c3, m0, m1, m2] = self.c[i];
                    for (ch, x) in [&mut l, &mut r].into_iter().enumerate() {
                        let (s1, s2) = (&mut self.s1[i][ch], &mut self.s2[i][ch]);
                        let v3 = *x - *s2;
                        let v1 = c1 * *s1 + c2 * v3;
                        let v2 = *s2 + c2 * *s1 + c3 * v3;
                        *s1 = 2.0 * v1 - *s1;
                        *s2 = 2.0 * v2 - *s2;
                        *x = m0 * *x + m1 * v1 + m2 * v2;
                    }
                }
            }
        }
        if self.side {
            if self.turning > 0 {
                self.turning -= 1;
                let end = self.turning == 0;
                self.feed = if end { self.feed_to } else { self.feed + self.feed_step };
                self.wide = if end { self.wide_to } else { self.wide + self.wide_step };
                if end {
                    self.see();
                }
            }
            let (mid, mut dif) = ((l + r) / 2.0, (l - r) / 2.0);
            self.low += self.pole * (dif - self.low);
            if self.low.abs() < 1e-15 {
                self.low = 0.0;
            }
            dif = self.wide * (dif - self.feed * self.low);
            (l, r) = (mid + dif, mid - dif);
        }
        let w = (self.fed & self.mask) as usize * 2;
        (self.past[w], self.past[w + 1]) = (l as f32, r as f32);
        let (a, b) = (self.past[w] as f64, self.past[w + 1] as f64);
        let (lim, clip) = (self.mode == LIMITER || self.mix[LIMITER] > 0.0, self.mode == CLIPPER || self.mix[CLIPPER] > 0.0);
        if lim || clip {
            let q = 2 * self.line_at;
            for e in [q, q + 4 * HALF] {
                (self.line[e], self.line[e + 1]) = (a, b);
            }
            self.line_at = (self.line_at + 1) % (2 * HALF);
            if a.abs() > self.quiet || b.abs() > self.quiet {
                self.loud = 2 * HALF;
            } else {
                self.loud = self.loud.saturating_sub(1);
            }
            if lim {
                let (a, b) = if self.loud > 0 { self.peaks() } else { (0.0, 0.0) };
                let most = if self.truth { TOP } else { 1.0 };
                let db = |v: f64| if v > most { 20.0 * (v / most).log10() } else { 0.0 };
                self.limit.push(db(a), db(b));
            }
            if clip {
                self.shave(self.fed - HALF as i64);
            }
        }
        self.fed += 1;
    }
    /// HALF 프레임 앞의 표본과 그다음 표본 사이에서 가장 큰 값. 사이 값들 중 솟은 곳은 포물선으로 이어 꼭대기를 찾는다
    fn peaks(&mut self) -> (f64, f64) {
        let (mut left, mut right) = (0f64, 0f64);
        let p = &self.line[2 * self.line_at..];
        for j in 0..if self.truth { self.over } else { 1 } {
            let (l, r) = if j == 0 { (p[2 * HALF - 2], p[2 * HALF - 1]) } else { between(p, &self.look[j * 2 * HALF..]) };
            if self.truth {
                left = left.max(top(self.l2, self.l1, l));
                right = right.max(top(self.r2, self.r1, r));
            } else {
                (left, right) = (l.abs(), r.abs());
            }
            (self.l2, self.l1, self.r2, self.r1) = (self.l1, l, self.r1, r);
        }
        (left, right)
    }
    /// c와 c+1 사이의 값들에서 깎이는 양
    fn shave(&mut self, c: i64) {
        if self.knee != self.knee_to { // 바꿀 때 뚝 끊기지 않게
            let s = 20.0 * (1.0 - KNEE) / self.rate as f64;
            self.knee = if (self.knee_to - self.knee).abs() <= s { self.knee_to } else if self.knee_to > self.knee { self.knee + s } else { self.knee - s };
        }
        let knee = self.knee;
        let round = |x: f64| {
            let a = x.abs();
            if a <= knee {
                return 0.0;
            }
            let y = if knee > 0.9999 { 1.0 } else { 1.0 - (1.0 - knee) * (-(a - knee) / (1.0 - knee)).exp() };
            if x > 0.0 { y - a } else { a - y }
        };
        let size = self.shaved.len() as i64 / 2 - 1;
        let first = c * self.over as i64;
        let w = (first & size) as usize * 2;
        let p = &self.line[2 * self.line_at..];
        for j in 0..self.over {
            let (mut l, mut r) = (0.0, 0.0);
            if self.loud > 0 {
                (l, r) = if j == 0 { (p[2 * HALF - 2], p[2 * HALF - 1]) } else { between(p, &self.up[j * 2 * HALF..]) };
                (l, r) = (round(l), round(r));
                if l != 0.0 || r != 0.0 {
                    self.last = first + j as i64;
                }
            }
            (self.shaved[w + 2 * j], self.shaved[w + 2 * j + 1]) = (l as f32, r as f32);
        }
    }
    /// 통의 rd번째 프레임을 처리한 값
    pub fn next(&mut self, ring: &Ring, rd: i64) -> (f32, f32) {
        if self.at != rd || self.thin >= 0 && ring.wr > self.thin { // 처음이거나, 소리가 모자랐다가 다시 들어왔다
            self.start(rd, ring);
        }
        self.feed(ring);
        self.at += 1;
        if self.warm > 0 {
            self.warm -= 1;
        } else if self.mix[self.mode] < 1.0 {
            let was = self.mix[self.mode];
            let now = (was + self.turn).min(1.0);
            for i in 0..3 {
                self.mix[i] = if i == self.mode { now } else if now == 1.0 { 0.0 } else { self.mix[i] * (1.0 - now) / (1.0 - was) };
            }
        }
        self.seen = self.seen.saturating_sub(1);
        let q = (rd & self.mask) as usize * 2;
        let (l, r) = (self.past[q] as f64, self.past[q + 1] as f64);
        let (mut x, mut y) = (l * self.mix[OFF], r * self.mix[OFF]);
        if self.mix[LIMITER] > 0.0 {
            x += l * self.limit.l * self.mix[LIMITER];
            y += r * self.limit.r * self.mix[LIMITER];
            if self.seen > 0 {
                self.least = self.least.min(self.limit.l.min(self.limit.r));
            }
        }
        if self.mix[CLIPPER] > 0.0 {
            let (mut a, mut b) = (l, r);
            let n = (rd - HALF as i64) * self.over as i64;
            if self.last >= n {
                let size = self.shaved.len() / 2 - 1;
                let mut w = (n & size as i64) as usize;
                for d in &self.down {
                    a += self.shaved[2 * w] as f64 * d;
                    b += self.shaved[2 * w + 1] as f64 * d;
                    w = (w + 1) & size;
                }
                (a, b) = (a.clamp(-1.0, 1.0), b.clamp(-1.0, 1.0));
                if self.seen > 0 {
                    for (now, was) in [(a, l), (b, r)] {
                        if was.abs() > self.knee {
                            self.least = self.least.min((now / was).abs());
                        }
                    }
                }
            }
            x += a * self.mix[CLIPPER];
            y += b * self.mix[CLIPPER];
        }
        if self.mode == LIMITER && self.mix[LIMITER] == 1.0 { // 계산의 끝자리 오차
            (x, y) = (x.clamp(-1.0, 1.0), y.clamp(-1.0, 1.0));
        }
        if self.mode != OFF || self.mix[OFF] < 1.0 || self.eq || self.side {
            self.idle = 0;
        } else {
            self.idle += 1;
            if self.idle > self.ahead + 1 {
                (self.on, self.idle) = (false, 0);
            }
        }
        (x as f32, y as f32)
    }
}

// ---------- 통 ----------
const LOG: usize = 128;
const LEARN: usize = 10;

/// 랙까지 지난 소리. 통(ring)과 같은 번호의 프레임이 같은 순간이다. from부터 to 앞까지 쓸 수 있다
pub struct Line {
    wet: Vec<f32>,
    size: i64,
    c: Dsp, // 랙 뒤의 피크 처리
    pub from: i64,
    pub to: i64,
    pub on: bool,
    pub seen: u32, // 플러그인이 제때 답하지 못한 횟수
}
impl Line {
    pub fn new(rate: u32, at: i64, look: Option<&Asked>) -> Line {
        let mut c = Dsp::new(rate);
        if let Some(l) = look {
            c.set(&l.only(true));
        }
        c.snap();
        Line { wet: vec![0.0; rate as usize * 4], size: 2 * rate as i64, c, from: at, to: at, on: true, seen: 0 }
    }
    pub fn put(&mut self, at: i64, a: &[f32]) {
        for (i, v) in a.chunks_exact(2).enumerate() {
            let j = ((at + i as i64) % self.size) as usize * 2;
            self.wet[j..j + 2].copy_from_slice(v);
        }
    }
}
/// 앞서 처리하는 스레드를 깨우는 것
#[derive(Default)]
pub struct Nudge(Mutex<bool>, Condvar);
impl Nudge {
    pub fn set(&self) {
        *lock(&self.0) = true;
        self.1.notify_one();
    }
    pub fn wait(&self, ms: u64) {
        let mut on = lock(&self.0);
        if !*on {
            on = self.1.wait_timeout(on, Duration::from_millis(ms)).unwrap_or_else(|e| e.into_inner()).0;
        }
        *on = false;
    }
}

pub struct State {
    pub ring: Vec<f32>,
    pub cap: i64,
    pub rd: i64,
    pub wr: i64,
    floor: i64, // 비운 뒤 새로 시작한 자리
    tail: Vec<f32>, // 비울 때 뚝 끊기지 않게 짧게 줄여 가며 내보낼 조각
    tail_at: usize,
    pub paused: bool,
    pub fade: f64,
    gain: f64,
    target: f64,
    dsp: Dsp,
    pub line: Option<Line>,
    pub blend: f64, // 0 랙을 거치지 않는 길, 1 랙을 거친 길
    pub turn: i64, // 통을 비운 횟수
    pub look: Option<Asked>, // 지금의 소리 다듬기 (밴드 값은 푼 것)
    pub look_at: i64,
    pub quit: bool,
    pub began: bool, // floor부터 소리가 나가기 시작했는지
    log: [(i64, i64, i64); LOG], // 장치로 보낸 묶음들: 장치 기준 시작 프레임, 통 기준 시작 프레임, 실제 소리의 길이
    log_at: usize,
    sent: i64, // 장치로 보낸 프레임 수 (무음 포함)
    snap: (f64, f64), // (들리던 장치 기준 프레임, 그 시각)
    cuts: [(u32, f64); 3],
    dry_at: i64,
    dry: i64,
    watch: Watch,
}
/// 장치가 제때 가져가는지. output.cs의 Asked(int)
#[derive(Default)]
struct Watch {
    usual: Vec<f64>,
    first: Option<f64>,
    window: f64,
    called: f64,
    given: f64,
    least: f64,
    before: f64,
    widest: f64,
    limit: f64,
    behind_by: f64,
    late_by: f64,
}
pub struct Core {
    pub rate: u32,
    pub s: Mutex<State>,
    pub nudge: Nudge,
}
pub struct Sound {
    pub rate: u32,
    born: Instant,
    core: Arc<Core>,
}
impl Drop for Sound {
    fn drop(&mut self) {
        lock(&self.core.s).quit = true;
        self.core.nudge.set();
    }
}
impl State {
    /// 통의 at번째 프레임이 장치로 나갈 때의 값. 소리가 나기 전인데 랙의 소리가 아직 없으면 None
    fn sound(&mut self, at: i64) -> Option<(f32, f32)> {
        if let Some(q) = &self.line {
            let can = at >= q.from && (at + (q.c.ahead as i64) < q.to || q.to >= self.wr && at < q.to);
            if !self.began && q.on {
                if !can {
                    return None;
                }
                self.blend = 1.0;
            }
            let to = if can && q.on { 1.0 } else { 0.0 };
            if !can {
                self.blend = 0.0;
            } else if self.blend != to {
                let s = 50.0 / (self.cap as f64);
                self.blend = if (to - self.blend).abs() <= s { to } else if to > self.blend { self.blend + s } else { self.blend - s };
            }
        }
        let (mut l, mut r) = (0.0, 0.0);
        if self.blend < 1.0 {
            let ring = Ring { a: &self.ring, cap: self.cap, wr: self.wr };
            (l, r) = if self.dsp.on { self.dsp.next(&ring, at) } else { ring.get(at) };
        }
        if let (Some(q), true) = (&mut self.line, self.blend > 0.0) {
            let ring = Ring { a: &q.wet, cap: q.size, wr: q.to };
            let (a, b) = if q.c.on { q.c.next(&ring, at) } else { ring.get(at) };
            (l, r) = if self.blend == 1.0 { (a, b) } else { ((l as f64 + (a - l) as f64 * self.blend) as f32, (r as f64 + (b - r) as f64 * self.blend) as f32) };
        }
        Some((l, r))
    }
    pub fn cut(&mut self, kind: usize, ms: f64) {
        self.cuts[kind].0 += 1;
        self.cuts[kind].1 += ms;
    }
}
impl Sound {
    pub fn new(rate: u32) -> Sound {
        let cap = rate as i64;
        Sound {
            rate, born: Instant::now(),
            core: Arc::new(Core { rate, nudge: Nudge::default(), s: Mutex::new(State {
                ring: vec![0.0; cap as usize * 2], cap, rd: 0, wr: 0, floor: 0, tail: vec![], tail_at: 0, paused: true, fade: 1.0, gain: 1.0, target: 1.0, dsp: Dsp::new(rate), line: None, blend: 0.0, turn: 0, look: None, look_at: 0, quit: false, began: false,
                log: [(0, 0, 0); LOG], log_at: 0, sent: 0, snap: (0.0, 0.0), cuts: [(0, 0.0); 3], dry_at: -1, dry: 0, watch: Watch { least: f64::MAX, ..Watch::default() },
            }) }),
        }
    }
    /// 이 출력부의 시계(초)
    pub fn now(&self) -> f64 {
        self.born.elapsed().as_secs_f64()
    }
    /// 받아 간 프레임 수
    pub fn write(&self, a: &[f32]) -> usize {
        crate::ahead::join(&self.core);
        let mut s = lock(&self.core.s);
        let n = (a.len() / 2).min((s.cap - (s.wr - s.rd)).max(0) as usize);
        if n == 0 {
            return 0;
        }
        let (at, cap) = ((s.wr % s.cap) as usize, s.cap as usize);
        let k = n.min(cap - at);
        s.ring[at * 2..(at + k) * 2].copy_from_slice(&a[..k * 2]);
        s.ring[..(n - k) * 2].copy_from_slice(&a[k * 2..n * 2]);
        if s.dry_at == s.wr {
            let ms = s.dry as f64 * 1000.0 / self.rate as f64;
            s.cut(0, ms);
        }
        (s.dry_at, s.dry) = (-1, 0);
        s.wr += n as i64;
        n
    }
    pub fn written(&self) -> f64 { lock(&self.core.s).wr as f64 }
    pub fn taken(&self) -> f64 { lock(&self.core.s).rd as f64 }
    pub fn volume(&self, v: f64, now: bool) {
        let mut s = lock(&self.core.s);
        s.target = v;
        if now {
            s.gain = v;
        }
    }
    pub fn shape(&self, text: &str) {
        let Some(mut a) = Asked::parse(text) else { return };
        a.gains = solve(&a.gains, self.rate as f64);
        let mut s = lock(&self.core.s);
        let s = &mut *s;
        s.dsp.set(&a);
        if !s.began {
            s.dsp.snap();
        }
        if let Some(q) = &mut s.line {
            q.c.set(&a.only(true));
            if !s.began {
                q.c.snap();
            }
        }
        s.look = Some(a);
        s.look_at += 1;
    }
    pub fn took(&self) -> f64 {
        let s = &mut *lock(&self.core.s);
        s.dsp.took().max(s.line.as_mut().map_or(0.0, |q| q.c.took()))
    }
    pub fn play(&self, fade_in: bool) {
        let mut s = lock(&self.core.s);
        s.fade = if fade_in { s.fade.min(0.0) } else { 1.0 };
        s.paused = false;
    }
    pub fn resume(&self) { lock(&self.core.s).paused = false }
    pub fn pause(&self) { lock(&self.core.s).paused = true }
    /// 통에 남은 소리를 버린다. 소리가 나던 중이면 10ms 동안 줄이며 끝낸다
    pub fn flush(&self) {
        let s = &mut *lock(&self.core.s);
        s.tail.clear();
        s.tail_at = 0;
        if !s.paused && s.fade > 0.0 {
            let n = (self.rate as i64 / 100).min(s.wr - s.rd);
            for i in 0..n {
                let g = s.gain * s.fade * (1.0 - (i as f64 + 1.0) / n as f64);
                let (l, r) = s.sound(s.rd + i).unwrap_or_default();
                s.tail.extend([(l as f64 * g) as f32, (r as f64 * g) as f32]);
            }
        }
        (s.rd, s.floor, s.began, s.dry_at, s.dry) = (s.wr, s.wr, false, -1, 0);
        s.dsp.snap();
        s.turn += 1;
        if let Some(q) = &mut s.line {
            q.c.snap();
            (q.from, q.to, s.blend) = (s.wr, s.wr, 0.0);
        }
        self.core.nudge.set();
    }
    /// 장치에 줄 소리를 채운다
    pub fn fill(&self, out: &mut [f32]) {
        let (n, rate) = (out.len() / 2, self.rate as f64);
        let s = &mut *lock(&self.core.s);
        let (step, turn) = (100.0 / rate, 50.0 / rate);
        let skip = n.min(s.tail.len() / 2 - s.tail_at);
        out[..skip * 2].copy_from_slice(&s.tail[s.tail_at * 2..(s.tail_at + skip) * 2]);
        s.tail_at += skip;
        let (mut i, from) = (skip, s.rd);
        while i < n && s.rd < s.wr {
            if !s.began && s.line.is_some() && s.sound(s.rd).is_none() { // 랙의 첫 소리를 기다린다
                if s.paused {
                    s.fade = 0.0;
                }
                break;
            }
            if s.paused {
                if s.fade > 0.0 {
                    s.fade -= step;
                }
                if s.fade <= 0.0 {
                    s.fade = 0.0;
                    break;
                }
            } else if s.fade < 1.0 {
                s.fade = (s.fade + step).min(1.0);
            }
            if s.gain != s.target {
                s.gain = if (s.target - s.gain).abs() <= turn { s.target } else if s.target > s.gain { s.gain + turn } else { s.gain - turn };
            }
            let g = s.gain * s.fade;
            let (l, r) = s.sound(s.rd).unwrap_or_default();
            s.began = true;
            (out[2 * i], out[2 * i + 1]) = if g == 1.0 { (l, r) } else { ((l as f64 * g) as f32, (r as f64 * g) as f32) };
            i += 1;
            s.rd += 1;
        }
        if s.began && !s.paused && i < n && s.rd == s.wr {
            s.dry_at = s.wr;
            s.dry += (n - i) as i64;
        }
        if s.paused && s.rd == s.wr {
            s.fade = 0.0;
        }
        out[2 * i..].fill(0.0);
        s.log_at = (s.log_at + 1) % LOG;
        s.log[s.log_at] = (s.sent + skip as i64, from, s.rd - from);
        s.sent += n as i64;
        if s.line.is_some() {
            self.core.nudge.set();
        }
    }
    /// 플러그인이 제때 답하지 못한 횟수, 랙의 길에 있는 정도 (시험용)
    #[cfg(feature = "check")]
    pub fn path(&self) -> (u32, f64) {
        let s = lock(&self.core.s);
        (s.line.as_ref().map_or(0, |l| l.seen), s.blend)
    }
    pub fn sent(&self) -> i64 { lock(&self.core.s).sent }
    /// 장치 기준 played번째 프레임이 when(now()의 시계)에 들린다. when은 앞날일 수도 있다
    pub fn snap(&self, played: f64, when: f64) { lock(&self.core.s).snap = (played, when) }
    /// 지금 스피커에서 들리는 자리 (통 기준 프레임)
    pub fn heard(&self) -> f64 {
        let s = lock(&self.core.s);
        let p = (s.sent as f64).min(s.snap.0 + (self.now() - s.snap.1) * self.rate as f64);
        let mut k = s.log_at;
        for _ in 0..LOG {
            let (dev, rd, n) = s.log[k];
            if dev + rd + n <= 0 {
                break;
            }
            if p >= dev as f64 {
                return (s.floor as f64).max(rd as f64 + (p - dev as f64).min(n as f64));
            }
            k = (k + LOG - 1) % LOG;
        }
        s.floor as f64
    }
    /// 일시정지의 페이드나 비울 때의 꼬리까지 다 나가 조용해졌는지
    pub fn quiet(&self) -> bool {
        let s = lock(&self.core.s);
        s.tail_at * 2 >= s.tail.len() && (s.rd == s.wr || s.paused && s.fade <= 0.0)
    }
    pub fn cuts(&self) -> String {
        lock(&self.core.s).cuts.iter().map(|c| format!("{},{:.0}", c.0, c.1)).collect::<Vec<_>>().join(",")
    }
    /// 장치가 frames만큼 가져갈 때마다. 늦었거나 건너뛴 것을 센다
    pub fn asked(&self, frames: usize) {
        let (now, rate, f) = (self.now(), self.rate as f64, frames as f64);
        let s = &mut *lock(&self.core.s);
        let w = &mut s.watch;
        let (first, gap) = match w.first {
            None => {
                (w.first, w.window) = (Some(now), now);
                (now, 0.0)
            }
            Some(t) => (t, now - w.called),
        };
        w.called = now;
        w.least = w.least.min(now - first - w.given / rate);
        w.given += f;
        w.widest = w.widest.max(gap);
        if now - w.window < 0.5 {
            return;
        }
        let (skip, late) = (w.least - w.before, w.widest - w.limit);
        (w.before, w.least, w.widest, w.window) = (w.least, f64::MAX, 0.0, now);
        if w.usual.len() < LEARN {
            w.usual.push(late + w.limit);
            if w.usual.len() == LEARN {
                w.usual.sort_by(f64::total_cmp);
                w.limit = 2.0 * w.usual[LEARN / 2].max(f / rate);
            }
            return;
        }
        let mut cut = false;
        if skip > (0.5 * f / rate).max(0.002) && skip < 3.0 {
            w.behind_by += skip;
            cut = true;
        }
        if late > 0.0 && late < 3.0 {
            w.late_by += late;
            cut = true;
        }
        if cut {
            return;
        }
        let ms = 1000.0 * w.behind_by.max(w.late_by);
        (w.behind_by, w.late_by) = (0.0, 0.0); // 두 구간에 걸친 것은 하나로 센다
        if ms > 0.0 && s.began && !s.paused && s.rd < s.wr {
            s.cut(1, ms);
        }
    }
}
