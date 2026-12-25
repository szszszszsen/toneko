"use strict";
// 기준 좌표로 그리고 창 크기에 맞춰 확대/축소한다.
// 창 비율에 따라 배치가 바뀐다. 남는 폭과 높이는 패널이 나눠 가져 네 방향 여백은 늘 EDGE다
//   wide  넓은 창:      BEAT | PLAYLIST, METER / SPECTROGRAM / METADATA, DOTS
//   mid   4:3 안팎:     BEAT, METADATA | PLAYLIST, METER / SPECTROGRAM / DOTS
//   tall  정사각형, 세로: BEAT, METADATA | PLAYLIST / METER / SPECTROGRAM / DOTS
const EDGE = 36, TOP = 23, GL = 64, GAP = 17;
const MODES_BY_SIZE = { wide: [1792, 1058], mid: [1792, 1272], tall: [1240, 1462] };  // 가장 작을 때의 내용 폭, 맨 아래 y
// 왼쪽 칸 GL~LR(아래 묶음은 LB만큼 내려감), 가운데 GM~MR, 오른쪽 GR~GE. 각 패널은 제목 → 18 → 그림 → 38 → 숫자 순서
let place = "wide", scale = 1, ox = 0, oy = 0;  // (ox, oy): 화면에서 좌표 원점의 자리
let LW, LR, LB, ring;  // ring: BEAT 원의 중심과 배율. KEY 줄 아래와 BEAT CORRECTION 줄 위의 가운데이고, mid가 아니면 옆 제목과 같은 높이
let GM, MR, GR, GE, MID, SUB, BW, BH, PT, R1, MT, RM;  // PT·MT: 목록과 미터를 내린 거리, R1·RM: 더 받은 높이
let NX, NY, SY, SH, RANGEX, QX, QW, QT, QG, DX, DE, DT, DH;  // NEXT, 스펙트로그램, 메타데이터(QG: 줄 간격), DOTS
function layout() {
  const fit = m => Math.min(innerWidth / (MODES_BY_SIZE[m][0] + 2 * EDGE), innerHeight / (MODES_BY_SIZE[m][1] - TOP + 2 * EDGE));
  place = "wide";
  for (const m of ["mid", "tall"]) if (fit(m) >= fit(place) - 1e-9) place = m;  // 글씨가 가장 크게 나오는 배치. 같으면 덜 비는 쪽
  scale = fit(place);
  const [w, h] = MODES_BY_SIZE[place], EX = innerWidth / scale - w - 2 * EDGE, EY = innerHeight / scale - (h - TOP) - 2 * EDGE, end = h + EY, tall = place === "tall";
  ox = (EDGE - GL) * scale; oy = (EDGE - TOP) * scale;
  LB = place === "wide" ? EY : place === "mid" ? -110 + EY * 0.6 : 80 + EY * 0.6;
  // 왼쪽 칸은 원이 커질 수 있는 데까지만 넓힌다. 높이만 남으면 오른쪽 칸에서 조금 얻어 온다
  const most = (336 + LB / 2) / 274, lx = Math.min(EX * (tall ? 0.45 : 0.28), 540 * (most - 1)), lend = place === "wide" ? Math.min(70, EY * 0.5) : 0;
  LW = 540 + lx + lend; LR = GL + LW;
  ring = { x: GL + LW / 2, y: 483 + LB / 2, k: Math.min(LW / 540, most) };
  GM = LR + 60;
  const mx = (EX - lx) * 0.45;
  if (tall) { GR = GM; GE = MR = GM + 640 + EX - lx; } else { MR = GM + 520 + mx; GR = MR + 46; GE = GL + w + EX; }
  MID = [0, 1, 2, 3, 4].map(i => GM + i * (MR - GM) / 5);
  BW = (GE - GR - 36 - 3 * GAP + 1) / 3; SUB = [0, 1, 2].map(i => GR + i * (BW + GAP));
  const more = end - (tall ? h : 1058);  // 가운데와 오른쪽 칸이 나눠 가질 높이
  R1 = Math.floor(more * (tall ? 0.3 : 0.4) / 24) * 24;  // 목록은 줄이 잘리지 않게 한 줄씩 늘린다
  RM = tall ? more * 0.2 : R1;
  PT = tall ? 44 : 0; MT = tall ? 444 + R1 : 0; NX = GR; NY = PT; BH = 150 + RM;
  SY = tall ? 924 + R1 + RM : 480 + R1;
  // 원의 2(와 4)를 옆 제목 글자와 같은 높이에 둔다. 넓은 창은 03 SPECTROGRAM, 세로 창은 02 METER. 위의 KEY 줄은 침범하지 않게
  if (place !== "mid") { ring.y = (tall ? 80 + MT : SY) - 4.8; ring.k = Math.min(ring.k, (ring.y - 147) / 274); }
  const left = more - R1 - (tall ? RM : 0), R2 = left * 0.5;
  SH = 176 + R2; 
  RANGEX = tall ? GE - 169 : GR;  // RANGE(폭 169)는 METER 칸의 왼쪽 선, tall에서는 오른쪽 끝에 맞춘다
  DX = place === "wide" ? GR : GM; DE = GE; DT = SY + 312 + R2; DH = end - DT - 84;
  if (place === "wide") { QX = GM; QW = MR - GM; QT = DT; } else { QX = GL; QW = LW; QT = 1116 + LB; }
  QG = (end - QT - 66) / 5;
  Object.assign(LIST, { x: GM, y: 120 + PT, w: MR - GM, h: 240 + R1 });
}
// pink: 강조색, fill: 넓게 칠하는 강조색(없으면 pink), low: VU 미터의 조용한 구간(없으면 teal), mark: 강조색 글자(옅은 색은 더 진하게), on: 강조색 위의 글자, sd·teal·mid: 둘째 색들, wave: 아직 재생하지 않은 파형
// g1·g2: LP판 홈, ramp: 스펙트로그램 조용함 → 큼. bg, ink, pink는 splash.py의 COLORS와 같게 둔다
const THEMES = {
  pink: { name: "Toneko Pink", bg: "#f6eef4", ink: "#231c28", pink: "#ff3c92", mark: "#ff3c92", on: "#ffffff", teal: "#20bfb3", sd: "#ffb3d7", mid: "#8c6e91", gray: "#968a99", line: "#cbbfcb", faint: "#e6dbe5", node: "#fad5e7", plot: "#efe3ec",
    wave: "#d9cad7", g1: "#e2d8e1", g2: "#f1e8ef", ramp: ["#f6eef4", "#f0e0ec", "#ffb3d7", "#ff3c92", "#8c1e5c", "#231c28"] },
  coral: { name: "Coral White", bg: "#ffffff", ink: "#2b2422", pink: "#ff8559", mark: "#d9501f", on: "#2b2422", teal: "#2a9d98", sd: "#ffc7b0", mid: "#a8968c", gray: "#857a76", line: "#d8cfcb", faint: "#f0eae7", node: "#ffe4d9", plot: "#faf4f1",
    wave: "#e6dcd8", g1: "#ece5e2", g2: "#f8f5f3", ramp: ["#ffffff", "#ffefe8", "#ffc7b0", "#ff8559", "#a63d1a", "#2b2422"] },
  teal: { name: "Teal Night", dark: true, bg: "#1a1a1a", ink: "#d6d6d6", pink: "#00a0b0", mark: "#12b4c5", on: "#101415", teal: "#f0c95a", sd: "#0f6d78", mid: "#7fa889", gray: "#949494", line: "#4b4b4b", faint: "#2c2c2c", node: "#17434a", plot: "#232729",
    wave: "#474747", g1: "#323232", g2: "#212121", ramp: ["#1a1a1a", "#15343a", "#00707c", "#00a0b0", "#f0c95a", "#fff6d8"] },
  rust: { name: "Terracotta", bg: "#fafaf7", ink: "#4a3530", pink: "#c44e28", mark: "#c44e28", on: "#ffffff", teal: "#1f6b3a", sd: "#e3a78e", mid: "#8a6a35", gray: "#887a73", line: "#cdc4be", faint: "#eae7e4", node: "#f4dfd4", plot: "#f4efeb",
    wave: "#ddd4ce", g1: "#e5dfda", g2: "#f3f0ec", ramp: ["#fafaf7", "#f4e4da", "#e3a78e", "#c44e28", "#6e2a14", "#2a1712"] },
  mint: { name: "Mint Black", dark: true, bg: "#000000", ink: "#deeae8", pink: "#78d9ce", mark: "#78d9ce", on: "#06100f", teal: "#ab7fd8", sd: "#3c7c75", mid: "#9ab0dc", gray: "#76a39d", line: "#2f514d", faint: "#14211f", node: "#17403b", plot: "#0d1817",
    wave: "#2c4a46", g1: "#1d2e2b", g2: "#0c1413", ramp: ["#000000", "#0c2421", "#23524c", "#4fa399", "#b99ae4", "#ffffff"] },
  foobar: { name: "Studio Blue", dark: true, bg: "#101214", ink: "#e2e6ea", pink: "#51a5d5", mark: "#68b2e2", on: "#07131b", teal: "#f9b8b8", sd: "#2f6e98", mid: "#a9a6bd", gray: "#949ba3", line: "#424a52", faint: "#22262a", node: "#1f3b4e", plot: "#1a1e22",
    wave: "#3b424a", g1: "#282c31", g2: "#181b1e", ramp: ["#101214", "#122c3b", "#2a5f83", "#51a5d5", "#f9b8b8", "#ffffff"] },
  crimson: { name: "Crimson Night", dark: true, bg: "#1c162e", ink: "#f0e4e6", pink: "#dc3a52", fill: "#9c162e", mark: "#ee5a70", on: "#ffffff", teal: "#f0b3a4", sd: "#9c162e", mid: "#b8657a", gray: "#a493a6", line: "#54405a", faint: "#2c2440", node: "#5c162e", plot: "#3c162e",
    wave: "#523a52", g1: "#352b48", g2: "#241e36", ramp: ["#1c162e", "#3c162e", "#7c162e", "#c42a42", "#f0b3a4", "#ffffff"] },
  bayleef: { name: "Bayleef", bg: "#fdf6da", ink: "#2f3320", pink: "#6a9c48", fill: "#557f3b", mark: "#4c7534", on: "#fffdf0", teal: "#c2443a", low: "#e6c65c", sd: "#a3c07c", mid: "#b8a57e", gray: "#7d7452", line: "#d6c99e", faint: "#efe5c0", node: "#f8e49b", plot: "#f8edc4",
    wave: "#dfd3a8", g1: "#eadfb8", g2: "#f7eecd", ramp: ["#fdf6da", "#f8e49b", "#c2ce9c", "#6a9c48", "#3d5c2b", "#23260f"] },
  fl: { name: "FL Slate", dark: true, bg: "#2f3e47", ink: "#e6ecee", pink: "#f0a860", mark: "#f6ba72", on: "#1e1a14", teal: "#aee05a", sd: "#b87f52", mid: "#c78fa6", gray: "#a3b3ba", line: "#5a6b75", faint: "#3b4b55", node: "#4c5d67", plot: "#364650",
    wave: "#586974", g1: "#41515b", g2: "#364650", ramp: ["#2f3e47", "#3d505c", "#7d6450", "#d08a4c", "#f3c684", "#ffffff"] },
  live: { name: "Live Gray", bg: "#c2c2cb", ink: "#16161c", pink: "#00857d", fill: "#ffb60a", low: "#35a55a", mark: "#00605a", on: "#16161c", teal: "#ff9d00", sd: "#7f8ee8", mid: "#8a7a98", gray: "#54545f", line: "#93939f", faint: "#b2b2bc", node: "#d9caec", plot: "#cdcdd6",
    wave: "#a0a0ac", g1: "#adadb8", g2: "#babac4", ramp: ["#c2c2cb", "#b3d3d2", "#35b8ae", "#0a7d78", "#29404f", "#16161c"] },
  // skin: 색만이 아니라 테두리, 제목판, 버튼까지 따로 그린다 (아래 "특수 테마"의 SKINS)
  arcade: { name: "Reboot", skin: "arcade", dark: true, bg: "#0a0d10", ink: "#eef3f5", pink: "#2fc8ff", fill: "#7d5b20", mark: "#62d8ff", on: "#fff8e6", teal: "#ff62ad", low: "#1f4fd8", good: "#4fe36a", sd: "#2b86f0", mid: "#a48cff", gray: "#97a4ab", line: "#4c575d", faint: "#1b2226", node: "#1c3f52", plot: "#151d22",
    wave: "#33414a", g1: "#2c3439", g2: "#15191c", ramp: ["#070a0d", "#0b2742", "#125f9c", "#22b9ff", "#ff9acb", "#ffffff"] },
  respect: { name: "Respect", skin: "respect", dark: true, bg: "#0b0a0b", ink: "#f5f4f4", pink: "#ffb02e", fill: "#f7a21b", mark: "#ffc629", on: "#1a1000", teal: "#ff5f8f", low: "#ff5a7a", good: "#4fe36a", sd: "#ff8a4a", mid: "#ff8a4a", gray: "#aaa6a8", line: "#5a5658", faint: "#242123", node: "#4a3520", plot: "#2a2527",
    wave: "#4b474a", g1: "#2d2b2c", g2: "#141314", ramp: ["#0b0a0b", "#2a1026", "#a3214f", "#f57a26", "#ffd84a", "#ffffff"] },
  muse: { name: "New World", skin: "muse", bg: "#f7f7f7", ink: "#141213", pink: "#c8061a", fill: "#111011", mark: "#c8061a", on: "#ffffff", teal: "#12a5a8", low: "#b4b2b4", good: "#12a5a8", sd: "#6a686a", mid: "#2a2829", gray: "#6d696c", line: "#b9b5b8", faint: "#e2dfe1", node: "#f3cfd2", plot: "#eceaeb",
    wave: "#d3cfd1", g1: "#dedbdd", g2: "#ececec", ramp: ["#fbfafa", "#f6dadc", "#ee8088", "#c8061a", "#560610", "#0c0a0b"] },
  evolve: { name: "Evolve", skin: "evolve", dark: true, bg: "#0d1015", ink: "#f8f3f4", pink: "#ff2f55", fill: "#b3122f", mark: "#ffcb1f", on: "#ffffff", teal: "#6cc0ee", low: "#8c1730", good: "#ffcb1f", sd: "#ff8a2a", mid: "#ffcb1f", gray: "#a3a8b0", line: "#464c56", faint: "#1d2127", node: "#4a1020", plot: "#191d23",
    wave: "#444a54", g1: "#23272e", g2: "#13161a", ramp: ["#0a0c10", "#251019", "#7d102a", "#f02a45", "#ffbe2a", "#ffffff"] },
  endless: { name: "Endless", skin: "endless", bg: "#ffffff", ink: "#0d2a25", pink: "#ec2f66", fill: "#ec2f66", mark: "#d81f55", on: "#ffffff", teal: "#0fa588", low: "#a8d5ca", good: "#0fa588", sd: "#4f9c8c", mid: "#4f9c8c", gray: "#546b66", line: "#9fb5af", faint: "#dfe9e6", node: "#c9f0e6", plot: "#eaf3f0",
    wave: "#c3d2ce", g1: "#dcdee2", g2: "#efeff3", ramp: ["#ffffff", "#d3f3ea", "#5fd2ba", "#0e9480", "#0b3a33", "#041a16"] },
  traveler: { name: "Time Traveler", skin: "traveler", dark: true, bg: "#040907", ink: "#f4f7f5", pink: "#19d69a", fill: "#0b5a41", mark: "#ffb52e", on: "#ffffff", teal: "#12e6d8", low: "#0b5a41", good: "#ffb52e", sd: "#0f9c70", mid: "#19d69a", gray: "#93a59d", line: "#33473f", faint: "#14201b", node: "#0c3a2b", plot: "#0f1f19",
    wave: "#31443c", g1: "#1c2622", g2: "#101714", ramp: ["#020504", "#06261c", "#0b7a55", "#19d69a", "#ffd23a", "#ffffff"] },
};
const C = { ...THEMES.pink };
let K = null;  // 특수 테마일 때 그 그리는 법(SKINS의 하나), 색만 바꾸는 테마는 null
let themed = null;
const PITCH = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
const KEY = ["C", "D♭", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B♭", "B"];
const RELMIN = ["A", "B♭", "B", "C", "C♯", "D", "D♯", "E", "F", "F♯", "G", "G♯"];  // KEY와 음이 같은 단조의 으뜸음

const $ = id => document.getElementById(id);
const cv = $("c");
const view2d = cv.getContext("2d", { alpha: false });
let g = view2d;
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const bytes = s => Uint8Array.from(atob(s), c => c.charCodeAt(0));
const fmt = s => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, "0")}`;

// lists: 모든 재생목록, view: 보고 있는 목록, playing: 재생 중인 목록, songs: 화면에 보이는 줄(검색 적용)
let lists = [], lib = new Map(), view = localStorage.view, playing = localStorage.playing;
let D = null, songId = null, songs = [], jobs = {}, message = "", hot = [], volume = clamp(+(localStorage.volume ?? 80), 0, 100);

// ---------- 오디오 ----------
const DEFAULTS = { device: "", norm: "off", restore: false, follow: true, vuMin: -48, specSpeed: 165, specRange: "20-20000", prefetch: true, onTop: false, theme: "pink", beatTail: true, beatPulse: true, beatGlow: true, keys: {}, cols: null };
let S = { ...DEFAULTS, theme: localStorage.theme ?? "pink" };
function setting(k, v) {
  S[k] = v; wake();
  saving = saving.then(() => post("/api/settings", S)).catch(() => toast("Couldn't save settings."));  // 잇달아 바꿔도 순서대로 저장한다
}
let saving = Promise.resolve();
// 소리는 프로그램(engine.py)이 직접 내보낸다. 여기서는 명령을 보내고, 돌아온 위치를 시계로 이어 지금 들리는 시점을 안다
class Player extends EventTarget {
  paused = true; ended = false; live = false; key = 0; id = null; seq = -1; command = null;
  #pos = 0; #at = 0; #line = Promise.resolve(); #busy = 0; #want = {};
  get currentTime() { return this.paused || !this.live ? this.#pos : this.#pos + (performance.now() - this.#at) / 1000; }
  set currentTime(t) { this.#set(t); this.ended = false; this.#fire("seeking"); this.#last("seek", { pos: t }).then(() => this.#fire("seeked")); }
  #set(t) { this.#pos = t; this.#at = performance.now(); }
  #fire(e) { this.dispatchEvent(new Event(e)); }
  // 명령은 누른 순서대로 하나씩 보낸다. 앞선 상태가 늦게 와서 화면이 되돌아가지 않게, 보내는 동안 온 소식은 버린다
  send(body) {
    this.#busy++;
    return this.#line = this.#line.then(() => post("/api/player", body)).catch(() => null).then(r => { this.#busy--; if (r && !this.#busy) this.#take(r); return r; });
  }
  #last(op, body) {  // 끌고 있는 동안처럼 잇달아 오면 마지막 것만
    const first = !this.#want[op];
    this.#want[op] = body;
    if (!first) return this.#line;
    this.#busy++;
    return this.#line = this.#line.then(() => { const b = this.#want[op]; delete this.#want[op]; return post("/api/player", { op, ...b }); }).catch(() => null).then(r => { this.#busy--; if (r && !this.#busy) this.#take(r); return r; });
  }
  open(id, pos, play) { return this.send({ op: "open", id, pos, play }); }
  volume(value) { this.#last("volume", { value }); }
  play() { if (this.ended) this.#set(0); this.#at = performance.now(); this.paused = this.ended = this.live = false; this.#fire("play"); return this.send({ op: "resume" }); }
  pause() { if (this.paused) return; this.#set(this.currentTime); this.paused = true; this.#fire("pause"); return this.send({ op: "pause" }); }
  #take(st) {
    const moved = st.key !== this.key, was = { paused: this.paused, ended: this.ended, error: this.error };
    this.seq = st.seq; this.key = st.key; this.id = st.id; this.error = st.error;
    if (st.note && st.note !== this.note) toast(st.note, 8000);
    this.note = st.note;
    if (this.command && st.command[0] !== this.command[0]) setTimeout(() => ACTIONS[st.command[1]]?.[2]());
    this.command = st.command;
    if (!st.key) return;
    const off = st.pos - this.currentTime;
    this.#set(moved || !st.live || !this.live || this.paused || Math.abs(off) > 0.05 ? st.pos : this.currentTime + off * 0.2);
    this.paused = !st.playing; this.live = st.live; this.ended = st.ended;
    if (moved && st.auto) went(st.id);
    if (was.paused !== this.paused) this.#fire(this.paused ? "pause" : "play");
    if (st.ended && !was.ended) this.#fire("ended");
    if (st.error && st.error !== was.error) broke(st.error);
    this.#fire("timeupdate"); plan();
  }
  async watch() {
    for (;;) {
      try {
        const st = await (await fetch(`/api/player?seq=${this.seq}`)).json();
        if (!this.#busy && st.seq >= this.seq) this.#take(st); else await sleep(20);
      } catch { await sleep(1000); }
    }
  }
}
const audio = new Player();
function setVolume(v) {
  volume = clamp(Math.round(v), 0, 100);
  localStorage.volume = volume;
  audio.volume((volume / 100) ** 2);
}
// 미터가 쓸 소리. 들리기 2초쯤 전에 미리 받아 두었다가, 지금 들리는 표본이 [end - 1]이 되게 꺼낸다. 음량 조절 전 신호다
const TAPE = 1 << 20, tapeL = new Float32Array(TAPE), tapeR = new Float32Array(TAPE), bufL = new Float32Array(8192), bufR = new Float32Array(8192), end = 8192;
const tape = { key: 0, rate: 48000, from: 0, to: 0, busy: false, wait: 0 };
async function pull() {
  const key = audio.key;
  tape.busy = true;
  try {
    const b = await (await fetch(`/api/wave?key=${key}&from=${tape.key === key ? tape.to : -1}`)).arrayBuffer(), [rate, at] = new Int32Array(b, 0, 2), d = new Int16Array(b, 8);
    if (key !== audio.key) return;
    if (!d.length) { tape.wait = performance.now() + 60; return; }
    if (tape.key !== key || at !== tape.to) { tape.key = key; tape.rate = rate; tape.from = at; }
    for (let i = 0, n = at; i < d.length; i += 2, n++) { tapeL[n % TAPE] = d[i] / 32768; tapeR[n % TAPE] = d[i + 1] / 32768; }
    tape.to = at + d.length / 2; tape.from = Math.max(tape.from, tape.to - TAPE);
  } catch { tape.wait = performance.now() + 1000; } finally { tape.busy = false; }
}
function listen() {
  const now = Math.floor(audio.currentTime * tape.rate), mine = tape.key === audio.key;
  if (!audio.paused && !tape.busy && performance.now() > tape.wait && (!mine || tape.to - now < 0.8 * tape.rate)) pull();
  for (let i = 0, n = now - 8192; i < 8192; i++, n++) { const on = !audio.paused && mine && n >= tape.from && n < tape.to; bufL[i] = on ? tapeL[n % TAPE] : 0; bufR[i] = on ? tapeR[n % TAPE] : 0; }
}
async function toggle() {
  if (!D) return songs.length ? playRow(cursor ?? songs[0].id) : open_("files");
  audio.paused ? audio.play() : audio.pause();
}
const stop = () => { audio.pause(); levStop(); if (D) audio.currentTime = 0; };
const seek = t => { if (D) audio.currentTime = clamp(t, 0, D.dur - 0.05); };

// ---------- 서버 ----------
const post = async (path, body = {}, signal) => { const r = await fetch(path, { signal, method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) }); return { status: r.status, ...(await r.json()) }; };
const tracks = n => n + (n === 1 ? " track" : " tracks");
const sleep = ms => new Promise(r => setTimeout(r, ms));
let toastAt = 0;
const toast = (m, ms = 4000) => { message = m; toastAt = performance.now() + ms; wake(); setTimeout(wake, ms + 50); };

let rev = 0, tick = -1, scan = { seq: 0 }, polling = false, filter = "";
const listOf = id => lists.find(l => l.id === id) ?? lists[0];
const full = () => listOf(view).ids.map(i => lib.get(i)).filter(Boolean);
const playSongs = () => (listOf(playing)?.ids ?? []).map(i => lib.get(i)).filter(Boolean);
function applyView() {
  const words = filter.toLowerCase().split(/\s+/).filter(Boolean);
  songs = full().filter(s => { const t = [s.title, s.artist, s.album, s.path?.split("\\").pop() ?? ""].join("\n").toLowerCase(); return words.every(w => t.includes(w)); });
  const ids = new Set(songs.map(s => s.id));
  sel = new Set([...sel].filter(i => ids.has(i)));
  if (!ids.has(cursor)) cursor = null;
  scroll = clamp(scroll, 0, maxScroll());
}
async function refresh(wait) {  // wait: 바뀐 것이 생길 때까지 서버가 답을 미룬다
  let j;
  try { j = await (await fetch(`/api/state?rev=${rev}${wait ? "&tick=" + tick : ""}`)).json(); }
  catch { toast("Internal server stopped. Please restart Toneko.", 1e9); return false; }
  if (j.tick < tick) return true;  // 먼저 보낸 요청의 늦은 답
  if (j.tick !== tick) wake();
  tick = j.tick; jobs = j.jobs;
  if (j.songs) {
    lib = new Map(j.songs.map(s => [s.id, s])); lists = j.lists; rev = j.rev;
    view = listOf(view).id;
    if (listOf(playing).id !== playing) { playing = listOf(playing).id; seat = 0; }
    queue = queue.filter(i => lib.has(i)); history = history.filter(i => lib.has(i)); planned = null;
    applyView();
  }
  const ended = j.scan.seq > scan.seq;
  scan = j.scan;
  if (scan.busy) toast(`Reading ${scan.done} / ${scan.found}`, 1500);
  else if (ended) {
    const rest = [scan.dup && `${scan.dup} already in list`, scan.failed && `${scan.failed} unreadable`].filter(Boolean).join(", ");
    toast(scan.error ? "Couldn't add: " + scan.error : scan.added || rest ? `Added ${tracks(scan.added)}` + (rest ? ` (${rest})` : "") : "No music files found.", 6000);
    if (scan.first) {
      if (scan.list && scan.list !== view && scan.play) showList(scan.list);
      if (scan.added && scan.list === view) select(scan.first);
      if (scan.play) playRow(scan.first);
    }
  }
  return true;
}
async function poll() {
  if (polling) return;
  polling = true;
  for (;;) await sleep(await refresh(true) ? 60 : 3000);  // 분석 진행률처럼 잦은 변화는 한데 모아 받는다
}
async function add(path, body) {
  const before = { list: view, ids: full().map(s => s.id) };
  const r = await post(path, { list: view, ...body });
  if (r.count) { if (body.kind !== "playlist") remember(before); else { await refresh(); showList(r.list); } scan.busy = true; poll(); }
  return r.count;
}
// files, folder: 추가 / replace: 목록을 새로 채우고 재생 / playlist: m3u를 새 목록으로
let choosing = false;  // 선택 창이 떠 있는 동안 또 열지 않는다
async function open_(kind) {
  if (choosing) return;
  choosing = true;
  try { return await add("/api/open", { kind, play: kind === "replace" }); } finally { choosing = false; }
}

// ---------- 창 제목 ----------
// 재생 중이거나 일시정지한 곡을 보여 준다. 정지했거나 켠 뒤 아직 재생하지 않았으면 이름만 남긴다
let started = false, titleTimer, shownTitle = "Toneko";
function syncTitle() {
  clearTimeout(titleTimer);
  titleTimer = setTimeout(() => {  // 곡이 바뀌는 순간에 깜빡이지 않게 잠깐 기다린다
    const s = lib.get(songId), on = s && started && !audio.ended && (!audio.paused || audio.currentTime > 0);
    const t = on ? `${s.artist ? s.artist + " - " : ""}${s.title} // Toneko` : "Toneko";
    if (t !== shownTitle) { document.title = shownTitle = t; post("/api/title", { title: t }); }
  }, 250);
}
audio.addEventListener("play", () => { started = true; });
for (const e of ["play", "pause", "ended", "seeked"]) audio.addEventListener(e, syncTitle);

