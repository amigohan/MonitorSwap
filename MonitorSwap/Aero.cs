using System.Drawing.Drawing2D;

namespace MonitorSwap;

/// <summary>
/// Frutiger Aero temasının çizimleri: arkada tropik bir deniz/gökyüzü görseli, üstünde buzlu cam paneller.
/// Fotoğraf ve camın arkasındaki bulanık hali pencere başına bir kez hazırlanır; her kontrol kendi altına düşen
/// parçayı kopyalar, böylece iç içe kontroller tek bir cam gibi görünür. Diğer temalarda hiçbir şey çizmez.
/// </summary>
static class Aero
{
    static readonly Dictionary<Size, (Bitmap Photo, Bitmap Glass)> Scenes = new();
    static readonly Lazy<Image> Photo = new(() =>
        Image.FromStream(typeof(Aero).Assembly.GetManifestResourceStream("MonitorSwap.Images.aero.jpg")));

    static readonly Color CardLayer = Color.FromArgb(20, Color.White);

    /// <summary>Kontrolün zemini: Aero'da cam (kart içindekilerde kart katmanıyla), diğer temalarda düz renk.</summary>
    public static void Background(Graphics g, Control c, Color back)
    {
        if (!Pal.Aero || !Find(c, out var scene, out var offset)) { g.Clear(back); return; }
        g.DrawImage(scene.Glass, c.ClientRectangle, new Rectangle(offset, c.ClientSize), GraphicsUnit.Pixel);
        if (back != Pal.Surface) return;
        using var layer = new SolidBrush(CardLayer);
        g.FillRectangle(layer, c.ClientRectangle);
    }

    /// <summary>Kontrolün zeminine fotoğrafı, üstüne parlak kenarlı yuvarlak bir cam panel çizer.</summary>
    public static void Panel(Graphics g, Control c, RectangleF r, float rad)
    {
        if (!Pal.Aero || !Find(c, out var scene, out var offset)) return;
        g.DrawImage(scene.Photo, c.ClientRectangle, new Rectangle(offset, c.ClientSize), GraphicsUnit.Pixel);
        using (var glass = new TextureBrush(scene.Glass))
        using (var path = Draw.Round(r, rad))
        {
            glass.TranslateTransform(-offset.X, -offset.Y);
            g.FillPath(glass, path);
        }
        Rim(g, r, rad);
    }

    /// <summary>Cam panelin içindeki kart.</summary>
    public static void Card(Graphics g, RectangleF r, float rad)
    {
        Draw.Fill(g, CardLayer, r, rad);
        Rim(g, r, rad);
    }

    /// <summary>Camın çok katmanlı kenarı: dışta koyu çizgi, içinde ışığı yakalayan parlak çizgi.</summary>
    public static void Rim(Graphics g, RectangleF r, float rad)
    {
        if (!Pal.Aero) return;
        Draw.Stroke(g, Color.FromArgb(170, 0x05, 0x0A, 0x0C), r, rad);
        var inner = RectangleF.Inflate(r, -1.5f, -1.5f);
        using var b = Gradient(inner, Color.FromArgb(170, Color.White), Color.FromArgb(50, 0xC8, 0xF0, 0xFF));
        using var pen = new Pen(b, 1f);
        using var p = Draw.Round(inner, Math.Max(1, rad - 1));
        g.DrawPath(pen, p);
    }

