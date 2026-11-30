param([string]$Wyjscie, [switch]$Beta)
# Miniaturka moda na Steam Workshop (kwadrat 1024x1024): promienie, rozerwana zapora LIMIT, wiezowce, tytul 3D, konfetti.
Add-Type -AssemblyName System.Drawing
$kod = @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;

public static class Miniatura5
{
    static Color C(string h) { return ColorTranslator.FromHtml(h); }
    static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    static GraphicsPath Zaokraglony(RectangleF r, float p)
    {
        var g = new GraphicsPath();
        g.AddArc(r.X, r.Y, p, p, 180, 90);
        g.AddArc(r.Right - p, r.Y, p, p, 270, 90);
        g.AddArc(r.Right - p, r.Bottom - p, p, p, 0, 90);
        g.AddArc(r.X, r.Bottom - p, p, p, 90, 90);
        g.CloseFigure();
        return g;
    }

    static void Poswiata(Graphics g, float cx, float cy, float rx, float ry, Color c)
    {
        using (var p = new GraphicsPath())
        {
            p.AddEllipse(cx - rx, cy - ry, 2 * rx, 2 * ry);
            using (var pb = new PathGradientBrush(p))
            {
                pb.CenterColor = c;
                pb.SurroundColors = new[] { Color.FromArgb(0, c) };
                g.FillPath(pb, p);
            }
        }
    }