// ---------- 곡 불러오기 ----------
let loadTurn = 0, loadStop = null, loading = null, history = [];
const EMPTY = { pending: true, beats: [0, 1], lufs: { m: [], s: [], i: null, peak: null }, wave: [], drums: [], dots: [], lr: [], lows: [], highs: [] };
const playRow = id => { playing = localStorage.playing = view; return load(id, true); };
let skipBad = false;  // 자동으로 넘어가다 못 여는 곡을 만나면 건너뛴다
async function load(id, autoplay, back, pos = 0) {
  const turn = ++loadTurn;
  loading = id; planned = null; skipBad = false;
  const r = await audio.open(id, pos, autoplay);
  if (turn !== loadTurn) return;
  loading = null; skipBad = autoplay && back === "next";
  if (!r || r.failed) { audio.pause(); return broke(r?.failed ?? "internal server error", id); }
  show(id, back);
}
function broke(why, id = songId) {
  toast("Can't play: " + why, 8000);
  if (skipBad) { skipBad = false; const n = follow(1, id); if (n && n !== id) load(n, true, "next"); }
}
// 엔진이 끊김 없이 다음 곡으로 넘어갔다
function went(id) {
  if (loading) return;
  const queued = queue[0] === id;
  if (queued) queue.shift();
  if (id === songId && mode === "track" && !queued) { levAt = null; return; }
  show(id, "next");
}
// 지금 곡이 끝나면 이어질 곡을 엔진에 미리 알려 준다. 바뀌었을 때만 보낸다
let told = "";
function plan() {
  if (!songId || loading || audio.id !== songId) return;
  const id = stopAfter ? null : mode === "track" && !queue.length ? songId : follow(1), now = audio.key + " " + id;
  if (now !== told) { told = now; audio.send({ op: "follow", id }); }
}
async function show(id, back) {
  const turn = ++loadTurn, live = () => turn === loadTurn;
  loadStop?.abort();  // 앞서 고른 곡을 기다리던 요청은 끊는다. 한 번에 여섯 개까지만 보낼 수 있어, 남겨 두면 재생 명령이 줄을 선다
  const { signal } = loadStop = new AbortController(), ask = body => post("/api/prepare", { id, ...body }, signal).catch(e => { if (live()) throw e; return { cancelled: true }; });
  if (songId && songId !== id && back !== true) { history.push(songId); if (history.length > 200) history.shift(); }
  const turned = !songId ? 0 : back === true ? -1 : 1;  // 커버가 도는 방향. 켤 때는 돌지 않는다
  D = { ...EMPTY, dur: lib.get(id)?.dur ?? 0 }; songId = id; spec = null; bars.fill(0); peaks.fill(0); wake(); syncTitle();
  played.add(id); planned = null; plan();
  loadLevels(id, signal); loadCover(id, turned, signal);
  if (S.follow && view === playing && songs.some(v => v.id === id)) select(id);
  localStorage.song = id;
  // 소리는 벌써 나고 있다. 분석이 되는 대로 스펙트로그램, 나머지 패널 순서로 채운다
  let r = await ask({ start: true });
  while (live() && !r.ready && !r.playable && !r.error && !r.cancelled) r = await ask({ wait: "playable" });
  if (!live()) return;
  if (r.ready || r.playable) { D = { ...D, dur: r.dur }; loadSpec(id); wake(); }
  while (live() && !r.ready && !r.error && !r.cancelled) r = await ask({ wait: "ready" });
  if (!live()) return;
  if (!r.ready) { toast("Analysis failed: " + (r.error ?? "cancelled"), 8000); return; }
  const d = await getData(id);
  if (!live()) return;
  D = d; wake();
  if (!audio.paused && S.prefetch) { const n = follow(1); if (n && n !== id) { post("/api/prepare", { id: n, start: true, bg: true }); fetch(`/library/${n}/cover.jpg`).catch(() => {}); } }  // 다음 곡 미리 분석
}

async function getData(id) {
  const d = await (await fetch(`/library/${id}/data.json`)).json();
  d.wave = bytes(d.wave); d.dots = bytes(d.dots); d.lr = bytes(d.lr); d.lows = bytes(d.lows); d.highs = bytes(d.highs);
  d.key = mainKey(d);
  return d;
}

// 곡 전체의 키 하나. 구간마다 찾은 키 가운데 가장 오래 이어지는 것을 고르고, 장조인지 단조인지도 그 안에서 긴 쪽으로 정한다
function mainKey(d) {
  const sum = Array.from({ length: 12 }, () => [0, 0]), at = i => timeAt(i, d.beats);
  d.keys.forEach(([a, k, minor], i) => { sum[k][+minor] += at(d.keys[i + 1]?.[0] ?? d.beats.length - 1) - at(a); });
  const all = sum.map(v => v[0] + v[1]), k = all.indexOf(Math.max(...all)), minor = sum[k][1] > sum[k][0];
  return { name: (minor ? RELMIN : KEY)[k], scale: minor ? "minor" : "major" };
}

// ---------- 박자 직접 고치기 ----------
// 누르는 즉시 화면의 박자선을 바꾸고, 잠시 뒤 새 마디에 맞춰 코드 등을 뒤에서 다시 분석한다. 소리는 끊기지 않는다
let fixing = Promise.resolve(), fixTimer = 0;
const isFixed = () => !!D?.fix && (D.fix[0] !== 0 || D.fix[1] !== 0);
const FIXED = { later: "Downbeat moved 1 beat later", earlier: "Downbeat moved 1 beat earlier", later16: "Downbeat moved 1/16 bar later", earlier16: "Downbeat moved 1/16 bar earlier", half: "Tempo halved", double: "Tempo doubled", reset: "Automatic beats restored" };
function fixBeats(op) { return fixing = fixing.then(() => fixNow(op)).catch(e => toast("Couldn't change beats: " + e.message)); }
async function fixNow(op) {
  if (!D || D.pending) return toast(D ? "Please wait until the analysis is done." : "Play a track first.");
  const id = songId, r = await post("/api/beats", { id, op });
  if (r.error) return toast(r.error);
  if (songId === id && !D.pending) D = { ...regrid(D, r.beats), fix: r.fix, bpm: r.bpm };
  toast(`${FIXED[op]} · ${r.bpm} BPM · saved for this track`);
  clearTimeout(fixTimer);
  fixTimer = setTimeout(() => reanalyze(id), 1200);  // 여러 번 누르면 마지막 것만 분석
}
async function reanalyze(id) {
  let r = await post("/api/prepare", { id, start: true, bg: true });
  while (!r.ready && !r.error && !r.cancelled) r = await post("/api/prepare", { id, wait: "ready" });
  if (r.error) return toast("Analysis failed: " + r.error, 8000);
  if (r.cancelled) return songId === id && !D.pending ? reanalyze(id) : undefined;  // 분석하는 사이 또 고쳤다
  if (songId !== id || D.pending) return;
  const d = await getData(id);
  if (songId === id && !D.pending && String(d.fix) === String(D.fix)) D = d;
}
function regrid(d, beats) {  // 박 번호로 적힌 결과를 시각 기준으로 새 박자에 옮긴다
  const old = d.beats, to = i => beatAt(timeAt(i, old), beats), slot = i => Math.round(4 * to(i / 4)), n = old.length * 4 - 5;
  const src = Array.from({ length: (beats.length - 1) * 4 }, (_, j) => clamp(Math.floor(4 * beatAt(timeAt((j + 0.5) / 4, beats), old)), 0, n)), pick = a => Uint8Array.from(src, i => a[i]);
  const dots = new Uint8Array(src.length * 26);
  src.forEach((i, j) => dots.set(d.dots.subarray(i * 26, i * 26 + 26), j * 26));
  return { ...d, beats, dots, lr: pick(d.lr), lows: pick(d.lows), highs: pick(d.highs),
    drums: d.drums.map(v => [slot(v[0]), v[1]]) };
}

// ---------- 재생 순서 (foobar2000과 같은 다섯 가지) ----------
const MODES = [["default", "DEFAULT"], ["repeat", "REPEAT"], ["track", "REPEAT 1"], ["random", "RANDOM"], ["shuffle", "SHUFFLE"]];
let stopAfter = false;
let mode = MODES.some(m => m[0] === localStorage.mode) ? localStorage.mode : "default", queue = [], planned = null, played = new Set();
const setMode = m => { mode = localStorage.mode = m; planned = null; played = new Set(songId ? [songId] : []); };
let seat = 0;  // 재생 중인 곡이 있던 자리. 그 곡을 목록에서 빼도 처음으로 가지 않고 그 자리에서 이어 간다
function sit(songs, id) { const i = songs.findIndex(s => s.id === id); if (i >= 0) seat = i; return i; }
function follow(n, from = loading ?? songId) {  // 다음(n=1) 곡의 id. 대기열이 항상 먼저
  if (queue.length) return queue[0];
  const songs = playSongs(), at = sit(songs, from), i = at < 0 ? seat - 1 : at, len = songs.length;
  if (!len) return null;
  if (mode === "random" || mode === "shuffle") {
    if (planned && planned !== from && songs.some(s => s.id === planned)) return planned;
    let pool = songs.filter(s => s.id !== from && (mode === "random" || !played.has(s.id)));
    if (!pool.length) { played = new Set([from]); pool = songs.filter(s => s.id !== from); }
    return planned = pool.length ? pool[Math.floor(Math.random() * pool.length)].id : from;
  }
  return songs[i + n]?.id ?? (mode === "repeat" ? songs[0].id : null);
}
function next(auto) {
  if (auto && stopAfter) { stopAfter = false; stop(); return; }
  if (auto && mode === "track" && !queue.length) { audio.play(); return; }
  const id = follow(1);
  if (queue.length) queue.shift();
  if (id) load(id, true, "next"); else if (auto) levStop();
}
function prev() {
  if ((mode === "random" || mode === "shuffle") && history.length) return load(history.pop(), true, true);
  const songs = playSongs(), at = sit(songs, loading ?? songId), i = at < 0 ? seat : at, id = songs[i - 1]?.id ?? (mode === "repeat" ? songs.at(-1)?.id : null);
  if (id) load(id, true, true);
}
audio.addEventListener("ended", () => next(true));

// ---------- 목록 편집 ----------
let sel = new Set(), cursor = null, anchor = null, undo = [], redo = [], sorted = null;
function select(id, e = {}) {
  const at = i => songs.findIndex(s => s.id === i);
  if (e.shiftKey && anchor && at(anchor) >= 0) {
    const [a, z] = [at(anchor), at(id)].sort((x, y) => x - y);
    if (!e.ctrlKey) sel.clear();
    songs.slice(a, z + 1).forEach(s => sel.add(s.id));
  } else if (e.ctrlKey) { sel.has(id) ? sel.delete(id) : sel.add(id); anchor = id; }
  else { sel = new Set([id]); anchor = id; }
  cursor = id; showRow(id);
}
function remember(before) { undo.push(before); if (undo.length > 50) undo.shift(); redo = []; }
async function putList(list, ids) {
  const r = await post("/api/order", { list, ids, rev });
  if (r.status === 409) { await refresh(); toast("The list was changing. Please try again."); return false; }
  await refresh();
  return true;
}
async function setOrder(list, label) {
  const before = { list: view, ids: full().map(s => s.id) };
  if (await putList(view, list.map(s => s.id))) { remember(before); if (label) toast(label); }
}
async function travel(from, to, label) {  // 실행 취소 / 다시 실행
  const u = from.pop();
  if (!u) return;
  if (!lists.some(l => l.id === u.list)) return travel(from, to, label);
  if (u.list !== view) showList(u.list);
  const now = { list: view, ids: full().map(s => s.id) }, other = u.also && lists.find(l => l.id === u.also.list);
  if (other) now.also = { list: other.id, ids: [...other.ids] };
  sorted = null;
  if (await putList(u.list, u.ids) && (!other || await putList(other.id, u.also.ids))) { to.push(now); toast(label); } else from.push(u);
}
function removeSongs(ids) {
  if (!ids.size) return;
  const i = songs.findIndex(s => ids.has(s.id));
  setOrder(full().filter(s => !ids.has(s.id)), `Removed ${tracks(ids.size)}` + (keyOf("undo") ? ` · ${keyOf("undo")} to undo` : "")).then(() => { const n = songs[Math.min(i, songs.length - 1)]; if (n && !sel.size) select(n.id); });
}
function sortBy(key, dir = sorted?.key === key ? -sorted.dir : 1) {
  const cmp = new Intl.Collator(undefined, { numeric: true, sensitivity: "base" }).compare;
  const f = { title: (a, b) => cmp(a.title, b.title), artist: (a, b) => cmp(a.artist || "\uffff", b.artist || "\uffff") || cmp(a.album, b.album) || cmp(a.track, b.track), album: (a, b) => cmp(a.album || "\uffff", b.album || "\uffff") || cmp(a.disc, b.disc) || cmp(a.track, b.track), dur: (a, b) => a.dur - b.dur, ext: (a, b) => cmp(a.ext, b.ext), kbps: (a, b) => a.kbps - b.kbps, path: (a, b) => cmp(a.path ?? "", b.path ?? "") }[key];
  sorted = { key, dir };
  setOrder(full().sort((a, b) => dir * f(a, b)));
}
function shuffleList() { const a = full(); for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; } sorted = null; setOrder(a, "List shuffled"); }
function removeDuplicates() {  // 같은 파일은 애초에 한 번만 들어가므로, 제목·아티스트·길이가 같은 곡을 찾는다
  const seen = new Set(), out = new Set();
  for (const s of full()) { const k = [s.title, s.artist, Math.round(s.dur)].join("\n").toLowerCase(); seen.has(k) ? out.add(s.id) : seen.add(k); }
  out.size ? removeSongs(out) : toast("No duplicates found.");
}
async function removeDead() { const r = await post("/api/dead", { list: view }); r.ids.length ? removeSongs(new Set(r.ids)) : toast("No missing files."); }
function toQueue(ids) { for (const s of songs) if (ids.has(s.id)) queue.push(s.id); planned = null; toast(`Queue: ${tracks(queue.length)}`); }
const reveal = async id => { const r = await post("/api/reveal", { id }); if (r.error) toast(r.error); };

// 잘라내기, 복사, 붙여넣기. 다른 프로그램에는 "아티스트 - 제목" 글자로 붙는다
let copied = [];
function copyTracks(cut) {
  const pick = picked();
  if (!pick.length) return;
  copied = pick.map(s => s.id);
  navigator.clipboard?.writeText(pick.map(s => (s.artist ? s.artist + " - " : "") + s.title).join("\r\n")).catch(() => {});
  cut ? removeSongs(new Set(copied)) : toast(`Copied ${tracks(copied.length)}`);
}
async function pasteTracks() {  // 커서가 있는 곡 다음에. 같은 목록에 이미 있는 곡은 그 자리로 옮긴다
  if (!copied.length) return;
  const was = [...listOf(view).ids], i = filter ? -1 : was.indexOf(cursor), rest = a => a.filter(id => !copied.includes(id));
  if (!await putList(view, i < 0 ? [...rest(was), ...copied] : [...rest(was.slice(0, i + 1)), ...copied, ...rest(was.slice(i + 1))])) return;
  remember({ list: view, ids: was }); sorted = null; sel = new Set(copied);
  toast(`Pasted ${tracks(copied.length)}`);
}

// ---------- 재생목록 여러 개 ----------
const turnList = n => showList(lists.at((lists.findIndex(l => l.id === view) + n) % lists.length).id);
function showList(id) {
  view = localStorage.view = listOf(id).id;
  sel.clear(); cursor = null; sorted = null; scroll = 0;
  closeSearch(); applyView();
  if (view === playing && songId) showRow(songId);
}
async function newList(ids = []) {
  const name = await ask("New playlist", "", "Playlist");
  if (name == null) return;
  const r = await post("/api/lists", { op: "new", name, ids });
  await refresh(); showList(r.list);
}
async function renameList() { const name = await ask("Rename playlist", "", listOf(view).name); if (name) { await post("/api/lists", { op: "rename", list: view, name }); refresh(); } }
async function deleteList() {
  const l = listOf(view);
  if (l.ids.length && !await ask("Delete playlist", `Delete "${l.name}" (${tracks(l.ids.length)})? This can't be undone.\nYour music files will not be deleted.`)) return;
  const r = await post("/api/lists", { op: "delete", list: view });
  await refresh(); showList(r.list);
}
async function exportList() { const r = await post("/api/export", { list: view }); if (r.name) toast(`Saved ${tracks(r.count)} to ${r.name}`); }

// value가 없으면 확인 창(true/false), 있으면 입력 창(문자열/null)
function ask(title, body, value) {
  const d = $("ask"), input = d.querySelector("input");
  d.querySelector("h2").textContent = title; d.querySelector("p").textContent = body;
  input.hidden = value === undefined; input.value = value ?? "";
  d.returnValue = ""; d.showModal();
  // Enter는 첫 번째 버튼(취소)을 누르므로 직접 확인으로 돌린다
  input.onkeydown = e => { if (e.key === "Enter" && !e.isComposing) { e.preventDefault(); d.close("ok"); } };
  if (value === undefined) d.querySelector(".main").focus(); else input.select();
  return new Promise(done => { d.onclose = () => { const ok = d.returnValue === "ok"; done(value === undefined ? ok : ok ? input.value.trim() : null); }; });
}

// ---------- 그리기 도구 ----------
// sign: 제목과 이름표, 큰 숫자. 특수 테마에서는 곡 이름 같은 내용과 다른 글꼴을 쓴다
const font = (px, bold, sign) => { g.font = K ? K.font(px, bold, sign) : `${bold ? "700 " : ""}${px}px DJV, "Malgun Gothic", monospace`; };
function text(s, x, y, px, color, { bold = false, align = "left", sp = 0, max, wide, face, sign = sp > 0 } = {}) {  // face: 글꼴을 직접 정한다, wide: 특수 테마의 큰 글자. 옆으로 넓히는 테마도 있다
  if (wide && K) { const k = K.wide ? wide : 1; g.save(); g.translate(x, y); g.scale(k, 1); text(s, 0, 0, px, color, { bold, align, sp, face, max: max && max / k, sign: true }); g.restore(); return; }
  if (bold && K?.thinHangul && !sign && /[\u3131-\uD7A3]/.test(s)) bold = false;
  if (face) g.font = face; else font(px, bold, sign);
  g.fillStyle = color; g.textAlign = align; g.letterSpacing = sp + "px"; g.textBaseline = "alphabetic";
  g.fillText(s, x, y, max);
  g.letterSpacing = "0px";
}
const rect = (x, y, w, h, c) => { g.fillStyle = c; g.fillRect(x, y, w, h); };
function line(x1, y1, x2, y2, c, w = 1) { g.strokeStyle = c; g.lineWidth = w; g.beginPath(); g.moveTo(x1, y1); g.lineTo(x2, y2); g.stroke(); }
function dot(x, y, r, c) { g.fillStyle = c; g.beginPath(); g.arc(x, y, r, 0, 7); g.fill(); }
function clip(x, y, w, h, fn) { g.save(); g.beginPath(); g.rect(x, y, w, h); g.clip(); fn(); g.restore(); g.globalAlpha = 1; }
// 화면은 두 번에 나눠 그린다. still: 바뀌지 않는 부분(한 장으로 그려 두고 쓴다), live: 소리를 따라 움직이는 부분
let still = true, live = true;
const head = (n, name, x, y) => {
  if (!still) return;
  if (K) return K.head(n, name, x, y);
  text(n, x, y, 14, C.mark, { bold: true, sp: 1 }); text(name, x + 36, y, 14, C.ink, { bold: true, sp: 1.5 });
};
const stat = (label, val, x, y, max) => { if (K?.stat) return K.stat(label, val, x, y, max); if (still) text(label, x, y, 13, K?.label ?? C.gray, { sp: 1.5 }); if (live) text(val, x, y + 28, 20, K?.lamp(label) ?? C.ink, { max, bold: !!K, wide: 1.1 }); };
// 숫자 한 줄: 첫 칸은 a, 마지막 칸은 z에 두고 이름 글자 사이의 빈칸이 모두 같게 놓는다 (13px 한 글자 = 9.327, 마지막 글자 뒤 1.5는 뺀다)
function stats(a, z, y, list) {
  const wide = list.map(v => v[0].length * 9.327 - 1.5), space = (z - a - wide.slice(0, -1).reduce((p, w) => p + w, 0)) / (list.length - 1);
  list.forEach(([label, val, max], i) => { stat(label, val, a, y, max); a += wide[i] + space; });
}
function fit(s, w) {  // 현재 글꼴 기준으로 넘치면 …로 줄인다
  if (g.measureText(s).width <= w) return s;
  let lo = 0, hi = s.length;
  while (lo < hi) { const m = (lo + hi + 1) >> 1; g.measureText(s.slice(0, m) + "…").width <= w ? lo = m : hi = m - 1; }
  return s.slice(0, lo) + "…";
}
const mix = (a, b, t) => a.map((v, i) => Math.round(v + (b[i] - v) * t));
const hit = (x, y, w, h, fn, drag) => hot[hot.push({ x, y, w, h, fn, drag }) - 1];

// ---------- 특수 테마 ----------
// 색만이 아니라 테두리, 버튼, 글꼴까지 바꾸는 테마. 패널과 글자의 자리는 다른 테마와 똑같이 두고, 비어 있는 틈에만 테두리를 두른다
// 새로 만들 때: 버튼과 표시창은 frames()의 테두리 안쪽에 3 이상 여유를 두고 들어가야 한다
const shade = (y0, y1, ...c) => { const v = g.createLinearGradient(0, y0, 0, y1); c.forEach((s, i) => v.addColorStop(i / (c.length - 1), s)); return v; };
const across = (x0, x1, ...c) => { const v = g.createLinearGradient(x0, 0, x1, 0); c.forEach((s, i) => v.addColorStop(i / (c.length - 1), s)); return v; };
const metal = (y0, y1) => shade(y0, y1, "#f4f7f8", "#b3bcc1", "#7d868b", "#4a5157", "#6d767b");
function plate(x0, y0, x1, y1, [a, b, c, d], r = 5) {  // 네 귀를 왼쪽 위부터 시계 방향으로 비스듬히 깎은 판
  const p = [[x0 + a, y0], [x1 - b, y0], [x1, y0 + b], [x1, y1 - c], [x1 - c, y1], [x0 + d, y1], [x0, y1 - d], [x0, y0 + a]].filter(([x, y], i, all) => { const q = all[(i + 7) % 8]; return x !== q[0] || y !== q[1]; });
  g.beginPath(); g.moveTo((p[0][0] + p[1][0]) / 2, (p[0][1] + p[1][1]) / 2);
  for (let i = 1; i <= p.length; i++) g.arcTo(...p[i % p.length], ...p[(i + 1) % p.length], r);
  g.closePath();
}
const edge = () => GR === GM ? 18 : 15;
// 메뉴, 검색, NEXT. 버튼과 글자의 가운데(32)에 맞춘다
const topFrames = () => [[GL - 18, 12, LR + 18, 52], [GM - 18, 12, MR + edge(), 52], [GR - edge(), 12 + NY, GE + 18, 52 + NY]];
// BEAT, PLAYLIST, METER, SPECTROGRAM, METADATA, DOTS. 다섯째 값은 크게 깎을 귀
const frames = () => [
  [GL - 18, 60, LR + 18, 942 + LB, [0, 1, 0, 0]],
  [GM - 18, 60 + PT, MR + edge(), 440 + PT + R1, [0, 0, 0, 1]],
  [GR - edge(), 60 + MT, GE + 18, 440 + MT + RM, [0, 1, 1, 0]],
  [GM - 18, SY - 20, GE + 18, SY + 98 + SH, [0, 1, 1, 0]],
  [QX - 18, QT - 20, QX + QW + (QX === GM ? edge() : 18), QT + 83.5 + 5 * QG, [0, 1, 0, 0]],
  [DX - (DX === GR ? edge() : 18), DT - 20, DE + 18, DT + DH + 101.5, [0, 1, 1, 0]],
];
const deck = () => [GL - 18, 953 + LB, LR + 18, 1078 + LB], slots = () => [[433, 963 + LB, LR + 9, 991 + LB], [GL - 9, 1004 + LB, LR + 9, 1064 + LB]];  // 재생 버튼 자리와 그 안의 표시창 둘
const stage = { c: null, lamp: null, of: "" };  // 바탕과 테두리를 한 번만 그려 둔 그림
function drawStage() {
  const of = [cv.width, cv.height, innerWidth, themed, K.backdrop && cover && coverOf].join(), main = g;
  if (stage.of !== of) {
    (stage.c ??= document.createElement("canvas")).width = cv.width; stage.c.height = cv.height;
    clearTo(stage.c.getContext("2d", { alpha: false })); K.paint(-ox / scale, -oy / scale, innerWidth / scale, innerHeight / scale);
    stage.lamp = null; K.paintLamp?.(); g = main; stage.of = of;
  }
  g.save(); g.setTransform(1, 0, 0, 1, 0, 0); g.drawImage(stage.c, 0, 0); g.restore();
}

