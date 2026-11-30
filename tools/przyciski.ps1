param([string]$Folder)
# Przyciski „donate” do opisu na Steam Workshop (600×150 PNG), w stylu miniaturki moda.
Add-Type -AssemblyName System.Drawing
$kod = @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;

public static class Przyciski
{
    static Color C(string h) { return ColorTranslator.FromHtml(h); }

    static GraphicsPath Pigulka(RectangleF r)
    {
        var g = new GraphicsPath();
        float p = r.Height;
        g.AddArc(r.X, r.Y, p, p, 90, 180);
        g.AddArc(r.Right - p, r.Y, p, p, 270, 180);
        g.CloseFigure();
        return g;
    }

    static void Serce(Graphics g, float cx, float cy, float s, Brush b)
    {
        using (var p = new GraphicsPath())
        {
            p.AddBezier(cx, cy + s * .9f, cx - s * 1.3f, cy, cx - s * .9f, cy - s * 1.1f, cx, cy - s * .35f);
            p.AddBezier(cx, cy - s * .35f, cx + s * .9f, cy - s * 1.1f, cx + s * 1.3f, cy, cx, cy + s * .9f);
            p.CloseFigure();
            g.FillPath(b, p);
        }
    }

    public static void Rysuj(string plik, string gora, string dol, string kolor1, string kolor2)
    {
        int W = 600, H = 150;
        using (var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            var r = new RectangleF(10, 10, W - 24, H - 28);
            using (var cien = Pigulka(new RectangleF(r.X + 4, r.Y + 8, r.Width, r.Height)))
            using (var cb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(cb, cien);
            using (var p = Pigulka(r))
            {
                using (var b = new LinearGradientBrush(r, C(kolor1), C(kolor2), 90f)) g.FillPath(b, p);
                // połysk
                var gora2 = new RectangleF(r.X + 20, r.Y + 6, r.Width - 40, r.Height * .42f);
                using (var gp = Pigulka(gora2))
                using (var gb = new LinearGradientBrush(gora2, Color.FromArgb(90, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillPath(gb, gp);
                using (var pen = new Pen(Color.White, 5f)) g.DrawPath(pen, p);
            }
            // kółko z sercem
            float cx = r.X + r.Height / 2 + 8, cy = r.Y + r.Height / 2;
            using (var kb = new SolidBrush(Color.White)) g.FillEllipse(kb, cx - 40, cy - 40, 80, 80);
            using (var sb = new SolidBrush(C("#ff3d6e"))) Serce(g, cx, cy + 2, 26, sb);
            // napisy
            float tx = cx + 58;
            using (var f1 = new Font("Segoe UI Black", 34f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var f2 = new Font("Segoe UI", 21f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var cien = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
            using (var jasny = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
            {
                g.DrawString(gora, f1, cien, tx + 2, r.Y + 14);
                g.DrawString(gora, f1, Brushes.White, tx, r.Y + 12);
                g.DrawString(dol, f2, jasny, tx + 2, r.Y + 62);
            }
            bmp.Save(plik, ImageFormat.Png);
        }
    }
}
'@
Add-Type -TypeDefinition $kod -ReferencedAssemblies System.Drawing
New-Item -ItemType Directory -Force $Folder | Out-Null
[Przyciski]::Rysuj((Join-Path $Folder 'przycisk_paypal.png'), 'SUPPORT ME', 'Donate with PayPal  ' + [char]0x2022 + '  Wesprzyj', '#2a6bff', '#1238b8')
[Przyciski]::Rysuj((Join-Path $Folder 'przycisk_tipply.png'), 'WESPRZYJ MNIE', 'Tipply  ' + [char]0x2022 + '  BLIK, przelew', '#ff7a2f', '#e8202a')
Get-ChildItem $Folder -Filter 'przycisk_*.png' | Select-Object Name, Length
