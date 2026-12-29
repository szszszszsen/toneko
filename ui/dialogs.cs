// 화면 위에 떠 있는 것: 메뉴, 설정 창, 묻는 창, 아이콘 설명, 글을 쓰는 칸. 자리는 모니터 배율(dp)을 뺀 픽셀로 적는다
using System; using System.Linq; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Runtime.InteropServices; using System.Text; using System.Threading.Tasks; using System.Windows.Forms;
unsafe partial class Full {
    const string VERSION = "1.7.0"; double dp = 1; double UW { get { return W / dp; } } double UH { get { return H / dp; } } double ux { get { return px / dp; } } double uy { get { return py / dp; } }
    delegate int MkParams(IntPtr o, float gamma, float contrast, float level, int geometry, int mode, out IntPtr r); delegate void SetP(IntPtr o, IntPtr p); IntPtr flatInk;
    void Flat() { if (flatInk == IntPtr.Zero) V.Ok(V.F<MkParams>(dw, 12)(dw, 2.2f, 1, 1, 0, 0, out flatInk)); Set(new M32(dp, 0, 0, dp, 0, 0)); V.F<SetI>(rt, 34)(rt, 2); V.F<SetP>(rt, 36)(rt, flatInk); } void Unflat() { V.F<SetP>(rt, 36)(rt, IntPtr.Zero); V.F<SetI>(rt, 34)(rt, 1); Base(); }
    double Rise(int font, double fs, out double high, out double gap) { ushort* fm = stackalloc ushort[16]; IntPtr f = Base_(font); V.F<GetFm>(f, 8)(f, fm); double a = Math.Floor(fs * fm[1] / fm[0] + 0.5); high = a + Math.Floor(fs * fm[2] / fm[0] + 0.5); gap = Math.Floor(fs * (short)fm[3] / fm[0] + 0.5); return a; }
    double LineOf(int font, double fs) { double h, g; Rise(font, fs, out h, out g); return h + g; }
    void Word(string s, double x, double y, double line, double fs, int font, IntPtr br, int align = 0, double sp = 0) { double h, g, a = Rise(font, fs, out h, out g); Txt(s, x + nudge, Math.Floor((y + Math.Floor((line - h) / 2) + a) * dp + 0.01) / dp, fs, br, false, sp, align, font); }   // 줄 높이 가운데에 한 줄
    List<string> Wrap(string s, double w, double fs, int font) {
        var r = new List<string>(); foreach (var part in s.Split('\n')) {
            string now_ = ""; int at = 0; while (at < part.Length) { int z = at; while (z < part.Length && part[z] != ' ' && !(part[z] == '/' && z + 1 < part.Length && char.IsLetter(part[z + 1]) && z > at)) z++; if (z < part.Length) z++; string word = part.Substring(at, z - at); if (now_ != "" && Wide((now_ + word).TrimEnd(), fs, false, 0, font) > w) { r.Add(now_.TrimEnd()); now_ = ""; } now_ += word; at = z; } r.Add(now_.TrimEnd());
        } return r;
    }
    IntPtr GradStops(double x0, double y0, double x1, double y1, double[] at, params string[] c) { string key = x0 + "|" + y0 + "|" + x1 + "|" + y1 + "|" + string.Join(",", at) + string.Join(",", c); IntPtr r; if (grads.TryGetValue(key, out r)) return r; if (grads.Count > 300) { foreach (var k in grads.Values) Marshal.Release(k); grads.Clear(); } IntPtr sc = Stops_(at, c); var p = new Two { a = new F2(x0, y0), b = new F2(x1, y1) }; V.Ok(V.F<MkLinear>(win, 10)(win, ref p, null, sc, out r)); Marshal.Release(sc); return grads[key] = r; }

    // ---------- 떠 있는 판 ----------
    class Soft { public IntPtr bmp; public int m, w, h; } Dictionary<string, Soft> softs = new Dictionary<string, Soft>();
    void DropSofts() { foreach (var s in softs.Values) Marshal.Release(s.bmp); softs.Clear(); }
    void Halo(double x, double y, double w, double h, double r, double blur, string color) {   // CSS box-shadow 하나. 같은 크기의 판은 한 번만 흐리게 만든다
        int pw = (int)Math.Round(w * dp), ph = (int)Math.Round(h * dp); if (pw < 1 || ph < 1) return; string key = pw + "|" + ph + "|" + r + "|" + blur + "|" + color; Soft s;
        if (!softs.TryGetValue(key, out s)) {
            if (softs.Count > 24) DropSofts(); double sigma = blur * dp / 2; int m = (int)Math.Ceiling(sigma * 3) + 1, sw = pw + 2 * m, sh = ph + 2 * m; var a = new float[sw * sh]; double q = r * dp;
            for (int j = 0; j < ph; j++) for (int i = 0; i < pw; i++) { double dx = Math.Max(0, Math.Max(q - i - 0.5, i + 0.5 - pw + q)), dy = Math.Max(0, Math.Max(q - j - 0.5, j + 0.5 - ph + q)); a[(j + m) * sw + i + m] = (float)Clamp(q - Math.Sqrt(dx * dx + dy * dy) + 0.5, 0, 1); }
            Blur(a, sw, sh, 1, sigma); var c = Rgba4(color); var data = new int[sw * sh]; for (int i = 0; i < data.Length; i++) data[i] = a[i] < 0.002 ? 0 : Pack(c, c[3] * Math.Min(1, a[i])); s = new Soft { m = m, w = sw, h = sh }; fixed (int* p = data) s.bmp = Bmp(p, sw, sh, sw * 4); softs[key] = s;
        }
        double k = 1 / dp; Image_(s.bmp, new F4(x - s.m * k, y - s.m * k, x + (s.w - s.m) * k, y + (s.h - s.m) * k), new F4(0, 0, s.w, s.h));
    }
    double BorderOf(int kind) { return K == ARCADE || K == RESPECT ? 2 : K == MUSE ? 0 : K == TRAVELER ? kind == 0 ? 4 : 2 : 1; } double TopOf(int kind) { return K == MUSE ? 3 : BorderOf(kind); } double RadiusOf(int kind) { return K == QUANTUM || K == BALLERS || K == NIHIL ? 2 : K == DIVE ? 3 : K == RESPECT || K == TRAVELER ? 5 : K == MUSE ? 0 : K == EVOLVE ? 3 : K == ENDLESS ? 6 : kind == 0 ? 10 : 7; }
    static readonly string[] CARDEDGE = { "line", "#9aa5ab", "#4e4a4c", "", "#ffb3c0", "#1b5a4e", "#cfd5d2", "#2fa9e8", "#23282d", "#4a4853", "#8c8c8c" };
    void Card(double x, double y, double w, double h, int kind) {   // 0 창, 1 메뉴와 설명, 2 끄는 곡의 이름표
        double b = BorderOf(kind), r = RadiusOf(kind);
        switch (K) {
            case 0: if (kind > 0) Halo(x, y + 6, w, h, r, 20, "#00000033"); break; case ARCADE: Halo(x, y + 8, w, h, r, 26, "#000000cc"); Round_(x - 1, y - 1, w + 2, h + 2, r + 1, Ink("#000000")); break; case RESPECT: Halo(x, y + 10, w, h, r, 30, "#000000cc"); Round_(x - 1, y - 1, w + 2, h + 2, r + 1, Ink("#000000")); break;
            case MUSE: Halo(x, y + 10, w, h, 0, 30, "#00000066"); Rect(x - 1, y - 1, w + 2, h + 2, Ink("#14121340")); Rect(x, y, w, h, Ink("#f9f8f8")); Rect(x, y, w, 3, Ink("#8a0606")); return;
            case EVOLVE: Halo(x, y + 10, w, h, r, 30, "#000000cc"); Halo(x, y, w, h, r, 10, "#ff1f4850"); Round_(x - 2, y - 2, w + 4, h + 4, r + 2, Ink("#a3243c")); break; case ENDLESS: Halo(x, y + 10, w, h, r, 30, "#3a5a6a66"); break; case DIVE: case NIHIL: Halo(x, y + 10, w, h, r, 30, "#000000cc");  break; case BALLERS: Halo(x, y + 10, w, h, r, 30, "#15181b70"); break; case QUANTUM: Halo(x, y + 10, w, h, r, 30, "#000000cc"); Halo(x, y, w, h, r, 10, "#1f9bff60"); break; case TRAVELER: Halo(x, y + 10, w, h, r, 30, "#000000cc"); Round_(x - 1, y - 1, w + 2, h + 2, r + 1, Ink("#020403")); break;
        }
        Round_(x, y, w, h, r, Ink(K == 0 && kind == 2 ? "pink" : CARDEDGE[K])); double p = y + b, q = y + h - b; Round_(x + b, p, w - 2 * b, h - 2 * b, Math.Max(0, r - b), K == ARCADE ? Down_(p, q, "#161c20", "#090c0e") : K == RESPECT ? Down_(p, q, "#282526", "#121112") : K == EVOLVE ? Down_(p, q, "#1a1f26", "#0c0d11") : K == TRAVELER ? Down_(p, q, "#0a110e", "#04090a") : K == QUANTUM ? Down_(p, q, "#0a1830", "#050b18") : Ink(K == ENDLESS ? "#fdfcfe" : "bg"));
    }

