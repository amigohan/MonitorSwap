using System.Drawing.Drawing2D;

namespace MonitorSwap;

/// <summary>
/// Frutiger Aero temasının çizimleri: gökyüzü, tepeler ve baloncuklardan oluşan manzara, cam yüzeyler, parlak butonlar.
/// Manzara pencere başına bir kez çizilir; her kontrol kendi altına düşen parçasını kopyalar.
/// </summary>
static class Aero
{
    const int GlassAlpha = 185;
    static readonly Dictionary<Size, Bitmap> Scenes = new();

    /// <summary>Kontrolün zeminini boyar: Aero'da manzara (kart ve kenar çubuğunda üstüne cam), diğer temalarda düz renk.</summary>
    public static void Background(Graphics g, Control c, Color back)
    {
        var form = c.FindForm();
        if (!Pal.Aero || form == null || form.ClientSize.IsEmpty) { g.Clear(back); return; }
        var offset = Point.Empty;
        for (var p = c; p != form; p = p.Parent) offset.Offset(p.Location);
        var area = c.ClientRectangle;
        g.DrawImage(Scene(form.ClientSize), area, new Rectangle(offset, area.Size), GraphicsUnit.Pixel);
        if (back == Pal.Bg) return;
        using var glass = new SolidBrush(Glass(back));
        g.FillRectangle(glass, area);
    }

    /// <summary>Manzaranın üstüne sürülecek yarı saydam yüzey rengi (diğer temalarda rengin kendisi).</summary>
    public static Color Glass(Color c) => Pal.Aero ? Color.FromArgb(GlassAlpha, c) : c;

    /// <summary>Butonların üst yarısındaki cam parlaması ve alttaki hafif ışık.</summary>
    public static void Gloss(Graphics g, RectangleF r, float rad)
    {
        if (!Pal.Aero || r.Width < 2 || r.Height < 2) return;
        var state = g.Save();
        using (var clip = Draw.Round(r, rad)) g.SetClip(clip, CombineMode.Intersect);
        var top = new RectangleF(r.X, r.Y, r.Width, r.Height * 0.48f);
        using (var b = Gradient(top, Color.FromArgb(125, Color.White), Color.FromArgb(35, Color.White))) g.FillRectangle(b, top);
        var bottom = new RectangleF(r.X, r.Y + r.Height * 0.62f, r.Width, r.Height * 0.38f);
        using (var b = Gradient(bottom, Color.FromArgb(0, Color.White), Color.FromArgb(70, 0xB0, 0xF4, 0xFF))) g.FillRectangle(b, bottom);
        g.Restore(state);
    }

    // Kenarda geçişin başa sarmasıyla oluşan ince çizgiyi önlemek için dikdörtgen biraz büyütülür.
    static LinearGradientBrush Gradient(RectangleF r, Color from, Color to) =>
        new(RectangleF.Inflate(r, 1, 1), from, to, LinearGradientMode.Vertical);