    static void Tekst3D(Graphics g, string t, FontFamily ff, float rozmiar, RectangleF r, Brush wyp, Color glebia)
    {
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
        for (int k = 16; k >= 1; k--)
            using (var p = new GraphicsPath())
            {
                p.AddString(t, ff, 0, rozmiar, new RectangleF(r.X + k * .6f, r.Y + k, r.Width, r.Height), sf);
                using (var pen = new Pen(glebia, 16f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
                using (var b = new SolidBrush(glebia)) g.FillPath(b, p);
            }
        using (var p = new GraphicsPath())
        {
            p.AddString(t, ff, 0, rozmiar, r, sf);
            using (var pen = new Pen(C("#14204a"), 22f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
            using (var pen = new Pen(Color.White, 10f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
            g.FillPath(wyp, p);
        }
    }

    public static bool Beta;
    public static void Rysuj(string plik)
    {
        // Obraz 16:9 (1820×1024). Cała treść siedzi w środkowym kwadracie 1024×1024 (lista Workshopu pokazuje kwadrat),
        // boki to tylko przedłużone tło. Rysujemy we współrzędnych kwadratu przesuniętych o Bok.
        const int S = 1024, W = 1820;
        const float Bok = (W - S) / 2f;
        using (var bmp = new Bitmap(W, S, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(Bok, 0);
            var los = new Random(5);
            float cx = 512, cy = 600;

            using (var tlo = new SolidBrush(C("#ff9d00"))) g.FillRectangle(tlo, -Bok, 0, W, S);
            int n = 28;
            for (int i = 0; i < n; i += 2)
            {
                float a0 = 360f / n * i, a1 = 360f / n * (i + 1);
                using (var p = new GraphicsPath())
                {
                    p.AddPie(cx - 1500, cy - 1500, 3000, 3000, a0, a1 - a0);
                    using (var b = new SolidBrush(C("#ffc21a"))) g.FillPath(b, p);
                }
            }
            Poswiata(g, cx, cy, 560, 560, Color.FromArgb(235, 255, 250, 200));
            using (var p = new GraphicsPath())
            {
                p.AddRectangle(new Rectangle(-800, -300, S + 1600, S + 600));
                p.AddEllipse(-700, -220, S + 1400, S + 500);
                using (var vb = new SolidBrush(Color.FromArgb(70, 200, 40, 0))) g.FillPath(vb, p);
            }

            Konfetti(g, los, 55, S);
            // konfetti na bokach (osobny los, żeby miasto zostało takie samo)
            var losBoki = new Random(77);
            Color[] kk = { C("#ff3d6e"), C("#2a6bff"), C("#13c6b3"), C("#8f5bff"), Color.White, C("#22b8ff") };
            for (int q = 0; q < 70; q++)
            {
                float x = losBoki.Next(2) == 0 ? -Bok + losBoki.Next((int)Bok - 20) : S + 20 + losBoki.Next((int)Bok - 20);
                float y = losBoki.Next(S);
                var st0 = g.Save();
                g.TranslateTransform(x, y); g.RotateTransform(losBoki.Next(360));
                using (var b = new SolidBrush(kk[losBoki.Next(kk.Length)])) g.FillRectangle(b, -7, -3.5f, 14, 7);
                g.Restore(st0);
            }

            Miasto.Rysuj(g, los);
            float yZapory = 575;

            Zapora(g, -40 - Bok - 60, yZapory, 430 + Bok + 60, 6f, true);
            Zapora(g, 634, yZapory, 430 + Bok + 60, -6f, false);
            for (int k = 0; k < 16; k++)
            {
                float sx = 512 + (float)(los.NextDouble() - .5) * 300, sy = yZapory - 30 + (float)(los.NextDouble() - .5) * 90;
                if (Math.Abs(sx - 512) < 70) sx += sx < 512 ? -70 : 70;
                float r = 7 + los.Next(10);
                var st = g.Save();
                g.TranslateTransform(sx, sy); g.RotateTransform(los.Next(360));
                using (var b = new SolidBrush(k % 2 == 0 ? C("#e8202a") : Color.White))
                using (var pen = new Pen(C("#14204a"), 2.5f))
                {
                    var tri = new[] { new PointF(-r, -r * .6f), new PointF(r, -r * .2f), new PointF(-r * .2f, r) };
                    g.FillPolygon(b, tri); g.DrawPolygon(pen, tri);
                }
                g.Restore(st);
            }
            using (var pen = new Pen(Color.FromArgb(230, 255, 255, 255), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, 466, 508, 466, 478);
                g.DrawLine(pen, 512, 492, 512, 482);
                g.DrawLine(pen, 558, 508, 558, 478);
            }

            var stT = g.Save();
            g.TranslateTransform(512, 200); g.RotateTransform(-4); g.TranslateTransform(-512, -200);
            using (var ff = new FontFamily("Segoe UI Black"))
            {
                using (var bialy = new LinearGradientBrush(new RectangleF(0, 50, S, 130), Color.White, C("#e6f2ff"), 90f))
                    Tekst3D(g, "LIMIT", ff, 132f, new RectangleF(0, 22, S, 170), bialy, C("#c43c00"));
                using (var zl = new LinearGradientBrush(new RectangleF(0, 180, S, 130), C("#ff3d6e"), C("#c5115a"), 90f))
                    Tekst3D(g, "CHANGER", ff, 132f, new RectangleF(0, 152, S, 170), zl, C("#7a0a35"));
            }
            g.Restore(stT);

            var pill = new RectangleF(512 - 300, 338, 600, 82);
            using (var cienP = Zaokraglony(new RectangleF(pill.X + 5, pill.Y + 9, pill.Width, pill.Height), 82))
            using (var cb = new SolidBrush(Color.FromArgb(110, 120, 30, 0))) g.FillPath(cb, cienP);
            using (var pp = Zaokraglony(pill, 82))
            {
                using (var pb = new LinearGradientBrush(pill, C("#2a6bff"), C("#1238b8"), 90f)) g.FillPath(pb, pp);
                using (var pen = new Pen(Color.White, 6f)) g.DrawPath(pen, pp);
            }
            using (var fX = new Font("Segoe UI Black", 46f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var yb = new SolidBrush(C("#ffe14d")))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("ALL LIMITS RAISED", fX, yb, new RectangleF(pill.X, pill.Y + 2, pill.Width, pill.Height), sf);
            }
            using (var ff2 = new FontFamily("Segoe UI Black"))
            using (var p = new GraphicsPath())
            {
                var sf2 = new StringFormat { Alignment = StringAlignment.Center };
                p.AddString("BUILDINGS • ROADS • VEHICLES • PROPS • TREES • CITIZENS", ff2, 0, 24f, new RectangleF(0, 434, S, 34), sf2);
                using (var pen = new Pen(C("#14204a"), 6f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
                g.FillPath(Brushes.White, p);
            }

            if (Beta) {
            Gwiazda(g, 905, 112, 96, 74, 18, C("#e8202a"));
            var stB = g.Save();
            g.TranslateTransform(905, 112); g.RotateTransform(14);
            using (var fB = new Font("Segoe UI Black", 38f, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("BETA", fB, Brushes.White, new RectangleF(-90, -30, 180, 60), sf);
            }
            g.Restore(stB);
            }

            // Plakietka zgodności z TM:PE (lewy górny róg, symetrycznie do BETA): sygnalizator + napis.
            {
                float px = 118, py = 116, pr = 92;
                var stT2 = g.Save();
                g.TranslateTransform(px, py); g.RotateTransform(-12);
                using (var cb = new SolidBrush(Color.FromArgb(110, 120, 20, 0))) g.FillEllipse(cb, -pr + 5, -pr + 8, 2 * pr, 2 * pr);
                var kolo = new RectangleF(-pr, -pr, 2 * pr, 2 * pr);
                using (var kb = new LinearGradientBrush(kolo, C("#2ee06a"), C("#12a046"), 90f)) g.FillEllipse(kb, kolo);
                using (var pen = new Pen(Color.White, 6f)) g.DrawEllipse(pen, kolo);
                // sygnalizator
                var sw = new RectangleF(-15, -74, 30, 66);
                using (var sp = Zaokraglony(sw, 14)) { using (var sb = new SolidBrush(C("#14204a"))) g.FillPath(sb, sp); using (var pen = new Pen(Color.White, 2.5f)) g.DrawPath(pen, sp); }
                using (var r = new SolidBrush(C("#ff3b3b"))) g.FillEllipse(r, -8, -69, 16, 16);
                using (var y = new SolidBrush(C("#ffd23f"))) g.FillEllipse(y, -8, -49, 16, 16);
                using (var gr = new SolidBrush(C("#4dff7a"))) g.FillEllipse(gr, -8, -29, 16, 16);
                var sfc = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using (var f1 = new Font("Segoe UI Black", 34f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var f2 = new Font("Segoe UI Black", 15f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var ciem = new SolidBrush(C("#0b3d1f")))
                {
                    g.DrawString("TM:PE", f1, Brushes.White, new RectangleF(-pr, -4, 2 * pr, 40), sfc);
                    g.DrawString("COMPATIBLE", f2, ciem, new RectangleF(-pr, 36, 2 * pr, 22), sfc);
                }
                g.Restore(stT2);
            }


            bmp.Save(plik, ImageFormat.Png);
        }
    }

    static void Zapora(Graphics g, float x, float y, float dl, float kat, bool lewa)
    {
        var st = g.Save();
        float px = lewa ? x + dl : x, py = y;
        g.TranslateTransform(px, py); g.RotateTransform(kat); g.TranslateTransform(-px, -py);
        var r = new RectangleF(x, y - 26, dl, 52);
        using (var cien = new SolidBrush(Color.FromArgb(90, 100, 20, 0))) g.FillRectangle(cien, r.X + 4, r.Y + 8, r.Width, r.Height);
        using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, r);
        var clip = g.Clip;
        g.SetClip(r, CombineMode.Intersect);
        using (var red = new SolidBrush(C("#e8202a")))
            for (float s = x - 60; s < x + dl + 60; s += 56)
                g.FillPolygon(red, new[] { new PointF(s, r.Bottom), new PointF(s + 28, r.Bottom), new PointF(s + 28 + 52, r.Top), new PointF(s + 52, r.Top) });
        g.Clip = clip;
        using (var pen = new Pen(C("#14204a"), 5f)) g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
        using (var f = new Font("Segoe UI Black", 30f, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            var tr = new RectangleF(lewa ? x + dl - 190 : x + 40, r.Y + 6, 150, 40);
            using (var tp = Zaokraglony(tr, 16)) using (var tb = new SolidBrush(C("#14204a"))) g.FillPath(tb, tp);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using (var yb = new SolidBrush(C("#ffe14d"))) g.DrawString("LIMIT", f, yb, new RectangleF(tr.X, tr.Y + 1, tr.Width, tr.Height), sf);
        }
        g.Restore(st);
    }

    static void Gwiazda(Graphics g, float cx, float cy, float rz, float rw, int ramiona, Color kolor)
    {
        var pts = new PointF[ramiona * 2];
        for (int i = 0; i < pts.Length; i++)
        {
            double a = Math.PI * i / ramiona;
            float r = i % 2 == 0 ? rz : rw;
            pts[i] = new PointF(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
        }
        var cien = Array.ConvertAll(pts, p => new PointF(p.X + 5, p.Y + 8));
        using (var cb = new SolidBrush(Color.FromArgb(110, 120, 20, 0))) g.FillPolygon(cb, cien);
        using (var b = new SolidBrush(kolor)) g.FillPolygon(b, pts);
        using (var pen = new Pen(Color.White, 6f) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, pts);
    }

    static void Konfetti(Graphics g, Random los, int ile, int S)
    {
        Color[] k = { C("#ff3d6e"), C("#2a6bff"), C("#13c6b3"), C("#8f5bff"), Color.White, C("#22b8ff") };
        for (int i = 0; i < ile; i++)
        {
            float x = los.Next(S), y = los.Next(S);
            if (y > 640 && Math.Abs(x - 512) < 330) continue;
            if (y < 470 && x > 150 && x < 880) continue;
            var st = g.Save();
            g.TranslateTransform(x, y); g.RotateTransform(los.Next(360));
            using (var b = new SolidBrush(k[los.Next(k.Length)])) g.FillRectangle(b, -7, -3.5f, 14, 7);
            g.Restore(st);
        }
    }

    static void Wieza(Graphics g, float x, float y, float hw, float hh, float h, Color kolor, bool srodek)
    {
        PointF L = new PointF(x - hw, y), P = new PointF(x + hw, y), D = new PointF(x, y + hh), G = new PointF(x, y - hh);
        Func<PointF, PointF> up = p => new PointF(p.X, p.Y - h);
        var lewa = new[] { up(L), up(D), D, L };
        var prawa = new[] { up(D), up(P), P, D };
        var dach = new[] { up(G), up(P), up(D), up(L) };
        if (srodek) Poswiata(g, x, y - h, hw * 2.6f, hh * 3.2f, Color.FromArgb(200, 255, 255, 220));
        using (var lb = new LinearGradientBrush(new PointF(x, y - h), new PointF(x, y + hh), Mix(kolor, Color.White, .1f), Mix(kolor, Color.Black, .08f)))
            g.FillPolygon(lb, lewa);
        using (var pb = new LinearGradientBrush(new PointF(x, y - h), new PointF(x, y + hh), Mix(kolor, Color.Black, .25f), Mix(kolor, Color.Black, .38f)))
            g.FillPolygon(pb, prawa);
        using (var db = new SolidBrush(srodek ? C("#ffe14d") : Mix(kolor, Color.White, .45f))) g.FillPolygon(db, dach);
        int rzedy = (int)((h - 14) / 13);
        for (int r = 0; r < rzedy; r++)
        {
            float dy = 10 + r * 13;
            for (int k = 0; k < 3; k++)
            {
                float u = (k + .5f) / 3f;
                Okno(g, L.X + (D.X - L.X) * u, L.Y + (D.Y - L.Y) * u - h + dy, .5f, Color.FromArgb(210, 230, 248, 255));
                Okno(g, D.X + (P.X - D.X) * u, D.Y + (P.Y - D.Y) * u - h + dy, -.5f, Color.FromArgb(150, 160, 210, 245));
            }
        }
        using (var pen = new Pen(Color.FromArgb(120, 20, 32, 74), 1.5f))
        {
            g.DrawPolygon(pen, lewa); g.DrawPolygon(pen, prawa); g.DrawPolygon(pen, dach);
        }
    }

    static void Okno(Graphics g, float x, float y, float nachylenie, Color c)
    {
        float w = 6f, hgt = 6f;
        var pts = new[] { new PointF(x - w / 2, y - w / 2 * nachylenie), new PointF(x + w / 2, y + w / 2 * nachylenie),
                          new PointF(x + w / 2, y + w / 2 * nachylenie + hgt), new PointF(x - w / 2, y - w / 2 * nachylenie + hgt) };
        using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
    }

    static void Drzewko(Graphics g, float x, float y, Random los)
    {
        using (var pien = new SolidBrush(C("#7a4b2a"))) g.FillRectangle(pien, x - 2.5f, y - 14, 5, 14);
        float r = 14 + los.Next(5);
        using (var kb = new LinearGradientBrush(new RectangleF(x - r, y - 12 - 2 * r, 2 * r, 2 * r), C("#b6f26b"), C("#2fa04c"), 60f))
            g.FillEllipse(kb, x - r, y - 12 - 2 * r, 2 * r, 2 * r);
        using (var pen = new Pen(Color.FromArgb(110, 20, 60, 30), 1.5f)) g.DrawEllipse(pen, x - r, y - 12 - 2 * r, 2 * r, 2 * r);
    }
}
public static class Miasto
{
    static Color C(string h) { return ColorTranslator.FromHtml(h); }
    static Color Ciemniej(Color c, float t) { return Color.FromArgb(c.A, (int)(c.R * (1 - t)), (int)(c.G * (1 - t)), (int)(c.B * (1 - t))); }
    static Color Jasniej(Color c, float t) { return Color.FromArgb(c.A, (int)(c.R + (255 - c.R) * t), (int)(c.G + (255 - c.G) * t), (int)(c.B + (255 - c.B) * t)); }
    static PointF F(PointF a, PointF b, float u, float z) { return new PointF(a.X + (b.X - a.X) * u, a.Y + (b.Y - a.Y) * u - z); }

    const int N = 11;
    const float HW = 30, HH = 15, OX = 512, OY = 650;

    static bool Droga(int i, int j) { return i % 4 == 3 || j % 4 == 3; }
    static PointF Srodek(int i, int j) { return new PointF(OX + (i - j) * HW, OY + (i + j + 1) * HH); }

    public static void Rysuj(Graphics g, Random los)
    {
        // Wyspa
        PointF T = new PointF(OX, OY - 4), R = new PointF(OX + N * HW + 6, OY + N * HH), B = new PointF(OX, OY + 2 * N * HH + 4), Lw = new PointF(OX - N * HW - 6, OY + N * HH);
        using (var cien = new SolidBrush(Color.FromArgb(70, 120, 40, 0))) g.FillEllipse(cien, Lw.X - 20, B.Y - 40, R.X - Lw.X + 40, 90);
        using (var b1 = new SolidBrush(C("#6b8f3a"))) g.FillPolygon(b1, new[] { Lw, B, new PointF(B.X, B.Y + 24), new PointF(Lw.X, Lw.Y + 24) });
        using (var b2 = new SolidBrush(C("#52702b"))) g.FillPolygon(b2, new[] { B, R, new PointF(R.X, R.Y + 24), new PointF(B.X, B.Y + 24) });
        using (var zb = new SolidBrush(C("#7ccf5a"))) g.FillPolygon(zb, new[] { T, R, B, Lw });

        // Podłoże kafli: drogi, chodniki, trawa
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                var c = Srodek(i, j);
                var romb = new[] { new PointF(c.X, c.Y - HH), new PointF(c.X + HW, c.Y), new PointF(c.X, c.Y + HH), new PointF(c.X - HW, c.Y) };
                float d = Odl(i, j);
                if (Droga(i, j))
                {
                    using (var b = new SolidBrush(C("#4b505c"))) g.FillPolygon(b, romb);
                    bool wzdluzJ = i % 4 == 3, wzdluzI = j % 4 == 3;
                    if (wzdluzJ ^ wzdluzI)
                    {
                        var kier = wzdluzJ ? new PointF(-HW, HH) : new PointF(HW, HH);
                        using (var pen = new Pen(Color.FromArgb(230, 255, 240, 200), 2f))
                            g.DrawLine(pen, c.X - kier.X * .22f, c.Y - kier.Y * .22f, c.X + kier.X * .22f, c.Y + kier.Y * .22f);
                    }
                }
                else
                {
                    Color kol = d < 3.9 ? C("#d8d2c4") : C("#8ad66a");
                    using (var b = new SolidBrush(kol)) g.FillPolygon(b, romb);
                    using (var pen = new Pen(Color.FromArgb(40, 0, 0, 0), 1f)) g.DrawPolygon(pen, romb);
                }
            }

        // Obiekty od tyłu do przodu
        var lista = new List<int[]>();
        for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) lista.Add(new[] { i, j });
        lista.Sort((a, b) => (a[0] + a[1]).CompareTo(b[0] + b[1]));
        Color[] szklo = { C("#3f97d8"), C("#2f7fc0"), C("#4fb3c9"), C("#5b84d6") };
        Color[] beton = { C("#ece6da"), C("#d7dde4"), C("#f2e7d0") };
        Color[] mieszk = { C("#c96a4c"), C("#e8c79a"), C("#f1ede4"), C("#b9874f") };
        foreach (var t in lista)
        {
            int i = t[0], j = t[1];
            var c = Srodek(i, j);
            float d = Odl(i, j);
            if (Droga(i, j))
            {
                if (los.Next(100) < 38) Auto(g, c, i % 4 == 3, los);
                continue;
            }
            float wys;
            if (TryWieza(i, j, out wys))
            {
                Wiezowiec(g, c, wys, szklo[(i * 3 + j) % szklo.Length], i == 5 && j == 5, los);
                continue;
            }
            if (d < 2.6)
            {
                if (los.Next(2) == 0) Wiezowiec(g, c, 110 + los.Next(70), szklo[los.Next(szklo.Length)], false, los);
                else Biurowiec(g, c, 90 + los.Next(70), beton[los.Next(beton.Length)], los);
            }
            else if (d < 3.9)
            {
                int r = los.Next(10);
                if (r < 4) Biurowiec(g, c, 55 + los.Next(55), beton[los.Next(beton.Length)], los);
                else if (r < 9) Blok(g, c, 40 + los.Next(45), mieszk[los.Next(mieszk.Length)], los);
                else Park(g, c, los);
            }
            else
            {
                int r = los.Next(10);
                if (r < 6) Domek(g, c, los);
                else if (r < 8) Blok(g, c, 30 + los.Next(25), mieszk[los.Next(mieszk.Length)], los);
                else Park(g, c, los);
            }
        }
    }

    static float Odl(int i, int j) { return (float)Math.Sqrt((i - 5) * (i - 5) + (j - 5) * (j - 5)); }

    static bool TryWieza(int i, int j, out float h)
    {
        h = 0;
        if (i == 5 && j == 5) h = 322;
        else if ((i == 4 && j == 5) || (i == 5 && j == 4)) h = 284;
        else if (i == 4 && j == 4) h = 250;
        else if ((i == 6 && j == 5) || (i == 5 && j == 6)) h = 262;
        else if (i == 6 && j == 6) h = 205;
        else if ((i == 4 && j == 6) || (i == 6 && j == 4)) h = 220;
        return h > 0;
    }

    // Prostopadłościan od z0 do z1; s – skala podstawy (0..1). Zwraca rogi: L, D, P, G (na poziomie 0).
    static void Bryla(Graphics g, PointF c, float s, float z0, float z1, Color lewa, Color prawa, Color dach)
    {
        PointF L = new PointF(c.X - HW * s, c.Y), D = new PointF(c.X, c.Y + HH * s), P = new PointF(c.X + HW * s, c.Y), G = new PointF(c.X, c.Y - HH * s);
        var fl = new[] { F(L, L, 0, z1), F(D, D, 0, z1), F(D, D, 0, z0), F(L, L, 0, z0) };
        var fp = new[] { F(D, D, 0, z1), F(P, P, 0, z1), F(P, P, 0, z0), F(D, D, 0, z0) };
        var fd = new[] { F(G, G, 0, z1), F(P, P, 0, z1), F(D, D, 0, z1), F(L, L, 0, z1) };
        using (var b = new SolidBrush(lewa)) g.FillPolygon(b, fl);
        using (var b = new SolidBrush(prawa)) g.FillPolygon(b, fp);
        using (var b = new SolidBrush(dach)) g.FillPolygon(b, fd);
    }

    static void Krawedzie(Graphics g, PointF c, float s, float z0, float z1)
    {
        PointF L = new PointF(c.X - HW * s, c.Y), D = new PointF(c.X, c.Y + HH * s), P = new PointF(c.X + HW * s, c.Y), G = new PointF(c.X, c.Y - HH * s);
        using (var pen = new Pen(Color.FromArgb(90, 20, 30, 50), 1f))
        {
            g.DrawPolygon(pen, new[] { F(G, G, 0, z1), F(P, P, 0, z1), F(D, D, 0, z1), F(L, L, 0, z1) });
            g.DrawLine(pen, F(L, L, 0, z1), F(L, L, 0, z0));
            g.DrawLine(pen, F(P, P, 0, z1), F(P, P, 0, z0));
        }
        using (var pen = new Pen(Color.FromArgb(110, 255, 255, 255), 1f)) g.DrawLine(pen, F(D, D, 0, z1), F(D, D, 0, z0));
    }

    static void Wiezowiec(Graphics g, PointF c, float h, Color kol, bool ladowisko, Random los)
    {
        if (h > 230) Poswiata(g, c.X, c.Y - h, 70, 46, Color.FromArgb(190, 255, 255, 215));
        float[] granice = h > 180 ? new[] { 0f, h * .62f, h * .86f, h } : new[] { 0f, h * .8f, h };
        float[] skale = { .9f, .74f, .58f };
        for (int k = 0; k + 1 < granice.Length; k++)
        {
            float s = skale[k], z0 = granice[k], z1 = granice[k + 1];
            Color lw = Jasniej(kol, .12f), pr = Ciemniej(kol, .3f);
            Bryla(g, c, s, z0, z1, lw, pr, Jasniej(kol, .55f));
            PointF L = new PointF(c.X - HW * s, c.Y), D = new PointF(c.X, c.Y + HH * s), P = new PointF(c.X + HW * s, c.Y);
            // szprosy pionowe
            using (var pen = new Pen(Color.FromArgb(110, 230, 245, 255), 1f))
                for (int m = 1; m < 6; m++)
                {
                    float u = m / 6f;
                    g.DrawLine(pen, F(L, D, u, z0 + 2), F(L, D, u, z1 - 2));
                    g.DrawLine(pen, F(D, P, u, z0 + 2), F(D, P, u, z1 - 2));
                }
            // linie pięter
            using (var pen = new Pen(Color.FromArgb(60, 10, 30, 60), 1f))
                for (float z = z0 + 9; z < z1 - 2; z += 9)
                {
                    g.DrawLine(pen, F(L, D, 0, z), F(L, D, 1, z));
                    g.DrawLine(pen, F(D, P, 0, z), F(D, P, 1, z));
                }
            // odbicie światła na lewej ścianie
            using (var b = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
                g.FillPolygon(b, new[] { F(L, D, .15f, z1 - 2), F(L, D, .4f, z1 - 2), F(L, D, .4f, z0 + (z1 - z0) * .35f), F(L, D, .15f, z0 + (z1 - z0) * .55f) });
            Krawedzie(g, c, s, z0, z1);
        }
        float sg = skale[granice.Length - 2];
        if (ladowisko)
        {
            using (var b = new SolidBrush(C("#2b2f3a"))) g.FillEllipse(b, c.X - 12, c.Y - h - 6, 24, 12);
            using (var pen = new Pen(Color.White, 1.6f)) g.DrawEllipse(pen, c.X - 12, c.Y - h - 6, 24, 12);
            using (var f = new Font("Segoe UI Black", 9f, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("H", f, Brushes.White, new RectangleF(c.X - 12, c.Y - h - 6, 24, 12), sf);
            }
        }
        else
        {
            float iglica = h > 180 ? 36 : 14;
            using (var pen = new Pen(C("#e6edf5"), 2f)) g.DrawLine(pen, c.X, c.Y - h, c.X, c.Y - h - iglica);
            using (var b = new SolidBrush(C("#ff2a2a"))) g.FillEllipse(b, c.X - 2.5f, c.Y - h - iglica - 2.5f, 5, 5);
        }
    }

    static void Biurowiec(Graphics g, PointF c, float h, Color kol, Random los)
    {
        float s = .86f;
        Bryla(g, c, s, 0, h, kol, Ciemniej(kol, .25f), Jasniej(kol, .3f));
        PointF L = new PointF(c.X - HW * s, c.Y), D = new PointF(c.X, c.Y + HH * s), P = new PointF(c.X + HW * s, c.Y);
        using (var bl = new SolidBrush(C("#35608f")))
        using (var bp = new SolidBrush(C("#284a70")))
            for (float z = 6; z < h - 6; z += 11)
            {
                g.FillPolygon(bl, new[] { F(L, D, .06f, z + 6), F(L, D, .94f, z + 6), F(L, D, .94f, z), F(L, D, .06f, z) });
                g.FillPolygon(bp, new[] { F(D, P, .06f, z + 6), F(D, P, .94f, z + 6), F(D, P, .94f, z), F(D, P, .06f, z) });
            }
        Krawedzie(g, c, s, 0, h);
        Klima(g, c, h, los);
    }

    static void Blok(Graphics g, PointF c, float h, Color kol, Random los)
    {
        float s = .84f;
        Bryla(g, c, s, 0, h, kol, Ciemniej(kol, .25f), Jasniej(kol, .25f));
        PointF L = new PointF(c.X - HW * s, c.Y), D = new PointF(c.X, c.Y + HH * s), P = new PointF(c.X + HW * s, c.Y);
        using (var bl = new SolidBrush(C("#4f7397")))
        using (var bp = new SolidBrush(C("#3d5a78")))
            for (float z = 7; z < h - 5; z += 10)
                for (int k = 0; k < 4; k++)
                {
                    float u0 = .1f + k * .21f, u1 = u0 + .1f;
                    g.FillPolygon(bl, new[] { F(L, D, u0, z + 5), F(L, D, u1, z + 5), F(L, D, u1, z), F(L, D, u0, z) });
                    g.FillPolygon(bp, new[] { F(D, P, u0, z + 5), F(D, P, u1, z + 5), F(D, P, u1, z), F(D, P, u0, z) });
                }
        Krawedzie(g, c, s, 0, h);
        Klima(g, c, h, los);
    }

    static void Klima(Graphics g, PointF c, float h, Random los)
    {
        for (int k = 0; k < 2; k++)
        {
            var p = new PointF(c.X + (los.Next(3) - 1) * 8, c.Y + (los.Next(3) - 1) * 4 - h);
            PointF L = new PointF(p.X - 5, p.Y), D = new PointF(p.X, p.Y + 2.5f), P = new PointF(p.X + 5, p.Y), G = new PointF(p.X, p.Y - 2.5f);
            using (var b = new SolidBrush(C("#c9ccd2"))) g.FillPolygon(b, new[] { F(L, L, 0, 4), F(D, D, 0, 4), D, L });
            using (var b = new SolidBrush(C("#9aa0aa"))) g.FillPolygon(b, new[] { F(D, D, 0, 4), F(P, P, 0, 4), P, D });
            using (var b = new SolidBrush(C("#e3e6ea"))) g.FillPolygon(b, new[] { F(G, G, 0, 4), F(P, P, 0, 4), F(D, D, 0, 4), F(L, L, 0, 4) });
        }
    }

    static void Domek(Graphics g, PointF c, Random los)
    {
        float s = .62f, h = 14;
        Color sciana = los.Next(2) == 0 ? C("#f4e6c8") : C("#eef0f2");
        Bryla(g, c, s, 0, h, sciana, Ciemniej(sciana, .22f), sciana);
        PointF L = new PointF(c.X - HW * s, c.Y - h), D = new PointF(c.X, c.Y + HH * s - h), P = new PointF(c.X + HW * s, c.Y - h), G = new PointF(c.X, c.Y - HH * s - h);
        var szczyt = new PointF(c.X, c.Y - h - 14);
        Color dach = los.Next(3) == 0 ? C("#5d6a7a") : C("#c8553a");
        using (var b = new SolidBrush(Jasniej(dach, .1f))) g.FillPolygon(b, new[] { L, D, szczyt });
        using (var b = new SolidBrush(Ciemniej(dach, .25f))) g.FillPolygon(b, new[] { D, P, szczyt });
        using (var pen = new Pen(Color.FromArgb(90, 40, 20, 10), 1f)) { g.DrawPolygon(pen, new[] { L, D, szczyt }); g.DrawPolygon(pen, new[] { D, P, szczyt }); }
        // okienko i drzwi
        PointF L0 = new PointF(c.X - HW * s, c.Y), D0 = new PointF(c.X, c.Y + HH * s);
        using (var b = new SolidBrush(C("#5b86b0"))) g.FillPolygon(b, new[] { F(L0, D0, .25f, 10), F(L0, D0, .45f, 10), F(L0, D0, .45f, 5), F(L0, D0, .25f, 5) });
        if (los.Next(2) == 0) Drzewo(g, new PointF(c.X + 14, c.Y + 6), los, .8f);
    }

    static void Park(Graphics g, PointF c, Random los)
    {
        var romb = new[] { new PointF(c.X, c.Y - HH * .9f), new PointF(c.X + HW * .9f, c.Y), new PointF(c.X, c.Y + HH * .9f), new PointF(c.X - HW * .9f, c.Y) };
        using (var b = new SolidBrush(C("#5fc455"))) g.FillPolygon(b, romb);
        Drzewo(g, new PointF(c.X - 10, c.Y - 2), los, 1f);
        Drzewo(g, new PointF(c.X + 10, c.Y + 1), los, .9f);
        Drzewo(g, new PointF(c.X, c.Y + 7), los, 1.05f);
    }

    static void Drzewo(Graphics g, PointF p, Random los, float s)
    {
        using (var cien = new SolidBrush(Color.FromArgb(60, 0, 40, 0))) g.FillEllipse(cien, p.X - 8 * s, p.Y - 2 * s, 16 * s, 6 * s);
        using (var pien = new SolidBrush(C("#7a4b2a"))) g.FillRectangle(pien, p.X - 1.5f * s, p.Y - 9 * s, 3 * s, 9 * s);
        float r = (8 + los.Next(3)) * s;
        using (var kb = new LinearGradientBrush(new RectangleF(p.X - r, p.Y - 8 * s - 2 * r, 2 * r, 2 * r), C("#a8e86b"), C("#2f8f45"), 60f))
            g.FillEllipse(kb, p.X - r, p.Y - 8 * s - 2 * r, 2 * r, 2 * r);
    }

    static void Auto(Graphics g, PointF c, bool wzdluzJ, Random los)
    {
        Color[] k = { C("#e53935"), C("#ffffff"), C("#1e88e5"), C("#fdd835"), C("#424242"), C("#43a047") };
        Color kol = k[los.Next(k.Length)];
        float off = (los.Next(2) == 0 ? -1 : 1) * .18f;
        var kier = wzdluzJ ? new PointF(-HW, HH) : new PointF(HW, HH);
        var bok = wzdluzJ ? new PointF(HW, HH) : new PointF(-HW, HH);
        var p = new PointF(c.X + bok.X * off * .5f + kier.X * (float)(los.NextDouble() - .5) * .5f, c.Y + bok.Y * off * .5f + kier.Y * (float)(los.NextDouble() - .5) * .5f);
        float dl = .16f, sz = .07f, h = 4;
        var a = new PointF(p.X - kier.X * dl - bok.X * sz, p.Y - kier.Y * dl - bok.Y * sz);
        var b2 = new PointF(p.X + kier.X * dl - bok.X * sz, p.Y + kier.Y * dl - bok.Y * sz);
        var c2 = new PointF(p.X + kier.X * dl + bok.X * sz, p.Y + kier.Y * dl + bok.Y * sz);
        var d = new PointF(p.X - kier.X * dl + bok.X * sz, p.Y - kier.Y * dl + bok.Y * sz);
        using (var br = new SolidBrush(Ciemniej(kol, .3f))) g.FillPolygon(br, new[] { a, b2, c2, d });
        using (var br = new SolidBrush(kol)) g.FillPolygon(br, new[] { F(a, a, 0, h), F(b2, b2, 0, h), F(c2, c2, 0, h), F(d, d, 0, h) });
    }

    static void Poswiata(Graphics g, float cx, float cy, float rx, float ry, Color c)
    {
        using (var p = new GraphicsPath())
        {
            p.AddEllipse(cx - rx, cy - ry, 2 * rx, 2 * ry);
            using (var pb = new PathGradientBrush(p))
            {
                pb.CenterColor = c;
                pb.SurroundColors = new[] { Color.FromArgb(0, c) };
                g.FillPath(pb, p);
            }
        }
    }
}

'@
Add-Type -TypeDefinition $kod -ReferencedAssemblies System.Drawing
[Miniatura5]::Beta = [bool]$Beta; [Miniatura5]::Rysuj($Wyjscie)
(Get-Item $Wyjscie).Length