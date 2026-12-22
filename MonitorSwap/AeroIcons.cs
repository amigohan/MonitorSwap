using System.Drawing.Drawing2D;

namespace MonitorSwap;

/// <summary>
/// Frutiger Aero temasının renkli, hacimli ikonları (Windows Vista tarzı: ışık sol üstten, gölge sağ altta).
/// 32×32 birimlik tuvalde tanımlıdır. Karşılığı olmayan işaretler normal ikon fontuyla çizilir.
/// </summary>
static class AeroIcons
{
    public static bool TryDraw(Graphics g, string glyph, RectangleF area)
    {
        Action<Graphics> draw =
            glyph == Glyph.Monitor ? Monitor :
            glyph == Glyph.Volume ? Speaker :
            glyph == Glyph.Windows ? Windows :
            glyph == Glyph.Keyboard ? Keyboard :
            glyph == Glyph.Settings ? Gear :
            glyph == Glyph.Folder ? Folder :
            glyph == Glyph.Play ? Play :
            glyph == Glyph.Info ? Info :
            glyph == Glyph.Warning ? Warning : null;
        if (draw == null) return false;
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TranslateTransform(area.X, area.Y);
        g.ScaleTransform(area.Width / 32f, area.Height / 32f);
        draw(g);
        g.Restore(state);
        return true;
    }

    static PointF P(float x, float y) => new(x, y);
    static Color White(int alpha) => Color.FromArgb(alpha, Color.White);

    static GraphicsPath Poly(params PointF[] pts)
    {
        var p = new GraphicsPath();
        p.AddPolygon(pts);
        return p;
    }

    static GraphicsPath Oval(float x, float y, float w, float h)
    {
        var p = new GraphicsPath();
        p.AddEllipse(x, y, w, h);
        return p;
    }

    /// <summary>Şekli gölgesi, renk geçişi ve ince koyu kenarıyla çizer.</summary>
    static void Solid(Graphics g, GraphicsPath p, int light, int dark, int edge, bool shadow = true)
    {
        using (p)
        {
            if (shadow)
            {
                using var s = new SolidBrush(Color.FromArgb(80, Color.Black));
                var st = g.Save();
                g.TranslateTransform(0.9f, 1.1f);
                g.FillPath(s, p);
                g.Restore(st);
            }
            using var b = new LinearGradientBrush(RectangleF.Inflate(p.GetBounds(), 1, 1), Pal.C(light), Pal.C(dark), 60f);
            using var e = new Pen(Pal.C(edge), 0.9f) { LineJoin = LineJoin.Round };
            g.FillPath(b, p);
            g.DrawPath(e, p);
        }
    }

    static void Shine(Graphics g, GraphicsPath p, int alpha = 130)
    {
        using (p)
        using (var b = new LinearGradientBrush(RectangleF.Inflate(p.GetBounds(), 1, 1), White(alpha), White(20), 90f)) g.FillPath(b, p);
    }

    static void Monitor(Graphics g)
    {
        Solid(g, Oval(8, 25.5f, 16, 4), 0xF4F7F8, 0x8D989E, 0x59646A);
        Solid(g, Poly(P(13.5f, 22), P(18.5f, 22), P(19.5f, 27), P(12.5f, 27)), 0xDDE3E6, 0x7E898F, 0x59646A, false);
        Solid(g, Draw.Round(new RectangleF(2, 3, 28, 20), 2.5f), 0xFFFFFF, 0x9AA6AC, 0x4C575D);
        Solid(g, Draw.Round(new RectangleF(4.5f, 5.5f, 23, 15), 1), 0x6AD4FF, 0x0058B8, 0x083B70, false);
        using (var hill = Poly(P(5, 20), P(5, 17), P(12, 14.5f), P(20, 16.5f), P(27, 15), P(27, 20)))
        using (var b = new LinearGradientBrush(new RectangleF(4, 13, 24, 8), Pal.C(0xA8EA4A), Pal.C(0x2F9A2A), 90f)) g.FillPath(b, hill);
        Shine(g, Poly(P(5, 6), P(27, 6), P(27, 8.5f), P(5, 15)));
    }