    // ---------- 메뉴 ----------
    class Menu_ { public double fx, fy, x, y, w, h, all, scroll; public List<MI> items; public double[] top; public int on = -1, open = -1; } List<Menu_> menus = new List<Menu_>(); int MF { get { return BODY[K]; } } double MH { get { return LineOf(MF, 13) + 14; } }
    void CloseMenu(int from) { if (menus.Count > from) { menus.RemoveRange(from, menus.Count - from); dirty = true; } if (from == 0) headOn = -1; }
    void ShowMenu(double x, double y, List<MI> items, int level, double flip, double least = 230, double above = -1) {   // above: 아래에 자리가 없을 때 대신 붙을 위쪽 자리
        CloseMenu(level); HideTip(); double b = BorderOf(1), t0 = TopOf(1), h = 5, w = least, mh = MH; var top = new double[items.Count + 1];
        for (int i = 0; i < items.Count; i++) { top[i] = h; var t = items[i]; h += t.sep ? 11 : mh; if (!t.sep) w = Math.Max(w, 2 * b + 10 + 6 + 14 + 6 + Wide(t.label, 13, false, 0, MF) + 18 + 6 + Wide(t.sub != null ? "›" : t.key, 13, false, 0, MF) + 10); } top[items.Count] = h; h += 5; w = Math.Ceiling(w); double all = h, box = Math.Min(h + t0 + (K == MUSE ? 0 : b), Math.Floor(UH * 0.92)); if (box < h + t0) w += 15;
        if (flip > 0 && x + w > UW) x = flip - w; if (above >= 0 && y + box > UH - 4) y = above - box; x = Clamp(x, 0, Math.Max(0, UW - w - 4)); y = Clamp(y, 0, Math.Max(0, UH - box - 4)); menus.Add(new Menu_ { fx = x, fy = y, x = Math.Floor(x * dp + 0.5) / dp, y = Math.Floor(y * dp + 0.5) / dp, w = w, h = box, all = all, items = items, top = top }); dirty = true;
        var m = menus[menus.Count - 1]; int on = above >= 0 ? items.FindIndex(t => t.check) : -1; if (on >= 0) { m.on = on; ShowItem(m, on); }
    }
    double InMenu(Menu_ m) { return m.h - TopOf(1) - (K == MUSE ? 0 : BorderOf(1)); } void ShowItem(Menu_ m, int i) { m.scroll = Clamp(m.scroll, m.top[i + 1] - InMenu(m), m.top[i]); m.scroll = Clamp(m.scroll, 0, Math.Max(0, m.all - InMenu(m))); }
    int ItemAt(Menu_ m, double x, double y) { if (x < m.x || x > m.x + m.w || y < m.y || y > m.y + m.h) return -1; y -= m.y + TopOf(1) - m.scroll; for (int i = 0; i < m.items.Count; i++) if (!m.items[i].sep && y >= m.top[i] && y < m.top[i + 1]) return i; return -1; }
    int MenuAt(double x, double y) { return menus.FindLastIndex(m => x >= m.x && x <= m.x + m.w && y >= m.y && y <= m.y + m.h); }
    void OpenSub(int level) { var m = menus[level]; CloseMenu(level + 1); m.open = -1; if (m.on < 0) return; var t = m.items[m.on]; if (t.sub == null || t.off) return; m.open = m.on; double e = BorderOf(1) + 5; ShowMenu(m.fx + m.w - e - 2, m.fy + TopOf(1) + m.top[m.on] - m.scroll - 6, t.sub(), level + 1, m.fx + e + 2); }
    void OpenHead(int i) { CloseMenu(0); ShowMenu(headX[i], headY + headH + 2, MenuOf(HEADS[i]), 0, 0); headOn = i; }
    void Choose(int level) { var m = menus[level]; if (m.on < 0) return; var t = m.items[m.on]; if (t.off) return; if (t.sub != null) { OpenSub(level); return; } CloseMenu(0); if (t.fn != null) t.fn(); Wake(); }
    bool MenuKey(string c) {
        int l = menus.Count - 1; var m = menus[l]; Func<int, int> step = d => { int i = m.on; for (int q = 0; q < m.items.Count; q++) { i = i < 0 ? d > 0 ? 0 : m.items.Count - 1 : (i + d + m.items.Count) % m.items.Count; if (!m.items[i].sep && !m.items[i].off) return i; } return m.on; }; bool sub = m.on >= 0 && m.items[m.on].sub != null && !m.items[m.on].off;
        if (c == "ArrowDown") { m.on = step(1); if (m.on >= 0) ShowItem(m, m.on); } else if (c == "ArrowUp") { m.on = step(-1); if (m.on >= 0) ShowItem(m, m.on); } else if (c == "Escape" || c == "ArrowLeft" && l > 0) { CloseMenu(l); if (l > 0) menus[l - 1].open = -1; } else if ((c == "Enter" || c == "Space") && m.on >= 0 || c == "ArrowRight" && sub) { Choose(l); if (sub && menus.Count > l + 1) { m = menus[l + 1]; m.on = step(1); } } else if (headOn >= 0 && (c == "ArrowLeft" || c == "ArrowRight")) { OpenHead((headOn + (c == "ArrowRight" ? 1 : 5)) % 6); m = menus[0]; m.on = step(1); } dirty = true; return true;
    }
    IntPtr Lit(double x, double y, double w, double h, string plain) { return K == RESPECT ? GradAt(x, 0, x + w, 0, new[] { "#ffc21a", "#ff8a2a" }) : K == EVOLVE ? GradStops(0, y, 0, y + h, new[] { 0, 0.45, 1 }, "#ff5f70", "#e0203c", "#a80d24") : Ink(plain); }
    string LitInk { get { return K == RESPECT ? "#1a1000" : K == EVOLVE ? "#ffffff" : "on"; } }
    void Scrolls(double x, double y, double h, double view, double all, double at) {   // 원래 쓰던 것과 같은 모양의 스크롤 막대
        string back = dark ? "#2c2c2c" : "#fcfcfc", ink = dark ? "#9f9f9f" : "#8b8b8b"; Rect(x, y, 15, h, Ink(back)); double cx = x + 7.5, run = h - 36, th = Math.Max(17, run * view / all), ty = y + 18 + (run - th) * (all > view ? at / (all - view) : 0); Facet(ink, cx - 4.5, y + 12, cx, y + 5, cx + 4.5, y + 12); Facet(ink, cx - 4.5, y + h - 11.5, cx, y + h - 4.5, cx + 4.5, y + h - 11.5); Round_(x + 3, ty, 9, th, 4.5, Ink(ink));
    }
    void DrawMenus() {
        double b = BorderOf(1), t0 = TopOf(1), mh = MH, r = K == MUSE ? 0 : 4;
        foreach (var m in menus) {
            Card(m.x, m.y, m.w, m.h, 1); bool long_ = m.all > InMenu(m) + 0.5; double right = m.x + m.w - b - (long_ ? 15 : 0);
            Action body = () => {
                for (int i = 0; i < m.items.Count; i++) {
                    var t = m.items[i]; double y = m.y + t0 + m.top[i] - m.scroll, x = m.x + b + 5, w = right - 5 - x; if (y > m.y + m.h || y + mh < m.y) continue; if (t.sep) { Rect(x + 4, y + 5, w - 8, 1, Ink("faint")); continue; } bool on = !t.off && (m.on == i || m.open == i); double al = t.off ? 0.55 : 1; string ink = t.off ? "gray" : on ? LitInk : "ink";
                    if (t.head) { Word(t.label, x + 6, y, mh, 13, BODYB[K], Ink("gray")); continue; } if (on) Round_(x, y, w, mh, r, Lit(x, y, w, mh, "fill")); if (t.check) Word("●", x + 13, y, mh, 13, MF, Ink(ink, al), 1); Word(t.label, x + 26, y, mh, 13, MF, Ink(ink, al)); Word(t.sub != null ? "›" : t.key, right - 15, y, mh, 13, MF, Ink(ink, 0.6 * al), 2);
                }
            };
            if (long_) { Clip(m.x + b, m.y + t0, m.w - 2 * b, InMenu(m), body); Scrolls(right, m.y + t0, InMenu(m), InMenu(m), m.all, m.scroll); } else body();
        }
    }
    void DrawTag() {   // 끄는 곡의 이름표
        var p = Picked(); int bold = BODYB[K]; double b = BorderOf(2), t0 = TopOf(2), room = 280 - 2 * b - 22; string name = Fit(p.Count == 1 ? p[0].title : Tracks(p.Count), room, 12, bold), say = moving.to != null ? (moving.copy ? "Copy" : "Move") + " to " + moving.toName : moving.at >= 0 ? "Move here" : moving.over && filter != "" ? "Clear the search to reorder" : "Drag out of the window to copy the file";
        Tag_(name, say, ux + 16, uy + 18);
    }
    void Tag_(string name, string say, double x, double y) {
        int bold = BODYB[K]; double b = BorderOf(2), t0 = TopOf(2), room = 280 - 2 * b - 22; var rows = Wrap(say, room, 11, MF); double h1 = LineOf(bold, 12), h2 = LineOf(MF, 11), w = Math.Min(280, Math.Max(Wide(name, 12, false, 0, bold), rows.Count > 1 ? room : Wide(say, 11, false, 0, MF)) + 2 * b + 22), h = t0 + (K == MUSE ? 0 : b) + 14 + h1 + 2 + h2 * rows.Count;
        x = Clamp(x, 4, Math.Max(4, UW - w - 4)); y = Clamp(y, 4, Math.Max(4, UH - h - 4)); Card(x, y, w, h, 2); Word(name, x + b + 11, y + t0 + 7, h1, 12, bold, Ink("ink")); for (int i = 0; i < rows.Count; i++) Word(rows[i], x + b + 11, y + t0 + 9 + h1 + i * h2, h2, 11, MF, Ink("ink", 0.75));
    }