    /// <summary>Panelin üstündeki bombeli, deniz mavisi cam başlık şeridi.</summary>
    public static void Header(Graphics g, RectangleF panel, float height, float rad)
    {
        if (!Pal.Aero) return;
        var state = g.Save();
        using (var clip = Draw.Round(panel, rad)) g.SetClip(clip, CombineMode.Intersect);
        var r = new RectangleF(panel.X, panel.Y, panel.Width, height);
        g.SetClip(r, CombineMode.Intersect);
        using (var b = Gradient(r, Color.FromArgb(225, 0x2B, 0x73, 0xB4), Color.FromArgb(235, 0x07, 0x2C, 0x58))) g.FillRectangle(b, r);
        // Üst yarıdaki yansıma aşağı doğru kavisli biter; bombe hissini bu verir.
        var dome = new RectangleF(r.X - r.Width * 0.15f, r.Y - height * 0.62f, r.Width * 1.3f, height * 1.12f);
        using (var p = new GraphicsPath())
        {
            p.AddEllipse(dome);
            using var b = Gradient(new RectangleF(r.X, r.Y, r.Width, height * 0.5f), Color.FromArgb(120, Color.White), Color.FromArgb(24, Color.White));
            g.SetClip(new RectangleF(r.X, r.Y, r.Width, height * 0.5f), CombineMode.Intersect);
            g.FillPath(b, p);
        }
        g.Restore(state);
        using (var dark = new Pen(Color.FromArgb(200, Color.Black))) g.DrawLine(dark, r.X + 2, r.Bottom, r.Right - 2, r.Bottom);
        using (var light = new Pen(Color.FromArgb(70, Color.White))) g.DrawLine(light, r.X + 2, r.Bottom + 1, r.Right - 2, r.Bottom + 1);
        Rim(g, panel, rad);
    }

    /// <summary>Pencerenin üstünü kenardan kenara kaplayan başlık çubuğu; her kontrol kendi altına düşen parçayı çizer.</summary>
    public static void TitleBar(Graphics g, Control c, float height)
    {
        if (!Pal.Aero || !Find(c, out _, out var offset)) return;
        // Üst ve yan kenar çizgileri pencerenin dışında kalsın diye 3 piksel taşırılır.
        Header(g, new RectangleF(-offset.X - 3, -offset.Y - 3, c.FindForm().ClientSize.Width + 6, height + 3), height + 3, 0);
    }

    /// <summary>Kabartmalı jel buton: ortadan bölünen parlama, koyu dış ve parlak iç kenar; glow alttan yeşil ışık verir.</summary>
    public static void Button(Graphics g, RectangleF r, float rad, Color color, bool glow = false, bool pressed = false)
    {
        var state = g.Save();
        using (var clip = Draw.Round(r, rad)) g.SetClip(clip, CombineMode.Intersect);
        float mid = r.Height * 0.48f;
        var top = new RectangleF(r.X, r.Y, r.Width, mid);
        var bottom = new RectangleF(r.X, r.Y + mid, r.Width, r.Height - mid);
        float shift = pressed ? -0.2f : 0f;
        using (var b = Gradient(top, Pal.Lighten(color, 0.48f + shift), Pal.Lighten(color, 0.2f + shift))) g.FillRectangle(b, top);
        using (var b = Gradient(bottom, Pal.Darken(color, 0.22f), Pal.Lighten(color, 0.14f + shift / 2))) g.FillRectangle(b, bottom);
        if (glow)
        {
            var st = g.Save();
            g.TranslateTransform(r.X + r.Width / 2, r.Bottom);
            g.ScaleTransform(r.Width / 2, r.Height * 0.85f);
            Glow(g, 0, 0, 1, Color.FromArgb(230, 0x8E, 0xF0, 0x3A));
            g.Restore(st);
        }
        g.Restore(state);
        Rim(g, r, rad);
    }

    /// <summary>Anahtar gibi küçük parçaların üst yarısındaki parlama.</summary>
    public static void Gloss(Graphics g, RectangleF r, float rad)
    {
        if (!Pal.Aero || r.Width < 2 || r.Height < 2) return;
        var state = g.Save();
        using (var clip = Draw.Round(r, rad)) g.SetClip(clip, CombineMode.Intersect);
        var top = new RectangleF(r.X, r.Y, r.Width, r.Height * 0.48f);
        using (var b = Gradient(top, Color.FromArgb(150, Color.White), Color.FromArgb(35, Color.White))) g.FillRectangle(b, top);
        g.Restore(state);
    }

    // Kenarda geçişin başa sarmasıyla oluşan ince çizgiyi önlemek için dikdörtgen biraz büyütülür.
    static LinearGradientBrush Gradient(RectangleF r, Color from, Color to) =>
        new(RectangleF.Inflate(r, 1, 1), from, to, LinearGradientMode.Vertical);