// Reboot: 은색 금속 테두리와 파란 제목판
function streaks() {  // 천장의 조명. 창 위쪽에만 걸친다
  const x0 = -ox / scale, w = innerWidth / scale, mid = x0 + w / 2;
  g.lineCap = "round";
  for (let i = 0; i < 34; i++) {
    const v = Math.sin(i * 127.1 + 11.7) * 43758.5453, u = v - Math.floor(v), a = Math.PI * (0.27 + 0.46 * u);
    g.strokeStyle = i % 3 ? "#1ca6ff" : "#a5ebff"; g.lineWidth = 4; g.beginPath(); g.ellipse(mid, -w * 0.21 + (i % 8) * 11, w * 0.78, w * 0.21, 0, a, a + 0.02 + 0.03 * ((u * 7) % 1)); g.stroke();
  }
  g.lineCap = "butt";
}
const LAMP = { MOMENTARY: "#2ce89a", INTEGRATED: "#2ce89a", "RMS MAX": "#ff77b8", KEY: "#f5d32a", SCALE: "#f5d32a", TEMPO: "#ff77b8", TRACK: "#62d8ff" };
const arcade = {
  wide: true, thinHangul: true,  // 한글은 고정폭 굴림. 굵게 하면 획이 뭉개진다
  font: (px, bold, sign) => `${bold ? "700 " : ""}${px}px ${sign ? "Bahnschrift, " : ""}DJV, GulimChe, "Malgun Gothic", monospace`,
  ink: "#ffffff", halo: "#bfe9ff", arcs: ["#ffa24a", "#2fc8ff", "#ff62ad"], label: "#ffa24a", keyInk: LAMP.KEY, boxInk: "#9ccfe4", rule: "#2a343a", lamp: k => LAMP[k], meta: () => "#ffa24a", bar: () => C.pink,
  head(n, name, x, y) {
    const in_ = x === GR && GR !== GM ? 12 : 15, l = x - in_, t = y - 17, w = 78 + in_ + name.length * 12;
    g.beginPath(); g.moveTo(l, t + 4); g.lineTo(l + 4, t); g.lineTo(l + w - 34, t); g.lineTo(l + w - 24, t + 8); g.lineTo(l + w, t + 8); g.lineTo(l + w, t + 24); g.lineTo(l, t + 24); g.closePath();
    g.fillStyle = shade(t, t + 24, "#2f8ec4", "#14587f", "#0c3249"); g.fill(); g.strokeStyle = "#5cbce8aa"; g.lineWidth = 1; g.stroke();
    text(n, x, y, 14, "#9fe8ff", { bold: true, wide: 1.2 }); text(name, x + 36, y, 14, "#ffffff", { bold: true, sp: 0.8, wide: 1.2 });
  },
  ring() {  // 커버를 두른 흰 고리와 바깥의 네 토막
    for (const [w, v] of [[17, 0.05], [12, 0.09], [8, 0.16], [4.5, 1]]) ringArc(130, 0, 7, "#eaf8ff", w, v);
    for (let i = 0; i < 4; i++) { const a = Math.PI * (i / 2 + 0.25); ringArc(244, a - 0.42, a + 0.42, "#dfe7ea", 3, 1); }
    g.globalAlpha = 1;
  },
  tab(l, y, z, on) { g.beginPath(); g.roundRect(l, y, z - l, 19, 3); g.fillStyle = on ? shade(y, y + 19, "#7be9f7", "#1da5bc") : shade(y, y + 19, "#29698e", "#123a52"); g.fill(); },
  tabInk: on => on ? "#04222a" : "#d2eaf6",
  row(x, y, w, h) { rect(x, y, w, h, across(x, x + w, "#94702c", "#6c4f1a", "#33240a")); g.strokeStyle = "#e3b44e99"; g.lineWidth = 1; g.strokeRect(x + 0.5, y + 0.5, w - 1, h - 1); },
  box(x, y, w, h) { g.beginPath(); g.roundRect(x, y, w, h, 4); g.strokeStyle = metal(y, y + h); g.lineWidth = 2.6; g.stroke(); },
  // 은색 테두리 안의 어두운 유리. 재생 버튼은 하늘색으로, 고른 재생 순서는 테두리만 초록으로 켜진다
  keycap(id, half, { main, picked, over, p }) {
    const top = id.startsWith("order"), w = top ? 17 : half, h = top ? 14 : 18;
    plate(-w, -h, w, h, [5, 5, 5, 5], 3); g.fillStyle = picked ? "#16e391" : metal(-h, h); g.fill(); g.strokeStyle = "#0008"; g.lineWidth = 1; g.stroke();
    plate(-w + 2.5, -h + 2.5, w - 2.5, h - 2.5, [4, 4, 4, 4], 2); g.fillStyle = main ? shade(-16, 16, "#0d3042", "#1b86b2", "#9af0ff") : over || p ? shade(-16, 16, "#1b3a48", "#0e2530") : shade(-16, 16, "#2a3035", "#0b0e10"); g.fill();
    return main ? "#ffffff" : picked ? "#3df0a6" : undefined;
  },
  frame(x0, y0, x1, y1, cut, w = 6) {
    plate(x0, y0, x1, y1, cut); g.save(); g.shadowColor = "#000"; g.shadowBlur = 16 * px(); g.fillStyle = C.bg; g.fill(); g.restore();
    g.strokeStyle = "#1c2024"; g.lineWidth = w + 4; g.stroke(); g.strokeStyle = metal(y0, y1); g.lineWidth = w; g.stroke(); g.strokeStyle = "#ffffff90"; g.lineWidth = 0.9; g.stroke();
  },
  paint(x0, y0, w, h) {
    g.fillStyle = shade(y0, y0 + h, "#0b0e10", "#171c20", "#060809"); g.fillRect(x0, y0, w, h);
    for (let i = 0; i < 9; i++) { g.strokeStyle = i % 2 ? "#2a3035" : "#090b0d"; g.lineWidth = 13; g.beginPath(); g.ellipse(x0 + w / 2, -w * 0.21 + i * 11, w * 0.78, w * 0.21, 0, 0, Math.PI); g.stroke(); g.strokeStyle = "#69747a55"; g.lineWidth = 1; g.stroke(); }
    g.globalAlpha = 0.5; streaks(); g.globalAlpha = 1;
    for (const f of topFrames()) this.frame(...f, [0, 12, 0, 0], 3);
    for (const [a, b, c, d, cut] of frames()) this.frame(a, b, c, d, cut.map(v => v ? 22 : 6));
    const [a, y, b, z] = deck();
    plate(a, y, b, z, [6, 8, 6, 6]); g.fillStyle = shade(y, z, "#d5dcdf", "#98a2a7", "#6b747a", "#50585e"); g.fill();
    g.save(); g.clip(); for (let i = y; i < z; i += 2.6) line(a, i, b, i, "#ffffff16", 0.7); g.restore();
    plate(a, y, b, z, [6, 8, 6, 6]); g.strokeStyle = "#ffffffaa"; g.lineWidth = 1.4; g.stroke();
    for (const f of slots()) { plate(...f, [5, 5, 5, 5], 3); g.fillStyle = "#07090b"; g.fill(); g.strokeStyle = "#3b4348"; g.lineWidth = 2; g.stroke(); }
    g.save(); g.shadowColor = "#ff2f6d"; g.shadowBlur = 9 * px(); line(a + 4, 947.5 + LB, b - 4, 947.5 + LB, "#ff5a8c", 3); g.restore();
  },
  paintLamp() {  // 박자에 맞춰 밝아지는 조명만 따로 그려 둔다. 메뉴와 패널에 가린 곳은 비운다
    const c = stage.lamp = document.createElement("canvas");
    c.width = cv.width; c.height = Math.max(1, Math.ceil((oy + 60 * scale) * cv.width / innerWidth));
    clearTo(c.getContext("2d")); g.clearRect(-ox / scale, -oy / scale, innerWidth / scale, 70 + oy / scale); streaks();
    g.globalCompositeOperation = "destination-out"; for (const [a, b, c, d] of topFrames()) g.fillRect(a - 3, b - 3, c - a + 6, d - b + 6);
    g.globalCompositeOperation = "source-over";
  },
  beat(b) { if (!stage.lamp) return; g.save(); g.setTransform(1, 0, 0, 1, 0, 0); g.globalAlpha = Math.exp(-3 * (b % 1)); g.drawImage(stage.lamp, 0, 0); g.restore(); },
};

// Respect: 흐린 커버 위에 테두리 없는 유리판을 띄운다. 노란 제목 숫자와 끝이 비스듬한 이름표를 쓴다
const GAUGE = ["#fff3c4", "#ffe04a", "#ffc629", "#ffa23a", "#ff7f5a", "#ff5a7a"].map(h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16)));
const gauge = Array.from({ length: 36 }, (_, i) => { const v = i / 35 * 5, k = Math.min(4, Math.floor(v)); return `rgb(${mix(GAUGE[k], GAUGE[k + 1], v - k)})`; });
const LATO = 'Lato, "Segoe UI", "Malgun Gothic", sans-serif', JUDGE = 949.5;  // JUDGE: 판정선의 높이
const tag = (x, y, w, c) => { g.beginPath(); g.moveTo(x, y); g.lineTo(x + w - 11, y); g.lineTo(x + w, y + 18); g.lineTo(x, y + 18); g.closePath(); g.fillStyle = c; g.fill(); };  // 끝이 비스듬한 이름표
const respect = {
  backdrop: true, halo: "#ffb52e", arcs: ["#ff5f8f", "#ffc629", "#f5f4f4"],  // arcs: 안쪽부터 저음, 중음, 고음. 이 테마에는 푸른색을 쓰지 않는다
  get ink() { const v = g.createConicGradient(-Math.PI / 2, CX, CY); [[0, "#ffd21f"], [0.25, "#ffa83a"], [0.5, "#ff7f86"], [0.75, "#ffa83a"], [1, "#ffd21f"]].forEach(([at, c]) => v.addColorStop(at, c)); return v; },  // 노랑에서 분홍으로 물드는 고리
  font: (px, bold, sign) => `${bold ? "700 " : sign ? "600 " : ""}${px}px ${LATO}`,
  label: "#a4a8ae", boxInk: "#d9dbde", sub: "#ffffff", rule: "#ffffff24",
  lamp: () => undefined, keyFace: `20px ${LATO}`, fonts: ["16px Lato", "700 16px Lato"], keyMark: () => rect(64, 114, 20, 2, "#ffc629"),
  meta: i => ["#f5c723", "#f9ab35", "#fb8f4c", "#fb7668", "#f7608a", "#ee52a6"][i], vu: v => gauge[Math.round(v * 35)], bar: () => across(GL, LR, "#ffc91f", "#ff7a2a"),
  head(n, name, x, y) {
    const l = x - (x === GR && GR !== GM ? edge() : 18), z = n === "06" ? LR : n === "01" ? MR : n === "04" ? QX + QW : GE;
    rect(l, y - 20, 4, 27, "#ff9a2e"); line(x, y + 8, n === "01" ? x + 150 : z, y + 8, "#ffffff40", 1.2);
    text(n, x, y, 14, "#ffc629", { face: `600 14px ${LATO}` }); text(name, x + 36, y, 14, "#f2f3f5", { face: `700 15px ${LATO}`, sp: 0.6 });
  },
  stat(label, val, x, y, max) {
    const gold = { MOMENTARY: 1, INTEGRATED: 1, TRACK: 1, KEY: 1, SCALE: 1 }[label], pink = label === "TEMPO" || label === "RMS MAX", low = y + 28;
    if (still) { const face = `700 12.5px ${LATO}`; g.font = face; tag(x - 7, y - 13.5, g.measureText(label).width + 28, "#ffffff26"); text(label, x, y, 13, "#ffffff", { face }); }
    if (live) text(val, x, low, 20, gold ? "#ffd02e" : pink ? "#ff86bd" : "#ffffff", { face: `${gold || pink ? "700 " : ""}21px ${LATO}`, max });
  },
  platter() {},  // LP판 홈을 그리지 않는다
  ring() { ringArc(130, 0, 7, "#ffffff", 3, 1); g.globalAlpha = 1; },
  note(x, y) { for (const [r, v, c] of [[18, 0.18, "#ffd9a0"], [10.5, 1, "#ffffff"], [7.5, 1, "#ff3f75"]]) { g.globalAlpha = v * lines; dot(x, y, r, c); } },  // 떨어지는 노트처럼 흰 테를 두른 원
  row(x, y, w, h) { g.beginPath(); g.moveTo(x, y); g.lineTo(x + w, y); g.lineTo(x + w - 8, y + h); g.lineTo(x, y + h); g.closePath(); g.fillStyle = across(x, x + w, "#ffc71f", "#ffab22", "#ff7f2c"); g.fill(); },
  box(x, y, w, h) { rect(x, y, w, h, "#00000070"); rect(x, y, w, 1.6, "#ffffff59"); },
  keycap(id, half, { main, picked, over, off, p }) {  // 납작한 타일. 재생과 고른 재생 순서만 노랗다
    const hot = over || p, top = id.startsWith("order"), fix = !main && !top, w = top ? 17 : fix ? Math.min(half, 16) : 18, h = top ? 13 : fix ? 13 : 16;
    if (fix && !hot) return off ? undefined : id === "beatReset" ? "#ffc629" : "#e2e4e7";
    g.beginPath(); g.roundRect(-w, -h, w * 2, h * 2, 3); g.fillStyle = main || picked ? "#ffc629" : hot ? "#ffffff55" : "#ffffff24"; g.fill();
    return main || picked ? "#1a1000" : "#ffffff";
  },
  fader(x, y) { rect(x - 2.5, y - 8, 5, 16, "#ffffff"); },
  paint(x0, y0, w, h) {
    // 배경: 흐린 커버와 가는 빗금
    g.fillStyle = "#211c1f"; g.fillRect(x0, y0, w, h);
    if (cover) {
      const k = Math.max(w, h) * 1.2, d = cv.width / innerWidth * scale; g.save(); g.filter = `blur(${42 * d}px) saturate(1.2)`; g.drawImage(cover, x0 + (w - k) / 2, y0 + (h - k) / 2, k, k); g.restore();
    } else for (const [a, b, c] of [[0.35, 0.05, "#8e5a2c"], [0.62, 0.5, "#6e3348"], [0.95, 0.2, "#a8456a"], [0.8, 1, "#9c6a2e"], [0.3, 0.95, "#7a3a55"]]) {
      const v = g.createRadialGradient(x0 + a * w, y0 + b * h, 0, x0 + a * w, y0 + b * h, w * 0.4); v.addColorStop(0, c); v.addColorStop(1, c + "00"); g.fillStyle = v; g.fillRect(x0, y0, w, h);
    }
    g.fillStyle = "#0b0a0b59"; g.fillRect(x0, y0, w, h);
    g.strokeStyle = "#ffffff0b"; g.lineWidth = 1.2; g.beginPath(); for (let i = -h; i < w; i += 7) { g.moveTo(x0 + i, y0); g.lineTo(x0 + i + h, y0 + h); } g.stroke();
    // 유리판
    const glass = "#1c1a1cb8", list = frames(), right = x0 + w;
    rect(x0, y0, w, 54 - y0, "#161416cc"); if (NY) rect(GR - 18, 58, right - GR + 18, NY - 4, "#161416cc");
    for (const [a, b, c, d] of [...list, deck()]) rect(a, b, c - a, d - b, glass);
    rect(GL - 18, JUDGE + LB, LW + 36, 3, "#ffffff");  // 판정선
    rect(DX, DT + 10, DE - DX, DH + 16, "#00000059");
  },
  beat(b) {  // 박자마다 판정선의 네 자리 중 하나가 짧게 빛난다
    const l = GL - 18, lane = (LW + 36) / 4, x = l + lane * (Math.floor(b) % 4 + 0.5);
    g.save(); g.globalCompositeOperation = "lighter"; g.globalAlpha = Math.exp(-4 * (b % 1)); g.translate(x, JUDGE + LB + 1.5); g.scale(1, 0.13);
    const f = g.createRadialGradient(0, 0, 0, 0, 0, 62); f.addColorStop(0, "#ffffff"); f.addColorStop(0.4, "#ffe3a0cc"); f.addColorStop(1, "#ff6a5a00"); g.fillStyle = f; g.beginPath(); g.arc(0, 0, 62, 0, 7); g.fill(); g.restore();
  },
};
// New World: 흰 종이 위에 45도로 접은 검정, 빨강 삼각형. 얇은 흰 판 아래로 색이 비치고, 마름모와 가는 선, 점선을 쓴다
const ANGLE = '"Toneko Angle", "Segoe UI", "Malgun Gothic", sans-serif', SERIF = '"Noto Serif KR", "Source Serif 4", "Times New Roman", Batang, serif';
const facet = (c, ...p) => { g.beginPath(); p.forEach(([x, y], i) => i ? g.lineTo(x, y) : g.moveTo(x, y)); g.closePath(); g.fillStyle = c; g.fill(); };
const gem = (x, y, r, c) => facet(c, [x, y - r], [x + r, y], [x, y + r], [x - r, y]);  // 마름모
const dash = (c, w, on, ...p) => { g.setLineDash(on ? [7, 5] : []); g.strokeStyle = c; g.lineWidth = w; g.beginPath(); p.forEach(([x, y], i) => i ? g.lineTo(x, y) : g.moveTo(x, y)); g.stroke(); g.setLineDash([]); };
const muse = {
  halo: "#ea0616", arcs: ["#141213", "#c8061a", "#8f8a8d"], fonts: ['16px "Toneko Angle"', '700 16px "Toneko Angle"'],
  font: (px, bold, sign) => sign ? `${bold ? "700 " : "600 "}${px}px "Segoe UI", "Malgun Gothic", sans-serif` : `${bold ? "700 " : "500 "}${px}px ${SERIF}`,
  label: "#6d696c", boxInk: "#141213", sub: "#c8061a", rule: "#0000001c", lamp: k => k === "KEY" || k === "SCALE" || k === "TEMPO" || k === "TRACK" ? "#c8061a" : "#141213",
  keyFace: `20px ${ANGLE}`, keyMark: () => facet("#8a0606", [66, 104], [78, 115], [66, 126]),
  meta: () => "#8a0606", vu: v => v < 0.18 ? "#ea0616" : `rgb(${mix([20, 18, 19], [186, 182, 184], (v - 0.18) / 0.82)})`, bar: () => "#c8061a",
  head(n, name, x, y) {  // 숫자는 빨간 마름모 안에, 제목 밑줄은 끝에서 45도로 꺾인다
    const z = n === "06" ? LR : n === "01" ? x + 150 : n === "04" ? QX + QW : GE;
    const face = `700 12.5px ${ANGLE}`; g.font = face; const mid = x + g.measureText(n).width / 2;
    gem(mid, y - 4.5, 14.5, "#c8061a"); dash("#141213", 1.2, false, [mid + 14.5, y - 4.5], [mid + 27, y + 8], [z, y + 8]);
    text(n, x, y, 14, "#ffffff", { face }); text(name, x + 36, y, 14, "#141213", { face: `700 15px ${ANGLE}`, sp: 1 });
  },
  stat(label, val, x, y, max) {
    if (still) text(label, x, y, 13, this.label, { face: '600 12px "Segoe UI", sans-serif', sp: 1 });
    if (live) text(val, x, y + 28, 20, this.lamp(label), { face: `700 20px ${ANGLE}`, max });
  },
  platter() {  // 부챗살 스피너. 살이 조금씩 기울어 있다
    const n = 20;
    ringArc(182, 0, 7, "#ffffff", 104, 0.55);
    for (let i = 0; i < n; i++) {
      const a = i * 2 * Math.PI / n + Math.PI / n, p = polar(a, 134), q = polar(a + 0.09, 230);
      if (i % 2) { g.beginPath(); g.arc(CX, CY, 230, a + 0.09, a + 0.09 + 2 * Math.PI / n); g.arc(CX, CY, 134, a + 2 * Math.PI / n, a, true); g.closePath(); g.fillStyle = "#0000000a"; g.fill(); }
      line(...p, ...q, "#12a5a855", 1.2);
    }
    ringArc(230, 0, 7, "#12a5a8", 1.2, 0.6); g.globalAlpha = 1;
  },
  ring() { ringArc(129, 0, 7, "#ffffff", 9, 1); ringArc(134, 0, 7, "#141213", 1.4, 1); ringArc(124.5, 0, 7, "#141213", 1.4, 1); g.globalAlpha = 1; },
  note(x, y) { for (const [r, v, c] of [[21, 0.16, "#ea0616"], [13, 1, "#ffffff"], [10, 1, "#c8061a"]]) { g.globalAlpha = v * lines; gem(x, y, r, c); } },
  row(x, y, w, h) { facet("#111011", [x, y], [x + w, y], [x + w, y + h], [x, y + h]); rect(x, y, 3, h, "#ea0616"); facet("#ea0616", [x + w, y + h - 9], [x + w, y + h], [x + w - 9, y + h]); },
  box(x, y, w, h) { rect(x, y, w, h, "#ffffffb0"); dash("#141213", 1.2, false, [x + w, y], [x, y], [x, y + h - 14], [x + 14, y + h], [x + w, y + h]); dash("#14121366", 1.2, true, [x + w, y], [x + w, y + h]); },
  keycap(id, half, { main, picked, over, off, p }) {  // 마름모 버튼. 재생은 빨강, 고른 재생 순서는 검정
    const hot = over || p, top = id.startsWith("order"), r = main ? 20 : top ? 18 : Math.min(half + 4, 18);
    if (main || picked || hot && !off) gem(0, 0, r, main ? hot ? "#ea0616" : "#c8061a" : picked ? "#111011" : "#dcd8da");
    return main || picked ? "#ffffff" : undefined;
  },
  fader(x, y) { gem(x, y, 8, "#141213"); },
  sheet([a, b, c, d], cut) { g.beginPath(); g.moveTo(a, b); g.lineTo(c, b); g.lineTo(c, d); g.lineTo(a + cut, d); g.lineTo(a, d - cut); g.closePath(); },
  corner: () => [LR + 18, 60],
  paint(x0, y0, w, h) {
    // 접힌 종이. 창 높이를 한 칸으로 삼아 45도로만 자른다
    const u = h / 4, X = x0 + w, Y = y0 + h, tri = (x, y, r, c, d) => facet(c, ...{ up: [[x - r, y], [x + r, y], [x, y - r]], down: [[x - r, y], [x + r, y], [x, y + r]], left: [[x, y - r], [x, y + r], [x - r, y]], right: [[x, y - r], [x, y + r], [x + r, y]] }[d]);
    rect(x0, y0, w, h, "#f7f7f7");
    tri(x0 + w * 0.3, y0, u * 2, "#8a0606", "down"); tri(x0 + w * 0.3, y0, u * 1.1, "#ea0606", "down"); tri(x0 + w * 0.3 + u, y0 + u, u, "#0a0a0a", "right");
    tri(x0, y0 + u * 2, u * 1.5, "#0a0a0a", "right"); tri(x0, y0 + u * 3, u, "#8a0606", "right"); tri(x0 + u, Y, u, "#5f5f5d", "up");
    tri(X, y0 + u * 1.2, u * 1.6, "#0a0a0a", "left"); tri(X, y0 + u * 1.6, u, "#8a0606", "left"); tri(X - u * 0.6, y0, u * 0.8, "#c9c7c8", "down");
    tri(x0 + w * 0.62, Y, u * 1.7, "#8a0606", "up"); tri(x0 + w * 0.62, Y, u * 0.9, "#0a0a0a", "up"); tri(x0 + w * 0.62 + u * 1.7, Y, u, "#dcdadb", "up"); tri(X, Y - u * 0.7, u * 0.9, "#ea0606", "left");
    tri(x0 + w * 0.55, y0 + u * 2, u * 0.8, "#dcdadb", "right"); tri(x0 + w * 0.45, y0 + u * 2, u * 0.7, "#0a0a0a", "left");
    // 위쪽 띠와 흰 판
    g.fillStyle = shade(y0, 54, "#d2d0d1", "#f6f5f5"); g.fillRect(x0, y0, w, 54 - y0); line(x0, 54, X, 54, "#141213", 1.2); if (NY) { rect(GR - 18, 58, X - GR + 18, NY - 4, "#f6f5f5"); line(GR - 18, 54 + NY, X, 54 + NY, "#141213", 1.2); }
    for (const f of [...frames(), deck()]) { this.sheet(f, 14); g.fillStyle = "#faf9f9ee"; g.fill(); rect(f[0], f[1], f[2] - f[0], 2, "#8a0606"); }
    // BEAT: 오른쪽 위의 접힌 귀와 원을 품은 마름모
    const [cx, cy] = this.corner(), bx = ring.x, by = ring.y, r = 330 * ring.k; g.save(); this.sheet(frames()[0], 14); g.clip(); g.beginPath(); g.rect(GL - 18, 60, LW + 36, 760 + LB); g.clip();  // 마름모가 BEAT CORRECTION 줄에 닿지 않게
    facet("#d9d6d8", [bx - r, by], [bx, by - r], [bx, by]); facet("#ebe9ea", [bx, by - r], [bx + r, by], [bx, by]); facet("#e3e0e2", [bx, by + r], [bx + r, by], [bx, by]);
    dash("#141213", 1.2, false, [bx - r, by], [bx, by - r], [bx + r, by]); dash("#14121388", 1.2, true, [bx - r, by], [bx, by + r], [bx + r, by]);
    facet("#0a0a0a", [cx - 104, cy + 34], [cx, cy + 34], [cx, cy + 138]); facet("#c8061a", [cx - 52, cy + 34], [cx, cy + 34], [cx, cy + 86]);
    g.restore();
    dash("#14121355", 1.2, true, [DX, DT + 10], [DE, DT + 10]); dash("#14121355", 1.2, true, [DX, DT + DH + 26], [DE, DT + DH + 26]);
  },
  beat(b) { const [x, y] = this.corner(); g.globalAlpha = 0.9 * Math.exp(-4 * (b % 1)); facet("#ff4a55", [x - 52, y + 34], [x, y + 34], [x, y + 86]); g.globalAlpha = 1; },  // 박자마다 접힌 귀가 밝아진다
};
// Evolve: 어두운 붉은 공간에 테가 붉게 빛나는 판. 왼쪽 위가 탭처럼 솟고, 버튼은 불이 들어오는 빨간 키다
const DIN = 'Bahnschrift, "Malgun Gothic", sans-serif', HEAVY = '"Segoe UI Black", "Arial Black", "Malgun Gothic", sans-serif';
const key3d = (x, y, w, h, r, on) => {  // 빨간 키 하나. on이면 불이 켜진다
  g.beginPath(); g.roundRect(x, y, w, h, r); g.fillStyle = on ? shade(y, y + h, "#ff7d86", "#f0263f", "#a80d24") : shade(y, y + h, "#3b4048", "#23272d", "#15181c"); g.fill();
  g.strokeStyle = on ? "#ffd9dd" : "#666d78"; g.lineWidth = 1.2; g.stroke();
};
const evolve = {
  ink: "#ffd21f", halo: "#ffb31f", arcs: ["#ff2f55", "#ff8a2a", "#e9eef2"],
  font: (px, bold, sign) => sign ? `${bold ? "700 " : "600 "}${px}px ${DIN}` : `${bold ? "700 " : ""}${px}px "Trebuchet MS", "Malgun Gothic", sans-serif`,
  label: "#b3b8c0", boxInk: "#eef0f3", sub: "#ff5f7b", rule: "#ffffff1f", keyFace: `19px ${HEAVY}`, keyMark: () => key3d(64, 106, 18, 18, 4, true),
  lamp: k => ({ MOMENTARY: 1, INTEGRATED: 1, KEY: 1, SCALE: 1, TRACK: 1, GRID: 1 }[k] ? "#ffcb1f" : k === "TEMPO" || k === "RMS MAX" ? "#ff6480" : "#ffffff"),
  meta: () => "#ffb92e", vu: v => v < 0.18 ? "#ff2f55" : v < 0.36 ? "#ff8a2a" : "#ffd21f", bar: () => across(GL, LR, "#b3122f", "#ff3a5c"),
  head(n, name, x, y) {  // 번호는 좁은 노란 글자, 이름은 옆으로 넓은 두꺼운 흰 글자에 붉은 외곽선
    text(n, x, y, 14, "#ffcb1f", { face: `condensed 700 18px ${DIN}` });
    g.save(); g.translate(x + 36, y); g.scale(1.3, 1); g.font = `15px ${HEAVY}`; g.lineJoin = "round"; g.textAlign = "left"; g.letterSpacing = "-0.3px";
    g.strokeStyle = "#4a0716"; g.lineWidth = 4.4; g.strokeText(name, 0, 1.4); g.strokeStyle = "#e0284c"; g.lineWidth = 2.8; g.strokeText(name, 0, 0.6);
    text(name, 0, 0, 14, shade(-11, 1, "#ffffff", "#ffffff", "#b9bfc6"), { face: `15px ${HEAVY}`, sp: -0.3 }); g.restore();
  },
  stat(label, val, x, y, max) {
    if (still) text(label, x, y, 13, this.label, { face: `600 13px ${DIN}`, sp: 0.8 });
    if (live) text(val, x, y + 28, 20, this.lamp(label), { face: `700 21px ${DIN}`, max });
  },
  platter() { ringArc(139, 0, 7, "#ff3a5c", 2, 0.7); g.globalAlpha = 1; },  // 디스크를 두른 붉은 고리 하나. 움직이는 것은 네 선뿐이다
  ring() { ringArc(131, 0, 7, "#0a0a0c", 9, 1); ringArc(125.5, 0, 7, "#e9eef2", 2, 1); g.globalAlpha = 1; },
  note(x, y) { for (const [r, v, c] of [[19, 0.22, "#ffb31f"], [11.5, 1, "#ffffff"], [8.5, 1, "#6d6a6c"], [6, 1, "#ffffff"], [2.6, 1, "#2a2527"]]) { g.globalAlpha = v * lines; dot(x, y, r, c); } },  // 둥근 노트
  row(x, y, w, h) { rect(x, y, w, h, across(x, x + w, "#a3112c", "#5c0c1c", "#1f0d14")); rect(x, y, w, 1.2, "#ff5f7b"); rect(x, y + h - 1.2, w, 1.2, "#ff5f7b"); rect(x, y, 3, h, "#ffcb1f"); },
  box(x, y, w, h) {
    rect(x, y, w, h, "#00000085"); g.strokeStyle = "#4a505a"; g.lineWidth = 1; g.strokeRect(x, y, w, h);
    const n = 9; g.strokeStyle = "#ffffff"; g.lineWidth = 1.8; g.beginPath(); for (const [a, b, i, j] of [[x, y, 1, 1], [x + w, y, -1, 1], [x + w, y + h, -1, -1], [x, y + h, 1, -1]]) { g.moveTo(a + n * i, b); g.lineTo(a, b); g.lineTo(a, b + n * j); } g.stroke();
  },
  keycap(id, half, { main, picked, over, off, p }) {
    const top = id.startsWith("order"), fix = CTRL.has(id), w = top ? 17 : fix ? Math.min(half, 15) : 18, h = top ? 14 : fix ? 13 : 17;
    if (!fix || over || p) key3d(-w, -h, w * 2, h * 2, 5, main || picked || (over || p) && !off);
    return main || picked || over || p ? "#ffffff" : off ? undefined : id === "beatReset" ? "#ffcb1f" : "#e8ebef";
  },
  fader(x, y) { key3d(x - 5, y - 9, 10, 18, 3, true); },
  sheet([a, b, c, d], tab, dip = 6) {  // 왼쪽은 제목만큼, 오른쪽은 짧게 솟은 판
    g.beginPath(); [[a, b + 9], [a + 9, b], [a + tab, b], [a + tab + 6, b + dip], [c - 64, b + dip], [c - 58, b], [c - 9, b], [c, b + 9], [c, d - 9], [c - 9, d], [a + 9, d], [a, d - 9]].forEach(([x, y], i) => i ? g.lineTo(x, y) : g.moveTo(x, y)); g.closePath();
  },
  wings(r, t) {  // 갈라진 꺾쇠 둘
    g.beginPath(); for (const i of [1, -1]) [[14, -(r - 14)], [r, 0], [14, r - 14], [14, r - 14 - t], [r - t, 0], [14, -(r - 14 - t)]].forEach(([x, y], n) => n ? g.lineTo(x * i, y) : g.moveTo(x * i, y)), g.closePath();
  },
  paint(x0, y0, w, h) {
    const Y = y0 + h; g.fillStyle = shade(y0, Y, "#0a0e12", "#07080a", "#0b0709"); g.fillRect(x0, y0, w, h);  // 거의 검정
    g.save(); g.translate(x0 + w / 2, y0 + h / 2); g.scale(1.25, 1); for (const [r, t] of [[h * 0.56, h * 0.13], [h * 0.3, h * 0.07]]) { this.wings(r, t); g.fillStyle = "#0e1114"; g.fill(); g.strokeStyle = "#22272c"; g.lineWidth = 1.2; g.stroke(); } g.restore();
    [...frames(), deck()].forEach((f, i) => {
      const [a, b, c, d] = f, flat = i === 6, up = flat ? b : b - (i === 1 && NY ? 4 : 8);  // 제목 글자의 자리는 그대로 두고 판의 윗변만 올려 숨 쉴 틈을 준다
      this.sheet([a, up, c, d], 214, flat ? 0 : 6);  // 재생 버튼이 닿지 않게 그 판만 위가 평평하다
      g.fillStyle = shade(up, d, "#14181d", "#0c0e11", "#0f0b0d"); g.fill(); g.strokeStyle = shade(up, d, "#aab6be", "#625b62", "#a82a42"); g.lineWidth = 1.6; g.stroke();  // 위는 은색, 아래로 갈수록 붉다
    });
  },
};