    // ---------- 아이콘 설명: 같은 아이콘 위에 1초 머물면 뜬다 ----------
    static readonly Dictionary<string, string> TIPS = new Dictionary<string, string> {
        { "toggle", "Starts or pauses the current track." }, { "stop", "Stops playback and goes back to the start of the track." }, { "prev", "Goes to the previous track." }, { "next", "Goes to the next track." }, { "addFiles", "Choose music files to add to this playlist." }, { "addFolder", "Adds every music file in a folder to this playlist." }, { "mute", "Turns the sound off, or back on at the same volume." }, { "volume", "Drag, or turn the mouse wheel here, to change the volume." },
        { "beatEarlier", "Use when beat 1 of each bar comes too late. Saved for this track." }, { "beatLater", "Use when beat 1 of each bar comes too early. Saved for this track." }, { "fineEarlier", "Moves beat 1 back by 1/16 bar (a quarter of a beat). Saved for this track." }, { "fineLater", "Moves beat 1 forward by 1/16 bar (a quarter of a beat). Saved for this track." }, { "tempoHalf", "Use when the beat counts twice too fast. Saved for this track." }, { "tempoDouble", "Use when the beat counts twice too slow. Saved for this track." },
        { "orderDefault", "Plays the playlist once, from top to bottom." }, { "orderRepeat", "Starts the playlist again when it ends." }, { "orderTrack", "Plays the same track again and again." }, { "orderShuffle", "Plays every track once in a mixed order." }, { "resetPeak", "Clears the highest true peak and measures again from here." }, { "resetMoment", "Clears the momentary loudness. It returns after 0.4 seconds of sound." }, { "resetRms", "Clears the highest RMS and measures again from here." }, { "beatReset", "Removes your beat corrections and goes back to the detected beats." } };
    static readonly Dictionary<string, string> ORDERN = new Dictionary<string, string> { { "orderDefault", "Default" }, { "orderRepeat", "Repeat playlist" }, { "orderTrack", "Repeat track" }, { "orderShuffle", "Shuffle tracks" } };
    string tipId; double tipAt = -1, tipOn = -1;   // 뜰 시각, 뜬 시각
    void HideTip() { tipAt = -1; if (tipOn >= 0) { tipOn = -1; dirty = true; } } void Hover(string id) { if (id == tipId) return; HideTip(); tipId = id; if (id != null) tipAt = Ms() + 1000; }
    void DrawTip() {
        if (tipAt >= 0 && Ms() >= tipAt) { tipAt = -1; if (menus.Count == 0 && dlg == null) tipOn = Ms(); } if (tipOn < 0) return; var h = hits.Find(v => v.tip == tipId); if (h == null || menus.Count > 0) return; double age = Math.Min(1, (Ms() - tipOn) / 120), ease = 1 - (1 - age) * (1 - age); if (age < 1) settle = Math.Max(settle, Ms() + 30);
        string name = tipId == "toggle" ? paused ? "Play" : "Pause" : tipId == "mute" ? volume > 0 ? "Mute" : "Unmute" : tipId == "volume" ? "Volume " + volume : tipId == "resetPeak" ? "Reset true peak" : tipId == "resetMoment" ? "Reset momentary" : tipId == "resetRms" ? "Reset RMS max" : ORDERN.ContainsKey(tipId) ? ORDERN[tipId] : ACT[tipId].name, key = ACT.ContainsKey(tipId) ? ShowKey(KeyOf(tipId)) : "", why = !h.off ? "" : D == null ? " Play a track first." : D.pending ? " Available when the analysis is done." : " This track has no corrections.";
        int bold = BODYB[K]; double b = BorderOf(1), t0 = TopOf(1), room = 290 - 2 * b - 24, head = Wide(name, 13, false, 0, bold) + (key != "" ? 18 + Wide(key, 13, false, 0, MF) : 0); var rows = Wrap(TIPS[tipId] + why, room, 12, MF); double w = rows.Count > 1 ? 290 : Math.Min(290, Math.Max(head, Wide(rows[0], 12, false, 0, MF)) + 2 * b + 24), tall = t0 + (K == MUSE ? 0 : b) + 18 + 19.5 + 3 + 18 * rows.Count;
        double k = scale / dp, X = ox / dp, Y = oy / dp, x = Clamp(X + (h.x + h.w / 2) * k - w / 2, 4, Math.Max(4, UW - w - 4)), y = Y + h.y * k - tall - 6; if (y < 4) y = Y + (h.y + h.h) * k + 6; y += 4 * (1 - ease); var lp = new LayerP { bounds = new F4(-1e6, -1e6, 1e6, 1e6), aa = 0, m = new M32(1, 0, 0, 1, 0, 0), opacity = (float)ease }; if (ease < 1) V.F<PushL>(rt, 40)(rt, ref lp, IntPtr.Zero); Card(x, y, w, tall, 1); Word(name, x + b + 12, y + t0 + 9, 19.5, 13, bold, Ink("ink")); if (key != "") Word(key, x + w - b - 12, y + t0 + 9, 19.5, 13, MF, Ink("mark"), 2); for (int i = 0; i < rows.Count; i++) Word(rows[i], x + b + 12, y + t0 + 31.5 + 18 * i, 18, 12, MF, Ink("ink", 0.75)); if (ease < 1) V.F<Do0>(rt, 41)(rt);
    }

    // ---------- 글을 쓰는 칸 ----------
    [DllImport("imm32.dll")] static extern bool ImmAssociateContextEx(IntPtr h, IntPtr c, int flags); [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr h); [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr h, IntPtr c); [DllImport("imm32.dll", CharSet = CharSet.Unicode)] static extern int ImmGetCompositionStringW(IntPtr c, int what, byte[] b, int n);
    [DllImport("imm32.dll")] static extern bool ImmNotifyIME(IntPtr c, int a, int b, int v); [StructLayout(LayoutKind.Sequential)] struct CompForm { public int style, x, y, l, t, r, b; } [DllImport("imm32.dll")] static extern bool ImmSetCompositionWindow(IntPtr c, ref CompForm f); [StructLayout(LayoutKind.Sequential)] struct CandForm { public int index, style, x, y, l, t, r, b; } [DllImport("imm32.dll")] static extern bool ImmSetCandidateWindow(IntPtr c, ref CandForm f); [DllImport("user32.dll")] static extern int GetCaretBlinkTime();
    class Edit {
        public string text = "", comp = ""; public int caret, mark; public double off, x, y, w, h, fs, blink; public int font; public Action changed; public string hint = ""; readonly List<KeyValuePair<string, int>> back = new List<KeyValuePair<string, int>>(), ahead = new List<KeyValuePair<string, int>>(); bool typing;
        public string All { get { return comp == "" ? text : text.Insert(caret, comp); } } public int From { get { return Math.Min(caret, mark); } } public int To { get { return Math.Max(caret, mark); } } public string Picked { get { return text.Substring(From, To - From); } }
        public void Reset(string t, bool all) { text = t; comp = ""; caret = t.Length; mark = all ? 0 : caret; off = 0; back.Clear(); ahead.Clear(); typing = false; blink = Ms(); }
        void Keep(bool more) { if (!(more && typing) && (back.Count == 0 || back[back.Count - 1].Key != text)) { back.Add(new KeyValuePair<string, int>(text, caret)); if (back.Count > 200) back.RemoveAt(0); } ahead.Clear(); typing = more; }
        public void Put(string s, bool more = false) { s = new string(s.Where(c => c >= ' ' && c != 127).ToArray()); if (s == "" && From == To) return; Keep(more); int at = From; text = text.Remove(at, To - at).Insert(at, s); caret = mark = at + s.Length; blink = Ms(); if (changed != null) changed(); }
        public void Go(int to, bool keep) { caret = Math.Max(0, Math.Min(text.Length, to)); if (!keep) mark = caret; blink = Ms(); typing = false; }
        int Step(int d) { int to = caret + d; if (to > 0 && to < text.Length && char.IsLowSurrogate(text[to])) to += d; return to; } public int WordAt(int from, int d) { int i = from; if (d < 0) { while (i > 0 && text[i - 1] == ' ') i--; while (i > 0 && text[i - 1] != ' ') i--; } else { while (i < text.Length && text[i] != ' ') i++; while (i < text.Length && text[i] == ' ') i++; } return i; }
        void Travel(List<KeyValuePair<string, int>> a, List<KeyValuePair<string, int>> b) { if (a.Count == 0) return; var u = a[a.Count - 1]; a.RemoveAt(a.Count - 1); b.Add(new KeyValuePair<string, int>(text, caret)); text = u.Key; caret = mark = Math.Min(u.Value, text.Length); typing = false; blink = Ms(); if (changed != null) changed(); }
        public bool Key(Keys k) {   // 칸이 쓰는 글쇠면 true
            bool ctrl = (k & Keys.Control) != 0, shift = (k & Keys.Shift) != 0; if ((k & Keys.Alt) != 0) return false;
            switch (k & Keys.KeyCode) {
                case Keys.Left: Go(!shift && From != To && !ctrl ? From : ctrl ? WordAt(caret, -1) : Step(-1), shift); return true; case Keys.Right: Go(!shift && From != To && !ctrl ? To : ctrl ? WordAt(caret, 1) : Step(1), shift); return true; case Keys.Home: Go(0, shift); return true; case Keys.End: Go(text.Length, shift); return true;
                case Keys.Back: if (From == To) mark = ctrl ? WordAt(caret, -1) : Math.Max(0, Step(-1)); if (From != To) Put(""); return true; case Keys.Delete: if (shift) { Cut(); return true; } if (From == To) mark = ctrl ? WordAt(caret, 1) : Math.Min(text.Length, Step(1)); if (From != To) Put(""); return true;
                case Keys.Insert: if (shift) Paste(); else if (ctrl) Copy(); return true;
            }
            if (!ctrl) return false; switch (k & Keys.KeyCode) { case Keys.A: mark = 0; caret = text.Length; return true; case Keys.C: Copy(); return true; case Keys.X: Cut(); return true; case Keys.V: Paste(); return true; case Keys.Z: if (shift) Travel(ahead, back); else Travel(back, ahead); return true; case Keys.Y: Travel(ahead, back); return true; } return false;
        }
        void Copy() { if (From != To) try { Clipboard.SetText(Picked); } catch (ExternalException) { } } void Cut() { if (From == To) return; Copy(); Put(""); } void Paste() { string s = ""; try { s = Clipboard.GetText(); } catch (ExternalException) { } if (s != "") Put(s.Replace("\r", "").Replace("\n", "")); }
    }
    Edit seek = new Edit { hint = "Search title, artist, album" }, dragged;  bool seekOn, imeOn, dragWord;
    Edit Typing { get { return dlg != null ? dlg.field != null && dlg.focus == "field" && menus.Count == 0 ? dlg.field : null : seekOn ? seek : null; } }
    void SyncIme() { bool on = Typing != null; if (on != imeOn) { imeOn = on; ImmAssociateContextEx(Handle, IntPtr.Zero, on ? 0x10 : 0); } }   // 글을 쓰는 동안에만 한글 입력기를 켠다. 평소에는 한글 상태에서도 단축키가 먹는다
    void EndComp() { var e = Typing; if (e == null || e.comp == "") return; IntPtr c = ImmGetContext(Handle); if (c != IntPtr.Zero) { ImmNotifyIME(c, 0x15, 1, 0); ImmReleaseContext(Handle, c); } if (e.comp != "") { string s = e.comp; e.comp = ""; e.Put(s, true); } }
    static string CompText(IntPtr c, int what) { int n = ImmGetCompositionStringW(c, what, null, 0); if (n <= 0) return ""; var b = new byte[n]; ImmGetCompositionStringW(c, what, b, n); return Encoding.Unicode.GetString(b); }
    bool ImeMessage(ref Message m) {
        if (m.Msg == 0x281) { m.LParam = (IntPtr)((long)m.LParam & ~0x80000000L); return false; } var e = Typing; if (e == null) return false;
        if (m.Msg == 0x10D) { if (e.From != e.To) e.Put(""); PlaceIme(e); return true; } if (m.Msg == 0x10E) { if (e.comp != "") { e.comp = ""; if (e.changed != null) e.changed(); } dirty = true; return true; }
        if (m.Msg == 0x10F) { IntPtr c = ImmGetContext(Handle); if (c == IntPtr.Zero) return true; long f = (long)m.LParam; string done = (f & 0x800) != 0 ? CompText(c, 0x800) : ""; e.comp = ""; if (done != "") e.Put(done, true); if ((f & 8) != 0) { e.comp = CompText(c, 8); e.blink = Ms(); if (e.changed != null) e.changed(); } else if (done == "" && e.changed != null) e.changed(); ImmReleaseContext(Handle, c); PlaceIme(e); Wake(); return true; }
        return m.Msg == 0x286;
    }
    void PlaceIme(Edit e) { IntPtr c = ImmGetContext(Handle); if (c == IntPtr.Zero) return; int x = (int)((e.x - e.off + Wide(e.text.Substring(0, e.caret), e.fs, false, 0, e.font)) * dp), y = (int)(e.y * dp), h = (int)(e.h * dp); var f = new CompForm { style = 2, x = x, y = y }; ImmSetCompositionWindow(c, ref f); var k = new CandForm { style = 0x80, x = x, y = y + h, l = x, t = y, r = x + 1, b = y + h }; ImmSetCandidateWindow(c, ref k); ImmReleaseContext(Handle, c); }
    void DrawEdit(Edit e, double x, double y, double w, double h, double fs, int font, bool on) {
        e.x = x; e.y = y; e.w = w; e.h = h; e.fs = fs; e.font = font; string s = e.All; double high, gap, asc = Rise(font, fs, out high, out gap), top = Math.Floor((y + (h - high) / 2) * dp + 0.5) / dp; if (e == seek && K > 0) { double h0, g0, a0 = Rise(0, fs, out h0, out g0); top = Math.Floor((y + (h - h0) / 2) * dp + 0.5) / dp + a0 - asc; } int at = e.caret + e.comp.Length; Func<int, double> pos = i => Wide(s.Substring(0, i), fs, false, 0, font); double cx = pos(at), all = pos(s.Length); if (cx - e.off > w - 1) e.off = cx - w + 1; if (cx < e.off) e.off = cx; e.off = Clamp(e.off, 0, Math.Max(0, all + 1 - w));
        Clip(x, y, w, h, () => {
            if (s == "") Txt(e.hint, x, top + asc, fs, Ink("gray"), false, 0, 0, font); else { double x0 = x - e.off; Txt(s, x0, top + asc, fs, Ink("ink"), false, 0, 0, font); if (e.From != e.To && on) { double a = x0 + pos(e.From), z = x0 + pos(e.To); Rect(a, top, z - a, high, Ink(dark ? "#0237a1" : "#3164cf")); Clip(a, top, z - a, high, () => Txt(s, x0, top + asc, fs, Ink("#ffffff"), false, 0, 0, font)); } if (e.comp != "") Rect(x0 + pos(e.caret), top + asc + 2, cx - pos(e.caret), 1, Ink("ink")); }
            int beat = GetCaretBlinkTime(); if (on && e.From == e.To && (beat <= 0 || beat > 5000 || (long)((Ms() - e.blink) / beat) % 2 == 0)) Rect(Math.Floor((x - e.off + cx) * dp) / dp, top, 1, high, Ink("ink"));
        });
    }
    int CaretAt(Edit e, double x) { x -= e.x - e.off; int best = 0; double near = 1e9; for (int i = 0; i <= e.text.Length; i++) { if (i < e.text.Length && char.IsLowSurrogate(e.text[i])) continue; double d = Math.Abs(Wide(e.text.Substring(0, i), e.fs, false, 0, e.font) - x); if (d < near) { near = d; best = i; } } return best; }
    void PressEdit(Edit e, bool shift) { EndComp(); e.Go(CaretAt(e, ux), shift); dragged = e; dragWord = false; dirty = true; }
    void WordEdit(Edit e) { int i = CaretAt(e, ux); e.mark = i > 0 && i <= e.text.Length && (i == e.text.Length || e.text[i - 1] != ' ') ? e.WordAt(i, -1) : i; e.caret = e.WordAt(i, 1); dragWord = true; dirty = true; }
    protected override void OnKeyPress(KeyPressEventArgs e) { var t = Typing; if (t != null && e.KeyChar >= ' ' && e.KeyChar != 127) { t.Put(e.KeyChar.ToString(), true); e.Handled = true; Wake(); } base.OnKeyPress(e); }