    static bool Find(Control c, out (Bitmap Photo, Bitmap Glass) scene, out Point offset)
    {
        scene = default;
        offset = Point.Empty;
        var form = c.FindForm();
        if (form == null || form.ClientSize.IsEmpty) return false; // ör. tepsi menüsündeki kaydırıcı
        for (var p = c; p != form; p = p.Parent) offset.Offset(p.Location);
        scene = Scene(form.ClientSize);
        return true;
    }

    static (Bitmap Photo, Bitmap Glass) Scene(Size size)
    {
        if (Scenes.TryGetValue(size, out var s)) return s;
        if (Scenes.Count >= 8)
        {
            foreach (var (p, gl) in Scenes.Values) { p.Dispose(); gl.Dispose(); }
            Scenes.Clear();
        }
        var photo = MakePhoto(size);
        return Scenes[size] = (photo, MakeGlass(photo));
    }

    static Bitmap MakePhoto(Size size)
    {
        var bmp = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g = Prepare(bmp);
        var img = Photo.Value;
        float w = size.Width, h = size.Height, u = Math.Min(w, h);
        // Fotoğraf pencereyi tamamen doldurur; kırpma gerekiyorsa deniz görünsün diye alta yakın kısım seçilir.
        float k = Math.Min(img.Width / w, img.Height / h), sw = w * k, sh = h * k;
        g.DrawImage(img, new RectangleF(0, 0, w, h),
            new RectangleF((img.Width - sw) * 0.5f, (img.Height - sh) * 0.85f, sw, sh), GraphicsUnit.Pixel);

        // Güneş ve mercek parlaması
        float sx = w * 0.90f, sy = h * 0.10f;
        Glow(g, sx, sy, u * 0.55f, Color.FromArgb(120, 0xD8, 0xF2, 0xFF));
        Glow(g, sx, sy, u * 0.16f, Color.White);
        Glow(g, w * 0.72f, h * 0.36f, u * 0.09f, Color.FromArgb(55, 0xB8, 0xFF, 0xE0));
        Glow(g, w * 0.63f, h * 0.47f, u * 0.05f, Color.FromArgb(60, 0xC8, 0xE8, 0xFF));

        // Su damlaları
        foreach (var (x, y, r) in new[]
        {
            (0.985f, 0.22f, 0.014f), (0.965f, 0.30f, 0.009f), (0.988f, 0.37f, 0.018f), (0.975f, 0.47f, 0.010f), (0.99f, 0.56f, 0.012f),
            (0.012f, 0.62f, 0.010f), (0.35f, 0.885f, 0.011f), (0.58f, 0.985f, 0.010f), (0.27f, 0.955f, 0.012f), (0.985f, 0.90f, 0.012f),
        }) Drop(g, w * x, h * y, Math.Max(2f, u * r));
        return bmp;
    }