// Endless: 흰 바탕에 끝없이 도는 화살표 고리와 둥근 버튼
const ROUND = '"Century Gothic", "Segoe UI", "Malgun Gothic", sans-serif';
function arrows(x, y, r0, r1, n, turn, c, only) {  // 화살표 n개로 된 고리. only가 있으면 그 하나만
  const at = (a, r) => [x + Math.cos(a) * r, y + Math.sin(a) * r], mid = (r0 + r1) / 2, e = (r1 - r0) * 0.22; g.fillStyle = c;
  for (let i = 0; i < n; i++) {
    if (only != null && only !== i) continue;
    const a = turn + i * 2 * Math.PI / n + 0.04, z = a + 2 * Math.PI / n - 0.36;
    g.beginPath(); g.arc(x, y, r1, a, z); g.lineTo(...at(z, r1 + e)); g.lineTo(...at(z + 0.27, mid)); g.lineTo(...at(z, r0 - e)); g.arc(x, y, r0, z, a, true); g.lineTo(...at(a + 0.13, mid)); g.closePath(); g.fill();
  }
}
const target = (x, y, r, c) => { dot(x, y, r, c); dot(x, y, r * 0.72, "#ffffff"); dot(x, y, r * 0.44, c); };  // 과녁
const BLACK = (y0, y1) => shade(y0, y1, "#1d2725", "#08100e", "#0b4238");  // 검정. 아래로 갈수록 짙은 초록이 돈다
const endless = {
  meter(fn) { const was = C.pink; C.pink = "#0a8a6c"; try { fn(); } finally { C.pink = was; } },  // 그래프는 모두 초록, 분홍은 강조에만 쓴다
  dots: ["#0b5a4a", "#0fa588", "#7fcfbd"],
  halo: "#0fa588", arcs: ["#ec2f66", "#0d2a25", "#0fa588"], lit: "#ec2f66",
  ink: "#0d2a25",
  font: (px, bold, sign) => sign ? `${bold ? "700 " : ""}${px}px ${ROUND}` : `${bold ? "700 " : ""}${px}px "Segoe UI", "Malgun Gothic", sans-serif`,
  label: "#546b66", boxInk: "#0d2a25", sub: "#d81f55", rule: "#0d2a251f", keyFace: `700 19px ${ROUND}`, keyMark: () => target(73, 115, 10, "#ec2f66"),
  lamp: k => k === "TEMPO" || k === "RMS MAX" ? "#d81f55" : { KEY: 1, SCALE: 1, TRACK: 1, MOMENTARY: 1, INTEGRATED: 1, GRID: 1 }[k] ? "#0a8a6c" : "#0d2a25",
  meta: () => "#0a8a6c", vu: v => v < 0.18 ? "#ec2f66" : `rgb(${mix([10, 80, 66], [96, 212, 184], (v - 0.18) / 0.82)})`, bar: () => across(GL, LR, "#ec2f66", "#0fa588"),
  head(n, name, x, y) {  // 흰 배너에 핑크 밑줄. 첫 글자만 굵은 핑크다
    const l = x - (x === GR && GR !== GM ? edge() : 18), wide = 78 + name.length * 12.4, r = l + wide, z = n === "06" ? LR : n === "01" ? r + 30 : n === "04" ? QX + QW : GE;
    facet("#ffffff", [l + 10, y - 20], [r + 10, y - 20], [r - 8, y + 8], [l, y + 8], [l, y - 10]);
    g.fillStyle = across(l, r, "#ff4f7d", "#c4164a"); g.beginPath(); [[l, y + 7], [r - 8, y + 7], [r + 4, y - 11], [z, y - 11], [z, y - 9.4], [r + 6.5, y - 9.4], [r - 5.5, y + 11], [l, y + 11]].forEach(([a, b], i) => i ? g.lineTo(a, b) : g.moveTo(a, b)); g.closePath(); g.fill();
    for (let i = 0; r + 16 + i * 7 < z; i++) for (const j of [0, 1]) if ((i * 7 + j * 5) % 11 < 7) { g.globalAlpha = Math.max(0.1, 0.7 - i / 34); dot(r + 16 + i * 7, y - 4 + j * 6, 1.5, i % 9 < 6 ? "#ff6b95" : "#2fc4a6"); } g.globalAlpha = 1;
    text(n, x, y, 14, "#0a8a72", { face: `700 14px ${ROUND}` }); let at = x + 36; const half = { PLAYLIST: 4, SPECTROGRAM: 7, METADATA: 4 }[name] ?? 1, red = shade(y - 11, y + 1, "#ff4f7d", "#c4164a"), green = shade(y - 11, y + 1, "#0f5a4c", "#08201b");
    [...name].forEach((c, i) => {  // 앞은 핑크(첫 글자만 굵게), 뒤는 굵은 짙은 초록, O에는 과녁 점
      const face = `${i && i < half ? "" : "700 "}15.5px ${ROUND}`; text(c, at, y, 14, i < half ? red : green, { face }); const w = g.measureText(c).width;
      if (c === "O") dot(at + w / 2, y - 5.6, 2.3, "#ec2f66"); at += w + 0.7;
    });
  },
  stat(label, val, x, y, max) {
    if (still) text(label, x, y, 13, this.label, { face: `700 11.5px ${ROUND}`, sp: 0.6 });
    if (live) text(val, x, y + 28, 20, this.lamp(label), { face: `700 19px ${ROUND}`, max });
  },
  platter() { dot(CX, CY, 128, "#ffffff"); ringArc(138, 0, 7, "#0d2a25", 4, 1); g.globalAlpha = 1; },  // 은테 디스크와 검은 고리
  ring() { const v = g.createLinearGradient(CX - 90, CY - 90, CX + 90, CY + 90); ["#ffffff", "#8b9299", "#f2f5f7", "#6b7278", "#d5dade"].forEach((c, i) => v.addColorStop(i / 4, c)); ringArc(129.5, 0, 7, v, 8, 1); ringArc(125.2, 0, 7, "#14181c", 1.4, 1); g.globalAlpha = 1; },
  note(x, y) { for (const [r, v, c] of [[18, 0.14, "#0fa588"], [10.5, 1, "#0d2a25"], [7.5, 1, "#ffffff"], [4.5, 1, "#ec2f66"]]) { g.globalAlpha = v * lines; dot(x, y, r, c); } },
  row(x, y, w, h) { g.beginPath(); g.roundRect(x, y, w, h, [0, h / 2, h / 2, 0]); g.fillStyle = across(x, x + w, "#ec2f66", "#ff6b95"); g.fill(); },
  box(x, y, w, h) { g.beginPath(); g.roundRect(x, y, w, h, Math.min(9, w / 4)); g.fillStyle = "#ffffff"; g.fill(); g.strokeStyle = "#8fb3a9"; g.lineWidth = 1.4; g.stroke(); },
  keycap(id, half, { main, picked, over, off, p }) {  // 둥근 버튼. 재생은 핑크, 고른 재생 순서는 짙은 초록
    const top = id.startsWith("order"), fix = CTRL.has(id), r = main ? 19 : top ? 17 : fix ? Math.min(half, 15) : 18, lit = main || picked;
    if (lit || !fix || (over || p) && !off) {
      dot(0, 0, r, main ? shade(-r, r, "#ff6b95", "#ec2f66", "#b8124a") : picked ? BLACK(-r, r) : over || p ? "#c9f0e6" : "#ffffff"); g.strokeStyle = lit ? "#ffffff" : "#1b5a4e"; g.lineWidth = 1.3; g.beginPath(); g.arc(0, 0, r - (lit ? 3 : 0.7), 0, 7); g.stroke();
    }
    return lit ? "#ffffff" : undefined;
  },
  fader(x, y) { dot(x, y, 8.5, "#ffffff"); target(x, y, 7, "#ec2f66"); },
  paint(x0, y0, w, h) {  // 흰 바탕, 옅은 곡선과 날아가는 화살촉, 옅은 하늘빛 화살표 고리와 가운데 점
    const X = x0 + w, Y = y0 + h, mx = x0 + w * 0.6, my = y0 + h * 0.52;
    g.fillStyle = shade(y0, Y, "#ffffff", "#fbf9fd", "#f1f7fa"); g.fillRect(x0, y0, w, h);
    for (let i = 0; i < 12; i++) {
      const a = w * (0.14 + i * 0.075), b = h * (0.1 + i * 0.1), y = y0 + h * 0.16;
      g.strokeStyle = ["#eecbe4", "#c4e8ef", "#d9d0ea"][i % 3]; g.lineWidth = 1.6; g.beginPath(); g.ellipse(mx, y, a, b, 0, 0, 7); g.stroke();
      for (let k = 0; k < 10; k++) { const t = 0.25 + k * 0.29 + i * 0.05, x = mx + Math.cos(t) * a, v = y + Math.sin(t) * b, z = 5 + i * 0.7; facet("#cbc4d8", [x - z, v - z], [x + z, v], [x - z, v + z], [x - z * 0.35, v]); }
    }
    const pale = shade(my - h * 0.44, my + h * 0.44, "#e6f0f3", "#d6e6ec"); arrows(mx, my, h * 0.27, h * 0.44, 3, -0.6, pale); dot(mx, my, h * 0.17, pale);  // 흰 바탕 뒤로 옅게 깔리는 원
    rect(x0, y0, w, 52 - y0, "#ffffff"); rect(x0, 52, w, 2.4, across(x0, X, "#ec2f66", "#ec2f66", "#0fa588")); if (NY) { rect(GM - 18, 57, X - GM + 18, NY - 5, "#ffffff"); rect(GM - 18, 52 + NY, X - GM + 18, 2, "#0fa588"); }
    for (const [a, b, c, d] of [...frames(), deck()]) {  // 섹션은 모두 같은 흰 판
      plate(a, b, c, d, [5, 14, 5, 14], 3); g.save(); g.shadowColor = "#0b2f2950"; g.shadowBlur = 9 * px(); g.fillStyle = "#ffffff"; g.fill(); g.restore(); g.strokeStyle = "#1b5a4e"; g.lineWidth = 1.5; g.stroke();
    }
  },
};

// Time Traveler: 거의 검은 초록 바탕, 은색 틀에 끼운 검은 화면, 초록 글자와 노란 점수
const traveler = {
  ink: "#19f0d8", halo: "#19d69a", arcs: ["#ffb52e", "#19d69a", "#f4f7f5"], dots: ["#ffb52e", "#19d69a", "#0f8f7c"], lit: "#ffb52e",
  font: (px, bold, sign) => sign ? `${bold ? "700 " : ""}${px}px ${DIN}` : `${bold ? "600 " : ""}${px}px "Segoe UI", "Malgun Gothic", sans-serif`,
  label: "#1cc48c", boxInk: "#1cc48c", sub: "#ffb52e", rule: "#19d69a30", keyFace: `600 19px ${DIN}`, keyMark() { this.mark(73, 115, 5.2, 2.7); },
  lamp: k => k === "RMS MAX" ? "#ff5a6e" : { KEY: 1, SCALE: 1, TEMPO: 1, TRACK: 1, MOMENTARY: 1, INTEGRATED: 1, GRID: 1 }[k] ? "#ffb52e" : "#f4f7f5",
  meta: () => "#1cc48c", vu: v => v < 0.18 ? "#ff5a6e" : v < 0.36 ? "#ffb52e" : "#19d69a", bar: () => across(GL, LR, "#0b7a55", "#19f0d8"),
  mark(x, y, r, d) { for (const [i, j] of [[0, -1], [1, 0], [0, 1], [-1, 0]]) dot(x + i * r, y + j * r, d, "#19d69a"); },  // 제목 앞의 네 점
  head(n, name, x, y) {  // 제목판: 왼쪽 위에 붙은 판, 초록 밑줄, 가는 각진 글자
    const l = x - (x === GR && GR !== GM ? edge() : 18) + 5, t = y - 25, r = x + 58 + name.length * 11.5;
    facet("#0f1a16", [l, t], [r, t], [r, y + 1], [r - 8, y + 9], [l, y + 9]);
    g.strokeStyle = "#19d69a"; g.lineWidth = 1.6; g.beginPath(); g.moveTo(l, y + 9); g.lineTo(r - 8, y + 9); g.lineTo(r, y + 1); g.lineTo(r, y - 6); g.stroke();
    text(n, x, y, 14, "#ffb52e", { face: `600 14px ${DIN}` }); this.mark(x + 26, y - 5, 3.3, 1.5); text(name, x + 36, y, 14, "#2be3a7", { face: `400 15px ${DIN}`, sp: 0.8 });
  },
  stat(label, val, x, y, max) {
    if (still) text(label, x, y, 13, this.label, { face: `400 13px ${DIN}`, sp: 0.8 });
    if (live) text(val, x, y + 28, 20, this.lamp(label), { face: `600 20px ${DIN}`, max });
  },
  platter() {  // 회색 고리 사이에 초록 불이 들어온 원형 장치. 움직이지 않는다
    g.globalAlpha = 1; dot(CX, CY, 128, "#020504"); ringArc(135, 0, 7, "#121a17", 13, 1); ringArc(142, 0, 7, "#aeb7b3", 2.4, 1);
    for (let i = 0; i < 4; i++) { const a = i * Math.PI / 2 + Math.PI / 4; ringArc(135.5, a - 0.2, a + 0.2, "#19d69a", 6, 1); } g.globalAlpha = 1;
    g.strokeStyle = "#1c5a45"; g.lineWidth = 1.6; g.beginPath(); for (let i = 0; i < 120; i++) if (i % 30) { const a = i * Math.PI / 60; g.moveTo(...polar(a, 224)); g.lineTo(...polar(a, 230)); } g.stroke();  // 원의 잔눈금
  },
  ring() { ringArc(127.5, 0, 7, "#d5dbd8", 3, 1); g.globalAlpha = 1; },
  note(x, y) { for (const [r, v, c] of [[19, 0.2, "#19f0d8"], [11, 1, "#f4f7f5"], [8, 1, "#0d1512"], [4.5, 1, "#19f0d8"]]) { g.globalAlpha = v * lines; dot(x, y, r, c); } },
  row(x, y, w, h) { rect(x, y, w, h, across(x, x + w, "#04140e", "#0a4a36")); rect(x, y, w, 1.2, "#19d69a"); rect(x, y + h - 1.2, w, 1.2, "#19d69a"); rect(x + w - 4, y, 4, h, "#2bf0c0"); },
  box(x, y, w, h) {
    rect(x, y, w, h, "#020504"); g.strokeStyle = "#1f5a46"; g.lineWidth = 1.2; g.strokeRect(x, y, w, h);
    const n = Math.min(8, w / 3); facet("#19d69a", [x + w - n, y], [x + w, y], [x + w, y + n]); facet("#19d69a", [x, y + h - n], [x + n, y + h], [x, y + h]);
  },
  key(x, y, w, h, on) { g.beginPath(); g.roundRect(x, y, w, h, 4); g.fillStyle = on ? shade(y, y + h, "#5ff5cd", "#19d69a", "#0c8a63") : shade(y, y + h, "#f6f8f7", "#cfd5d2", "#a3aca8"); g.fill(); g.strokeStyle = on ? "#c9ffee" : "#ffffff"; g.lineWidth = 1; g.stroke(); },  // 은색 건반. 켜지면 초록
  keycap(id, half, { main, picked, over, off, p }) {
    const top = id.startsWith("order"), fix = CTRL.has(id), w = top ? 17 : fix ? Math.min(half, 15) : 18, h = top ? 14 : fix ? 13 : 17, hot = (over || p) && !off;
    if (!fix || hot) this.key(-w, -h, w * 2, h * 2, main || picked || hot);
    return fix && !hot ? undefined : off ? "#7d8783" : "#07120e";
  },
  fader(x, y) { this.key(x - 5, y - 9, 10, 18, false); rect(x - 1, y - 6, 2, 12, "#0c8a63"); },
  paint(x0, y0, w, h) {  // 물결치는 점들. 섹션 사이로만 보인다
    const Y = y0 + h; g.fillStyle = shade(y0, Y, "#06120d", "#030705", "#05140e"); g.fillRect(x0, y0, w, h);
    const lots = [[], [], []]; for (let y = 60 + NY; y < Y; y += 15) for (let x = x0 + 8; x < x0 + w; x += 15) { const v = Math.sin(x / 130 + Math.sin(y / 95) * 1.6) * Math.cos(y / 120 - x / 420), k = Math.floor((v + 0.2) * 2.6); if (k >= 0) lots[Math.min(2, k)].push([x, y + v * 7]); }
    lots.forEach((all, k) => { g.fillStyle = ["#0b3a2a", "#0f5a41", "#168a62"][k]; for (const [x, y] of all) g.fillRect(x, y, 1.6 + k * 0.4, 1.6 + k * 0.4); });
    [...frames(), deck()].forEach(([a, b, c, d], i) => {  // 은색 틀에 끼운 검은 화면. 글자 자리는 그대로 두고 틀의 윗변만 올린다
      const up = i === 6 ? b - 4 : b - (i === 1 && NY ? 5 : 9);
      plate(a, up, c, d, [11, 11, 11, 11], 1); g.fillStyle = shade(up, d, "#f3f5f4", "#c3cac7", "#dfe4e2", "#9aa39f"); g.fill(); g.strokeStyle = "#020403"; g.lineWidth = 1.5; g.stroke();
      for (const [x, y, m, n] of [[c, up, -1, 1], [a, d, 1, -1]]) facet("#19d69a", [x + m * 13, y + n * 1.2], [x + m * 22, y + n * 1.2], [x + m * 19, y + n * 4.2], [x + m * 13, y + n * 4.2]);  // 틀에 박힌 초록 조각
      plate(a + 5, up + 4, c - 5, d - 5, [9, 9, 9, 9], 1); g.fillStyle = shade(up, d, "#0a110e", "#040706", "#06130e"); g.fill(); g.strokeStyle = "#0d3427"; g.lineWidth = 1.2; g.stroke();
    });
  },
};
const CTRL = new Set(["fineEarlier", "fineLater", "beatEarlier", "beatLater", "tempoHalf", "tempoDouble", "beatReset"]);  // BEAT CORRECTION의 작은 버튼
const SKINS = { arcade, respect, muse, evolve, endless, traveler };
// ---------- 시간 위치 ----------
function beatAt(t, b = D.beats) {
  let lo = 0, hi = b.length - 1;
  while (hi - lo > 1) { const m = (lo + hi) >> 1; b[m] <= t ? lo = m : hi = m; }
  return lo + clamp((t - b[lo]) / (b[hi] - b[lo]), 0, 1);
}
const timeAt = (n, b = D.beats) => { const i = clamp(Math.floor(n), 0, b.length - 2); return b[i] + (b[i + 1] - b[i]) * (n - i); };
const find = (list, b) => list.findIndex(c => c.a <= b && b < c.z);