    // ---------- 검색 ----------
    void Filter() { string f = seek.All.Trim(); if (f == filter) { Wake(); return; } filter = f; scroll = 0; ApplyView(); if (filter == "") { if (cursor != null) ShowRow(cursor); } else if (songs.Count > 0) Select(songs[0].id); Wake(); }
    void OpenSearch() { CloseMenu(0); seekOn = true; barOn = -1; seek.mark = 0; seek.caret = seek.text.Length; seek.blink = Ms(); SyncIme(); Wake(); } void BlurSearch() { if (!seekOn) return; EndComp(); seekOn = false; SyncIme(); Wake(); }
    void CloseSearch() { BlurSearch(); seek.Reset("", false); if (filter == "") return; filter = ""; ApplyView(); if (cursor != null) ShowRow(cursor); }
    bool InSeek(double x, double y) { return x >= GM && x < MR - (filter != "" ? 26 : 28) && y >= 16 && y < 47; }
    bool SeekKey(string c, Keys k) {   // 검색 칸에서 누른 글쇠. true면 끝, false면 단축키로 넘긴다
        if (c == "Escape") CloseSearch(); else if (c == "Enter") { if (cursor != null && songs.Count > 0) { PlayRow(cursor); BlurSearch(); } } else if (c.EndsWith("ArrowDown") && !c.StartsWith("Ctrl")) MoveCursor(1, (k & Keys.Shift) != 0); else if (c.EndsWith("ArrowUp") && !c.StartsWith("Ctrl")) MoveCursor(-1, (k & Keys.Shift) != 0); else if (c == "Tab" || c == "Shift+Tab") return false; else return seek.Key(k); Wake(); return true;
    }

