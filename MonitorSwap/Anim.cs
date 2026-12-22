using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MonitorSwap;

/// <summary>Kısa arayüz animasyonları. Windows'ta "Animasyon efektleri" kapalıysa her şey anında olur.</summary>
static class Anim
{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int param, out bool value, int winIni);

    public static bool Enabled => !SystemParametersInfo(0x1042, 0, out bool on, 0) || on; // SPI_GETCLIENTAREAANIMATION

    /// <summary>step'i 0'dan 1'e yavaşlayarak çağırır. Dönen zamanlayıcı Dispose edilirse animasyon yarıda kalır.</summary>
    public static IDisposable Run(Control owner, int ms, Action<float> step, Action done = null)
    {
        if (!Enabled) { step(1); done?.Invoke(); return null; }
        var timer = new System.Windows.Forms.Timer { Interval = 10 };
        long start = Environment.TickCount64;
        timer.Tick += (_, _) =>
        {
            if (owner.IsDisposed) { timer.Dispose(); return; }
            float t = Math.Min(1, (Environment.TickCount64 - start) / (float)ms);
            if (t >= 1) timer.Dispose();
            step(1 - (1 - t) * (1 - t) * (1 - t));
            if (t >= 1) done?.Invoke();
        };
        timer.Start();
        return timer;
    }

    /// <summary>Görüntüyü verilen saydamlıkla çizer.</summary>
    public static void DrawFaded(Graphics g, Bitmap image, float alpha)
    {
        using var ia = new ImageAttributes();
        ia.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
        g.DrawImage(image, new Rectangle(Point.Empty, image.Size), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, ia);
    }
}

/// <summary>Sayfa değişirken üstte durur: eski sayfanın görüntüsünden yenisininkine geçer, bitince kendini kaldırır.</summary>
sealed class PageFade : Control
{
    readonly Bitmap from;
    Bitmap to;
    float t;

    public PageFade(Control page)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        Bounds = page.Bounds;
        from = Snap(page);
    }

    static Bitmap Snap(Control page)
    {
        var bmp = new Bitmap(page.Width, page.Height, PixelFormat.Format32bppPArgb);
        page.DrawToBitmap(bmp, new Rectangle(Point.Empty, page.Size));
        return bmp;
    }

    public void Start(Control page)
    {
        to = Snap(page);
        Anim.Run(this, 180, v => { t = v; Invalidate(); }, Dispose);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.DrawImageUnscaled(from, 0, 0);
        if (to != null) Anim.DrawFaded(e.Graphics, to, t);
        base.OnPaint(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { from.Dispose(); to?.Dispose(); }
        base.Dispose(disposing);
    }
}