// ---------- 06 BEAT ----------
// 바깥 원은 마디 안의 박자, 가운데는 곡 커버, 그 사이는 소리 크기만큼 길어지는 호 세 개
const CX = 334, CY = 500;  // 원은 이 좌표로 그리고 ring이 자리와 크기를 맞춘다
const polar = (a, r) => [CX + Math.cos(a) * r, CY + Math.sin(a) * r];
// 세 줄로 쌓은 이름. 글자 굵기는 도는 호와 같고 O만 분홍색이다
const LOGO = (() => {
  const ink = new Path2D(), pink = new Path2D();
  for (const [y, w, l, r] of [[-91, 74, "T", "O"], [-25, 98, "N", "E"], [41, 74, "K", "O"]]) {
    const h = y + 25, b = y + 50;
    if (l === "T") { ink.moveTo(-w, y); ink.lineTo(-10, y); ink.moveTo(-w / 2 - 5, y); ink.lineTo(-w / 2 - 5, b); }
    if (l === "N") { ink.moveTo(-w, b); ink.arcTo(-w, y, -10, b, 4); ink.arcTo(-10, b, -10, y, 4); ink.lineTo(-10, y); }
    if (l === "K") { ink.moveTo(-w, y); ink.lineTo(-w, b); ink.moveTo(-10, y); ink.lineTo(-w, h); ink.lineTo(-10, b); }
    if (r === "E") { ink.moveTo(w, y); ink.arcTo(10, y, 10, b, 14); ink.arcTo(10, b, w, b, 14); ink.lineTo(w, b); ink.moveTo(10, h); ink.lineTo(w - 14, h); }
    if (r === "O") pink.roundRect(10, y, w - 10, 50, 25);
  }
  return [[ink, "ink"], [pink, "pink"]];
})();
// 창에 그려 둔 로딩 화면(splash.py)과 같은 그림을 같은 자리에 겹쳐 둔다. 창의 것을 걷은 뒤 이것을 서서히 없애 메인 화면으로 이어지게 한다
function drawSplash() {
  const c = $("splash").firstChild, k = devicePixelRatio, n = Math.ceil(210 * k), x = c.getContext("2d");
  c.width = c.height = n; c.style.width = c.style.height = n / k + "px";
  c.style.left = Math.floor((Math.round(innerWidth * k) - n) / 2) / k + "px"; c.style.top = Math.floor((Math.round(innerHeight * k) - n) / 2) / k + "px";
  x.translate(n / 2, n / 2); x.scale(k, k); x.lineWidth = 5; x.lineCap = x.lineJoin = "round";
  for (const [p, name] of LOGO) { x.strokeStyle = C[name]; x.stroke(p); }
}
async function endSplash() {
  await post("/api/ready").catch(() => {});  // 답이 오면 창의 로딩 화면은 걷혀 있다
  await sleep(60);
  $("splash").className = "out"; wake(700);
  setTimeout(() => $("splash").remove(), 700);
}
// LP판의 홈. 배경에 거의 묻히게 옅고, 마주 보는 두 곳만 빛이 비친 듯 조금 진하다. 커버 테두리와 빛의 방향이 같다
function drawGrooves() {
  g.strokeStyle = groove; g.lineWidth = 1.2;
  for (let r = 138; r < 236; r += 7) if ((r - 124) % 28) { g.beginPath(); g.arc(CX, CY, r, 0, 7); g.stroke(); }  // 호가 지나는 자리는 비운다
}
// 원 가운데의 곡 커버. 커버가 없는 곡은 이름을 그대로 둔다. 곡이 바뀌면 반 바퀴 돌아간 채 나타나 0.5초 동안 감기며 멈춘다
let cover = null, coverOf = null, spinAt = -1e9, spinDir = 0;
async function loadCover(id, dir, signal) {
  if (coverOf === id) return;
  let im = null;
  try { const r = await fetch(`/library/${id}/cover.jpg`, { signal }); if (r.status === 200) im = await createImageBitmap(await r.blob()); } catch {}
  if (signal.aborted || coverOf === id) return im?.close();
  cover?.close(); cover = im; coverOf = id;
  spinAt = performance.now(); spinDir = dir; wake(600);
}
function drawCover() {
  const left = Math.exp((spinAt - performance.now()) / 70);
  g.save(); g.translate(CX, CY); g.save();
  if (left > 0.0005) g.rotate(-spinDir * Math.PI * left);
  if (cover) {
    g.beginPath(); g.arc(0, 0, 124.5, 0, 7); g.clip();
    g.imageSmoothingQuality = "high"; g.drawImage(cover, -124.5, -124.5, 249, 249);
  } else {
    g.strokeStyle = C.line; g.lineWidth = 1.6; g.beginPath(); g.arc(0, 0, 3.2, 0, 7); g.stroke();  // LP 가운데 구멍
    g.scale(0.78, 0.78); g.lineWidth = 4.5 / 0.78; g.lineCap = g.lineJoin = "round";  // 글자만 줄이고 굵기는 호와 같게 둔다
    for (const [p, c] of LOGO) { g.strokeStyle = C[c]; g.stroke(p); }
  }
  g.restore(); g.translate(-CX, -CY);
  g.strokeStyle = rim; g.lineWidth = 5; g.beginPath(); g.arc(CX, CY, 126.5, 0, 7); g.stroke();  // 은빛 테두리. 굵기는 박자 원과 같다
  g.strokeStyle = C.line; g.lineWidth = 1.2; g.beginPath(); g.arc(CX, CY, 129.4, 0, 7); g.stroke();
  g.restore();
}
// 안쪽부터 저음, 중음, 고음 [반지름, 낮은 Hz, 높은 Hz, 색, 한 박에 도는 각도]
// 로고 테두리(124)와 박자 원(236) 사이를 28씩 똑같이 나눈다
const ARCS = [[152, 35, 230, "pink", 0.31], [180, 230, 2400, "sd", -0.22], [208, 2400, 16000, "teal", 0.16]];
// 곡마다 한 번, 대역별 소리 크기를 0~1로 만들어 둔다. 늘 큰 곡에서도 움직임이 보이도록 작은 소리(10%)와 큰 소리(98%) 사이로 맞추고,
// 커질 때는 바로, 작아질 때는 0.2초에 걸쳐 가라앉게 한다
function envelopes({ raw, n }) {
  return ARCS.map(([, lo, hi]) => {
    const a = Math.round(BIN(lo)), z = Math.round(BIN(hi)), e = new Float32Array(n), fall = Math.exp(-1 / SFPS / 0.2);
    for (let f = 0; f < n; f++) { let v = 0; for (let b = a; b < z; b++) v += raw[f * SB + b]; e[f] = v / (z - a) / 255; }
    const loud = e.filter(v => v > 0.1).sort(), l = loud[Math.floor(loud.length * 0.1)] ?? 0, h = loud[Math.floor(loud.length * 0.98)] ?? 1;
    for (let f = 0, last = 0; f < n; f++) last = e[f] = Math.max(e[f] > 0.1 ? clamp(0.12 + 0.88 * (e[f] - l) / (h - l + 1e-6), 0.04, 1) : 0, last * fall);
    return e;
  });
}
function drawArcs(s) {
  if (!s.on || !spec) return;
  const f = clamp(s.t * SFPS, 0, spec.n - 1.001), i = Math.floor(f);
  g.lineCap = "round";
  ARCS.forEach(([r, , , c, turn], n) => {
    const e = spec.env[n], v = e[i] + (e[i + 1] - e[i]) * (f - i), a = Math.PI / 2 + n * Math.PI * 2 / 3 + s.beat * turn, h = 0.05 + 1.35 * v, ink = K?.arcs?.[n] ?? C[c];
    glow(r, a - h, a + h, ink, 4.5, lines); g.lineCap = "round";
    g.strokeStyle = ink; g.lineWidth = 4.5;
    g.beginPath(); g.arc(CX, CY, r, a - h, a + h); g.stroke();
  });
  g.lineCap = "butt";
}
// Settings의 Beat effect 세 가지(꼬리, 파동, 발광). 흐림 필터는 무거워서 옅은 선을 겹쳐 빛나게 한다
const GLOW = 0.1, HALO = [[22, 0.07], [15, 0.1], [9, 0.16], [4, 0.26]];
function ringArc(r, a, z, c, w, alpha, cap = "butt") { g.globalAlpha = alpha; g.strokeStyle = c; g.lineWidth = w; g.lineCap = cap; g.beginPath(); g.arc(CX, CY, r, a, z); g.stroke(); }
function glow(r, a, z, c, w, alpha) {
  if (!S.beatGlow || alpha <= 0) return;
  for (const [more, v] of HALO) ringArc(r, a, z, c, w + more, v * GLOW * alpha, "round");
  g.globalAlpha = alpha;
}
function drawPulse(beat) {  // 박마다 커버에서 퍼지는 고리. 첫 박은 박자 원 밖으로도 퍼진다
  const f = beat % 1, left = 1 - f, out = 1 - left * left, w = 1 + 4 * left;
  const pulse = (r, c, v) => { glow(r, 0, 7, C.pink, w, 0.6 * left * lines); ringArc(r, 0, 7, c, w, v * left * lines); };
  pulse(132 + out * 104, C.pink, 0.5);
  if (Math.floor(beat) % 4 === 0) pulse(236 + out * 36, C.dark ? "#ffffff" : C.pink, 0.6);
}
const beatInk = () => ({ ink: K?.ink ?? C.pink, halo: K?.halo ?? C.pink });  // 박자 선과 그 둘레의 빛
function drawTail(beat) {  // 박자 선. 지난 자리는 옅고 끝으로 갈수록 밝고 굵어진다
  const { ink, halo } = beatInk(), top = -Math.PI / 2, end = top + (beat % 4) * Math.PI / 2, long = Math.min(beat * Math.PI / 2, Math.PI * 0.6), start = end - long, n = 24, [x, y] = polar(end, 236);
  ringArc(236, top, end, typeof ink === "string" ? halo : ink, 5, (typeof ink === "string" ? 0.45 : 1) * lines, "round");
  if (long > 0.01 && typeof ink === "string") {  // 조각을 이어 그리면 이음매가 보여서, 끝이 넓어지는 도형 하나를 원뿔 그라데이션으로 칠한다
    const fade = g.createConicGradient(start, CX, CY), edge = side => i => g.lineTo(...polar(start + long * i / n, 236 + side * (2.5 + 2.5 * (i / n) ** 2)));
    for (let i = 0; i <= 8; i++) fade.addColorStop(long / (2 * Math.PI) * i / 8, `rgba(${mix(rgb(halo), rgb(ink), i / 8)}, ${(i / 8) ** 2})`);
    const steps = Array.from({ length: n + 1 }, (_, i) => i);
    g.globalAlpha = lines; g.fillStyle = fade; g.beginPath(); steps.forEach(edge(1)); steps.reverse().forEach(edge(-1)); g.closePath(); g.fill();
  }
  if (K?.note) return K.note(x, y);
  for (const [r, v] of [[20, 0.13], [13, 0.26], [6, 1]]) { g.globalAlpha = v * lines; dot(x, y, r, r > 6 || !C.dark ? halo : "#ffffff"); }
}
let lines = 0;  // 박자 선과 호의 진하기. 재생 중에만 보이고, 멈추면 0.2초 동안 사라진다
function drawBeat(s) {
  head("06", "BEAT", 64, 80);
  if (still) { if (K?.keyMark) K.keyMark(); else rect(64, 106, 18, 18, K ? K.keyInk : C.fill); text("KEY " + s.keyName, 96, 122, 20, K?.lamp("KEY") ?? C.ink, { bold: true, wide: 1.15, face: K?.keyFace }); }
  if (still && s.scale !== "—") { if (K?.keyFace) g.font = "700 20px DJV"; else font(20, true, true); text(s.scale, 96 + g.measureText("KEY " + s.keyName).width * (K?.wide ? 1.15 : 1) + 12, 122, 14, C.gray); }  // 글꼴이 달라도 조성 이름의 자리는 같게

  g.save(); g.translate(ring.x, ring.y); g.scale(ring.k, ring.k); g.translate(-CX, -CY);
  if (still) {
    glow(236, 0, 7, C.pink, 1.2, 0.35); g.globalAlpha = 1;
    g.strokeStyle = C.line; g.lineWidth = 1.2; g.lineCap = "butt"; g.beginPath(); g.arc(CX, CY, 236, 0, 7); g.stroke();
    if (K?.platter) K.platter(); else drawGrooves();
    glow(126.5, 0, 7, C.gray, 5, 0.5); g.globalAlpha = 1; g.lineCap = "butt"; drawCover();
    K?.ring();
    if (D?.pending && !jobs[songId]?.error) text(`ANALYZING ${jobs[songId]?.pct ?? 0}%`, CX, CY + 184, 14, K?.dim ?? C.gray, { align: "center", sp: 1 });
  }
  if (live) lines = clamp(lines + (audio.paused ? -dt : dt) / 0.2, 0, 1);
  const beat = s.on && !audio.paused ? Math.floor(s.beat) % 4 : -1, frac = s.on ? (s.beat % 4) / 4 : 0;
  const moving = live && lines && s.on;
  if (moving && S.beatPulse) drawPulse(s.beat);
  if (moving) glow(236, -Math.PI / 2, -Math.PI / 2 + frac * 2 * Math.PI, beatInk().halo, 5, lines);
  if (live) g.globalAlpha = lines;
  if (moving && S.beatTail) { drawTail(s.beat); g.globalAlpha = lines; }
  else if (live && lines && frac > 0) { g.strokeStyle = beatInk().ink; g.lineWidth = 5; g.lineCap = "round"; g.beginPath(); g.arc(CX, CY, 236, -Math.PI / 2, -Math.PI / 2 + frac * 2 * Math.PI); g.stroke(); g.lineCap = "butt"; }
  if (live && lines && D && !D.pending) drawArcs(s);
  g.globalAlpha = 1;
  if (live) [[CX, CY - 255], [CX + 262, CY + 7], [CX, CY + 269], [CX - 262, CY + 7]].forEach(([x, y], i) => {
    const a = i * Math.PI / 2 - Math.PI / 2;
    line(...polar(a, 230), ...polar(a, 243), K?.tick ?? C.ink, 2);
    text(i + 1, x, y, 20, i === beat ? K?.lit ?? C.mark : K?.dim ?? C.gray, { align: "center" });
  });
  g.restore();
  const y = 900 + LB;
  stats(GL, GL + LW * 0.737, y, [["KEY", s.keyName], ["SCALE", s.scale], ["BAR", s.barText], ["TEMPO", s.tempo]]);
}

// ---------- 01 PLAYLIST ----------
const LIST = { row: 24 };  // x, y, w, h는 layout()이 정한다
let scroll = 0, mouse = [-1, -1], moving = null, boxing = null, dropAt = null, nameBox = [0, 0, 0, 0];
const maxScroll = () => Math.max(0, songs.length * LIST.row - LIST.h);
const inList = (x, y) => x >= LIST.x && x <= LIST.x + LIST.w && y >= LIST.y && y < LIST.y + LIST.h;
const rowAt = y => Math.floor((y - LIST.y + scroll) / LIST.row);
const gapAt = y => clamp(Math.round((y - LIST.y + scroll) / LIST.row), 0, songs.length);
function showRow(id) {
  const i = songs.findIndex(r => r.id === id);
  if (i >= 0) scroll = clamp(scroll, (i + 1) * LIST.row - LIST.h, i * LIST.row);
}
// 글자를 치는 칸은 index.html의 #search이고, 돋보기와 밑줄, 지우기 단추만 여기서 그린다
function drawSearch() {
  const on = document.activeElement === $("search");
  g.lineCap = "round"; g.strokeStyle = on ? C.pink : C.gray; g.lineWidth = 2;
  g.beginPath(); g.arc(GM + 7, 30, 5.5, 0, 7); g.moveTo(GM + 11.5, 34.5); g.lineTo(GM + 16, 39); g.stroke();
  if (filter) {
    g.strokeStyle = C.ink; g.beginPath(); g.moveTo(MR - 17, 27); g.lineTo(MR - 7, 37); g.moveTo(MR - 7, 27); g.lineTo(MR - 17, 37); g.stroke();
    hit(MR - 26, 16, 28, 31, () => closeSearch());
  }
  g.lineCap = "butt"; if (!K) line(GM, 48, MR, 48, on ? C.pink : C.line, on ? 2 : 1.4); else if (on) line(GM, 44, MR, 44, C.pink, 2);
}
// 열 사이의 경계 네 개: TITLE|ARTIST|TIME|EXT|KBPS. S.cols는 [첫 경계의 자리(목록 너비에 대한 비율), 나머지 셋이 오른쪽 끝에서 떨어진 거리]
const COL_LEAST = [110, 62, 50, 46, 58];  // 열마다 가장 좁은 너비
const baseEdges = () => [MID[2] - 7, MR - 194, MR - 136, MR - 80];
function pushEdges(b, k) {  // k번째 경계를 그대로 두고, 좁아진 쪽은 이웃한 경계를 밀어 낸다
  const least = i => GM + COL_LEAST.slice(0, i + 1).reduce((p, v) => p + v, 0), most = i => MR - COL_LEAST.slice(i + 1).reduce((p, v) => p + v, 0);
  b[k] = clamp(b[k], least(k), most(k));
  for (let i = k - 1; i >= 0; i--) b[i] = Math.min(b[i], b[i + 1] - COL_LEAST[i + 1]);
  for (let i = k + 1; i < 4; i++) b[i] = Math.max(b[i], b[i - 1] + COL_LEAST[i]);
  return b;
}
function edges() {
  const c = S.cols;
  if (!Array.isArray(c) || c.length !== 4 || !c.every(Number.isFinite)) return baseEdges();
  return pushEdges(pushEdges([GM + c[0] * (MR - GM), MR - c[1], MR - c[2], MR - c[3]], 3), 0);
}
let sizing = null;  // 끌고 있는 경계
function dragEdge(k, x) {
  sizing ??= { k, x, from: edges(), was: S.cols };
  if (x === sizing.x && S.cols === sizing.was) return;
  const b = [...sizing.from];
  b[k] += x - sizing.x; pushEdges(b, k);
  S.cols = [(b[0] - GM) / (MR - GM), MR - b[1], MR - b[2], MR - b[3]].map(v => Math.round(v * 1e4) / 1e4);
}
function endSizing(keep = true) {
  const z = sizing;
  sizing = null;
  if (!z) return;
  if (!keep) S.cols = z.was; else if (S.cols !== z.was) setting("cols", S.cols);
}
function drawPlaylist(s) {
  if (still) drawList();
  const i = view === playing ? songs.findIndex(v => v.id === songId) : -1, sum = songs.reduce((a, v) => a + v.dur, 0);
  stats(GM, MID[4], 398 + PT + R1, [["TRACK", songs.length ? `${i < 0 ? "—" : i + 1}/${songs.length}` : "—", 96],
    ["TOTAL", sum >= 3600 ? `${Math.floor(sum / 3600)}:${fmt(sum % 3600).padStart(5, "0")}` : fmt(sum)],
    ["TIME", fmt(s.t)], ["REMAIN", s.on ? "−" + fmt(D.dur - s.t) : "—"], ["QUEUE", queue.length || "—"]]);
}
function drawList() {
  head("01", "PLAYLIST", GM, 80 + PT);
  if (lists.length) {
    font(13);
    const name = fit(listOf(view).name, 150) + " ▾", nw = g.measureText(name).width;
    text(name, MR, 80 + PT, 13, C.gray, { align: "right" });
    if (view !== playing && songId) dot(MR - nw - 10, 76 + PT, 3, C.teal);  // 다른 목록이 재생 중
    nameBox = [MR - 4 - nw, 62 + PT, nw + 10, 26];
    hit(...nameBox, (x, y, e) => showMenu(e.clientX, e.clientY, listMenu()));
  }
  const { x, y, w, h, row } = LIST, E = edges(), cols = [E[2] - 14, E[3] - 14, MR - 12], AX = E[0] + 7, AR = E[1];
  const tabs = ["title", "artist", "dur", "ext", "kbps"], bounds = [x, ...E, MR];
  if (K?.tab) tabs.forEach((t, i) => K.tab(bounds[i] + (i ? 1.5 : 0), 94 + PT, bounds[i + 1] - (i < 4 ? 1.5 : 0), sorted?.key === t));
  const header = (t, key, tx, align, hx, hw) => {
    const on = sorted?.key === key;
    text(t + (on ? (sorted.dir > 0 ? " ▴" : " ▾") : ""), tx, 108 + PT, 11, K?.tabInk ? K.tabInk(on) : on ? C.mark : C.gray, { sp: 1, align });
    if (songs.length > 1) hit(hx, 94 + PT, hw, 22, () => sortBy(key));
  };
  header("TITLE", "title", x + 30, "left", x + 24, 58); header("ARTIST", "artist", AX, "left", AX - 6, Math.min(80, AR - AX));
  header("TIME", "dur", cols[0], "right", cols[0] - 50, 56); header("EXT", "ext", cols[1], "right", cols[1] - 46, 52); header("KBPS", "kbps", cols[2], "right", cols[2] - 66, 72);
  E.forEach((ex, i) => {  // 제목 줄에서 열 사이를 끌면 너비가 바뀐다. 대고 있을 때만 경계가 보인다
    const zone = [ex - 6, 92 + PT, 12, 24], on = sizing ? sizing.k === i : !dragging && !moving && !boxing && inBox(zone, ...mouse);
    hit(...zone, mx => dragEdge(i, mx), true).edge = i;
    if (on) line(ex, 97 + PT, ex, sizing ? y + h : 112 + PT, C.sd, 1.4);
  });
  line(x, y - 4, x + w, y - 4, C.line, 1.4);
  scroll = clamp(scroll, 0, maxScroll());
  clip(x, y, w, h, () => {
    const first = Math.floor(scroll / row), last = Math.min(songs.length, first + Math.ceil(h / row) + 1);
    for (let i = first; i < last; i++) {
      const r = songs[i], ry = y + i * row - scroll, j = jobs[r.id], now = r.id === songId && view === playing, picked = sel.has(r.id), over = !moving && !boxing && inList(...mouse) && rowAt(mouse[1]) === i;
      if (now && K) K.row(x, ry, w, row - 1);
      else if (now) rect(x, ry, w, row - 1, C.fill);
      else if (picked || over) rect(x, ry, w, row - 1, picked ? C.node : C.plot);
      if (now && picked) rect(x, ry, 4, row - 1, C.ink);
      if (r.id === cursor && !now) { g.strokeStyle = C.sd; g.lineWidth = 1; g.strokeRect(x + 0.5, ry + 0.5, w - 1, row - 2); }
      const ink = now ? C.on : C.ink, dim = now ? C.on : C.gray, ty = ry + 16.5, q = queue.indexOf(r.id);
      if (q >= 0) text("Q" + (q + 1), x + 7, ty, 11, now ? C.on : C.teal, { bold: true });
      else if (now) text(audio.paused ? "❚❚" : "▶", x + 9, ty - 0.5, 10, C.on);
      else text(String(i + 1).padStart(2, "0"), x + 6, ty, i > 98 ? 9.5 : 11, C.gray);
      font(13, now);
      text(fit(r.title, (r.artist ? AX - 14 : AR) - x - 30), x + 30, ty, 13, ink, { bold: now });
      if (r.artist) { font(12); text(fit(r.artist, AR - AX), AX, ty, 12, dim); }
      text(r.dur ? fmt(r.dur) : "—", cols[0], ty, 12, ink, { align: "right" });
      if (j?.error) text("FAILED", cols[2], ty, 12, now ? C.on : C.mark, { align: "right" });
      else if (j && !j.bg) { const bx = E[2] + 14, bw = MR - 48 - bx; rect(bx, ry + 10, bw, 3, now ? C.on + "66" : C.faint); rect(bx, ry + 10, bw * j.pct / 100, 3, now ? C.on : C.teal); text(j.pct + "%", cols[2], ty, 11, dim, { align: "right" }); }
      else { text(r.ext, cols[1], ty, 12, dim, { align: "right" }); text(r.kbps || "—", cols[2], ty, 12, dim, { align: "right" }); }
    }
    if (boxing?.to != null) {  // 빈 곳에서 끌어 고르는 상자
      const a = clamp(boxing.y - scroll, y, y + h), z = clamp(boxing.to - scroll, y, y + h), l = clamp(Math.min(boxing.x, mouse[0]), x, x + w), q = clamp(Math.max(boxing.x, mouse[0]), x, x + w);
      g.globalAlpha = 0.18; rect(l, Math.min(a, z), q - l, Math.abs(z - a), C.teal); g.globalAlpha = 1;
      g.strokeStyle = C.teal; g.lineWidth = 1; g.strokeRect(l + 0.5, Math.min(a, z) + 0.5, Math.max(0, q - l - 1), Math.max(0, Math.abs(z - a) - 1));
    }
    const gap = moving ? moving.at : dropAt;
    if (gap != null) rect(x, clamp(y + gap * row - scroll - 1.5, y, y + h - 3), w, 3, C.teal);
  });
  if (!songs.length && filter) text("No results", x + w / 2, y + 112, 14, C.gray, { align: "center" });
  else if (!songs.length) { text("Drop music files or folders here", x + w / 2, y + 112, 14, C.gray, { align: "center" }); text("Subfolders are included", x + w / 2, y + 136, 12, C.gray, { align: "center" }); }
  const m = maxScroll();
  if (m) { const th = Math.max(24, h * h / (h + m)); rect(x + w + 6, y, 3, h, C.faint); rect(x + w + 6, y + (h - th) * scroll / m, 3, th, C.gray); hit(x + w + 1, y, 13, h, (_, my) => { scroll = clamp((my - y - th / 2) / (h - th) * m, 0, m); }, true); }
}

// ---------- 02 METER ----------
const NB = 44, bars = new Float32Array(NB), peaks = new Float32Array(NB);
// 잘 바뀌지 않는 그림은 한 번만 그려 두고 쓴다. key가 달라지면 다시 그린다
const kept = new Map(), px = () => cv.width / innerWidth * scale;
function keep(name, key, w, h, draw) {
  let k = kept.get(name);
  if (!k) kept.set(name, k = { c: document.createElement("canvas") });
  const p = px();
  if (k.of !== D || k.key !== key || k.theme !== themed || k.p !== p) {
    Object.assign(k, { of: D, key, theme: themed, p });
    k.c.width = Math.ceil(w * p); k.c.height = Math.ceil(h * p);
    const main = g;
    g = k.c.getContext("2d"); g.setTransform(p, 0, 0, p, 0, 0);
    try { draw(); } finally { g = main; }
  }
  return k.c;
}
function box(x, y, w, h, title) {
  if (K) { K.box(x, y, w, h); if (title) text(title, x + 14, y + 23, 13, K.boxInk, { sp: 1.5 }); return; }
  g.strokeStyle = C.line; g.lineWidth = 1.5; g.strokeRect(x, y, w, h);
  if (title) text(title, x + 14, y + 23, 13, C.gray, { sp: 1.5 });
}
function drawMeter(s) {
  head("02", "METER", GR, 80 + MT);
  const WW = SUB[2] + BW - GR, X = GR + 4, XW = WW - 8, by = 188 + MT;
  if (live && s.on) {
    const at = XW * s.t / D.dur, shape = (played, key) => keep(key, XW, XW, 56, () => {
      D.wave.forEach((v, i) => { const h = Math.max(1, v / 255 * 54); rect(i * XW / 310, 55 - h, XW / 476, h, played ? C.ink : C.wave); });
      if (!played || D.pending) return;  // 분홍 선: 단기 음량 -40~0 LUFS
      g.strokeStyle = C.pink; g.lineWidth = 1.8; g.beginPath();
      for (let x = 0; x < XW; x += 2) { const l = D.lufs.s[Math.floor(x / XW * D.dur * 10)] ?? -60, y = 55 - clamp((l + 40) / 40, 0, 1) * 54; x ? g.lineTo(x, y) : g.moveTo(x, y); }
      g.stroke();
    });
    const px = X + at, one = shape(true, "played"), two = shape(false, "ahead"), k = one.width / XW, cut = clamp(Math.round(at * k), 0, one.width), wh = one.height / k;
    if (cut) g.drawImage(one, 0, 0, cut, one.height, X, by - 55, cut / k, wh);
    if (cut < two.width) g.drawImage(two, cut, 0, two.width - cut, two.height, X + cut / k, by - 55, (two.width - cut) / k, wh);
    line(px, 98 + MT, px, 193 + MT, C.pink, 2);
    hit(GR, 98 + MT, WW, 95, x => seek((x - X) / XW * D.dur), true);
  }
  const T = 210 + MT, cy = T + 11 + BH / 2, amp = BH * 0.36, step = Math.min(6, 2400 / BW), R = Math.min(BW / 2 - 40, BH / 2 - 25);
  const vx = SUB[2] + BW / 2, d = R * 0.6;
  if (still) {
    box(GR, 98 + MT, WW, 95, "WAVEFORM");
    text("LOUDNESS S", GR + 108, 121 + MT, 13, K ? C.pink : C.mark, { sp: 1.5 });
    for (const [i, t] of ["SCOPE", "SPECTRUM", "VECTOR"].entries()) {
      const x = SUB[i];
      if (t !== "VECTOR") for (let k = 1; k < 4; k++) { line(x + k * BW / 4, T, x + k * BW / 4, T + BH, C.faint); line(x, T + k * BH / 4, x + BW, T + k * BH / 4, C.faint); }
      box(x, T, BW, BH, t);
    }
    g.strokeStyle = C.line; g.lineWidth = 1.2;
    for (const r of [R, R / 2]) { g.beginPath(); g.arc(vx, cy, r, 0, 7); g.stroke(); }
    line(vx - R, cy, vx + R, cy, C.line); line(vx, cy - R, vx, cy + R, C.line);
    line(vx - d, cy - d, vx + d, cy + d, C.ink, 1.2); line(vx - d, cy + d, vx + d, cy - d, C.ink, 1.2);
  }
  if (live && s.on) listen();
  if (live && started && s.on) {
    // 스코프: 지금 들리는 곳에서 가장 가까운 상승 0점에 맞춰 흔들림을 줄인다
    const span = Math.ceil((BW - 2) * step) + 1;
    let o = end - span;
    for (let i = o; i > Math.max(1, o - 1400); i--) if (bufL[i - 1] < 0 && bufL[i] >= 0) { o = i; break; }
    clip(SUB[0] + 1, T + 1, BW - 2, BH - 2, () => {
      for (const [b, c, w] of [[bufR, C.gray, 1.3], [bufL, C.pink, 2.4]]) {
        g.strokeStyle = c; g.lineWidth = w; g.lineJoin = "bevel"; g.beginPath();
        for (let i = 0; i <= BW - 2; i++) { const y = cy - clamp(b[o + Math.round(i * step)], -1, 1) * amp; i ? g.lineTo(SUB[0] + 1 + i, y) : g.moveTo(SUB[0] + 1, y); }
        g.stroke();
      }
      g.lineJoin = "miter";
    });
    // 벡터: 위아래 = 모노, 좌우 = 스테레오 차이
    clip(vx - R, cy - R, 2 * R, 2 * R, () => {
      g.fillStyle = C.pink; g.beginPath();
      for (let i = end - 4096; i < end; i += 5) g.rect(vx + (bufR[i] - bufL[i]) * R * 0.7 - 1, cy - (bufL[i] + bufR[i]) * R * 0.7 - 1, 2.2, 2.2);
      g.fill();
    });
  }
  if (live && s.on) {
    // 스펙트럼: 파일에서 미리 만든 스펙트로그램을 재생 위치에서 읽어 늦지 않는다. 멈추면 가라앉는다
    const f = spec && !audio.paused ? clamp(s.t * SFPS, 0, spec.n - 1.001) : -1, fi = Math.floor(f), fall = Math.exp(-dt / 0.15);
    let top = 0;
    for (let i = 0; i < NB; i++) {
      if (f < 0) bars[i] = bars[i] < 0.002 ? 0 : bars[i] * fall;
      else {
        const a = Math.round(BIN(30 * (16000 / 30) ** (i / NB))), z = Math.max(a + 1, Math.round(BIN(30 * (16000 / 30) ** ((i + 1) / NB))));
        let m = 0;
        for (let b = a; b < z; b++) { const u = spec.raw[fi * SB + b]; m = Math.max(m, u + (spec.raw[(fi + 1) * SB + b] - u) * (f - fi)); }
        bars[i] = clamp((m / 255 * 75 - 3) / 72, 0, 1);
      }
      if (bars[i] > bars[top]) top = i;
      peaks[i] = Math.max(bars[i], peaks[i] - 1.3 * dt);
    }
    const base = T + BH - 6, sx = SUB[1] + 11, sw = (BW - 21) / NB, bw = sw * 0.58, sh = BH - 44;
    if (started) bars.forEach((v, i) => { const x = sx + i * sw; rect(x, base - v * sh, bw, v * sh, i === top && v > 0.05 ? C.pink : C.ink); rect(x, base - 3 - peaks[i] * sh, bw, 2.1, C.pink); });
  }
  drawVU();
  const l = s.on && !D.pending ? between(D.lufs.m, s.t * 10) : null, f = v => v == null ? "—" : v.toFixed(1).replace("-", "−");
  if (momentAt != null && (s.t < momentAt - 0.05 || s.t >= momentAt + 0.4)) momentAt = null;
  if (still && D) {  // 누르면 그 값만 새로 잰다
    const w = Math.min(BW, 130), y = 384 + MT + RM;
    hit(SUB[0] - 4, y, w, 48, () => { momentAt = state().t; }).tip = "resetMoment";
    hit(SUB[2] - 4, y, w, 48, () => { rmsMax = 0; levCut(); }).tip = "resetRms";
    hit(GE - 38, 93 + MT, 40, 20, () => { tpMax = 0; if (!lev) levCut(); }).tip = "resetPeak";
  }
  // 이 줄은 위 상자들의 왼쪽 선에 맞춘다
  stat("MOMENTARY", l == null ? "—" : (l <= -70 || momentAt != null ? "−∞" : f(l)) + " LUFS", SUB[0], 398 + MT + RM);
  stat("INTEGRATED", D?.lufs.i == null ? "—" : f(D.lufs.i) + " LUFS", SUB[1], 398 + MT + RM); stat("RMS MAX", !D ? "—" : (rmsMax > 1e-10 ? f(10 * Math.log10(rmsMax) + 3.0103) : "−∞") + " dB", SUB[2], 398 + MT + RM);
}