    /// <summary>Camın arkası: fotoğrafın hafif bulanık ve koyulaştırılmış hali (beyaz yazı bulutların üstünde de okunsun diye).</summary>
    static Bitmap MakeGlass(Bitmap photo)
    {
        int w = photo.Width, h = photo.Height;
        using var small = new Bitmap(Math.Max(1, w / 4), Math.Max(1, h / 4));
        using (var g = Prepare(small)) g.DrawImage(photo, new Rectangle(0, 0, small.Width, small.Height));
        var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Prepare(bmp))
        {
            using var edge = new System.Drawing.Imaging.ImageAttributes();
            edge.SetWrapMode(WrapMode.TileFlipXY); // kenarlar saydamlaşmasın
            // Renkleri çarparak koyult: deniz ve gökyüzü canlı kalır, beyaz bulutlar maviye döner.
            edge.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix
            {
                Matrix00 = 0.27f, Matrix11 = 0.51f, Matrix22 = 0.72f, Matrix41 = 0.02f, Matrix42 = 0.05f,
            });
            g.DrawImage(small, new Rectangle(0, 0, w, h), 0, 0, small.Width, small.Height, GraphicsUnit.Pixel, edge);
            using (var dark = new SolidBrush(Color.FromArgb(95, 0x0B, 0x16, 0x18))) g.FillRectangle(dark, 0, 0, w, h);
            if (h > w * 0.7f) // ayarlar penceresi: camda kuzey ışığı, odak dışı ışıklar ve damlalar
            {
                Aurora(g, w, h, 0.66f, Color.FromArgb(105, 0x39, 0xE0, 0x7A));
                Aurora(g, w, h, 0.84f, Color.FromArgb(85, 0x00, 0xE5, 0xD4));
                foreach (var (x, y, r, a) in new[]
                {
                    (0.93f, 0.86f, 0.050f, 34), (0.84f, 0.88f, 0.030f, 42), (0.55f, 0.90f, 0.040f, 26), (0.40f, 0.87f, 0.022f, 38),
                    (0.05f, 0.80f, 0.045f, 30), (0.16f, 0.90f, 0.030f, 38), (0.21f, 0.70f, 0.018f, 34),
                }) Bokeh(g, w * x, h * y, w * r, a);
                foreach (var (x, y, r) in new[]
                {
                    (0.977f, 0.24f, 0.007f), (0.978f, 0.31f, 0.009f), (0.977f, 0.40f, 0.006f), (0.979f, 0.58f, 0.008f),
                }) Drop(g, w * x, h * y, w * r);
            }
        }
        return bmp;
    }

    static Graphics Prepare(Bitmap bmp)
    {
        var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        return g;
    }

    static void Glow(Graphics g, float cx, float cy, float r, Color c)
    {
        using var p = new GraphicsPath();
        p.AddEllipse(cx - r, cy - r, r * 2, r * 2);
        using var b = new PathGradientBrush(p) { CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) } };
        g.FillPath(b, p);
    }

    /// <summary>Kuzey ışığı perdesi: dalgalı bir hat boyunca, yukarı ve aşağı doğru sönen dikey ışık huzmeleri.</summary>
    static void Aurora(Graphics g, float w, float h, float y, Color c)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.None;
        for (int x = 0; x < w; x += 2)
        {
            double t = x / w * Math.PI * 2;
            double ray = 0.68 + 0.2 * Math.Sin(t * 5 + y * 20) + 0.12 * Math.Sin(t * 13 + y * 7);
            var box = new RectangleF(x, h * (y - 0.24f + 0.06f * (float)Math.Sin(t * 0.9 + y * 9)), 2, h * 0.34f);
            using var b = Gradient(box, c, c);
            b.InterpolationColors = new ColorBlend
            {
                Colors = new[] { Color.FromArgb(0, c), Color.FromArgb((int)(c.A * ray), c), Color.FromArgb(0, c) },
                Positions = new[] { 0f, 0.65f, 1f },
            };
            g.FillRectangle(b, box);
        }
        g.Restore(state);
    }

    static void Bokeh(Graphics g, float cx, float cy, float r, int alpha)
    {
        var box = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        using var b = new SolidBrush(Color.FromArgb(alpha, 0xD8, 0xFF, 0xE8));
        using var rim = new Pen(Color.FromArgb(alpha + 25, Color.White), 1.2f);
        g.FillEllipse(b, box);
        g.DrawEllipse(rim, box);
    }

    static void Drop(Graphics g, float cx, float cy, float r)
    {
        var box = new RectangleF(cx - r, cy - r * 1.1f, r * 2, r * 2.2f);
        using (var b = Gradient(box, Color.FromArgb(120, 0x0A, 0x3C, 0x78), Color.FromArgb(150, 0xD8, 0xF6, 0xFF))) g.FillEllipse(b, box);
        using (var rim = new Pen(Color.FromArgb(170, Color.White), Math.Max(0.8f, r * 0.1f))) g.DrawEllipse(rim, box);
        using var shine = new SolidBrush(Color.FromArgb(235, Color.White));
        g.FillEllipse(shine, cx - r * 0.55f, cy - r * 0.7f, r * 0.55f, r * 0.45f);
    }
}