    static void Speaker(Graphics g)
    {
        Solid(g, Poly(P(3, 12), P(9, 12), P(17, 4), P(17, 28), P(9, 20), P(3, 20)), 0xFFFFFF, 0x7F8B93, 0x465158);
        Solid(g, Draw.Round(new RectangleF(3, 11.5f, 6, 9), 1), 0xE3E9EC, 0x6E7A82, 0x465158, false);
        Shine(g, Poly(P(10, 12), P(16, 6), P(16, 14), P(10, 15)), 200);
        for (int i = 0; i < 3; i++)
        {
            float r = 4 + i * 4;
            var box = new RectangleF(16 - r + 1, 16 - r, r * 2, r * 2);
            using var dark = new Pen(Pal.C(0x1E7A16), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var light = new Pen(Pal.C(0x9BEB3F), 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(dark, box, -42, 84);
            g.DrawArc(light, box, -42, 84);
        }
    }

    static void Windows(Graphics g)
    {
        void Window(float x, float y, int top, int bottom)
        {
            Solid(g, Draw.Round(new RectangleF(x, y, 20, 16), 2), top, bottom, 0x0B3F70);
            Solid(g, Draw.Round(new RectangleF(x + 1.8f, y + 4.6f, 16.4f, 9.6f), 0.5f), 0xFFFFFF, 0xCFE3EE, 0x4D7C9C, false);
            Shine(g, Draw.Round(new RectangleF(x + 1, y + 0.8f, 18, 2), 1), 210);
            using var close = new SolidBrush(Pal.C(0xE0452F));
            g.FillRectangle(close, x + 14.6f, y + 1.2f, 3.6f, 2.2f);
        }
        Window(2, 3, 0xA9E3A0, 0x2E8F2A);
        Window(9, 11, 0x9BE0FF, 0x0A6FC2);
    }

    static void Keyboard(Graphics g)
    {
        Solid(g, Poly(P(6, 8), P(26, 8), P(31, 24), P(1, 24)), 0xFFFFFF, 0x98A4AB, 0x465158);
        Solid(g, Poly(P(1, 24), P(31, 24), P(30.5f, 26.5f), P(1.5f, 26.5f)), 0xA5B0B6, 0x5E6A71, 0x465158, false);
        using var key = new SolidBrush(Pal.C(0x3A464D));
        using var top = new SolidBrush(White(110));
        for (int row = 0; row < 4; row++)
        {
            float y = 9.8f + row * 3.4f, inset = 6.2f - row * 1.05f, w = 32 - inset * 2;
            int n = row == 3 ? 3 : 8;
            for (int i = 0; i < n; i++)
            {
                // Son sırada ortada boşluk tuşu.
                float a = row == 3 ? new[] { 0f, 0.2f, 0.82f }[i] : i / 8f, b = row == 3 ? new[] { 0.17f, 0.79f, 1f }[i] : (i + 0.8f) / 8f;
                var r = new RectangleF(inset + w * a, y, w * (b - a), 2.5f);
                g.FillRectangle(key, r);
                g.FillRectangle(top, r.X, r.Y, r.Width, 0.9f);
            }
        }
    }

    static void Gear(Graphics g)
    {
        var p = new GraphicsPath { FillMode = FillMode.Alternate };
        var pts = new List<PointF>();
        for (int i = 0; i < 8; i++)
            foreach (var (deg, rad) in new[] { (-14f, 10.4f), (-9f, 14.2f), (9f, 14.2f), (14f, 10.4f) })
            {
                double a = (i * 45 + deg) * Math.PI / 180;
                pts.Add(P(16 + rad * (float)Math.Cos(a), 16 + rad * (float)Math.Sin(a)));
            }
        p.AddPolygon(pts.ToArray());
        p.AddEllipse(11.5f, 11.5f, 9, 9);
        Solid(g, p, 0xF4FAFD, 0x5F7F95, 0x2C4557);
        using var ring = new Pen(White(150), 1.2f);
        g.DrawArc(ring, 7.5f, 7.5f, 17, 17, 170, 120);
        using var blue = new Pen(Pal.C(0x2FA8EE), 1.8f);
        g.DrawEllipse(blue, 10.4f, 10.4f, 11.2f, 11.2f);
    }

    static void Folder(Graphics g)
    {
        Solid(g, Poly(P(3, 7), P(12, 7), P(14.5f, 10), P(28, 10), P(28, 26), P(3, 26)), 0xF7D774, 0xC98F1E, 0x8A5E0E);
        Solid(g, Poly(P(5, 5.5f), P(26, 8.5f), P(26, 20), P(5, 20)), 0xFFFFFF, 0xD5E3EA, 0x8FA2AC, false);
        Solid(g, Poly(P(1.5f, 13), P(30.5f, 13), P(28, 27.5f), P(4, 27.5f)), 0xFFF0A8, 0xE9B034, 0x8A5E0E, false);
        Shine(g, Poly(P(3, 14), P(29, 14), P(28, 18), P(4, 19)), 170);
    }

    static void Play(Graphics g)
    {
        Solid(g, Poly(P(7, 4), P(28, 16), P(7, 28)), 0xC8F77A, 0x2B9A1C, 0x135A0D);
        Shine(g, Poly(P(9, 7.5f), P(23, 15.5f), P(9, 15.5f)), 190);
    }

    static void Info(Graphics g)
    {
        Solid(g, Oval(2.5f, 2.5f, 27, 27), 0x7FD6FF, 0x0058B8, 0x07386C);
        using (var w = new SolidBrush(Color.White))
        {
            g.FillEllipse(w, 13.8f, 7.2f, 4.4f, 4.4f);
            g.FillRectangle(w, 14.2f, 13.4f, 3.6f, 11);
        }
        Shine(g, Oval(6, 3.4f, 20, 12), 170);
    }

    static void Warning(Graphics g)
    {
        Solid(g, Poly(P(16, 3), P(30.5f, 28), P(1.5f, 28)), 0xFFF38A, 0xF0A400, 0x8A5A00);
        using (var k = new SolidBrush(Pal.C(0x2A1E00)))
        {
            g.FillPolygon(k, new[] { P(14, 11), P(18, 11), P(17.2f, 20.5f), P(14.8f, 20.5f) });
            g.FillEllipse(k, 14.1f, 22, 3.8f, 3.8f);
        }
        Shine(g, Poly(P(16, 5), P(21, 14), P(11, 14)), 120);
    }
}