    // ---------- 묻는 창과 설정 창 ----------
    class Dlg { public string kind, title, body, focus; public Edit field; public bool ring; public TaskCompletionSource<string> done; public double scroll, all, view, x, y, w, h; public string hold; } Dlg dlg; class Wid { public string id; public char kind; public double x, y, w, h; public Action act; public bool page; public double cy; } List<Wid> wids = new List<Wid>(); string tab = "play", waiting; List<object> outputs; bool lastKey;
    void OpenDlg(Dlg d) { CloseMenu(0); HideTip(); BlurSearch(); barOn = -1; EndDrag(); dragging = null; held = null; d.ring = lastKey; dlg = d; wids.Clear(); SyncIme(); Wake(); }
    void CloseDlg(string got) { var d = dlg; if (d == null) return; EndComp(); dlg = d.kind == "pick" ? under : null; slotDrag = -1; waiting = null; dragged = null; dragging = null; CloseMenu(0); wids.Clear(); SyncIme(); Wake(); if (d.done != null) d.done.SetResult(got); }
    Task<string> AskBox(string title, string body, string value) {   // value가 null이면 확인 창("" 또는 null), 있으면 입력 창. 취소하면 null
        CloseDlg(null); var d = new Dlg { kind = "ask", title = title, body = body, done = new TaskCompletionSource<string>() }; if (value != null) { d.field = new Edit(); d.field.Reset(value, true); d.focus = "field"; } else d.focus = "ok"; OpenDlg(d); if (value != null) d.ring = true; return d.done.Task;
    }
    void About() { CloseDlg(null); OpenDlg(new Dlg { kind = "about", title = "Toneko " + VERSION, body = "Made by senjou\n\nPlaylists and analysis results are stored in the library folder next to the program.\n\nBeats and keys are estimates.\nFont: DejaVu Sans Mono", focus = "ok" }); }
    void OpenPrefs(string t) { CloseDlg(null); tab = t ?? tab; waiting = null; OpenDlg(new Dlg { kind = "prefs", title = "Settings", focus = "tab-play" }); Forget(LoadOutputs()); }
    static readonly string[][] TABS = { new[] { "play", "General" }, new[] { "dsp", "DSP" }, new[] { "view", "Display" }, new[] { "analysis", "Analysis" }, new[] { "keys", "Shortcuts" } };
    class Field { public string id, name, note; public object def; public object[][] opts; } static object[] O(object v, string n, string g = null) { return new[] { v, n, g }; }
    static Dictionary<string, Field[]> fields; static Dictionary<string, Field[]> FIELDS { get { return fields ?? (fields = Fields_()); } }
    static Dictionary<string, Field[]> Fields_() { return new Dictionary<string, Field[]> {
        { "play", new[] { new Field { id = "device", name = "Output device", note = "", def = "", opts = new object[0][] }, new Field { id = "norm", name = "Volume leveling", note = "Evens out loudness between tracks using measured LUFS. Files are not changed.", def = "off", opts = new[] { O("off", "Off"), O("-14", "−14 LUFS (loud)"), O("-16", "−16 LUFS (medium)"), O("-18", "−18 LUFS (quiet)") } }, new Field { id = "restore", name = "Resume last position", note = "Starts paused at the track and position you left off.", def = false }, new Field { id = "follow", name = "Cursor follows playback", note = "The list selection moves along with the playing track.", def = true } } },
        { "dsp", new[] { new Field { id = "eq", name = "Equalizer", note = "Files and the meters are not changed.", def = false }, new Field { id = "eqPreset", name = "Preset", note = "", def = "Flat", opts = new object[0][] } } },
        { "view", new[] { new Field { id = "theme", name = "Theme", note = "", def = "pink", opts = THEMES.Select(p => O(p.Key, p.Value.Split('|')[0], p.Value.Split('|')[1] == "" ? "Basic" : "Special")).ToArray() }, new Field { id = "beatTail", name = "Beat effect: trail", note = "The beat line ends in a bright, fading trail.", def = true }, new Field { id = "pulse", name = "Beat effect: pulse", note = "A ring spreads from the cover on every beat, or on every kick drum.", def = "beat", opts = new[] { O("off", "Off"), O("beat", "Beat"), O("kick", "Kick") } }, new Field { id = "beatGlow", name = "Beat effect: glow", note = "Adds a faint glow to the lines around the cover.", def = true },
            new Field { id = "vuMin", name = "VU meter range", note = "", def = -48.0, opts = new[] { O(-36.0, "−36 to 0 dB"), O(-48.0, "−48 to 0 dB"), O(-60.0, "−60 to 0 dB") } }, new Field { id = "specSpeed", name = "Spectrogram speed", note = "Faster scrolling shows less time on screen.", def = 165.0, opts = new[] { O(80.0, "Slow (about 14 s)"), O(165.0, "Normal (about 7 s)"), O(330.0, "Fast (about 3 s)") } },
            new Field { id = "specRange", name = "Spectrogram range", note = "", def = "20-20000", opts = new[] { O("20-20000", "Full, 20 Hz – 20 kHz"), O("40-10000", "40 Hz – 10 kHz"), O("20-1000", "Lows, 20 Hz – 1 kHz"), O("1000-20000", "Highs, 1 – 20 kHz") } }, new Field { id = "onTop", name = "Always on top", note = "Keeps the window above other windows.", def = false } } },
        { "analysis", new[] { new Field { id = "prefetch", name = "Analyze next track ahead", note = "Panels fill in right away when the next track starts.", def = true }, new Field { id = "cacheLimit", name = "Analysis cache limit", note = "Past it, the least recently played tracks are cleared first.", def = 500.0, opts = new[] { O(300.0, "300 MB"), O(500.0, "500 MB"), O(1024.0, "1 GB"), O(0.0, "No limit") } } } } }; }
    object ValueOf(Field f) { object v; if (f.id == "eqPreset") return ShapeName; if (f.id == "pulse") return Pulse_; return set.TryGetValue(f.id, out v) && v != null ? v : f.def; }
    object[][] OptsOf(Field f) {
        if (f.id == "eqPreset") return ShapeOpts(); if (f.id != "device") return f.opts; var r = new List<object[]> { O("", "Windows default") }; if (outputs != null) foreach (var o in outputs) { var p = o as List<object>; if (p != null && p.Count > 1) r.Add(O(p[0], (string)p[1])); } string now_ = set.S("device"); if (now_ != "" && !r.Exists(o => (string)o[0] == now_)) r.Add(O(now_, outputs != null && outputs.Count > 0 ? "Disconnected device" : "…")); return r.ToArray();
    }
    void Reset_() { if (tab == "keys") set["keys"] = new J(); else if (tab == "dsp") ResetDsp(); else foreach (var f in FIELDS[tab]) set[f.id] = f.def; Setting("keys", set.O("keys") ?? new J()); waiting = null; Toast(TABS.First(t => t[0] == tab)[1] + " settings reset to defaults"); }
    void TakeKey(string k) {   // 단축키를 바꾸는 중에 누른 글쇠
        string id = waiting; waiting = null; if (k == "Escape") return; string v = k == "Backspace" ? "" : k, other = v == "" ? null : ACT.Keys.FirstOrDefault(a => a != id && KeyOf(a) == v); var keys = new J(); var old = set.O("keys"); if (old != null) foreach (var p in old) keys[p.Key] = p.Value; keys[id] = v; if (other != null) { keys[other] = ""; Toast("Shortcut for \"" + ACT[other].name + "\" was cleared"); } Setting("keys", keys);
    }
    static readonly string FIXEDKEYS = "Fixed controls: ↑ ↓ PageUp PageDown Home End select a track · Ctrl/Shift+click select several · drag to reorder, or onto the playlist name to send to another playlist (hold Ctrl to copy), or out of the window to copy the files · drag from empty space to select · right-click for menu · wheel over the volume slider · F3 also searches, Ctrl+Y also redoes, Ctrl+F4 also removes the playlist";

