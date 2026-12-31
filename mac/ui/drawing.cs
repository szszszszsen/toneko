// 맥에는 없는 System.Drawing 가운데 ui\*.cs가 쓰는 것만. 커버 줄이기, 그림자와 로고의 흐린 바탕을 만드는 데 쓴다. 속은 Skia
#if MAC
using System; using System.Collections.Generic; using System.IO; using System.Runtime.InteropServices; using SkiaSharp;

namespace System.Drawing {
    public struct Size { public int Width, Height; public Size(int w, int h) { Width = w; Height = h; } }
    public struct Point { public int X, Y; public Point(int x, int y) { X = x; Y = y; } }
    public struct PointF { public float X, Y; public PointF(float x, float y) { X = x; Y = y; } }
    public struct Rectangle { public int X, Y, Width, Height; public Rectangle(int x, int y, int w, int h) { X = x; Y = y; Width = w; Height = h; } }
    public struct RectangleF { public float X, Y, Width, Height; public RectangleF(float x, float y, float w, float h) { X = x; Y = y; Width = w; Height = h; } }
    public struct Color { internal SKColor c; public static readonly Color White = new Color { c = SKColors.White }, Black = new Color { c = SKColors.Black }; }
    public enum GraphicsUnit { Pixel = 2 }
    public class Brush { internal SKColor c; }
    public static class Brushes { public static readonly Brush Black = new Brush { c = SKColors.Black }, White = new Brush { c = SKColors.White }; }
    public class Pen : IDisposable {
        internal readonly SKPaint p; public Pen(Color c, float w) { p = new SKPaint { Color = c.c, StrokeWidth = w, Style = SKPaintStyle.Stroke, StrokeMiter = 10 }; } Drawing2D.LineCap start, end;
        public Drawing2D.LineCap StartCap { get { return start; } set { start = value; p.StrokeCap = value == Drawing2D.LineCap.Round ? SKStrokeCap.Round : SKStrokeCap.Butt; } } public Drawing2D.LineCap EndCap { get { return end; } set { end = value; } }
        public Drawing2D.LineJoin LineJoin { set { p.StrokeJoin = value == Drawing2D.LineJoin.Round ? SKStrokeJoin.Round : SKStrokeJoin.Miter; } } public void Dispose() { p.Dispose(); }
    }
    public class Bitmap : IDisposable {
        internal SKBitmap b; public int Width { get { return b.Width; } } public int Height { get { return b.Height; } }
        public Bitmap(Stream s) { using (var d = SKData.Create(s)) b = d == null ? null : SKBitmap.Decode(d); if (b == null) throw new ArgumentException("unreadable picture"); }
        public Bitmap(int w, int h, Imaging.PixelFormat f) { b = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, f == Imaging.PixelFormat.Format32bppRgb ? SKAlphaType.Opaque : SKAlphaType.Premul)); b.Erase(f == Imaging.PixelFormat.Format32bppRgb ? SKColors.Black : SKColors.Transparent); }
        public Imaging.BitmapData LockBits(Rectangle r, Imaging.ImageLockMode m, Imaging.PixelFormat f) { return new Imaging.BitmapData { Scan0 = b.GetPixels(), Stride = b.RowBytes }; } public void UnlockBits(Imaging.BitmapData d) { }
        public void Dispose() { b.Dispose(); }
    }
    public class Graphics : IDisposable {
        SKCanvas c; SKBitmap on; SKPaint fill = new SKPaint(); bool soft; public static Graphics FromImage(Bitmap b) { return new Graphics { c = new SKCanvas(b.b), on = b.b }; } public void Dispose() { c.Dispose(); fill.Dispose(); }
        public Drawing2D.SmoothingMode SmoothingMode { set { soft = value == Drawing2D.SmoothingMode.AntiAlias; } } public Drawing2D.PixelOffsetMode PixelOffsetMode { set { } } public Drawing2D.InterpolationMode InterpolationMode { set { } }
        SKPaint Fill(Brush b) { fill.Color = b.c; fill.IsAntialias = soft; return fill; } SKPaint Line(Pen p) { p.p.IsAntialias = soft; return p.p; }
        static SKPath Path(PointF[] p, bool close) { using (var b = new SKPathBuilder()) { b.MoveTo(p[0].X, p[0].Y); for (int i = 1; i < p.Length; i++) b.LineTo(p[i].X, p[i].Y); if (close) b.Close(); return b.Detach(); } }
        public void TranslateTransform(float x, float y) { c.Translate(x, y); } public void ScaleTransform(float x, float y) { c.Scale(x, y); }
        public void FillPolygon(Brush b, PointF[] p) { using (var q = Path(p, true)) { q.FillType = SKPathFillType.EvenOdd; c.DrawPath(q, Fill(b)); } }
        public void FillEllipse(Brush b, float x, float y, float w, float h) { c.DrawOval(new SKRect(x, y, x + w, y + h), Fill(b)); }
        public void DrawLines(Pen p, PointF[] q) { using (var s = Path(q, false)) c.DrawPath(s, Line(p)); }
        public void DrawArc(Pen p, float x, float y, float w, float h, float from, float sweep) { using (var b = new SKPathBuilder()) { b.AddArc(new SKRect(x, y, x + w, y + h), from, sweep); using (var q = b.Detach()) c.DrawPath(q, Line(p)); } }
        public void DrawImage(Bitmap b, PointF[] to, RectangleF from, GraphicsUnit u, Imaging.ImageAttributes a) { Image_(b, new SKRect(to[0].X, to[0].Y, to[1].X, to[2].Y)); }
        public void DrawImage(Bitmap b, Rectangle to, int x, int y, int w, int h, GraphicsUnit u, Imaging.ImageAttributes a) { Image_(b, new SKRect(to.X, to.Y, to.X + to.Width, to.Y + to.Height)); }
        // 크게 줄일 때는 반씩 먼저 줄여서 자글거리지 않게 한다
        void Image_(Bitmap b, SKRect to) {
            var im = SKImage.FromBitmap(b.b); try {
                while (im.Width >= 2 * to.Width && im.Height >= 2 * to.Height && im.Width > 2 && im.Height > 2) { int w = (im.Width + 1) / 2, h = (im.Height + 1) / 2; using (var s = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul))) { s.Canvas.DrawImage(im, new SKRect(0, 0, im.Width, im.Height), new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear), null); var t = s.Snapshot(); im.Dispose(); im = t; } }
                using (var p = new SKPaint { IsAntialias = true }) c.DrawImage(im, new SKRect(0, 0, im.Width, im.Height), to, new SKSamplingOptions(SKCubicResampler.CatmullRom), p);
            } finally { im.Dispose(); }
        }
    }
}
namespace System.Drawing.Drawing2D { public enum LineCap { Flat = 0, Round = 2 } public enum LineJoin { Miter = 0, Round = 2 } public enum SmoothingMode { None = 3, AntiAlias = 4 } public enum PixelOffsetMode { HighQuality = 2 } public enum InterpolationMode { HighQualityBicubic = 7 } public enum WrapMode { TileFlipXY = 3 } }
namespace System.Drawing.Imaging {
    public enum PixelFormat { Format32bppRgb, Format32bppArgb, Format32bppPArgb } public enum ImageLockMode { ReadOnly = 1 } public class BitmapData { public IntPtr Scan0; public int Stride; }
    public class ImageAttributes : IDisposable { public void SetWrapMode(Drawing2D.WrapMode m) { } public void Dispose() { } }
}
#endif