const between = (a, x) => { const i = clamp(Math.floor(x), 0, a.length - 1), v = a[i] ?? -70; return v + ((a[i + 1] ?? v) - v) * (x - i); };  // 0.1초 간격 값 사이를 잇는다

// VU: METER 오른쪽 끝 칸. 왼쪽 막대 L, 오른쪽 막대 R
const VU = [0, 1].map(() => ({ ms: 0, peak: -90, hold: 0 })), SEG = 36;
// foobar2000과 같은 두 값. 곡이 시작된 뒤 실제로 들은 부분의 최댓값이고, 곡이 바뀌거나 정지했다 다시 재생하거나 숫자를 누르면 새로 잰다
// TP: Loudness Meter의 true peak / RMS MAX: Loudness History의 RMS max (300ms 평균을 0.1초마다, 사인파 = 0dB가 되게 +3dB)
let lev = null, tpMax = 0, rmsMax = 0, levAt = null, runs = [], levOver = false;  // runs: 끊김 없이 들은 구간 [시작, 끝, 이미 센 RMS 창]
function levFold(run, from) {
  const n = lev.length / 2;
  for (let i = Math.floor(from * 50), z = Math.min(n - 1, Math.floor(run[1] * 50)); i <= z; i++) if (lev[2 * i] > tpMax) tpMax = lev[2 * i];
  for (let s; (s = Math.round(run[0] * 50) + 5 * run[2]) + 15 <= Math.min(n, run[1] * 50 + 0.01); run[2]++) {
    let ms = 0;
    for (let i = s; i < s + 15; i++) ms += lev[2 * i + 1];
    if (ms / 15 > rmsMax) rmsMax = ms / 15;
  }
}
// 여기까지 들은 부분을 끊어, 방금 지운 값이 이미 들은 소리로 다시 채워지지 않게 한다
function levCut() { if (!lev) { runs = []; levAt = null; } else if (levAt != null) runs.push([levAt, levAt, 0]); }
let momentAt = null;  // MOMENTARY를 지운 시각. 0.4초치 소리가 새로 모일 때까지 비워 둔다
function levReset() { momentAt = null; tpMax = rmsMax = 0; levAt = null; runs = []; levOver = false; }
function levStop() { rmsMax = 0; levAt = null; levOver = true; }  // 정지하면 RMS MAX는 바로 지우고 TP는 다음 재생까지 남긴다
async function loadLevels(id, signal) {
  lev = null; levReset();
  const b = await fetch(`/library/${id}/levels.bin`, { signal }).then(r => r.ok ? r.arrayBuffer() : null).catch(() => null);
  if (!b || signal.aborted) return;
  lev = new Float32Array(b);
  for (const v of runs) levFold(v, v[0]);  // 재는 동안 이미 들은 부분
  wake();
}
function hearLevels() {
  if (levOver || audio.paused && !audio.ended) { levAt = null; return; }
  const t = Math.max(0, audio.currentTime);
  if (levAt != null && t <= levAt && levAt - t < 0.2) return;
  if (levAt == null || t < levAt) runs.push([levAt = t < 0.3 ? 0 : t - 0.05, t, 0]);
  const run = runs.at(-1);
  run[1] = t;
  if (lev) levFold(run, levAt);
  levAt = t;
}
// 창이 가려져 화면을 그리지 않는 동안에도 들은 부분을 놓치지 않는다
for (const e of ["timeupdate", "ended"]) audio.addEventListener(e, hearLevels);
audio.addEventListener("seeking", () => { levAt = null; });
audio.addEventListener("play", () => { if (levOver) levReset(); });
function drawTruePeak() {
  hearLevels();
  const v = +(20 * Math.log10(tpMax || 1e-12)).toFixed(2);
  const s = v < -200 ? "−∞" : (v > 0 ? "+" : v < 0 ? "−" : "") + Math.abs(v).toFixed(2), size = s.length > 5 ? 10 : 12;
  text(s, GE - 18, 107.5 + MT, size, v > 0 ? C.mark : C.ink, { bold: true, align: "center" });
}
function drawVU() {
  const VMIN = S.vuMin;
  const x0 = GE - 36, y0 = 123 + MT, h = 231 + RM, sh = h / SEG;  // 숫자 윗변부터 상자 아랫변까지가 왼쪽 패널들의 높이와 같다
  if (still) box(x0, 117 + MT, GE - x0, 243 + RM);
  if (!live) return;
  drawTruePeak();
  VU.forEach((m, c) => {
    const buf = c ? bufR : bufL;
    let sum = 0, pk = 0;
    // 지금 들리는 1024표본(약 21ms). 커질 때는 바로 따라가고 작아질 때만 천천히 내려간다
    if (started && D) for (let i = end - 1024; i < end; i++) { const a = buf[i]; sum += a * a; if (Math.abs(a) > pk) pk = Math.abs(a); }
    sum /= 1024; m.ms += (sum - m.ms) * (sum > m.ms ? 1 : 1 - Math.exp(-dt / 0.13));
    const p = 20 * Math.log10(pk + 1e-6), db = 10 * Math.log10(m.ms + 1e-9), x = x0 + 6 + c * 13;
    if (p >= m.peak) { m.peak = p; m.hold = 1; } else if ((m.hold -= dt) < 0) m.peak -= 24 * dt;
    for (let i = 0; i < SEG; i++) {
      const d = VMIN * (i + 0.5) / SEG;
      rect(x, y0 + i * sh + 1, 11, sh - 2, db >= d ? K?.vu ? K.vu(i / (SEG - 1)) : (d > -6 ? C.ink : d > -18 ? C.pink : d > -30 ? C.sd : C.low) : C.faint);
    }
    if (m.peak > VMIN) rect(x, clamp(y0 + h * m.peak / VMIN, y0, y0 + h - 2), 11, 2, m.peak > -0.1 ? C.pink : C.ink);
  });
}

// ---------- 03 SPECTROGRAM ----------
const SB = 160, SFPS = 50, CHUNK = 1000;
let spec = null;
async function loadSpec(id) {
  const r = await fetch(`/library/${id}/spec.bin`);
  if (!r.ok || id !== songId) return;
  const raw = new Uint8Array(await r.arrayBuffer());
  if (id !== songId) return;
  spec = { raw, n: raw.length / SB, tiles: [] };
  spec.env = envelopes(spec); wake();
}
function tile(k) {  // 보이는 구간만 1000프레임(20초)씩 이미지로 만들어 둔다
  if (spec.tiles[k]) return spec.tiles[k];
  const n = Math.min(CHUNK, spec.n - k * CHUNK), c = document.createElement("canvas"), q = c.getContext("2d");
  c.width = n; c.height = SB;
  const im = q.createImageData(n, SB), px = new Uint32Array(im.data.buffer), pal = new Uint32Array(RAMP.buffer);
  for (let x = 0; x < n; x++) for (let b = 0; b < SB; b++) px[(SB - 1 - b) * n + x] = pal[spec.raw[(k * CHUNK + x) * SB + b]];
  q.putImageData(im, 0, 0);
  return spec.tiles[k] = c;
}
const HZ = i => 20 * 1000 ** ((i + 0.5) / SB), BIN = hz => SB * Math.log(hz / 20) / Math.log(1000);
const LOWS = 60, TILT = Array.from({ length: SB }, (_, i) => 3 * Math.log2(HZ(i) / 1000)), specDb = (v, i) => v / 255 * 75 - 85 - TILT[i];  // 화면용 고음 보정을 뺀 실제 dB
let shapes = null, heardAt = {};
// 음높이가 정확히 f인 저음이 spec.bin에 어떤 모양으로 찍히는지 1/8반음 간격으로 미리 구해 둔다 (analyze.py의 write_spectrogram과 같은 계산)
function lowShapes() {
  const df = 44100 / 8192, lobe = d => (d = Math.abs(d)) < 1e-4 ? 1 : Math.abs(d - 1) < 1e-4 ? 0.5 : Math.abs(Math.sin(Math.PI * d) / (Math.PI * d * (1 - d * d)));
  return Array.from({ length: 305 }, (_, n) => {
    const f = 28 * 2 ** (n / 96), at = j => lobe(j - f / df);
    return { f, db: Array.from({ length: LOWS }, (_, i) => {
      const a = Math.ceil(20 * 1000 ** (i / SB) / df), b = Math.ceil(20 * 1000 ** ((i + 1) / SB) / df), p = HZ(i) / df, k = Math.floor(p);
      let v = 0;
      if (b > a) for (let j = a; j < b; j++) v = Math.max(v, at(j)); else v = at(k) * (1 - p + k) + at(k + 1) * (p - k);
      return 20 * Math.log10(Math.max(v, 1e-3));
    }) };
  });
}
// 지금 가장 큰 저음(28~250Hz)의 음높이. 스펙트로그램 한 칸이 0.75반음이라 주변 칸의 모양까지 맞춰 본다
function bassAt(f) {
  const a = Math.max(0, f - 2), z = Math.min(spec.n - 1, f + 2), db = Array(LOWS).fill(0);
  let bi = 0, loud = 0;
  for (let i = 0; i < LOWS; i++) {
    let v = 0;
    for (let j = a; j <= z; j++) v += spec.raw[j * SB + i];
    v /= z - a + 1; db[i] = specDb(v, i);
    if (HZ(i) > 28 && HZ(i) < 250 && (!bi || db[i] > db[bi])) { bi = i; loud = v; }
  }
  if (loud < 90) return null;
  let best = null, least = Infinity;
  for (const s of shapes ??= lowShapes()) {
    if (Math.abs(Math.log2(s.f / HZ(bi))) > 1 / 6) continue;
    let w = 0, m = 0, q = 0;
    for (let i = Math.max(0, bi - 3); i <= Math.min(LOWS - 1, bi + 3); i++) { const u = 10 ** ((db[i] - db[bi]) / 20), d = db[i] - s.db[i]; w += u; m += u * d; q += u * d * d; }
    const err = q / w - (m / w) ** 2;
    if (err < least) { least = err; best = s.f; }
  }
  return best;
}
// 고음 칸에는 여러 주파수(n개) 가운데 가장 큰 값이 들어 있고, 저음은 긴 창으로 재서 잡음이 작게 적힌다. 둘 다 같은 기준으로 되돌린다
const EVEN = Array.from({ length: SB }, (_, i) => { const w = HZ(i) < 300 ? 4 : HZ(i) < 1500 ? 2 : 1, n = 0.0432 * HZ(i) / (21.5 / w) / 1.5; return Math.max(1, Math.sqrt(2 * (Math.log(Math.max(n, 1)) + 0.577)) / 1.253) / Math.sqrt(w); });
function brightAt(f) {  // 소리의 무게중심 주파수. 앞뒤 0.1초를 함께 본다
  let sum = 0, all = 0;
  for (let j = Math.max(0, f - 5); j <= Math.min(spec.n - 1, f + 5); j++) for (let i = 0; i < SB; i++) {
    const v = spec.raw[j * SB + i];
    if (v) { const u = 10 ** (specDb(v, i) / 20) * HZ(i) / EVEN[i]; all += u; sum += u * HZ(i); }  // 칸 폭이 주파수에 비례한다
  }
  return all > 0 ? sum / all : null;
}
function drawSpec(s) {
  head("03", "SPECTROGRAM", GM, SY);
  const X0 = GM, XL = GM + 48, X1 = GE, Y0 = SY + 18, PX = XL + (X1 - XL) * 0.297, YS = Y0 + SH + 38, PPS = S.specSpeed, tx = t => PX + (t - s.t) * PPS;
  const [lo, hi] = S.specRange.split("-").map(Number), a = Math.log10(lo / 20) / 3, z = Math.log10(hi / 20) / 3;
  const fy = f => Y0 + SH * (1 - (Math.log10(f / 20) / 3 - a) / (z - a)), seen = f => f > lo * 1.1 && f < hi * 0.95;
  let peak = null, bass = null, bright = null;
  if (live && s.on) clip(XL, Y0, X1 - XL, SH, () => {
    if (spec) {
      g.imageSmoothingEnabled = true;
      const w = CHUNK / SFPS, first = Math.max(0, Math.floor((s.t - (PX - XL) / PPS) / w)), last = Math.min(Math.ceil(spec.n / CHUNK) - 1, Math.floor((s.t + (X1 - PX) / PPS) / w));
      for (let k = first; k <= last; k++) { const c = tile(k); g.drawImage(c, 0, (1 - z) * SB, c.width, (z - a) * SB, tx(k * w), Y0, c.width / SFPS * PPS + 0.5, SH); }
      const f = Math.min(Math.round(s.t * SFPS), spec.n - 1) * SB;
      let bi = 0;
      for (let i = 1; i < SB; i++) if (spec.raw[f + i] > spec.raw[f + bi]) bi = i;
      if (spec.raw[f + bi] > 60) {
        peak = HZ(bi);
        if (heardAt.of !== spec || heardAt.f !== f) heardAt = { of: spec, f, bass: bassAt(f / SB), bright: brightAt(f / SB) };
        ({ bass, bright } = heardAt);
      }
    } else text("Preparing spectrogram", PX + 20, Y0 + SH / 2, 13, C.gray);
    g.fillStyle = C.bg + "6b"; g.fillRect(PX, Y0, X1 - PX, SH);  // 아직 재생하지 않은 부분은 옅게
    for (let b = Math.max(0, Math.floor(beatAt(Math.max(0, s.t - (PX - XL) / PPS)))); !D.pending && b < D.beats.length; b++) {
      const x = tx(D.beats[b]);
      if (x > X1) break;
      const bar = b % 4 === 0;
      line(x, bar ? Y0 : Y0 + SH - 7, x, Y0 + SH, C.ink + (bar ? "38" : "66"), bar ? 1.4 : 1);
      if (bar) text(b / 4 + 1, x + 6, Y0 + 17, 13, C.ink, { bold: true });
    }
  });
  if (still) for (const [f, n] of [[50, "50"], [100, "100"], [300, "300"], [1000, "1k"], [3000, "3k"], [10000, "10k"]]) if (seen(f)) text(n, XL - 9, fy(f) + 4, 11, C.gray, { align: "right" });
  if (live) {
    for (const f of [100, 1000, 10000]) if (seen(f)) { line(XL, fy(f), X1, fy(f), C.ink + "1a"); line(XL - 5, fy(f), XL, fy(f), C.gray); }
    g.strokeStyle = C.line; g.lineWidth = 1.5; g.strokeRect(X0, Y0, X1 - X0, SH); line(XL, Y0, XL, Y0 + SH, C.line, 1.5);
    line(PX, Y0 - 12, PX, Y0 + SH + 12, C.ink, 2.4);
  }
  if (peak && seen(peak)) { const y = fy(peak); g.fillStyle = C.teal; g.beginPath(); g.moveTo(XL, y); g.lineTo(XL - 7, y - 4.5); g.lineTo(XL - 7, y + 4.5); g.fill(); dot(PX, y, 4.5, C.teal); }
  if (live && s.on) hit(XL, Y0, X1 - XL, SH, x => seek(s.t + (x - PX) / PPS));
  const note = f => { const m = Math.round(69 + 12 * Math.log2(f / 440)); return PITCH[m % 12] + (Math.floor(m / 12) - 1); }, freq = f => f >= 1000 ? (f / 1000).toFixed(1) + " kHz" : Math.round(f) + " Hz";
  const hz = f => f >= 1000 ? f / 1000 + " kHz" : f + " Hz";
  const row = [["BASS", bass ? note(bass) : "—"], ["BRIGHT", bright ? freq(bright) : "—"], ["LOUDEST", peak ? freq(peak) : "—"], ["PITCH", peak ? note(peak) : "—"]], range = ["RANGE", hz(lo) + " – " + hz(hi)];
  // PITCH는 위의 QUEUE와 같은 자리. tall에서는 그 자리에 RANGE가 오므로 다섯 칸을 고르게 놓는다
  if (place === "tall") stats(GM, RANGEX, YS, [...row, range]); else { stats(GM, MID[4], YS, row); stat(...range, RANGEX, YS); }
}

// ---------- 04 METADATA ----------
function drawMeta() {
  const top = QT, gap = QG, x2 = QX + QW * 0.6;
  head("04", "METADATA", QX, top);
  const m = lib.get(songId) ?? {}, col = (title, x, w, lx, rows) => {
    text(title, x, top + 30, 12, K?.sub ?? C.mark, { bold: true, sp: 1.5 });
    line(x, top + 40, x + w, top + 40, C.line, 1.4);
    rows.forEach(([k, v], i) => {
      const y = top + 66 + i * gap;
      text(k, x, y, 12, K ? K.meta(i) : C.gray, { sp: 1 });
      font(14); text(fit(String(v || "—"), w - lx), x + lx, y, 14, v ? C.ink : C.line);
      const under = y + (K ? (gap - 10) / 2 : gap - 26);  // 특수 테마는 테두리가 있어서 글자가 칸 한가운데 오게 긋는다
      if (i < rows.length - 1) line(x, under, x + w, under, K?.rule ?? C.faint);
    });
  };
  const ch = { 1: "mono", 2: "stereo" }[m.channels] ?? m.channels;
  col("TRACK", QX, x2 - QX - 20, 84, [["TITLE", m.title], ["ARTIST", m.artist], ["ALBUM", m.album], ["ALB.ART", m.albumArtist], ["NUMBER", m.track], ["LENGTH", m.dur && `${fmt(m.dur)}.${String(Math.floor(m.dur % 1 * 1000)).padStart(3, "0")}`]]);
  col("FILE", x2, QX + QW - x2, 92, [["CODEC", m.codec], ["PROFILE", m.profile], ["BITRATE", m.kbps && m.kbps + " kbps"], ["SAMPLE", m.rate && m.rate + " Hz"], ["CHANNELS", ch], ["ENCODING", m.codec && (m.lossless ? "lossless" : "lossy")]]);
  if (m.codec) dot(QX + QW - 4, top + 61 + 5 * gap, 4, m.lossless ? C.good : C.pink);
}

// ---------- 05 DOTS ----------
const rgb = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16));
let RAMP, ROWC, groove, rim;
function applyTheme() {
  themed = S.theme;
  const theme = THEMES[themed] ?? THEMES.pink;
  Object.assign(C, { dark: false, skin: "", fill: theme.pink, low: theme.teal, good: theme.low ?? theme.teal }, theme);
  K = SKINS[C.skin] ?? null; document.documentElement.className = C.skin;
  if (K?.fonts) Promise.all(K.fonts.map(f => document.fonts.load(f))).catch(() => {}).then(() => wake());  // 이 테마에서만 쓰는 글꼴은 고를 때 불러온다
  localStorage.theme = themed;  // 다음에 켤 때 설정을 읽기 전부터 이 색으로 그린다
  const root = document.documentElement.style;
  for (const k in C) if (typeof C[k] === "string" && k !== "name") root.setProperty("--" + k, C[k]);
  root.colorScheme = C.dark ? "dark" : "light";
  const at = [0, 0.28, 0.5, 0.7, 0.86, 1], ramp = C.ramp.map(rgb), rows = (K?.dots ?? [C.pink, C.mid, C.teal]).map(rgb);
  RAMP = new Uint8ClampedArray(1024);
  for (let i = 0; i < 256; i++) {
    const v = i / 255, k = Math.max(1, at.findIndex(p => p >= v));
    RAMP.set([...mix(ramp[k - 1], ramp[k], (v - at[k - 1]) / (at[k] - at[k - 1])), 255], i * 4);
  }
  ROWC = Array.from({ length: 13 }, (_, i) => i < 7 ? mix(rows[0], rows[1], i / 6) : mix(rows[1], rows[2], Math.min(1, (i - 6) / 4))).map(c => `rgb(${c})`);
  if (spec) spec.tiles = [];
  shadeGroove();
}
const LIGHT = -1.15;  // 빛이 비치는 방향. 홈과 테두리가 같다
function shadeGroove() {
  groove = g.createConicGradient(LIGHT, CX, CY);
  rim = g.createConicGradient(LIGHT, CX, CY);
  const tone = (a, b, v) => `rgb(${mix(rgb(a), rgb(b), v).map(Math.round)})`;
  const lit = C.dark ? tone(C.line, C.ink, 0.7) : tone(C.line, "#ffffff", 0.85), low = tone(C.line, C.gray, C.dark ? 0.25 : 0.55);
  for (const [at, c] of [[0, lit], [0.05, lit], [0.2, low], [0.36, C.line], [0.5, lit], [0.62, C.line], [0.8, low], [0.95, lit], [1, lit]]) rim.addColorStop(at, c);
  for (const [at, c] of [[0, C.g1], [0.1, C.g2], [0.4, C.g2], [0.5, C.g1], [0.6, C.g2], [0.9, C.g2], [1, C.g1]]) groove.addColorStop(at, c);
}
const STRIP = 32;
function drawStrip(n, pad, step, big, sy, cy) {
  for (let r = 0; r < 13; r++) {
    g.fillStyle = ROWC[r]; g.beginPath();
    for (let k = 0; k < STRIP && n * STRIP + k < D.lr.length; k++) for (const side of [0, 1]) {
      const v = D.dots[((n * STRIP + k) * 2 + side) * 13 + r] / 255;
      if (v < 0.04) continue;
      const x = pad + k * step, y = cy + (side ? 1 : -1) * (8 + r * 6.35) * sy, rad = big * (0.4 + 2.5 * v * v * (r > 9 ? 0.75 : 1));
      g.moveTo(x + rad, y); g.arc(x, y, rad, 0, 7);
    }
    g.fill();
  }
  for (const [sl, kick] of D.drums) if (kick && sl >= n * STRIP && sl < (n + 1) * STRIP) rect(pad + (sl - n * STRIP) * step - 2, cy - 1, 4, 2, C.ink);
}
function drawDots(s) {
  const top = DT, tall = DH, cy = top + 18 + tall / 2, sy = tall / 182, big = clamp(sy, 0.85, 1.4), step = 5.95 * big, NS = Math.floor((DE - DX) / step), y1 = top + tall + 56;
  head("05", "DOTS", DX, top);
  const i = s.on ? Math.min(Math.floor(s.beat * 4), D.lr.length - 1) : 0, right = DE - 4;
  if (live && s.on) {
    const p = px(), pad = 6, w = STRIP * step, first = Math.floor(Math.max(0, i - NS) / STRIP), last = Math.floor(i / STRIP), snap = v => Math.round((v * scale + ox) * p / scale) / p - ox / scale;
    clip(DX, top + 10, DE - DX, tall + 16, () => {
      for (let n = first; n <= last; n++) {  // 32칸씩 한 번만 그려 두고 밀어 준다
        const c = keep("dots" + n % 16, `${n} ${step} ${tall}`, w + 2 * pad, tall + 16, () => drawStrip(n, pad, step, big, sy, 8 + tall / 2));
        g.drawImage(c, right - (s.beat * 4 - n * STRIP) * step - pad, top + 10, c.width / p, c.height / p);
      }
      const x1 = right + 0.5;  // 지난 칸일수록 옅게 한다. 가운데 킥 표시는 그대로 둔다
      const fade = g.createLinearGradient(right - NS * step, 0, right, 0);
      fade.addColorStop(0, C.bg + "9e"); fade.addColorStop(1, C.bg + "00");
      g.fillStyle = fade; g.fillRect(DX, top + 10, x1 - DX, cy - 2 - top - 10); g.fillRect(DX, cy + 2, x1 - DX, top + tall + 26 - cy - 2);
    });
  }
  if (live) { g.strokeStyle = C.ink; g.lineWidth = 1.8; g.strokeRect(DE - 8, top + 18, 8, tall); }
  const p = a => s.on ? a[i] + " %" : "—";
  stats(DX, DX + 0.847 * (DE - DX), y1, [["GRID", "1/16"], ["L · R", s.on ? `${D.lr[i]} · ${100 - D.lr[i]}` : "—"], ["LOWS", p(D?.lows)], ["HIGHS", p(D?.highs)]]);
}