    double BR { get { return K == MUSE ? 0 : K == ENDLESS || K == DIVE ? 16 : K == TRAVELER ? 4 : K == QUANTUM || K == BALLERS || K == NIHIL ? 2 : 5; } }
    bool Hot(double x, double y, double w, double h) { return menus.Count == 0 && ux >= x && ux < x + w && uy >= y && uy < y + h; }
    void Ringed(string id, double x, double y, double w, double h, double r) { if (dlg.focus != id || !dlg.ring) return; RoundEdge(x - 2, y - 2, w + 4, h + 4, r > 0 ? Math.Min(r, h / 2) + 2 : 0, Ink("sd"), 2); }
    void Btn(string id, string text, double x, double y, double w, double h, bool main, Action act, bool wait = false, bool page = false) {
        bool hot = Hot(x, y, w, h) && (!page || uy >= pageY && uy < pageY + dlg.view); double r = Math.Min(BR, h / 2), p = y + 1, q = y + h - 1; string edge = "line", ink = "ink"; IntPtr bg = Ink(hot ? "node" : "bg");
        switch (K) {
            case 0: if (main) { edge = "fill"; ink = "on"; } break;
            case ARCADE: edge = main ? "#9af0ff" : "#7f8a90"; ink = main ? "#ffffff" : "ink"; bg = main && !hot || main ? Down_(p, q, "#0d3042", "#1b86b2") : hot ? Down_(p, q, "#1b3a48", "#0e2530") : Down_(p, q, "#2a3035", "#0b0e10"); break;
            case RESPECT: edge = main ? "#ffc21a" : "#5a5658"; ink = main ? "#1a1000" : "ink"; break; case MUSE: edge = main ? "#c8061a" : "#141213"; ink = main ? "#ffffff" : "ink"; break; case EVOLVE: edge = main ? "#ffd9dd" : "#666d78"; ink = main ? "#ffffff" : "ink"; break; case ENDLESS: edge = main ? "#ec2f66" : "#1b5a4e"; ink = main ? "#ffffff" : "ink"; break; case DIVE: edge = main ? "#ff0a7b" : "#8a6cc8"; ink = main ? "#ffffff" : "ink"; break; case NIHIL: edge = main ? "#ffffff" : hot ? "#8a8a8a" : "#4a4a4a"; ink = main ? "#0b0b0b" : "ink"; break; case BALLERS: edge = main ? "#8f2208" : "#23282d"; ink = main ? "#ffffff" : "ink"; break; case QUANTUM: edge = main ? "#ffffff" : "#2c7fbd"; ink = main ? "#04122a" : "ink"; break; case TRAVELER: edge = main || hot ? "#c9ffee" : "#ffffff"; ink = "#07120e"; break;
        }
        if (wait) { edge = "pink"; ink = "mark"; } Round_(x, y, w, h, r, Ink(edge));
        if (K == 0) bg = Ink(main && !hot ? "fill" : main ? "fill" : hot ? "node" : "bg"); if (K == RESPECT) bg = main ? GradAt(x + 1, 0, x + w - 1, 0, new[] { "#ffc21a", "#ff8a2a" }) : hot ? Ink("#4a3a24") : Down_(p, q, "#383536", "#1c1a1b"); if (K == MUSE) bg = Ink(main ? "#c8061a" : hot ? "#f3cfd2" : "#ffffff"); if (K == EVOLVE) bg = main ? GradStops(0, p, 0, q, new[] { 0, 0.45, 1 }, "#ff5f70", "#e0203c", "#a80d24") : hot ? Ink("#7a1a30") : Down_(p, q, "#3b4048", "#15181c"); if (K == ENDLESS) bg = Ink(main ? "#ec2f66" : hot ? "#c9f0e6" : "#ffffff"); if (K == DIVE) bg = main ? Down_(p, q, "#ff4fa2", "#e6007a") : Ink(hot ? "#0f3f5c" : "#1b1624"); if (K == NIHIL) bg = main ? Down_(p, q, "#ffffff", hot ? "#ffffff" : "#b4b4b4") : Ink(hot ? "#2b2b2b" : "#141414"); if (K == BALLERS) bg = main ? Down_(p, q, "#ff6a3c", "#e8401c", "#c63510") : hot ? Ink("#d8ece6") : Down_(p, q, "#ffffff", "#e6eaec"); if (K == QUANTUM) bg = main ? Down_(p, q, "#b8f6ff", "#2fd6ff", "#1b86e0") : hot ? Down_(p, q, "#1c6fb8", "#0c3a6e") : Down_(p, q, "#14305a", "#0a1a36"); if (K == TRAVELER) bg = main || hot ? Down_(p, q, "#5ff5cd", "#0c8a63") : Down_(p, q, "#f6f8f7", "#a3aca8");
        Round_(x + 1, p, w - 2, h - 2, Math.Max(0, r - 1), bg); Word(text, x + w / 2, y, h, 13, BTNF[K], Ink(ink), 1); Ringed(id, x, y, w, h, BR); wids.Add(new Wid { id = id, kind = 'b', x = x, y = y, w = w, h = h, act = act, page = page });
    }
    void TabBtn(string id, string text, double x, double y, double w, double h, bool on, Action act) {
        bool hot = Hot(x, y, w, h); double r = Math.Min(BR, h / 2); string ink = on ? "on" : "ink"; IntPtr bg = IntPtr.Zero; if (K == 0) bg = Ink(on ? "fill" : hot ? "node" : "bg");
        if (K == ARCADE) { ink = on ? "#ffffff" : "ink"; bg = on ? Down_(y, y + h, "#0d3042", "#1b86b2") : hot ? Down_(y, y + h, "#1b3a48", "#0e2530") : Down_(y, y + h, "#2a3035", "#0b0e10"); } if (K == RESPECT) { ink = on ? "#1a1000" : "ink"; bg = on ? GradAt(x, 0, x + w, 0, new[] { "#ffc21a", "#ff8a2a" }) : hot ? Ink("#4a3a24") : Down_(y, y + h, "#383536", "#1c1a1b"); } if (K == MUSE) { ink = on ? "#ffffff" : "ink"; if (on) bg = Ink("#111011"); }
        if (K == EVOLVE) { ink = on ? "#ffffff" : "ink"; bg = on ? GradStops(0, y, 0, y + h, new[] { 0, 0.45, 1 }, "#ff5f70", "#e0203c", "#a80d24") : hot ? Ink("#7a1a30") : Down_(y, y + h, "#3b4048", "#15181c"); } if (K == ENDLESS) { ink = on ? "#ffffff" : "ink"; bg = Ink(on ? "#0d2a25" : hot ? "#c9f0e6" : "#ffffff"); } if (K == DIVE) { ink = on ? "#ffffff" : "ink"; if (on || hot) bg = on ? GradAt(x, 0, x + w, 0, new[] { "#fd0285", "#fd0285" }) : Ink("#0f3f5c"); } if (K == NIHIL && (on || hot)) bg = Ink(on ? "#4a4a4a" : "#242424"); if (K == BALLERS) { ink = on ? "#ffffff" : "ink"; if (on || hot) bg = on ? Ink("#1b1f23") : Ink("#d8ece6"); } if (K == QUANTUM) { ink = on ? "#ffffff" : "#a9dcf5"; if (on || hot) bg = GradAt(x, 0, x + w, 0, new[] { on ? "#0d6fc4" : "#0f3b69", "#07213f" }); } if (K == TRAVELER) { ink = on ? "#ffffff" : "#1cc48c"; if (on) bg = GradAt(x, 0, x + w, 0, new[] { "#04140e", "#0a4a36" }); }
        if (bg != IntPtr.Zero) Round_(x, y, w, h, r, bg); if (on && K == MUSE) Facet("#c8061a", x + w, y + h - 18, x + w, y + h, x + w - 18, y + h); if (on && K == BALLERS) Rect(x, y, 4, h, Ink("#e8401c")); if (on && K == TRAVELER) { Clip(x + w - 4, y, 4, h, () => Round_(x, y, w, h, r, Ink("#2bf0c0"))); }
        Word(text, x + 12, y, h, 13, BTNF[K], Ink(ink)); Ringed(id, x, y, w, h, BR); wids.Add(new Wid { id = id, kind = 'b', x = x, y = y, w = w, h = h, act = act });
    }
    static readonly int[] TITLEF = { 1, 21, 10, 12, 13, 16, 2, 8, 13, 17, 23 }; static readonly double[] TITLEP = { 14, 14, 14, 16, 15, 16, 17, 18, 15, 15, 15 }, TITLES = { 1.12, 1.12, 1.12, 0.96, 1.12, 0.32, 0.85, 0.6, 0.4, 0.5, 1.4 };
    double TitleH(bool logo) { double t = LineOf(TITLEF[K], TITLEP[K]); if (logo) { double up, down; LogoLine(out up, out down); t = up + down; } return t + (K == 0 ? 30 : K == ENDLESS ? 24 : K == TRAVELER ? 24 : 22); }
    void LogoLine(out double up, out double down) { double h, g, a = Rise(TITLEF[K], TITLEP[K], out h, out g); ushort* fm = stackalloc ushort[16]; IntPtr f = Base_(TITLEF[K]); V.F<GetFm>(f, 8)(f, fm); double xh = TITLEP[K] * fm[5] / fm[0] / 2; up = Math.Max(a + g / 2, 22 + xh); down = Math.Max(h - a + g / 2, 22 - xh); }
    void Title(double x, double y, double w, bool logo) {
        double th = TitleH(logo), pad = K == 0 ? 18 : 11, px_ = TITLEP[K], sp = TITLES[K], r = Math.Max(0, RadiusOf(0) - BorderOf(0)); int f = TITLEF[K]; string s = dlg.title;
        if (K != 0) {
            Action back = () => { if (K == ARCADE) Rect(x, y, w, th, Down_(y, y + th, "#2f8ec4", "#0c3249")); if (K == RESPECT) Rect(x, y, w, th, GradStops(x, 0, x + w, 0, new[] { 0, 0.6, 1 }, "#666263", "#3d3a3b", "#3d3a3b00")); if (K == MUSE) { Rect(x, y, w, th, Ink("#111011")); Fill(q => { q.L(x, y); q.L(x + 65, y); q.L(x + 65 - th, y + th); q.L(x, y + th); }, Ink("#c8061a")); } if (K == EVOLVE) Rect(x, y, w, th, GradStops(x, 0, x + w, 0, new[] { 0, 0.6, 1 }, "#8a1029", "#2a121b", "#2a121b00")); if (K == ENDLESS) { Rect(x, y, w, th - 4, Ink("#ffffff")); Rect(x, y + th - 4, w, 4, Ink("#ec2f66")); } if (K == DIVE) { Rect(x, y, w, th, Ink("#050408")); Rect(x, y + th - 3, w, 3, Ink("#fd0285")); } if (K == NIHIL) Beam(x, x + w, y + th - 1, x + 60, 0.7); if (K == BALLERS) { Rect(x, y, w, th, Across(x, x + w, "#15181b", "#2b3136")); string[] c3 = { "#e8401c", "#f4f6f7", "#00a07f" }; for (int i = 0; i < 3; i++) { double q = x + w - 92 + i * 22; Facet(c3[i], q + 16, y, q + 30, y, q + 14, y + th, q, y + th); } } if (K == QUANTUM) { Rect(x, y, w, th - 2, Across(x, x + w, "#0f4f94", "#0a2c5a", "#071c3c")); Rect(x, y + th - 2, w, 2, Across(x, x + w, "#9ff0ff", "#2fd6ff", "#1f8fff60")); } if (K == TRAVELER) { Rect(x, y, w, th - 2, Ink("#0f1a16")); Rect(x, y + th - 2, w, 2, Ink("#19d69a")); } };
            back();
        }
        double h, g, asc = Rise(f, px_, out h, out g), base_ = y + pad + asc + g / 2, tx = x + (K == MUSE ? 72 : 22); if (logo) { double up, down; LogoLine(out up, out down); base_ = y + pad + up; LogoPic(tx + 22, base_ - (up - 22) , 22); tx += 58; } base_ = Math.Floor(base_ * dp + 0.01) / dp;
        if (K == TRAVELER) s = s.ToUpperInvariant(); string ink = K == 0 ? "mark" : K == ENDLESS ? "#0d2a25" : K == TRAVELER ? "#2be3a7" : "#ffffff";
        if (K == ENDLESS && !logo) { string a = s.Substring(0, 1); tx += nudge; Txt(a, tx, base_, px_, Ink("#ec2f66"), false, sp, 0, 17); Txt(s.Substring(1), tx + Wide(a, px_, false, sp, 17), base_, px_, Ink(ink), false, sp, 0, f); } else if (K == NIHIL && PenWide(s, 12, 3.4) > 0 && PenWide(s, 12, 3.4) < x + w - tx - 20) Pen(s, tx + nudge, base_, 12, Ink(ink), 3.4); else Txt(s, tx + nudge, base_, px_, Ink(ink), false, sp, 0, f);
    }
    void LogoPic(double cx, double cy, double r) {   // icon.svg와 같은 그림
        var was = now; double k = r / 130; Dot(cx, cy, r, Ink("#f6eef4")); Ellipse(cx, cy, r * 122.5 / 130, Ink("#cbbfcb"), 5 * k); Set(new M32(now.a * k * 0.95, 0, 0, now.d * k * 0.95, now.e + cx * now.a, now.f + cy * now.d)); Stroke(w => Logo(w, false), Ink("#231c28"), 7, joined); Stroke(w => Logo(w, true), Ink("#ff3c92"), 7, joined); Set(was);
    }
    double pageY, nudge;   // nudge: 창의 자리가 반 픽셀에 걸리면 글자는 그 자리에, 상자는 다음 픽셀에 놓인다
    void DrawDlg() {
        if (dlg == null) return; if (dlg.kind == "pick") { DrawPick(); return; } var d = dlg; Rect(0, 0, UW, UH, Ink("#00000066")); wids.Clear(); double b = BorderOf(0), t0 = TopOf(0), bot = K == MUSE ? 0 : b, bh = LineOf(BTNF[K], 13) + 14, foot = 30 + bh; bool logo = d.kind == "about"; double th = TitleH(logo);
        Func<string, double> bw = s => Math.Ceiling(Wide(s, 13, false, 0, BTNF[K]) * 64) / 64 + 26;
        if (d.kind != "prefs") {
            var rows = d.body == "" ? new List<string>() : Wrap(d.body, 396, 13, MF); double lh = 22.1, w = 2 * b + 44 + Math.Max(Wide(d.title, TITLEP[K], false, TITLES[K], TITLEF[K]) + (logo ? 58 : 0) + (K == MUSE ? 50 : 0), bw("Cancel") + 8 + bw("OK")); foreach (var s in rows) w = Math.Max(w, 2 * b + 44 + Wide(s, 13, false, 0, MF)); if (d.body != "" && rows.Count > d.body.Split('\n').Length) w = Math.Max(w, 2 * b + 440); if (d.field != null) w = Math.Max(w, 2 * b + 384); double fh = LineOf(MF, 13) + 14, h = t0 + bot + th + lh * rows.Count + (d.field != null ? 10 + fh : 0) + foot, x = Math.Floor((UW - w) / 2 + 0.5), y = Math.Floor((UH - h) / 2 + 0.5);
            d.x = x; d.y = y; d.w = w; d.h = h; Card(x, y, w, h, 0); Inside(x + b, y + t0, w - 2 * b, th, () => Title(x + b, y + t0, w - 2 * b, logo)); nudge = (UW - w) / 2 - x; double at = y + t0 + th, l = x + b + 22;
            for (int i = 0; i < rows.Count; i++, at += lh) { Word(logo && i == 0 ? "Made by " : rows[i], l, at, lh, 13, MF, Ink("ink")); if (logo && i == 0) { double a = Wide("Made by ", 13, false, 0, MF), lw = Wide("senjou", 13, false, 0, MF), hh, g, asc = Rise(MF, 13, out hh, out g), line_ = at + Math.Floor((lh - hh) / 2) + asc; Word("senjou", l + a, at, lh, 13, MF, Ink("mark")); Rect(l + a, Math.Floor(line_ + 1.5), lw, 1, Ink("mark")); Ringed("link", l + a, at + 3, lw, hh, 0); wids.Add(new Wid { id = "link", kind = 'l', x = l + a, y = at + 3, w = lw, h = hh, act = () => { try { Process.Start("https://x.com/senjou_sz"); } catch (Exception) { Toast("Couldn't open the browser."); } } }); } }
            if (d.field != null) { at += 10; double r = K == MUSE ? 0 : 5; Round_(l, at, 340, fh, r, Ink("line")); Round_(l + 1, at + 1, 338, fh - 2, Math.Max(0, r - 1), Ink("bg")); DrawEdit(d.field, l + 13, at + 7, 314, fh - 14, 13, MF, d.focus == "field"); Ringed("field", l, at, 340, fh, r); wids.Add(new Wid { id = "field", kind = 'i', x = l, y = at, w = 340, h = fh }); at += fh; }
            double right = x + w - b - 22, ow = bw("OK"), cw = bw("Cancel"); at += 12; Btn("cancel", "Cancel", right - ow - 8 - cw, at, cw, bh, false, () => CloseDlg(null)); Btn("ok", "OK", right - ow, at, ow, bh, true, Accept); nudge = 0; return;
        }
        double PW = Math.Min(720, Math.Floor(UW * 0.94)), PH = Math.Min(520, Math.Floor(UH * 0.9)), X = Math.Floor((UW - PW) / 2 + 0.5), Y = Math.Floor((UH - PH) / 2 + 0.5); d.x = X; d.y = Y; d.w = PW; d.h = PH; nudge = (UW - PW) / 2 - X; Card(X, Y, PW, PH, 0); Inside(X + b, Y + t0, PW - 2 * b, th, () => Title(X + b, Y + t0, PW - 2 * b, false));
        double bt = K == 0 ? 1 : 0, y0 = Y + t0 + th, y1 = Y + PH - bot - foot; if (bt > 0) Rect(X + b, y0, PW - 2 * b, 1, Ink("faint")); Rect(X + b, y1 - 1, PW - 2 * b, 1, Ink("faint")); Rect(X + b + 129, y0 + bt, 1, y1 - 1 - y0 - bt, Ink("faint")); pageY = y0 + bt; d.view = y1 - 1 - pageY; double ty = pageY + 12, tabH = LineOf(BTNF[K], 13) + 12;
        foreach (var t in TABS) { string id = t[0]; TabBtn("tab-" + id, t[1], X + b + 8, ty, 113, tabH, tab == id, () => { tab = id; waiting = null; dlg.scroll = 0; }); ty += tabH + 3; }
        double px0 = X + b + 130, pw = PW - 2 * b - 130; d.all = Page(px0, 0, pw - 44, false); bool long_ = d.all > d.view + 0.5; if (long_) d.all = Page(px0, 0, pw - 59, false); d.scroll = Clamp(d.scroll, 0, Math.Max(0, d.all - d.view)); Clip(px0, pageY, pw, d.view, () => Page(px0, pageY - d.scroll, pw - (long_ ? 59 : 44), true)); if (long_) Scrolls(px0 + pw - 15, pageY, d.view, d.view, d.all, d.scroll);
        double R = X + PW - b - 22, c1 = bw("Close"), c0 = bw("Reset"); Btn("reset", "Reset", R - c1 - 8 - c0, y1 + 12, c0, bh, false, Reset_); Btn("close", "Close", R - c1, y1 + 12, c1, bh, true, () => CloseDlg(null)); nudge = 0;
    }
    void Inside(double x, double y, double w, double h, Action draw) {   // 둥근 창의 위쪽 모서리에 맞춰 제목 줄을 자른다
        double r = Math.Max(0, RadiusOf(0) - BorderOf(0)); if (K == 0 || r == 0) { draw(); return; } IntPtr g = Shape(q => { q.M(x + r, y); q.L(x + w - r, y); q.To(x + w, y + r, r, true, false); q.L(x + w, y + h); q.L(x, y + h); q.L(x, y + r); q.To(x + r, y, r, true, false); }, true); var lp = new LayerP { bounds = new F4(-1e6, -1e6, 1e6, 1e6), mask = g, aa = 0, m = new M32(1, 0, 0, 1, 0, 0), opacity = 1 }; V.F<PushL>(rt, 40)(rt, ref lp, IntPtr.Zero); try { draw(); } finally { V.F<Do0>(rt, 41)(rt); Marshal.Release(g); }
    }
    [StructLayout(LayoutKind.Sequential)] struct LayerP { public F4 bounds; public IntPtr mask; public int aa; public M32 m; public float opacity; public IntPtr brush; public int opt; } delegate void PushL(IntPtr o, ref LayerP p, IntPtr layer);
    double Page(double x, double y, double w, bool draw) {   // 설정 창의 오른쪽. 높이를 재거나(draw=false) 그린다
        double from = y, l = x + 22; y += 6; double line = LineOf(MF, 13), bh = LineOf(BTNF[K], 13) + 14; Action<string> para = s => { y += 13; foreach (var t in Wrap(s, w, 13, MF)) { if (draw) Word(t, l, y, line, 13, MF, Ink("ink")); y += line; } y += 13; };
        if (tab == "keys") {
            para("Click a shortcut, then press the new key. Esc cancels, Backspace clears it.");
            foreach (var p in ACT) { string id = p.Key; double h = Math.Max(19.5, bh); if (draw && y > pageY - 60 && y < pageY + dlg.view) { Word(p.Value.name, l, y + 5 + (h - 19.5) / 2, 19.5, 13, MF, Ink("ink")); string k = ShowKey(KeyOf(id)); Btn("key-" + id, waiting == id ? "Press a key" : k == "" ? "None" : k, l + w - 170, y + 5, 170, h, false, () => { waiting = id; }, waiting == id, true); Rect(l, y + h + 10, w, 1, Ink("faint")); } else if (draw) wids.Add(new Wid { id = "key-" + id, kind = 'b', x = l + w - 170, y = y + 5, w = 170, h = h, page = true, act = () => { waiting = id; } }); y += h + 11; }
            para(FIXEDKEYS); return y + 6 - from;
        }
        foreach (var f in FIELDS[tab]) {
            bool pick = f.opts != null; double cw = pick ? 250 : 25, sh = LineOf(MF, 13) + 16, ch = pick ? sh : 24; var notes = f.note == "" ? new List<string>() : Wrap(f.note, w - 16 - cw, 11.5, MF); double th = 19.5 + 17.25 * notes.Count, h = Math.Max(th, ch);
            if (draw) {
                bool dim = f.id == "eqPreset" && !EqOn; double bright = alpha; if (dim) alpha *= 0.4;
                double ry_ = y + 11, t = ry_ + (h - th) / 2; Word(f.name, l, t, 19.5, 13, MF, Ink("ink")); for (int i = 0; i < notes.Count; i++) Word(notes[i], l, t + 19.5 + 17.25 * i, 17.25, 11.5, MF, Ink("gray")); var it = f; object now_ = ValueOf(f);
                if (pick) {
                    var opts = OptsOf(f); double sx = l + w - 250, sy = Math.Floor(ry_ + (h - sh) / 2 + 0.5), r = K == MUSE ? 0 : 5; int at = Array.FindIndex(opts, o => J.Write(o[0]) == J.Write(now_)); Round_(sx, sy, 250, sh, r, Ink("line")); Round_(sx + 1, sy + 1, 248, sh - 2, Math.Max(0, r - 1), Ink("bg")); Clip(sx + 1, sy, 226, sh, () => Word(at < 0 ? "" : (string)opts[at][1], sx + 17, sy, sh, 13, MF, Ink("ink")));
                    double ax = sx + 241, ay = sy + sh / 2; Stroke(q => { q.M(ax - 4.2, ay - 2); q.L(ax, ay + 2.2); q.L(ax + 4.2, ay - 2); }, Ink("ink"), 1.9, IntPtr.Zero); Ringed("set-" + f.id, sx, sy, 250, sh, r); wids.Add(new Wid { id = "set-" + f.id, kind = 's', x = sx, y = sy, w = 250, h = sh, page = true, act = () => PopSelect(it, sx, sy, sh) });
                } else {
                    bool on = now_ is bool && (bool)now_; double cx = l + w - 21, cy = Math.Floor(ry_ + (h - 24) / 2 + 3 + 0.5); if (on) { Round_(cx, cy, 18, 18, 2, Ink("pink")); Stroke(q => { q.M(cx + 3.8, cy + 10); q.L(cx + 7.6, cy + 13.2); q.L(cx + 14.2, cy + 4); }, Ink(dark ? "#3b3b3b" : "#ffffff"), 2.3, IntPtr.Zero); } else { Round_(cx, cy, 18, 18, 2, Ink(dark ? "#858585" : "#767676")); Round_(cx + 1, cy + 1, 16, 16, 1.5, Ink(dark ? "#3b3b3b" : "#ffffff")); }
                    Ringed("set-" + f.id, cx, cy, 18, 18, 2); wids.Add(new Wid { id = "set-" + f.id, kind = 'c', x = l, y = y, w = w, h = h + 22, page = true, act = () => Setting(it.id, !on) });
                }
                if (dim) { alpha = bright; wids.RemoveAt(wids.Count - 1); } Rect(l, Math.Floor(y + h + 22 + 0.5), w, 1, Ink("faint"));
            }
            y += h + 23;
        }
        if (tab == "dsp") y += DspRows(y, l, w, draw);
        return y + 6 - from;
    }
    void SetField(Field f, object v) { if (f.id == "eqPreset") { PickShape((string)v); return; } if (J.Write(ValueOf(f)) != J.Write(v)) Setting(f.id, v); }
    void PopSelect(Field f, double x, double y, double h) { var items = new List<MI>(); string group = null; object now_ = ValueOf(f); foreach (var o in OptsOf(f)) { if (o[2] != null && (string)o[2] != group) { group = (string)o[2]; items.Add(new MI { label = group, off = true, head = true }); } object v = o[0]; items.Add(M((string)o[1], () => SetField(f, v), false, J.Write(v) == J.Write(now_))); } ShowMenu(x, y + h + 2, items, 0, 0, 250, y - 2); }
    void Accept() { var d = dlg; if (d == null) return; if (d.kind == "pick") { AddPick(); return; } EndComp(); CloseDlg(d.kind == "about" ? null : d.field == null ? "" : d.field.text.Trim()); }
    List<string> Order_() {   // Tab으로 옮겨 다니는 순서
        if (dlg.kind == "prefs") return wids.Where(v => v.id.StartsWith("tab-")).Concat(wids.Where(v => v.page && v.kind != 'z')).Concat(wids.Where(v => v.id == "reset" || v.id == "close")).Select(v => v.id).ToList(); return wids.Select(v => v.id).ToList();
    }
    bool DlgKey(string c, Keys k) {
        var d = dlg; if (waiting != null) { if (c != "") TakeKey(c); Wake(); return c != ""; } if (c == "Escape") { CloseDlg(null); return true; } if (d.kind == "pick" && PickKey(c)) return true; var w = wids.Find(v => v.id == d.focus);
        if (c == "Tab" || c == "Shift+Tab") { EndComp(); var o = Order_(); if (o.Count == 0) return true; int i = o.IndexOf(d.focus); d.focus = o[((i < 0 ? 0 : i + (c == "Tab" ? 1 : -1)) + o.Count) % o.Count]; d.ring = true; w = wids.Find(v => v.id == d.focus); if (w != null && w.page) { double top = w.y - pageY + d.scroll; d.scroll = Clamp(d.scroll, top + w.h + 12 - d.view, top - 12); } if (d.focus == "field") { d.field.mark = 0; d.field.caret = d.field.text.Length; } SyncIme(); Wake(); return true; }
        if (d.focus == "field") { if (c == "Enter") { Accept(); return true; } bool ate = d.field.Key(k); Wake(); return ate; }
        if (w == null) return true; if (w.kind == 'v') { int step = c == "ArrowUp" || c == "ArrowRight" ? 1 : c == "ArrowDown" || c == "ArrowLeft" ? -1 : 0; bool clear = c == "Delete" || c == "Backspace"; if (step != 0) d.ring = true; if (w.id.StartsWith("fx-move-")) { int i = int.Parse(w.id.Substring(8)), to = (int)Clamp(i - step, 0, SLOTS - 1); if (step != 0) { MoveSlot(i, to); d.focus = "fx-move-" + to; } else if (clear) { var q = Slots; q[i] = null; PutSlots(q); d.focus = "fx-add-" + i; } } else if (w.id == "width") { if (step != 0) SetWide(Wide_ + 5 * step); else if (clear) SetWide(100); } else if (step != 0) BandKey(int.Parse(w.id.Substring(5)), step); else if (clear) SetBand(int.Parse(w.id.Substring(5)), 0); return true; } if (w.kind == 's') { var f = FIELDS[tab].First(v => "set-" + v.id == w.id); int step = c == "ArrowDown" || c == "ArrowRight" ? 1 : c == "ArrowUp" || c == "ArrowLeft" ? -1 : 0; if (step != 0) { var o = OptsOf(f); int i = Array.FindIndex(o, v => J.Write(v[0]) == J.Write(ValueOf(f))) + step; if (i >= 0 && i < o.Length) SetField(f, o[i][0]); return true; } if (c == "Space" || c == "Alt+ArrowDown" || c == "F4") w.act(); return true; }
        if ((c == "Enter" && w.kind != 'c' || c == "Space" && w.kind != 'l') && w.act != null) { d.ring = true; w.act(); Wake(); } return true;
    }
    Wid WidAt(double x, double y) { return wids.FindLast(w => x >= w.x && x < w.x + w.w && y >= w.y && y < w.y + w.h && (!w.page || y >= pageY && y < pageY + dlg.view)); }
    bool OnBar(out double y0, out double h) { y0 = pageY; h = dlg.view; return (dlg.kind == "prefs" || dlg.kind == "pick") && dlg.all > dlg.view + 0.5 && ux >= dlg.x + dlg.w - BorderOf(0) - 15 && ux < dlg.x + dlg.w - BorderOf(0) && uy >= pageY && uy < pageY + dlg.view; }
    void DlgDown(MouseEventArgs e, bool shift) {
        if (e.Button != MouseButtons.Left) return; var d = dlg; double y0, h; if (OnBar(out y0, out h)) { double run = h - 36, th = Math.Max(17, run * d.view / d.all), at = y0 + 18 + (run - th) * d.scroll / (d.all - d.view); if (uy < y0 + 18) d.scroll -= 40; else if (uy >= y0 + h - 18) d.scroll += 40; else if (uy < at) d.scroll -= d.view * 0.9; else if (uy >= at + th) d.scroll += d.view * 0.9; else { double grab = uy - at; dragging = (a, b) => { d.scroll = (uy - grab - y0 - 18) / (run - th) * (d.all - d.view); }; } dirty = true; return; }
        var w = WidAt(ux, uy); d.hold = w == null ? null : w.id; if (w == null) { d.ring = false; return; } EndComp(); if (w.kind == 'z') { dirty = true; return; } if (w.kind == 'r') { d.hold = null; w.act(); dirty = true; return; } if (w.kind == 'v') { var band = w.act; dragging = (a, b) => band(); band(); } d.focus = w.id; d.ring = w.kind == 'i'; SyncIme(); if (w.kind == 'i') PressEdit(d.field, shift); else if (w.kind == 's') w.act(); dirty = true;
    }
    void DlgUp(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; dragging = null; dragged = null; slotDrag = -1; var w = WidAt(ux, uy); if (dlg.hold != null && w != null && w.id == dlg.hold && w.kind != 's' && w.kind != 'i' && w.kind != 'v') w.act(); if (dlg != null) dlg.hold = null; Wake(); }