    static Bitmap Scene(Size size)
    {
        if (Scenes.TryGetValue(size, out var bmp)) return bmp;
        if (Scenes.Count >= 8)
        {
            foreach (var old in Scenes.Values) old.Dispose();
            Scenes.Clear();
        }
        bmp = new Bitmap(size.Width, size.Height);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float w = size.Width, h = size.Height, u = Math.Min(w, h);

        // Gökyüzü
        using (var sky = new LinearGradientBrush(new RectangleF(-1, -1, w + 2, h + 2), Color.White, Color.White, LinearGradientMode.Vertical)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = new[] { Pal.C(0x6CC6F3), Pal.C(0xA9E1FA), Pal.C(0xE4F8FF), Pal.C(0xDDF7EC) },
                Positions = new[] { 0f, 0.35f, 0.75f, 1f },
            },
        }) g.FillRectangle(sky, 0, 0, w, h);

        // Güneş ışığı
        Glow(g, w * 0.88f, h * 0.02f, u * 0.75f, Color.FromArgb(190, 255, 255, 240));

        // Işık kuşakları
        Ribbon(g, w, h, 0.30f, 0.05f, 0.42f, 0.10f, Color.FromArgb(75, Color.White));
        Ribbon(g, w, h, 0.52f, 0.72f, 0.30f, 0.07f, Color.FromArgb(70, Color.White));
        Ribbon(g, w, h, 0.62f, 0.40f, 0.66f, 0.05f, Color.FromArgb(60, 0x7F, 0xE8, 0xD0));

        // Tepeler
        Hill(g, w, h, 0.90f, 0.80f, 0.93f, Pal.C(0xB4E86F), Pal.C(0x6FC43C));
        Hill(g, w, h, 0.97f, 0.93f, 0.84f, Pal.C(0xA2E04E), Pal.C(0x4FAE2C));

        // Baloncuklar
        foreach (var (x, y, r) in new[]
        {
            (0.93f, 0.17f, 0.060f), (0.80f, 0.09f, 0.030f), (0.985f, 0.33f, 0.028f), (0.62f, 0.06f, 0.018f),
            (0.05f, 0.70f, 0.050f), (0.17f, 0.80f, 0.026f), (0.10f, 0.58f, 0.016f), (0.34f, 0.92f, 0.034f), (0.97f, 0.78f, 0.036f),
        }) Bubble(g, w * x, h * y, u * r);

        return Scenes[size] = bmp;
    }

    static void Glow(Graphics g, float cx, float cy, float r, Color c)
    {
        using var p = new GraphicsPath();
        p.AddEllipse(cx - r, cy - r, r * 2, r * 2);
        using var b = new PathGradientBrush(p) { CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) } };
        g.FillPath(b, p);
    }

    static void Ribbon(Graphics g, float w, float h, float y0, float yMid, float y1, float thick, Color c)
    {
        using var p = new GraphicsPath();
        p.AddBezier(0, h * y0, w * 0.35f, h * yMid, w * 0.65f, h * (yMid + 0.15f), w, h * y1);
        p.AddBezier(w, h * (y1 + thick), w * 0.65f, h * (yMid + 0.15f + thick * 0.4f), w * 0.35f, h * (yMid + thick * 1.6f), 0, h * (y0 + thick * 0.3f));
        p.CloseFigure();
        using var b = new SolidBrush(c);
        g.FillPath(b, p);
    }

    static void Hill(Graphics g, float w, float h, float left, float mid, float right, Color top, Color bottom)
    {
        using var p = new GraphicsPath();
        p.AddBezier(-1, h * left, w * 0.3f, h * mid, w * 0.7f, h * mid, w + 1, h * right);
        p.AddLine(w + 1, h + 1, -1, h + 1);
        p.CloseFigure();
        using var b = Gradient(p.GetBounds(), top, bottom);
        g.FillPath(b, p);
        using var edge = new Pen(Color.FromArgb(150, Color.White), Math.Max(1f, h / 400f));
        g.DrawBezier(edge, -1, h * left, w * 0.3f, h * mid, w * 0.7f, h * mid, w + 1, h * right);
    }

    static void Bubble(Graphics g, float cx, float cy, float r)
    {
        var box = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        using (var p = new GraphicsPath())
        {
            p.AddEllipse(box);
            using var b = new PathGradientBrush(p)
            {
                CenterColor = Color.FromArgb(15, Color.White),
                SurroundColors = new[] { Color.FromArgb(150, 0xDF, 0xF8, 0xFF) },
                FocusScales = new PointF(0.55f, 0.55f),
            };
            g.FillPath(b, p);
        }
        using (var rim = new Pen(Color.FromArgb(170, Color.White), Math.Max(1f, r * 0.05f))) g.DrawEllipse(rim, box);
        using var shine = new SolidBrush(Color.FromArgb(190, Color.White));
        g.FillEllipse(shine, cx - r * 0.55f, cy - r * 0.72f, r * 0.7f, r * 0.4f);
    }
}