// ---------- 재생 조작 ----------
// 아이콘은 가운데 (0, 0) 기준 약 18px 크기로 그린다
const poly = (...p) => { g.beginPath(); p.forEach(([x, y], i) => i ? g.lineTo(x, y) : g.moveTo(x, y)); g.closePath(); };
const solid = (...p) => { poly(...p); g.fill(); g.stroke(); };
const plus = (x, y) => { g.beginPath(); g.moveTo(x - 3, y); g.lineTo(x + 3, y); g.moveTo(x, y - 3); g.lineTo(x, y + 3); g.stroke(); };
const ICON = {
  play: () => solid([-4, -7], [7.5, 0], [-4, 7]),
  pause: () => { g.fillRect(-7, -8, 5, 16); g.fillRect(2, -8, 5, 16); },
  stop: () => solid([-5.5, -5.5], [5.5, -5.5], [5.5, 5.5], [-5.5, 5.5]),
  prev: () => { solid([7, -6], [-2.5, 0], [7, 6]); g.fillRect(-8, -7, 3, 14); },
  next: () => { solid([-7, -6], [2.5, 0], [-7, 6]); g.fillRect(5, -7, 3, 14); },
  addFiles: () => { poly([-7, -9], [2, -9], [7, -4], [7, 9], [-7, 9]); g.stroke(); g.beginPath(); g.moveTo(2, -9); g.lineTo(2, -4); g.lineTo(7, -4); g.stroke(); plus(0, 3); },
  addFolder: () => { poly([-10, -7], [-3.5, -7], [-1, -4], [10, -4], [10, 8], [-10, 8]); g.stroke(); plus(0, 2.2); },
  // 세로선(마디 첫 박)을 화살표 쪽으로 옮긴다
  beatEarlier: () => { g.beginPath(); g.moveTo(8, -8); g.lineTo(8, 8); g.moveTo(3, 0); g.lineTo(-8, 0); g.moveTo(-3.5, -4.5); g.lineTo(-8, 0); g.lineTo(-3.5, 4.5); g.stroke(); },
  beatLater: () => { g.beginPath(); g.moveTo(-8, -8); g.lineTo(-8, 8); g.moveTo(-3, 0); g.lineTo(8, 0); g.moveTo(3.5, -4.5); g.lineTo(8, 0); g.lineTo(3.5, 4.5); g.stroke(); },
  fineEarlier: () => { g.beginPath(); g.moveTo(2.5, -5.5); g.lineTo(-3, 0); g.lineTo(2.5, 5.5); g.stroke(); },
  fineLater: () => { g.beginPath(); g.moveTo(-2.5, -5.5); g.lineTo(3, 0); g.lineTo(-2.5, 5.5); g.stroke(); },
  tempoHalf: () => text("/2", 0, 5.5, 16, g.fillStyle, { bold: true, align: "center" }),
  tempoDouble: () => text("×2", 0, 5.5, 16, g.fillStyle, { bold: true, align: "center" }),
  beatReset: () => { g.beginPath(); g.arc(0, 0.5, 7.5, -2.3, 2.6); g.stroke(); g.beginPath(); g.moveTo(-5.5, -9.5); g.lineTo(-5, -5); g.lineTo(-0.5, -5.5); g.stroke(); },
  orderDefault: () => { g.beginPath(); g.moveTo(-9, 0); g.lineTo(9, 0); g.moveTo(4, -5); g.lineTo(9, 0); g.lineTo(4, 5); g.stroke(); },
  orderRepeat: () => {
    g.beginPath();
    for (const d of [1, -1]) { g.moveTo(-9 * d, -d); g.arcTo(-9 * d, -6 * d, -6 * d, -6 * d, 3); g.lineTo(9 * d, -6 * d); g.moveTo(6 * d, -9 * d); g.lineTo(9 * d, -6 * d); g.lineTo(6 * d, -3 * d); }
    g.stroke();
  },
  orderTrack: () => { ICON.orderRepeat(); text("1", 0, 3.6, 10, g.fillStyle, { bold: true, align: "center" }); },
  orderShuffle: () => { g.beginPath(); for (const d of [1, -1]) { g.moveTo(-9, -5 * d); g.lineTo(-4, -5 * d); g.lineTo(3, 5 * d); g.lineTo(9, 5 * d); g.moveTo(6, 5 * d - 3); g.lineTo(9, 5 * d); g.lineTo(6, 5 * d + 3); } g.stroke(); },
  mute: () => {
    solid([-9, -3], [-5.5, -3], [-1, -7], [-1, 7], [-5.5, 3], [-9, 3]);
    g.beginPath();
    if (!volume) { g.moveTo(3.5, -3.5); g.lineTo(10, 3.5); g.moveTo(10, -3.5); g.lineTo(3.5, 3.5); }
    else { g.arc(0, 0, 5.5, -0.8, 0.8); if (volume > 50) { g.moveTo(9.5 * Math.cos(0.8), -9.5 * Math.sin(0.8)); g.arc(0, 0, 9.5, -0.8, 0.8); } }
    g.stroke();
  },
};
let held = null, unmuted = 80;
const press = {};  // 버튼별 눌린 정도 0~1. 누르면 바로 들어가고 떼면 부드럽게 돌아온다
function mute() { if (volume) { unmuted = volume; setVolume(0); } else setVolume(unmuted); }
function button(id, icon, cx, fn, { main, cy = 977 + LB, color = C.ink, off, half = 20 } = {}) {
  const over = !off && Math.abs(mouse[0] - cx) <= half && Math.abs(mouse[1] - cy) <= 20;
  const p = press[id] = held === id && over ? 1 : (press[id] ?? 0) < 0.02 ? 0 : press[id] * Math.exp(-dt / 0.05), tone = (a, b) => `rgb(${mix(a, b, p)})`, acc = rgb(C.fill);
  g.save(); g.translate(cx, cy + 2 * p); g.scale(1 - 0.16 * p, 1 - 0.16 * p);
  const cap = K ? K.keycap(id, Math.min(half, 19), { main, picked: id.startsWith("order") && color === C.mark, over, off, p }) : null;  // 버튼 바탕을 그리고 아이콘 색을 돌려준다
  if (!K && (main || over || p)) {
    g.fillStyle = main ? tone(mix(acc, [0, 0, 0], over ? 0.08 : 0), mix(acc, [0, 0, 0], 0.26)) : tone(rgb(C.node), mix(rgb(C.node), acc, 0.4));
    g.beginPath(); main ? g.arc(0, 0, 20, 0, 7) : g.roundRect(-half, -18, 2 * half, 36, 9); g.fill();
  }
  g.fillStyle = g.strokeStyle = off ? C.line : cap ?? (main ? C.on : color); g.lineWidth = 1.8; g.lineJoin = g.lineCap = "round";
  ICON[icon]();
  g.restore();
  Object.assign(hit(cx - half - 1, cy - 20, 2 * half + 2, 40, off ? () => {} : fn), off ? { tip: id, off } : { id, tip: id });  // 꺼진 버튼도 설명은 보여 준다
}
// 박자 보정: 왼쪽 끝 제목부터 오른쪽 끝 되돌리기까지, 묶음 사이를 모두 같은 간격으로 띄우고 그 가운데에 선을 긋는다
function drawBeatFix() {
  const cy = 846 + LB, busy = !D || D.pending, fixed = isFixed(), key = (id, cx, o) => button(id, id, cx, ACTIONS[id][2], { cy, off: busy, ...o });
  const [title, fine, beat, tempo, reset] = [138, 75, 60, 62, 16], gap = (LW - title - fine - beat - tempo - reset) / 4;  // 눈에 보이는 폭
  const bar = x => line(x - gap / 2, cy - 11, x - gap / 2, cy + 11, C.line, 1.4);
  text("BEAT CORRECTION", GL, cy + 5, 13, K?.label ?? C.gray, { sp: 1.5 });
  let x = GL + title + gap;
  key("fineEarlier", x + 4, { half: 13 }); text("1/16", x + fine / 2, cy + 5.5, 16, busy ? C.line : C.ink, { bold: true, align: "center", sign: true }); key("fineLater", x + fine - 4, { half: 13 });
  bar(x += fine + gap); key("beatEarlier", x + 9); key("beatLater", x + beat - 9);
  bar(x += beat + gap); key("tempoHalf", x + 10); key("tempoDouble", x + tempo - 10);
  bar(x += tempo + gap); key("beatReset", x + 7.5, { off: busy || !fixed, color: C.mark });  // 보정한 곡에서만 분홍색으로 켜진다
}
// 지금 곡이 끝나면 실제로 이어질 곡. 없으면 이유를 적는다
function upNext() {
  if (stopAfter && songId) return { note: "Stops after this track" };
  const from = loading ?? songId, s = lib.get(mode === "track" && !queue.length && from ? from : follow(1, from));
  return s ? { s } : { note: playSongs().length ? "End of playlist" : "—" };
}
const ORDER = { orderDefault: ["default", "Default"], orderRepeat: ["repeat", "Repeat playlist"], orderTrack: ["track", "Repeat track"], orderShuffle: ["shuffle", "Shuffle tracks"] };
function drawNext() {
  const X = NX, y = 37 + NY, R = GE - 218, more = R - X - 408, { s, note } = upNext();
  text("NEXT", X, y, 13, C.gray, { sp: 1.5 });
  if (note) text(note, X + 56, y, 14, C.gray);
  else {
    font(14); const title = fit(s.title, s.artist ? 210 + more * 0.6 : 290 + more), x = X + 56 + g.measureText(title).width + 14;
    text(title, X + 56, y, 14, C.ink);
    font(13); if (s.artist && R - 56 - x > 40) text(fit(s.artist, R - 56 - x), x, y, 13, C.gray);
    text(s.dur ? fmt(s.dur) : "—", R, y, 13, C.gray, { align: "right" });
  }
  line(GE - 190, y - 16, GE - 190, y + 6, C.line, 1.4);
  Object.entries(ORDER).forEach(([id, [m]], i) => {  // Random은 메뉴에만 있고, 켜져 있으면 셔플 아이콘으로 알린다
    const on = mode === m || m === "shuffle" && mode === "random";
    button(id, id, GE - 152 + 46 * i, () => setMode(m), { cy: 32 + NY, color: on ? C.mark : C.ink });
  });
}
function drawTransport(s) {
  if (still) drawControls();
  if (!live) return;
  if (s.on) { line(GL, 1054 + LB, GL + LW * s.t / D.dur, 1054 + LB, K ? K.bar() : C.ink, 3); hit(60, 1040 + LB, LW + 8, 28, x => seek((x - GL) / LW * D.dur), true); }
  if (!message && D) text(`${fmt(s.t)} / ${fmt(D.dur)}`, LR, 1024 + LB, 14, C.gray, { align: "right" });
}
function drawControls() {
  const key = (id, cx) => button(id, id, cx, ACTIONS[id][2]);
  button("toggle", audio.paused ? "play" : "pause", 84, toggle, { main: true });
  key("stop", 136); key("prev", 182); key("next", 228);
  if (!K) line(262, 966 + LB, 262, 988 + LB, C.line, 1.4);
  key("addFiles", 296); key("addFolder", 342);
  if (!K) line(376, 966 + LB, 376, 988 + LB, C.line, 1.4);
  button("mute", "mute", 410, mute);
  const vw = LW - 386, vx = 445 + volume * vw / 100;
  line(440, 977 + LB, LR, 977 + LB, C.line, 2); line(440, 977 + LB, vx, 977 + LB, K ? C.pink : C.ink, 3); if (K?.fader) K.fader(vx, 977 + LB); else dot(vx, 977 + LB, 5, C.ink);
  hit(436, 960 + LB, vw + 18, 34, x => setVolume((x - 445) / vw * 100), true).tip = "volume";
  if (message && performance.now() > toastAt) message = "";
  font(14); const cur = lib.get(songId);
  if (message) text(fit(message, LW), GL, 1024 + LB, 14, C.mark);
  else if (cur) {  // 자리가 모자라면 곡 제목을 남기고 아티스트를 줄인다
    const title = fit(cur.title, LW - 150), room = LW - 150 - g.measureText(title).width;
    const by = cur.artist && room > 60 ? fit(cur.artist, room - g.measureText(" - ").width) + " - " : "";
    text(by, GL, 1024 + LB, 14, C.ink); text(title, GL + g.measureText(by).width, 1024 + LB, 14, C.ink);
  }
  line(GL, 1054 + LB, LR, 1054 + LB, C.line, 2);
  if (!D && !message && !lib.size) text("Drop music files or folders into this window", GL, 1024 + LB, 14, C.mark);
}

function state() {
  const s = { on: !!D, t: 0, beat: 0, keyName: "—", scale: "—", bar: "", barText: "—", tempo: "—" };
  if (!D) return s;
  s.t = clamp(audio.currentTime, 0, D.dur);
  if (D.pending) return s;
  s.beat = Math.min(beatAt(s.t), D.beats.length - 1.001);
  const b = Math.floor(s.beat);
  s.bar = Math.floor(b / 4) + 1; s.barText = `${s.bar}.${b % 4 + 1}`;
  const a = Math.max(0, b - 4), z = Math.min(D.beats.length - 1, b + 4);
  s.tempo = (60 * (z - a) / (D.beats[z] - D.beats[a])).toFixed(1);
  s.keyName = D.key.name; s.scale = D.key.scale;
  return s;
}

function resize() {
  layout();
  const dpr = devicePixelRatio || 1, k = scale, bar = $("bar").style, q = $("search").style, fs = Math.max(11, 15 * k);
  cv.width = Math.round(innerWidth * dpr); cv.height = Math.round(innerHeight * dpr);
  bar.left = ox + 64 * k - 0.6 * fs + "px"; bar.top = Math.max(2, oy + 18 * k) + "px"; bar.fontSize = fs + "px";  // 첫 글자를 왼쪽 기준선에
  q.left = ox + GM * k + "px"; q.top = oy + 16 * k + "px"; q.width = (MR - GM - 28) * k + "px"; q.height = 31 * k + "px"; q.padding = `0 0 0 ${28 * k}px`; q.fontSize = Math.max(10, 14 * k) + "px";
}
// 재생 중이거나 방금 무언가 바뀌었을 때만 그린다. 멈춰 있으면 1초에 한 번만 확인차 그린다
let awake = 0, raf = 0, skip = 0, seenAt = 0, drawnAt = 0, dt = 0, gap = 16;
function wake(ms = 400) { awake = Math.max(awake, performance.now() + (+ms || 400)); raf ||= requestAnimationFrame(frame); }
for (const e of ["pointermove", "pointerdown", "pointerup", "pointerout", "keydown", "wheel", "input", "focus", "blur", "dragover", "dragleave", "drop", "click"]) addEventListener(e, () => wake(), { capture: true, passive: true });
for (const e of ["play", "seeked", "ended"]) audio.addEventListener(e, () => wake());
audio.addEventListener("pause", () => wake(4000));  // 미터가 다 내려올 때까지
setInterval(() => { if (!raf) wake(1); }, 1000);
// 바뀌지 않는 부분을 그려 둔 한 장. 무언가 바뀌면 wake()가 불리므로 그동안은 바로 그리고, 잠잠해지면 다시 떠 둔다. 만일을 위해 1초마다도 새로 뜬다
const sheet = document.createElement("canvas"), sheetG = sheet.getContext("2d", { alpha: false });
let sheetHot = [], sheetAt = 0, sheetOf = "";
function clearTo(c) {
  const d = cv.width / innerWidth;
  g = c; g.setTransform(1, 0, 0, 1, 0, 0); g.globalAlpha = 1; rect(0, 0, cv.width, cv.height, C.bg);
  g.setTransform(d * scale, 0, 0, d * scale, d * ox, d * oy);
}
function frame() {
  const now = performance.now(), busy = !audio.paused || now < awake;
  raf = busy ? requestAnimationFrame(frame) : 0;  // 먼저 예약해 두어 한 번 오류가 나도 화면이 멈추지 않는다
  // 주사율이 높은 모니터에서는 몇 번에 한 번만 그린다 (165Hz면 두 번에 한 번)
  const d0 = now - seenAt;
  seenAt = now;
  if (d0 > 2 && d0 < 40) gap += (d0 - gap) * 0.1;
  if (raf && ++skip < Math.max(1, Math.floor(1000 / gap / 60 + 0.05))) return;
  skip = 0; dt = Math.min(0.1, (now - drawnAt) / 1000); drawnAt = now;
  if (S.theme !== themed) applyTheme();
  dragScroll();
  const s = state(), known = { ...s, on: s.on && !D.pending }, main = view2d;
  const panels = () => { if (K && live && known.on && !audio.paused && S.beatPulse) K.beat?.(known.beat); drawBeat(known); drawPlaylist(s); if (K?.meter) K.meter(() => drawMeter(s)); else drawMeter(s); drawSpec(s); drawDots(known); drawTransport(s); };
  const base = () => { hot = []; still = true; live = false; if (K) drawStage(); else if (stage.c) Object.assign(stage, { c: null, lamp: null, of: "" }); panels(); drawSearch(); drawNext(); drawMeta(); drawBeatFix(); plan(); };
  try {
    if (now < awake || !busy) { clearTo(main); base(); sheetOf = ""; }
    else {
      const of = [songId, cv.width, cv.height, themed, s.on].join();
      if (sheetOf !== of || now - sheetAt > 1000) {
        if (sheet.width !== cv.width || sheet.height !== cv.height) { sheet.width = cv.width; sheet.height = cv.height; }
        clearTo(sheetG); base(); sheetHot = hot; sheetOf = of; sheetAt = now;
      }
      clearTo(main); g.save(); g.setTransform(1, 0, 0, 1, 0, 0); g.drawImage(sheet, 0, 0); g.restore();
      hot = [...sheetHot];
    }
    still = false; live = true; panels();
  } finally { g = main; still = live = true; }
}

// ---------- 아이콘 설명 ----------
// 같은 아이콘 위에 1초 머물면 뜬다. 누르면 사라지고, 벗어났다가 다시 올려야 또 뜬다
const TIP_DELAY = 1000;
const TIPS = {
  toggle: "Starts or pauses the current track.",
  stop: "Stops playback and goes back to the start of the track.",
  prev: "Goes to the previous track.",
  next: "Goes to the next track.",
  addFiles: "Choose music files to add to this playlist.",
  addFolder: "Adds every music file in a folder to this playlist.",
  mute: "Turns the sound off, or back on at the same volume.",
  volume: "Drag, or turn the mouse wheel here, to change the volume.",
  beatEarlier: "Use when beat 1 of each bar comes too late. Saved for this track.",
  beatLater: "Use when beat 1 of each bar comes too early. Saved for this track.",
  fineEarlier: "Moves beat 1 back by 1/16 bar (a quarter of a beat). Saved for this track.",
  fineLater: "Moves beat 1 forward by 1/16 bar (a quarter of a beat). Saved for this track.",
  tempoHalf: "Use when the beat counts twice too fast. Saved for this track.",
  tempoDouble: "Use when the beat counts twice too slow. Saved for this track.",
  orderDefault: "Plays the playlist once, from top to bottom.",
  orderRepeat: "Starts the playlist again when it ends.",
  orderTrack: "Plays the same track again and again.",
  orderShuffle: "Plays every track once in a mixed order.",
  resetPeak: "Clears the highest true peak and measures again from here.",
  resetMoment: "Clears the momentary loudness. It returns after 0.4 seconds of sound.",
  resetRms: "Clears the highest RMS and measures again from here.",
  beatReset: "Removes your beat corrections and goes back to the detected beats.",
};
let tipId = null, tipTimer = 0;
function hideTip() { clearTimeout(tipTimer); $("tip").hidden = true; }
function hover(id) {
  if (id === tipId) return;
  hideTip();
  tipId = id;
  if (id) tipTimer = setTimeout(showTip, TIP_DELAY);
}
function showTip() {
  const h = hot.find(h => h.tip === tipId), t = $("tip"), el = (tag, s) => { const n = document.createElement(tag); n.textContent = s; return n; };
  if (!h || menus.length) return;
  const name = { toggle: audio.paused ? "Play" : "Pause", mute: volume ? "Mute" : "Unmute", volume: `Volume ${volume}`, resetPeak: "Reset true peak", resetMoment: "Reset momentary", resetRms: "Reset RMS max" }[tipId] ?? ORDER[tipId]?.[1] ?? ACTIONS[tipId][0];
  const why = !h.off ? "" : !D ? " Play a track first." : D.pending ? " Available when the analysis is done." : " This track has no corrections.";
  const head = el("b", name), key = ACTIONS[tipId] && keyOf(tipId);
  if (key) head.append(el("kbd", showKey(key)));
  t.replaceChildren(head, el("p", TIPS[tipId] + why));
  t.hidden = false;
  const top = oy + h.y * scale - t.offsetHeight - 6;
  t.style.left = clamp(ox + (h.x + h.w / 2) * scale - t.offsetWidth / 2, 4, Math.max(4, innerWidth - t.offsetWidth - 4)) + "px";
  t.style.top = (top < 4 ? oy + (h.y + h.h) * scale + 6 : top) + "px";  // 창 맨 위의 아이콘은 아래에 띄운다
}

// ---------- 입력 ----------
const pos = e => [(e.clientX - ox) / scale, (e.clientY - oy) / scale];
const under = (x, y) => hot.findLast(h => x >= h.x && x <= h.x + h.w && y >= h.y && y <= h.y + h.h);
let dragging = null;
// 목록: 클릭 선택. 곡을 끌면 옮기고, 빈 곳을 끌면 상자 안의 곡을 고른다
function rowsPointer(e, x, y) {
  const r = songs[rowAt(y)];
  if (e.button === 2) {  // Shift, Ctrl+우클릭은 왼쪽 클릭처럼 여러 곡을 고른다
    if (r && (e.shiftKey || e.ctrlKey)) { select(r.id, e); return; }
    if (!r) sel.clear(); else if (!sel.has(r.id)) select(r.id);
    return;
  }
  if (e.button) return;
  cv.setPointerCapture(e.pointerId);
  if (!r) {
    const add = e.ctrlKey || e.shiftKey;
    if (!add) sel.clear();
    boxing = { x, y: y + scroll, to: null, keep: new Set(sel) };
    return;
  }
  const plain = !e.ctrlKey && !e.shiftKey;
  if (plain && sel.has(r.id)) cursor = r.id; else select(r.id, e);  // 여러 곡을 고른 채 끌 수 있게, 이미 고른 곡은 떼는 순간에 단일 선택
  moving = { x, y, id: r.id, plain, on: false, at: null, to: null, copy: e.ctrlKey, cx: e.clientX, cy: e.clientY };
}
const picked = () => songs.filter(s => sel.has(s.id));
const inBox = ([bx, by, bw, bh], x, y) => x >= bx && x <= bx + bw && y >= by && y <= by + bh;
// 끄는 동안 다른 재생목록을 고르는 메뉴. 목록 이름 위로 가져가면 열린다
function dropLists() {
  const others = lists.filter(l => l.id !== view), [bx, by, bw, bh] = nameBox;
  showMenu(ox + bx * scale, oy + (by + bh) * scale, [...others.map(l => [`${l.name}  (${l.ids.length})`, "", () => {}]), ...(others.length ? [null] : []), ["New playlist…", "", () => {}]]);
  menus[0].dataset.drop = "1";
  [...menus[0].querySelectorAll("button")].forEach((b, i) => { b.drop = others[i] ?? { id: null, name: "new playlist" }; });
}
// 창 밖으로 나가면 Windows의 파일 끌기로 넘긴다. 다시 돌아와 목록에 놓으면 파일 추가가 아니라 순서 바꾸기다
let outgoing = null;
async function dragOut(ids) {
  const mine = outgoing = ids;
  endDrag();
  const r = await post("/api/dragout", { ids }).catch(e => ({ error: e.message }));
  if (r.error) toast(r.error); else if (r.copied) toast(`Copied ${tracks(r.copied)} out of Toneko`);
  setTimeout(() => { if (outgoing === mine) { outgoing = null; dropAt = null; wake(); } }, 400);  // 놓은 신호가 답보다 늦게 올 수 있다
}
function reorder(at) {
  const pick = picked(), out = [...songs.slice(0, at).filter(s => !sel.has(s.id)), ...pick, ...songs.slice(at).filter(s => !sel.has(s.id))];
  if (out.some((s, i) => s !== songs[i])) { sorted = null; setOrder(out, pick.length > 1 ? `Moved ${tracks(pick.length)}` : ""); }
}
function trackDrag() {  // 지금 커서 자리에 놓으면 어떻게 되는지 정하고 표시한다
  const m = moving, [x, y] = mouse, L = LIST;
  if (m.cx < 0 || m.cy < 0 || m.cx >= innerWidth || m.cy >= innerHeight) return dragOut(picked().map(s => s.id));
  let el = document.elementFromPoint(m.cx, m.cy)?.closest(".menu");
  if (!el && inBox(nameBox, x, y)) { if (!menus[0]?.dataset.drop) dropLists(); }
  else if (!el && menus[0]?.dataset.drop) {
    const r = menus[0].getBoundingClientRect();
    if (m.cx < r.left - 24 || m.cx > r.right + 24 || m.cy < r.top - 40 || m.cy > r.bottom + 24) closeMenu();
  }
  const b = el && document.elementFromPoint(m.cx, m.cy).closest("button");
  menus[0]?.querySelectorAll("button").forEach(v => v.classList.toggle("open", v === b));
  m.to = b?.drop ?? null;
  const over = !el && !inBox(nameBox, x, y) && x >= L.x - 20 && x <= L.x + L.w + 20 && y >= L.y - 24 && y <= L.y + L.h + 40;
  m.at = over && !filter ? gapAt(clamp(y, L.y, L.y + L.h - 1)) : null;
  const n = sel.size, tag = $("drag"), what = n === 1 ? lib.get([...sel][0])?.title ?? "1 track" : tracks(n);
  tag.querySelector("b").textContent = what;
  tag.querySelector("p").textContent = m.to ? `${m.copy ? "Copy" : "Move"} to ${m.to.name}` : m.at != null ? "Move here" : over && filter ? "Clear the search to reorder" : "Drag out of the window to copy the file";
  tag.hidden = false;
  tag.style.left = clamp(m.cx + 16, 4, Math.max(4, innerWidth - tag.offsetWidth - 4)) + "px";
  tag.style.top = clamp(m.cy + 18, 4, Math.max(4, innerHeight - tag.offsetHeight - 4)) + "px";
  cv.style.cursor = m.at == null && !m.to ? "no-drop" : m.copy && m.to ? "copy" : "grabbing";
}
function boxPick() {
  const b = boxing, a = Math.min(b.y, b.to) - LIST.y, z = Math.max(b.y, b.to) - LIST.y, inside = songs.filter((_, i) => (i + 1) * LIST.row > a && i * LIST.row < z);
  sel = new Set([...b.keep, ...inside.map(s => s.id)]);
  if (inside.length) cursor = anchor = inside.at(b.to < b.y ? 0 : -1).id;
}
function dragScroll() {  // 가장자리에 대고 있으면 커서를 움직이지 않아도 계속 밀린다. 멀수록 빠르다
  if (!moving?.on && boxing?.to == null) return;
  const y = mouse[1], L = LIST, over = y < L.y + 14 ? y - L.y - 14 : y > L.y + L.h - 14 ? y - L.y - L.h + 14 : 0, was = scroll;
  if (!over || moving && moving.at == null) return;
  scroll = clamp(scroll + Math.sign(over) * Math.min(900, 120 + Math.abs(over) * 14) * dt, 0, maxScroll());
  wake();
  if (scroll === was) return;
  if (moving) trackDrag(); else { boxing.to = y + scroll; boxPick(); }
}
function endDrag() {
  moving = boxing = null; $("drag").hidden = true; cv.style.cursor = "default";
  if (menus[0]?.dataset.drop) closeMenu();
}
async function sendTo(list, songs_, copy) {  // 다른 재생목록으로 옮기거나(기본) 복사한다(Ctrl)
  const from = view, ids = songs_.map(s => s.id), gone = new Set(ids);
  let name = list.name, also = null;
  if (list.id === null) {
    name = await ask("New playlist", "", "Playlist");
    if (name == null) return;
    const r = await post("/api/lists", { op: "new", name, ids });
    await refresh(); name = listOf(r.list).name;
  } else {
    const l = listOf(list.id);
    also = { list: l.id, ids: [...l.ids] };
    if (!await putList(l.id, [...l.ids, ...ids.filter(i => !l.ids.includes(i))])) return;
  }
  const was = [...listOf(from).ids];
  if (!copy && !await putList(from, was.filter(i => !gone.has(i)))) return;
  if (!copy || also) remember(copy ? { ...also } : { list: from, ids: was, also });
  toast(`${copy ? "Copied" : "Moved"} ${tracks(ids.length)} to "${name}"`);
}
cv.onpointerdown = e => {
  const [x, y] = pos(e);
  mouse = [x, y];
  closeMenu(); hideTip();
  if (inList(x, y)) return rowsPointer(e, x, y);
  const h = under(x, y);
  if (e.button === 0) { held = h?.id ?? null; if (held) press[held] = 1; }
  if (e.button === 0 && h?.drag) { dragging = h.fn; cv.setPointerCapture(e.pointerId); h.fn(x, y, e); }
};
cv.onpointermove = e => {
  const [x, y] = mouse = pos(e);
  if (dragging) dragging(x, y, e);
  if (moving) {
    Object.assign(moving, { cx: e.clientX, cy: e.clientY, copy: e.ctrlKey });
    if (moving.on ||= Math.hypot(x - moving.x, y - moving.y) > 5) return trackDrag();
  }
  if (boxing && (boxing.to != null || Math.hypot(x - boxing.x, y + scroll - boxing.y) > 4)) { boxing.to = y + scroll; boxPick(); }
  const h = inList(x, y) ? null : under(x, y);
  cv.style.cursor = sizing || h?.edge != null ? "col-resize" : h && !h.off ? "pointer" : "default";
  hover(dragging || moving || boxing ? null : h?.tip ?? null);
};
cv.onpointerup = () => {
  dragging = held = null; endSizing();
  const m = moving;
  endDrag();
  if (!m) return;
  if (!m.on) { if (m.plain) select(m.id); return; }
  if (m.to) return sendTo(m.to, picked(), m.copy);
  if (m.at == null) return;
  reorder(m.at);
};
for (const type of ["keydown", "keyup"]) addEventListener(type, e => {  // 끄는 동안: Esc 취소, Ctrl 복사
  if (sizing && e.key === "Escape") { dragging = null; endSizing(false); cv.style.cursor = "default"; e.preventDefault(); e.stopImmediatePropagation(); return; }
  if (!moving?.on && boxing?.to == null) return;
  if (e.key === "Escape" && type === "keydown") { if (boxing) sel = new Set(boxing.keep); endDrag(); }
  else if (moving) { moving.copy = e.ctrlKey; trackDrag(); }
  e.preventDefault(); e.stopImmediatePropagation();
}, true);
cv.onpointercancel = () => { dragging = held = null; endSizing(); endDrag(); };
cv.onpointerleave = () => { mouse = [-1, -1]; hover(null); };
let downId = null;
cv.addEventListener("pointerdown", () => { downId = held; });
cv.onclick = e => { const [x, y] = pos(e), h = under(x, y); if (!inList(x, y) && h && !h.drag && (h.id ?? null) === downId) h.fn(x, y, e); };
cv.ondblclick = e => { const [x, y] = pos(e); if (!inList(x, y) && under(x, y)?.edge != null) return setting("cols", null); const r = inList(x, y) && songs[rowAt(y)]; if (r && !e.ctrlKey && !e.shiftKey) playRow(r.id); };
cv.addEventListener("wheel", e => {
  hideTip();
  const [x, y] = pos(e), d = Math.sign(e.deltaY);
  if (inList(Math.min(x, LIST.x + LIST.w), y) && x < LIST.x + LIST.w + 14) scroll = clamp(scroll + d * LIST.row * 3, 0, maxScroll());
  else if (y > 950 + LB && y < 1000 + LB && x > 385 && x < LR + 12) setVolume(volume - d * 4);
  else return;
  e.preventDefault();
}, { passive: false });