    // ---------- 메뉴 줄에 초점 두기 ----------
    int barOn = -1;
    bool BarKey(string c) {   // Tab으로 메뉴 여섯 개와 검색 칸을 오간다
        if (c == "Tab" || c == "Shift+Tab") { bool fwd = c == "Tab"; int at = seekOn ? 6 : barOn; at = fwd ? at + 1 : at < 0 ? 6 : at - 1; bool find = at == 6; barOn = at < 0 || at > 5 ? -1 : at; if (find) OpenSearch(); else BlurSearch(); Wake(); return true; }
        if (barOn >= 0 && (c == "Enter" || c == "Space")) { OpenHead(barOn); MenuKey("ArrowDown"); return true; } if (barOn >= 0 && c == "Escape") barOn = -1; return false;
    }

    // ---------- 켤 때의 로딩 화면 ----------
    double splashAt = 1e18; bool splash;   // splashAt: 걷히기 시작한 시각
    void DrawSplash() {
        if (!splash) return; double t = Math.Max(0, (Ms() - splashAt) / 600); if (t >= 1) { splash = false; dirty = true; DropOpen(); return; } if (t > 0) settle = Math.Max(settle, Ms() + 50); double u = t < 0.5 ? 2 * t * t : 1 - 2 * (1 - t) * (1 - t); if (K > 0) { Opening(1 - u); return; } alpha = 1 - u; Rect(0, 0, UW, UH, Ink("bg")); var was = now; double n = Math.Ceiling(210 * dp); Set(new M32(dp, 0, 0, dp, Math.Floor((W - n) / 2) + n / 2, Math.Floor((H - n) / 2) + n / 2)); Stroke(w => Logo(w, false), Ink("ink"), 5, joined); Stroke(w => Logo(w, true), Ink("pink"), 5, joined); Set(was); alpha = 1;
    }
    void EndSplash() { if (splash && splashAt > 1e17) { splashAt = Ms() + 60; Wake(800); } }

