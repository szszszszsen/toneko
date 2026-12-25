"""화면이 준비될 때까지 창 가운데에 이름을 보여 준다. 웹 화면이 뜨기 전이라 창에 직접 그린다."""
import math

# 테마별 (바탕, 글자, O의 색). web/app.js THEMES의 bg, ink, pink와 같다
COLORS = {"pink": ("#F6EEF4", "#231C28", "#FF3C92"), "coral": ("#FFFFFF", "#2B2422", "#FF8559"), "teal": ("#1A1A1A", "#D6D6D6", "#00A0B0"),
          "rust": ("#FAFAF7", "#4A3530", "#C44E28"), "mint": ("#000000", "#DEEAE8", "#78D9CE"), "foobar": ("#101214", "#E2E6EA", "#51A5D5"),
          "crimson": ("#1C162E", "#F0E4E6", "#DC3A52"), "bayleef": ("#FDF6DA", "#2F3320", "#6A9C48"), "fl": ("#2F3E47", "#E6ECEE", "#F0A860"),
          "live": ("#C2C2CB", "#16161C", "#00857D"), "arcade": ("#0A0D10", "#EEF3F5", "#2FC8FF"),
          "respect": ("#0B0A0B", "#F5F4F4", "#FFB02E"), "muse": ("#F7F7F7", "#141213", "#C8061A"),
          "evolve": ("#0D1015", "#F8F3F4", "#FF2F55"), "endless": ("#FFFFFF", "#0D2A25", "#EC2F66"),
          "traveler": ("#040907", "#F4F7F5", "#19D69A")}


def colors(theme):
    return COLORS.get(theme, COLORS["pink"])


def logo():
    """web/app.js LOGO와 같은 모양. [(색 번호, 획)], 획은 [(x, y, 모서리 반지름)]"""
    out = []
    for y, w, left, right in ((-91, 74, "T", "O"), (-25, 98, "N", "E"), (41, 74, "K", "O")):
        h, b = y + 25, y + 50
        out += {"T": [(1, [(-w, y, 0), (-10, y, 0)]), (1, [(-w / 2 - 5, y, 0), (-w / 2 - 5, b, 0)])],
                "N": [(1, [(-w, b, 0), (-w, y, 4), (-10, b, 4), (-10, y, 0)])],
                "K": [(1, [(-w, y, 0), (-w, b, 0)]), (1, [(-10, y, 0), (-w, h, 0), (-10, b, 0)])]}[left]
        out += {"E": [(1, [(w, y, 0), (10, y, 14), (10, b, 14), (w, b, 0)]), (1, [(10, h, 0), (w - 14, h, 0)])],
                "O": [(2, [(37, y, 0), (w, y, 24.9), (w, b, 24.9), (10, b, 24.9), (10, y, 24.9), (37, y, 0)])]}[right]
    return out


def draw(theme, scale):
    from System.Drawing import Bitmap, ColorTranslator, Graphics, Pen
    from System.Drawing.Drawing2D import GraphicsPath, LineCap, LineJoin, PixelOffsetMode, SmoothingMode

    size = math.ceil(210 * scale)
    image = Bitmap(size, size)
    g = Graphics.FromImage(image)
    g.SmoothingMode, g.PixelOffsetMode = SmoothingMode.AntiAlias, PixelOffsetMode.HighQuality
    g.Clear(ColorTranslator.FromHtml(colors(theme)[0]))
    g.TranslateTransform(size / 2, size / 2)
    g.ScaleTransform(scale, scale)
    for color, points in logo():
        path, at = GraphicsPath(), points[0][:2]
        for i, (x, y, r) in enumerate(points[1:], 1):
            if not r:
                path.AddLine(*at, x, y)
                at = x, y
                continue
            ux, uy = points[i - 1][0] - x, points[i - 1][1] - y
            vx, vy = points[i + 1][0] - x, points[i + 1][1] - y
            u, v = math.hypot(ux, uy), math.hypot(vx, vy)
            ux, uy, vx, vy = ux / u, uy / u, vx / v, vy / v
            half = math.acos(ux * vx + uy * vy) / 2
            d, far, mid = r / math.tan(half), r / math.sin(half), math.hypot(ux + vx, uy + vy)
            cx, cy = x + (ux + vx) / mid * far, y + (uy + vy) / mid * far
            a = math.degrees(math.atan2(y + uy * d - cy, x + ux * d - cx))
            z = math.degrees(math.atan2(y + vy * d - cy, x + vx * d - cx))
            path.AddLine(*at, x + ux * d, y + uy * d)
            path.AddArc(cx - r, cy - r, 2 * r, 2 * r, a, (z - a + 180) % 360 - 180)
            at = x + vx * d, y + vy * d
        pen = Pen(ColorTranslator.FromHtml(colors(theme)[color]), 5.0)
        pen.StartCap = pen.EndCap = LineCap.Round
        pen.LineJoin = LineJoin.Round
        g.DrawPath(pen, path)
    g.Dispose()
    return image


def show(form, theme):
    """창 전체를 덮고, 걷어 내는 함수를 돌려준다. 창을 만든 스레드에서 불러야 한다."""
    from System import Func, Type
    from System.Drawing import ColorTranslator
    from System.Windows.Forms import DockStyle, PictureBox, PictureBoxSizeMode

    box = PictureBox()
    box.BackColor = ColorTranslator.FromHtml(colors(theme)[0])
    box.Image = draw(theme, form.DeviceDpi / 96)
    box.SizeMode, box.Dock = PictureBoxSizeMode.CenterImage, DockStyle.Fill
    form.Controls.Add(box)
    box.BringToFront()

    def remove():
        if not box.IsDisposed:
            image = box.Image
            form.Controls.Remove(box)
            box.Dispose()
            image.Dispose()

    def hide():
        if not form.IsDisposed:
            form.Invoke(Func[Type](remove))

    return hide