// ---------- 동작과 단축키 ----------
// 기본 단축키는 foobar2000의 기본값과 같다. foobar2000에 없는 것은 Space, 화살표, [ ]뿐이다
// id: [이름, 기본 단축키, 동작]. 메뉴와 설정의 단축키 화면이 모두 이 표를 쓴다
const ACTIONS = {
  open: ["Open (replace list and play)", "Ctrl+O", () => open_("replace")],
  addFiles: ["Add files", "", () => open_("files")],
  addFolder: ["Add folder", "", () => open_("folder")],
  newList: ["New playlist", "Ctrl+N", () => newList()],
  removeList: ["Remove playlist", "Ctrl+W", () => { if (lists.length > 1) deleteList(); else toast("The last playlist can't be removed."); }],
  nextList: ["Next playlist", "Ctrl+Tab", () => turnList(1)],
  prevList: ["Previous playlist", "Ctrl+Shift+Tab", () => turnList(-1)],
  loadList: ["Load playlist", "", () => open_("playlist")],
  saveList: ["Save playlist", "Ctrl+S", exportList],
  prefs: ["Settings", "Ctrl+P", () => openPrefs()],
  undo: ["Undo", "Ctrl+Z", () => travel(undo, redo, "Undone")],
  redo: ["Redo", "Ctrl+Shift+Z", () => travel(redo, undo, "Redone")],
  cut: ["Cut", "Ctrl+X", () => copyTracks(true)],
  copy: ["Copy", "Ctrl+C", () => copyTracks(false)],
  paste: ["Paste", "Ctrl+V", () => pasteTracks()],
  selectAll: ["Select all", "Ctrl+A", () => { sel = new Set(songs.map(s => s.id)); }],
  search: ["Search", "Ctrl+F", () => openSearch()],
  remove: ["Remove selected", "Delete", () => removeSongs(new Set(sel))],
  play: ["Play selected", "Enter", () => { if (cursor) playRow(cursor); }],
  queue: ["Add to queue", "", () => toQueue(sel)],
  toggle: ["Play / Pause", "Space", () => toggle()],
  stop: ["Stop", "Z", () => stop()],
  pause: ["Pause", "X", () => { if (D && (!audio.paused || audio.currentTime > 0)) toggle(); }],
  restart: ["Play", "C", () => { if (D && !audio.paused) audio.currentTime = 0; else toggle(); }],
  prev: ["Previous", "Shift+V", () => prev()],
  next: ["Next", "V", () => next()],
  back: ["Back 5 s", "ArrowLeft", () => seek(audio.currentTime - 5)],
  forward: ["Forward 5 s", "ArrowRight", () => seek(audio.currentTime + 5)],
  back10: ["Back 10 s", "Num4", () => seek(audio.currentTime - 10)],
  forward10: ["Forward 10 s", "Num6", () => seek(audio.currentTime + 10)],
  back60: ["Back 1 min", "Ctrl+Num4", () => seek(audio.currentTime - 60)],
  forward60: ["Forward 1 min", "Ctrl+Num6", () => seek(audio.currentTime + 60)],
  volUp: ["Volume up", "+", () => setVolume(volume + 5)],
  volDown: ["Volume down", "-", () => setVolume(volume - 5)],
  stopAfter: ["Stop after current", "", () => { stopAfter = !stopAfter; toast(stopAfter ? "Will stop after this track" : "Playback will continue"); }],
  beatEarlier: ["Downbeat 1 beat earlier", "[", () => fixBeats("earlier")],
  beatLater: ["Downbeat 1 beat later", "]", () => fixBeats("later")],
  fineEarlier: ["Downbeat 1/16 bar earlier", "{", () => fixBeats("earlier16")],
  fineLater: ["Downbeat 1/16 bar later", "}", () => fixBeats("later16")],
  tempoHalf: ["Tempo /2", "", () => fixBeats("half")],
  tempoDouble: ["Tempo ×2", "", () => fixBeats("double")],
  beatReset: ["Reset to automatic", "", () => fixBeats("reset")],
  fullscreen: ["Full screen", "F11", () => post("/api/fullscreen")],
  onTop: ["Always on top", "Alt+A", () => setting("onTop", !S.onTop)],
};
const ALSO = { F3: "search", "Ctrl+Y": "redo", "Ctrl+F4": "removeList" };  // 같은 동작의 두 번째 단축키
const REPEAT = new Set(["back", "forward", "back10", "forward10", "back60", "forward60", "volUp", "volDown", "undo", "redo"]);  // 꾹 눌렀을 때 되풀이할 동작
const keyOf = id => S.keys[id] ?? ACTIONS[id][1];
const showKey = k => k.replace("{", "Shift+[").replace("}", "Shift+]").replace("ArrowLeft", "←").replace("ArrowRight", "→").replace("ArrowUp", "↑").replace("ArrowDown", "↓").replace("Delete", "Del").replace("Num", "Num ");
function combo(e) {  // 한글 입력 상태에서도 같은 글쇠로 읽는다
  if (["Control", "Shift", "Alt", "Meta"].includes(e.key)) return "";
  const letter = /^Key([A-Z])$/.exec(e.code)?.[1] ?? /^Digit(\d)$/.exec(e.shiftKey ? "" : e.code)?.[1];
  const pad = { NumpadAdd: "+", NumpadSubtract: "-", NumpadDecimal: "Delete", Numpad4: "Num4", Numpad6: "Num6" }[e.code];
  const k = letter ?? pad ?? (e.key === " " || e.code === "Space" ? "Space" : e.key === "=" ? "+" : e.key), symbol = !letter && k.length === 1;
  return (e.ctrlKey ? "Ctrl+" : "") + (e.altKey ? "Alt+" : "") + (e.shiftKey && !symbol ? "Shift+" : "") + k;
}

// ---------- 메뉴 ----------
// 항목: [이름, 단축키, 동작, {checked, disabled, sub}], null = 구분선. act()는 ACTIONS에서 만든다
const act = (id, o) => [ACTIONS[id][0], showKey(keyOf(id)), ACTIONS[id][2], o];
let menus = [], menuHead = null;
function closeMenu(from = 0) {
  menus.splice(from).forEach(m => m.remove());
  if (!from && menuHead) { menuHead.setAttribute("aria-expanded", "false"); menuHead = null; }
}
function showMenu(x, y, items, level = 0, flip = 0) {
  closeMenu(level);
  const m = document.createElement("div");
  m.className = "menu"; m.setAttribute("role", "menu");
  m.append(...items.map(it => {
    if (!it) return document.createElement("hr");
    const [label, key, fn, o = {}] = it, b = document.createElement("button");
    b.setAttribute("role", "menuitem"); b.disabled = !!o.disabled;
    for (const [tag, t] of [["i", o.checked ? "●" : ""], ["span", label], ["kbd", o.sub ? "›" : key]]) { const n = document.createElement(tag); n.textContent = t; b.append(n); }
    const sub = () => { closeMenu(level + 1); m.querySelector(".open")?.classList.remove("open"); if (!o.sub) return; b.classList.add("open"); const r = b.getBoundingClientRect(); showMenu(r.right - 2, r.top - 6, o.sub, level + 1, r.left + 2); };
    b.onmouseenter = sub;
    b.onclick = () => { if (o.sub) { sub(); menus.at(-1).querySelector("button:enabled")?.focus(); } else { closeMenu(); fn(); } };
    return b;
  }));
  document.body.append(m);
  menus.push(m);
  if (flip && x + m.offsetWidth > innerWidth) x = flip - m.offsetWidth;
  m.style.left = clamp(x, 0, Math.max(0, innerWidth - m.offsetWidth - 4)) + "px"; m.style.top = clamp(y, 0, Math.max(0, innerHeight - m.offsetHeight - 4)) + "px";
}
const orderItems = () => MODES.map(([k], i) => [["Default", "Repeat playlist", "Repeat track", "Random", "Shuffle tracks"][i], "", () => setMode(k), { checked: k === mode }]);
const sortItems = () => [["Title", "title"], ["Artist", "artist"], ["Album", "album"], ["Length", "dur"], ["Extension", "ext"], ["Bitrate", "kbps"], ["Folder / file path", "path"]].map(([n, k]) => [n, "", () => sortBy(k, 1)]).concat([null, ["Reverse", "", () => { sorted = null; setOrder(full().reverse()); }], ["Randomize", "", shuffleList]]);
const listMenu = () => [...lists.map(l => [`${l.name}  (${l.ids.length})`, "", () => showList(l.id), { checked: l.id === view }]), null, act("newList"), ["Rename", "", renameList], act("removeList", { disabled: lists.length < 2 })];
const beatItems = () => { const o = { disabled: !D || D.pending }; return [act("beatEarlier", o), act("beatLater", o), act("fineEarlier", o), act("fineLater", o), null, act("tempoHalf", o), act("tempoDouble", o), null, act("beatReset", { disabled: o.disabled || !isFixed() })]; };
const none = () => ({ disabled: !full().length });
const GROUPS = ["Basic", "Special"], groupOf = v => GROUPS[v?.skin ? 1 : 0];  // 색만 다른 테마와 모양까지 다른 테마
const MENUS = {
  File: () => [act("open"), null, act("addFiles"), act("addFolder"), null, act("newList"), act("loadList"), act("saveList", none()), null, ["Exit", "", () => post("/api/quit")]],
  Edit: () => [act("undo", { disabled: !undo.length }), act("redo", { disabled: !redo.length }), null, act("cut", { disabled: !sel.size }), act("copy", { disabled: !sel.size }), act("paste", { disabled: !copied.length }), act("remove", { disabled: !sel.size }), ["Clear", "", () => removeSongs(new Set(full().map(s => s.id))), none()], act("selectAll", none()), ["Sort", "", null, { ...none(), sub: sortItems() }], act("search", none()), null, ["Remove duplicates", "", removeDuplicates, none()], ["Remove dead items", "", removeDead, none()]],
  View: () => [["Theme", "", null, { sub: GROUPS.map(n => [n, "", null, { checked: n === groupOf(THEMES[S.theme]), sub: Object.entries(THEMES).filter(([, v]) => groupOf(v) === n).map(([k, v]) => [v.name, "", () => setting("theme", k), { checked: k === S.theme }]) }]) }], null, act("fullscreen"), act("onTop", { checked: S.onTop })],
  Playback: () => [act("toggle"), act("stop", { disabled: !D }), act("prev"), act("next"), null, ["Order", "", null, { sub: orderItems() }], act("stopAfter", { checked: stopAfter }), ["Cursor follows playback", "", () => setting("follow", !S.follow), { checked: S.follow }], null, ["Beat correction", "", null, { sub: beatItems(), checked: isFixed() }], null, act("queue", { disabled: !sel.size }), [`Clear queue (${queue.length})`, "", () => { queue = []; planned = null; }, { disabled: !queue.length }]],
  Settings: () => Object.entries(TABS).map(([k, n]) => [n, "", () => openPrefs(k)]),
  Help: () => [["Controls and shortcuts", "", () => openPrefs("keys")], ["About", "", () => about("Playlists and analysis results are stored in the library folder next to the program.\n\nBeats and keys are estimates.\nFont: DejaVu Sans Mono")]],
};
function about(text) {
  ask("Toneko 1.3", text);
  const logo = new Image(44, 44);
  logo.src = "icon.svg"; logo.alt = ""; logo.style.cssText = "vertical-align:middle;margin-right:14px";
  $("ask").querySelector("h2").prepend(logo);
  const by = document.createElement("a");  // 누르면 기본 브라우저에서 열린다
  by.href = "https://x.com/senjou_sz"; by.target = "_blank"; by.rel = "noreferrer"; by.textContent = "senjou";
  $("ask").querySelector("p").prepend("Made by ", by, "\n\n");
}
function openHead(b, focus) {
  closeMenu();
  const r = b.getBoundingClientRect();
  showMenu(r.left, r.bottom + 2, MENUS[b.textContent]());
  menuHead = b; b.setAttribute("aria-expanded", "true");
  if (focus) menus[0].querySelector("button:enabled")?.focus();
}
for (const name in MENUS) {
  const b = document.createElement("button");
  b.textContent = name; b.setAttribute("aria-haspopup", "menu"); b.setAttribute("aria-expanded", "false");
  b.onmousedown = e => e.preventDefault();  // 누른 뒤에도 단축키가 계속 먹게 초점을 뺏지 않는다
  b.onclick = e => { menuHead === b ? closeMenu() : openHead(b, e.detail === 0); };
  b.onmouseenter = () => { if (menuHead && menuHead !== b) openHead(b); };
  $("bar").append(b);
}
cv.oncontextmenu = e => {
  e.preventDefault();
  const [x, y] = pos(e);
  if (!inList(x, y) || e.shiftKey || e.ctrlKey) return;  // 고르는 중에는 메뉴로 가리지 않는다
  const r = songs[rowAt(y)], ids = new Set(sel), others = lists.filter(l => l.id !== view);
  showMenu(e.clientX, e.clientY, [...(r ? [act("play"), act("queue"), null, act("remove"), ["Keep only selected", "", () => removeSongs(new Set(full().filter(s => !ids.has(s.id)).map(s => s.id)))],
    ["Add to playlist", "", null, { sub: [...others.map(l => [l.name, "", async () => { if (await putList(l.id, [...listOf(l.id).ids, ...songs.filter(s => ids.has(s.id)).map(s => s.id)])) toast(`Added to "${l.name}"`); }]), ...(others.length ? [null] : []), ["New playlist…", "", () => newList(songs.filter(s => ids.has(s.id)).map(s => s.id))]] }],
    ["Open file location", "", () => reveal(r.id)], null] : []), act("addFiles"), act("addFolder"), ["Sort", "", null, { ...none(), sub: sortItems() }]]);
};
addEventListener("pointerdown", e => { if (!e.target.closest(".menu, #bar")) closeMenu(); }, true);
addEventListener("blur", () => { endDrag(); closeMenu(); hideTip(); });

// ---------- 검색 ----------
function openSearch() { $("search").focus(); $("search").select(); }
function closeSearch() { const q = $("search"); q.blur(); q.value = ""; if (!filter) return; filter = ""; applyView(); if (cursor) showRow(cursor); }
$("search").oninput = e => { filter = e.target.value.trim(); scroll = 0; applyView(); if (!filter) { if (cursor) showRow(cursor); } else if (songs.length) select(songs[0].id); };
cv.addEventListener("pointerdown", () => $("search").blur());
$("search").onkeydown = e => {
  if (e.isComposing) return;
  if (e.key === "Escape") closeSearch(); else if (e.key === "Enter") { if (cursor && songs.length) { playRow(cursor); e.target.blur(); } }  // 바로 스페이스로 멈출 수 있게 커서를 뺀다
   else if (e.key === "ArrowDown") moveCursor(1, e); else if (e.key === "ArrowUp") moveCursor(-1, e); else return;
  e.preventDefault(); e.stopPropagation();
};

// ---------- 설정 창 ----------
let tab = "play", waiting = null;
const TABS = { play: "Playback", view: "Display", analysis: "Analysis", keys: "Shortcuts" };
const FIELDS = {
  play: [["device", "Output device", "", []], ["norm", "Volume leveling", "Evens out loudness between tracks using measured LUFS. Files are not changed.", [["off", "Off"], ["-14", "−14 LUFS (loud)"], ["-16", "−16 LUFS (medium)"], ["-18", "−18 LUFS (quiet)"]]],
    ["restore", "Resume last position", "Starts paused at the track and position you left off."], ["follow", "Cursor follows playback", "The list selection moves along with the playing track."]],
  view: [["theme", "Theme", "", Object.entries(THEMES).map(([k, v]) => [k, v.name, groupOf(v)])], ["beatTail", "Beat effect: trail", "The beat line ends in a bright, fading trail."], ["beatPulse", "Beat effect: pulse", "A ring spreads from the cover on every beat."], ["beatGlow", "Beat effect: glow", "Adds a faint glow to the lines around the cover."], ["vuMin", "VU meter range", "", [[-36, "−36 to 0 dB"], [-48, "−48 to 0 dB"], [-60, "−60 to 0 dB"]]], ["specSpeed", "Spectrogram speed", "Faster scrolling shows less time on screen.", [[80, "Slow (about 14 s)"], [165, "Normal (about 7 s)"], [330, "Fast (about 3 s)"]]],
    ["specRange", "Spectrogram range", "", [["20-20000", "Full, 20 Hz – 20 kHz"], ["40-10000", "40 Hz – 10 kHz"], ["20-1000", "Lows, 20 Hz – 1 kHz"], ["1000-20000", "Highs, 1 – 20 kHz"]]], ["onTop", "Always on top", "Keeps the window above other windows."]],
  analysis: [["prefetch", "Analyze next track ahead", "Panels fill in right away when the next track starts."]],
};
async function drawPage() {
  const page = $("page"), nodes = [];
  $("tabs").replaceChildren(...Object.entries(TABS).map(([k, n]) => { const b = document.createElement("button"); b.textContent = n; b.className = k === tab ? "on" : ""; b.onclick = () => { tab = k; waiting = null; drawPage(); }; return b; }));
  const el = (tag, t, ...kids) => { const n = document.createElement(tag); if (t) n.textContent = t; n.append(...kids); return n; };
  if (tab === "keys") {
    nodes.push(el("p", "Click a shortcut, then press the new key. Esc cancels, Backspace clears it."));
    for (const id in ACTIONS) {
      const b = el("button", waiting === id ? "Press a key" : showKey(keyOf(id)) || "None");
      if (waiting === id) b.className = "wait";
      b.onclick = () => { waiting = id; drawPage(); };
      const row = el("div", "", el("span", ACTIONS[id][0]), b); row.className = "key"; nodes.push(row);
    }
    nodes.push(el("p", "Fixed controls: ↑ ↓ PageUp PageDown Home End select a track · Ctrl/Shift+click select several · drag to reorder, or onto the playlist name to send to another playlist (hold Ctrl to copy), or out of the window to copy the files · drag from empty space to select · right-click for menu · wheel over the volume slider · F3 also searches, Ctrl+Y also redoes, Ctrl+F4 also removes the playlist"));
  } else for (const [k, name, note, options] of FIELDS[tab]) {
    let opts = options, input;
    if (k === "device") {
      if (!outputs) { outputs = []; loadOutputs().then(() => { if ($("prefs").open && tab === "play") drawPage(); }); }
      opts = [["", "Windows default"], ...outputs];
      if (S.device && !opts.some(o => o[0] === S.device)) opts.push([S.device, outputs.length ? "Disconnected device" : "…"]);
    }
    if (opts) {
      input = el("select", "", ...opts.map(([v, n]) => { const o = el("option", n); o.value = v; o.selected = String(S[k]) === String(v); return o; }));
      const heads = [...new Set(opts.map(o => o[2]).filter(Boolean))];  // 셋째 값이 있으면 그 이름으로 묶는다
      if (heads.length) { const all = [...input.options]; input.replaceChildren(...heads.map(n => { const v = el("optgroup", "", ...all.filter((_, i) => opts[i][2] === n)); v.label = n; return v; })); input.value = S[k]; }
      input.onchange = () => setting(k, input.value === String(S[k]) ? S[k] : opts.find(o => String(o[0]) === input.value)[0]);
    } else { input = el("input"); input.type = "checkbox"; input.checked = S[k]; input.onchange = () => setting(k, input.checked); }
    nodes.push(el("label", "", el("span", name, ...(note ? [el("small", note)] : [])), input));
  }
  const top = page.scrollTop;
  page.replaceChildren(...nodes);
  page.scrollTop = waiting || tab === "keys" ? top : 0;
}
let outputs = null;  // 출력 장치 목록. 설정 창을 열 때마다 새로 묻는다
const loadOutputs = async () => outputs = await (await fetch("/api/devices")).json().catch(() => []);
function openPrefs(t = tab) { tab = t; waiting = null; outputs = null; drawPage(); if (!$("prefs").open) $("prefs").showModal(); }
$("close").onclick = () => $("prefs").close();
$("reset").onclick = () => {  // 보고 있는 탭만 되돌린다
  if (tab === "keys") S.keys = {}; else for (const [k] of FIELDS[tab]) S[k] = DEFAULTS[k];
  setting("keys", { ...S.keys }); waiting = null; drawPage(); toast(`${TABS[tab]} settings reset to defaults`);
};
$("prefs").addEventListener("cancel", e => { if (waiting) e.preventDefault(); });

// ---------- 글쇠 ----------
function moveCursor(n, e) {
  if (!songs.length) return;
  const i = songs.findIndex(s => s.id === cursor);
  select(songs[clamp(i < 0 ? 0 : i + n, 0, songs.length - 1)].id, { shiftKey: e.shiftKey });
}
addEventListener("keydown", e => {
  hideTip();
  if (waiting) {
    const k = combo(e);
    if (!k) return;
    e.preventDefault(); e.stopPropagation();
    const id = waiting;
    waiting = null;
    if (k !== "Escape") {
      const v = k === "Backspace" ? "" : k, keys = { ...S.keys, [id]: v }, other = v && Object.keys(ACTIONS).find(a => a !== id && keyOf(a) === v);
      if (other) { keys[other] = ""; toast(`Shortcut for "${ACTIONS[other][0]}" was cleared`); }
      setting("keys", keys);
    }
    return drawPage();
  }
  if ($("prefs").open || $("ask").open) return;
  if (menus.length) {
    const m = menus.at(-1), items = [...m.querySelectorAll("button:enabled")], i = items.indexOf(document.activeElement), heads = [...$("bar").children];
    if (e.key === "ArrowDown") items[(i + 1) % items.length]?.focus();
    else if (e.key === "ArrowUp") items.at(i <= 0 ? -1 : i - 1)?.focus();
    else if (e.key === "Escape" || (e.key === "ArrowLeft" && menus.length > 1)) { closeMenu(menus.length - 1); menus.at(-1)?.querySelector(".open")?.focus(); }
    else if (e.key === "ArrowRight" && items[i]?.lastChild.textContent === "›") items[i].click();
    else if (menuHead && (e.key === "ArrowLeft" || e.key === "ArrowRight")) openHead(heads.at((heads.indexOf(menuHead) + (e.key === "ArrowRight" ? 1 : -1)) % heads.length), true);
    else return;
    return e.preventDefault();
  }
  const page = LIST.h / LIST.row, k = combo(e), typing = e.target.tagName === "INPUT";
  if (!k) return;  // Shift, Ctrl만 누른 것. 단축키가 비어 있는 동작과 같다고 보면 안 된다
  if (typing && !k.startsWith("Ctrl+") || typing && ["Ctrl+A", "Ctrl+Z", "Ctrl+Y", "Ctrl+Shift+Z", "Ctrl+X", "Ctrl+C", "Ctrl+V"].includes(k)) return;
  if (e.target.closest?.("#bar") && ["Enter", "Space"].includes(k)) return;
  const fixed = { ArrowUp: () => moveCursor(-1, e), ArrowDown: () => moveCursor(1, e), PageUp: () => moveCursor(-page, e), PageDown: () => moveCursor(page, e), Home: () => moveCursor(-1e9, e), End: () => moveCursor(1e9, e),
    Escape: () => { filter ? closeSearch() : sel.clear(); }, F11: ACTIONS.fullscreen[2] };
  const id = Object.keys(ACTIONS).find(a => keyOf(a) === k) ?? ALSO[k], fn = id ? ACTIONS[id][2] : fixed[k.replace("Shift+", "")];
  if (fn) { e.preventDefault(); if (e.repeat && id && !REPEAT.has(id)) return; if (id in press) press[id] = 1; fn(); }
}, true);

// 끌어다 놓기: 목록 위에 놓으면 그 자리에, 다른 곳이면 맨 뒤에 추가
addEventListener("dragover", e => {
  e.preventDefault();
  const [x, y] = pos(e);
  dropAt = inList(x, y) && !filter ? gapAt(y) : null;
  $("drop").hidden = !!outgoing || dropAt != null && songs.length > 0;
});
addEventListener("dragleave", e => { if (!e.relatedTarget) { $("drop").hidden = true; dropAt = null; } });
addEventListener("drop", async e => {
  e.preventDefault();
  const at = dropAt, files = e.dataTransfer.files, host = window.chrome?.webview;
  $("drop").hidden = true; dropAt = null;
  if (outgoing) { outgoing = null; if (at != null) reorder(at); return; }
  if (!files.length) return;
  if (!host?.postMessageWithAdditionalObjects) return toast("Drag and drop only works in the Toneko window.");
  host.postMessageWithAdditionalObjects("FilesDropped", files);
  if (!await add("/api/drop", { count: files.length, at })) toast("Couldn't read the drop. Try Add folder instead.");
});
addEventListener("resize", () => { resize(); wake(); });

resize(); applyTheme();
const fonts = Promise.all([document.fonts.load("16px DJV"), document.fonts.load("700 16px DJV")]).catch(() => {}).then(() => wake());
(async () => {
  try { S = { ...DEFAULTS, ...await (await fetch("/api/settings")).json() }; } catch {}
  if (S.device && !S.device.includes(":")) {  // 1.1까지는 브라우저 엔진이 붙인 번호로 적었다. 이름으로 같은 장치를 찾는다
    const plain = s => s?.replace(/\s/g, ""), old = plain((await navigator.mediaDevices.enumerateDevices().catch(() => [])).find(d => d.deviceId === S.device)?.label);
    setting("device", (old && (await loadOutputs()).find(o => plain(o[1]) === old)?.[0]) || "");
  }
  setVolume(volume); audio.watch();
  await refresh();
  fonts.then(() => { drawSplash(); wake(1000); requestAnimationFrame(() => requestAnimationFrame(() => { cv.style.opacity = 1; setTimeout(endSplash, 400); })); });  // 첫 그림이 모니터에 나올 때까지 기다렸다가 로딩 화면을 걷는다
  const last = localStorage.song;  // 빈 화면으로 시작한다. 설정에서 켰을 때만 지난번 곡을 불러온다
  if (S.restore && lib.has(last) && !loading) load(last, false, true, last === localStorage.posId ? +localStorage.pos || 0 : 0);
  poll();  // 연결 프로그램이나 두 번째 실행으로 들어온 곡도 바로 알아챈다
  setInterval(() => { const p = String(audio.currentTime); if (D && songId && (localStorage.pos !== p || localStorage.posId !== songId)) { localStorage.pos = p; localStorage.posId = songId; } }, 1000);
})();