    void Over_() {
        Flat(); if (seekOn) DrawSeek();
        if (dropping && (dropAt < 0 || songs.Count == 0)) { Round_(16, 16, UW - 32, UH - 32, 12, Ink("bg", 0.88)); var q = new RR { r = new F4(17.5, 17.5, UW - 17.5, UH - 17.5), x = 10.5f, y = 10.5f }; V.F<DRound>(rt, 18)(rt, ref q, Ink("pink"), 3, DropDash()); Txt("Drop music files or folders", UW / 2, UH / 2 + 7, 20, Ink("ink"), false, 0, 1, MF); }
        DrawTip(); DrawDlg(); DrawMenus(); if (moving != null && moving.on) DrawTag(); if (tagged) Tag_("3 tracks", "Drag out of the window to copy the file", 600, 300); DrawSplash(); Unflat();
    }
    IntPtr dropDash; IntPtr DropDash() { if (dropDash == IntPtr.Zero) { var s = new Style { miter = 10, dashStyle = 5 }; float* d = stackalloc float[2]; d[0] = 2; d[1] = 1; V.Ok(V.F<MkStyle>(fac, 11)(fac, ref s, d, 2, out dropDash)); } return dropDash; }
    double Due() { double t = trimAt; if (tipAt >= 0) t = Math.Min(t, tipAt); if (message != "") t = Math.Min(t, toastAt); var e = Typing; int beat = GetCaretBlinkTime(); if (e != null && ContainsFocus && beat > 0 && beat < 5000) t = Math.Min(t, e.blink + (Math.Floor((drawnAt - e.blink) / beat) + 1) * beat + 1); return t; }   // 다음에 그려야 할 때
}
