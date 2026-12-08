using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

// Erzeugt die mehrseitige Farb-Testdatei (10 Seiten, A4 bei 150 dpi, RGB, LZW) für TiffGrayscaleConverter.
// Aufruf: TiffGrayscaleConverter.TestdataGenerator.exe [ausgabe.tif]
// Standard: ..\..\..\..\Testdaten\Testdaten_10_Seiten_Farbe.tif (relativ zu bin\Release)
// Alle Zufallswerte haben feste Startwerte, die Datei ist also reproduzierbar.
internal static class Generator
{
    private const int W = 1240, H = 1754;
    private const float Dpi = 150f;
    private static readonly Random Rng = new Random(42);

    private const string Text =
        "Die Umstellung auf das neue Archivsystem erfolgt schrittweise. Alle eingehenden Dokumente werden " +
        "zunächst gescannt, anschließend geprüft und danach in die elektronische Akte übernommen. Bitte achten " +
        "Sie darauf, dass Belege vollständig und gut lesbar sind. Rückfragen richten Sie bitte an die zuständige " +
        "Sachbearbeitung. Für Unterlagen mit farbigen Markierungen, Stempeln oder handschriftlichen Vermerken gilt, " +
        "dass diese Hinweise auch in der Graustufen-Fassung erkennbar bleiben müssen. Größere Pläne und Fotos " +
        "werden gesondert behandelt.";

    private static int Main(string[] args)
    {
        string output = args.Length > 0 ? args[0]
            : Path.GetFullPath(Path.Combine("..", "..", "..", "..", "Testdaten", "Testdaten_10_Seiten_Farbe.tif"));
        Directory.CreateDirectory(Path.GetDirectoryName(output));

        Func<Bitmap>[] pages =
        {
            PageColorfulFlyer,       // 1 viel Farbe
            PageBusinessLetter,      // 2 wenig Farbe
            PageTable,               // 3 Tabelle
            PageBadScan,             // 4 schlechte Scan-Qualität
            PageBrightPhoto,         // 5 helles Foto
            PageDarkPhoto,           // 6 dunkles Foto
            PageIsoluminantChart,    // 7 Diagramm mit gleich hellen Farben
            PageTestChart,           // 8 Testchart
            PageForm,                // 9 Formular mit Stempel, Textmarker, Kugelschreiber
            PageDarkSlide,           // 10 dunkle Präsentationsfolie
        };

        var bitmaps = pages.Select((f, i) =>
        {
            Console.WriteLine("Seite " + (i + 1) + " …");
            Bitmap b = f();
            b.SetResolution(Dpi, Dpi);
            return b;
        }).ToList();

        SaveMultiPageTiff(output, bitmaps);
        foreach (var b in bitmaps) b.Dispose();
        Console.WriteLine(string.Format("Geschrieben: {0} ({1:0.0} MB)", output, new FileInfo(output).Length / 1048576.0));
        return 0;
    }

    // =====================================================================
    // Seiten
    // =====================================================================

    /// <summary>1: Bunter Flyer mit Verläufen, gesättigten Flächen und farbiger Schrift.</summary>
    private static Bitmap PageColorfulFlyer()
    {
        Bitmap bmp = NewPage(Color.White);
        using (Graphics g = G(bmp))
        {
            using (var bg = new LinearGradientBrush(new Rectangle(0, 0, W, H), Color.FromArgb(255, 94, 58), Color.FromArgb(120, 40, 200), 60f))
            {
                var blend = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(255, 94, 58), Color.FromArgb(255, 200, 0), Color.FromArgb(0, 180, 120), Color.FromArgb(0, 120, 255), Color.FromArgb(150, 40, 200) },
                    Positions = new[] { 0f, 0.25f, 0.5f, 0.75f, 1f },
                };
                bg.InterpolationColors = blend;
                g.FillRectangle(bg, 0, 0, W, H);
            }
            var rnd = new Random(1);
            for (int i = 0; i < 40; i++)
            {
                int r = rnd.Next(40, 220);
                Color c = Color.FromArgb(110, rnd.Next(256), rnd.Next(256), rnd.Next(256));
                using (var br = new SolidBrush(c)) g.FillEllipse(br, rnd.Next(-100, W), rnd.Next(-100, H), r, r);
            }
            using (var box = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
                g.FillRectangle(box, 90, 360, W - 180, 760);
            using (var f = new Font("Arial", 64, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.White))
            {
                g.DrawString("SOMMERFEST 2026", f, Brushes.Black, 104, 124);
                g.DrawString("SOMMERFEST 2026", f, br, 100, 120);
            }
            using (var f = new Font("Arial", 40, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("Samstag, 18. Juli – ab 14 Uhr", f, Brushes.Yellow, 100, 230);

            string[] items = { "Live-Musik auf zwei Bühnen", "Kinderprogramm und Hüpfburg", "Grillstation und Eiswagen", "Tombola mit tollen Preisen", "Feuerwerk um 22 Uhr" };
            Color[] colors = { Color.Red, Color.Green, Color.Blue, Color.DarkOrange, Color.Purple };
            using (var f = new Font("Arial", 42, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                for (int i = 0; i < items.Length; i++)
                {
                    using (var br = new SolidBrush(colors[i]))
                    {
                        g.FillEllipse(br, 140, 420 + i * 130, 60, 60);
                        g.DrawString(items[i], f, br, 230, 425 + i * 130);
                    }
                }
            }
            // Farbige Kacheln mit weißer Schrift
            Color[] tiles = { Color.Crimson, Color.SeaGreen, Color.RoyalBlue, Color.Goldenrod, Color.DeepPink, Color.Teal };
            using (var f = new Font("Arial", 30, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                for (int i = 0; i < tiles.Length; i++)
                {
                    int x = 90 + (i % 3) * 360, y = 1200 + (i / 3) * 200;
                    using (var br = new SolidBrush(tiles[i])) g.FillRectangle(br, x, y, 340, 180);
                    g.DrawString("Eintritt frei\nStand " + (i + 1), f, Brushes.White, x + 20, y + 40);
                }
            }
            using (var f = new Font("Arial", 28, FontStyle.Italic, GraphicsUnit.Pixel))
                g.DrawString("Veranstalter: Bürgerverein Musterstadt e. V. · www.example.org", f, Brushes.White, 90, 1640);
        }
        return bmp;
    }

    /// <summary>2: Geschäftsbrief, fast nur Schwarz, kleines farbiges Logo, blaue Unterschrift.</summary>
    private static Bitmap PageBusinessLetter()
    {
        Bitmap bmp = NewPage(Color.White);
        using (Graphics g = G(bmp))
        {
            // Logo
            using (var br = new SolidBrush(Color.FromArgb(0, 90, 170))) g.FillRectangle(br, 940, 90, 70, 70);
            using (var br = new SolidBrush(Color.FromArgb(240, 140, 0))) g.FillEllipse(br, 1020, 90, 70, 70);
            using (var f = new Font("Arial", 22, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(0, 90, 170)))
                g.DrawString("Muster GmbH", f, br, 940, 170);
            using (var f = new Font("Arial", 15, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(110, 110, 110)))
                g.DrawString("Muster GmbH · Hauptstraße 1 · 12345 Musterstadt", f, br, 140, 260);
            using (var f = new Font("Times New Roman", 26, GraphicsUnit.Pixel))
            {
                g.DrawString("Frau\nErika Beispiel\nLindenweg 7\n54321 Beispielstadt", f, Brushes.Black, 140, 300);
                g.DrawString("Musterstadt, 8. Dezember 2026", f, Brushes.Black, 820, 520);
                using (var fb = new Font("Times New Roman", 28, FontStyle.Bold, GraphicsUnit.Pixel))
                    g.DrawString("Ihre Anfrage vom 1. Dezember 2026", fb, Brushes.Black, 140, 620);
                g.DrawString("Sehr geehrte Frau Beispiel,", f, Brushes.Black, 140, 700);
                DrawParagraph(g, Text + " " + Text, f, Brushes.Black, new RectangleF(140, 760, 960, 560));
                g.DrawString("Mit freundlichen Grüßen", f, Brushes.Black, 140, 1340);
                g.DrawString("Max Mustermann, Abteilungsleiter", f, Brushes.Black, 140, 1520);
            }
            // Unterschrift in blauer Tinte
            using (var pen = new Pen(Color.FromArgb(20, 50, 160), 3f))
            {
                g.DrawBezier(pen, 150, 1470, 200, 1380, 230, 1500, 280, 1430);
                g.DrawBezier(pen, 280, 1430, 320, 1380, 340, 1490, 400, 1440);
                g.DrawBezier(pen, 400, 1440, 450, 1400, 480, 1470, 560, 1420);
            }
            // Fußzeile hellgrau
            using (var pen = new Pen(Color.FromArgb(190, 190, 190), 2)) g.DrawLine(pen, 140, 1640, 1100, 1640);
            using (var f = new Font("Arial", 15, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(130, 130, 130)))
                g.DrawString("Geschäftsführer: M. Muster · Amtsgericht Musterstadt HRB 0000 · IBAN DE00 0000 0000 0000 0000 00", f, br, 140, 1655);
        }
        return bmp;
    }

    /// <summary>3: Tabelle mit farbigem Kopf, Zebrastreifen, Ampelfarben und roten Minuswerten.</summary>
    private static Bitmap PageTable()
    {
        Bitmap bmp = NewPage(Color.White);
        using (Graphics g = G(bmp))
        {
            using (var f = new Font("Arial", 40, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("Quartalsbericht – Umsatz nach Region", f, Brushes.Black, 80, 80);
            string[] head = { "Region", "Q1", "Q2", "Q3", "Q4", "Δ Vorjahr", "Status" };
            int[] colX = { 80, 330, 470, 610, 750, 890, 1050 };
            int rowH = 58, top = 200;
            using (var br = new SolidBrush(Color.FromArgb(31, 78, 121))) g.FillRectangle(br, 80, top, 1080, rowH);
            using (var f = new Font("Arial", 24, FontStyle.Bold, GraphicsUnit.Pixel))
                for (int c = 0; c < head.Length; c++) g.DrawString(head[c], f, Brushes.White, colX[c] + 8, top + 14);

            string[] regions = { "Nord", "Süd", "West", "Ost", "Mitte", "Ausland EU", "Ausland Welt", "Online", "Großkunden", "Sonstige", "Filialen", "Partner" };
            var rnd = new Random(3);
            Color[] status = { Color.FromArgb(0, 170, 70), Color.FromArgb(255, 200, 0), Color.FromArgb(220, 30, 30) };
            string[] statusText = { "gut", "mittel", "kritisch" };
            using (var f = new Font("Arial", 24, GraphicsUnit.Pixel))
            using (var red = new SolidBrush(Color.FromArgb(200, 0, 0)))
            using (var green = new SolidBrush(Color.FromArgb(0, 120, 40)))
            {
                for (int r = 0; r < regions.Length; r++)
                {
                    int y = top + rowH * (r + 1);
                    using (var br = new SolidBrush(r % 2 == 0 ? Color.FromArgb(221, 235, 247) : Color.White)) g.FillRectangle(br, 80, y, 1080, rowH);
                    g.DrawString(regions[r], f, Brushes.Black, colX[0] + 8, y + 14);
                    for (int q = 0; q < 4; q++)
                        g.DrawString((rnd.Next(800, 9000) / 10.0).ToString("0.0") + " T€", f, Brushes.Black, colX[q + 1] + 8, y + 14);
                    double delta = rnd.Next(-150, 200) / 10.0;
                    g.DrawString((delta > 0 ? "+" : "") + delta.ToString("0.0") + " %", f, delta < 0 ? red : green, colX[5] + 8, y + 14);
                    int s = delta > 8 ? 0 : delta > -3 ? 1 : 2;
                    using (var br = new SolidBrush(status[s])) g.FillRectangle(br, colX[6] + 6, y + 8, 100, rowH - 16);
                    g.DrawString(statusText[s], f, Brushes.Black, colX[6] + 12, y + 14);
                }
            }
            using (var pen = new Pen(Color.FromArgb(150, 150, 150), 1))
            {
                for (int r = 0; r <= regions.Length + 1; r++) g.DrawLine(pen, 80, top + r * rowH, 1160, top + r * rowH);
                foreach (int x in colX.Concat(new[] { 1160 })) g.DrawLine(pen, x, top, x, top + rowH * (regions.Length + 1));
            }
            using (var f = new Font("Arial", 22, GraphicsUnit.Pixel))
            {
                DrawParagraph(g, "Hinweis: Die Ampelfarben Grün, Gelb und Rot müssen auch in Graustufen unterscheidbar bleiben. " +
                    "Negative Abweichungen sind rot, positive grün gedruckt. " + Text, f, Brushes.Black, new RectangleF(80, 1020, 1080, 400));
            }
            // Kleine farbige Kennzahlen-Kacheln
            Color[] kpi = { Color.FromArgb(91, 155, 213), Color.FromArgb(237, 125, 49), Color.FromArgb(165, 165, 165), Color.FromArgb(112, 173, 71) };
            string[] kpiText = { "Umsatz\n24,8 Mio. €", "Kosten\n18,1 Mio. €", "Mitarbeiter\n312", "Marge\n27 %" };
            using (var f = new Font("Arial", 28, FontStyle.Bold, GraphicsUnit.Pixel))
                for (int i = 0; i < 4; i++)
                {
                    using (var br = new SolidBrush(kpi[i])) g.FillRectangle(br, 80 + i * 275, 1460, 255, 160);
                    g.DrawString(kpiText[i], f, Brushes.White, 100 + i * 275, 1490);
                }
        }
        return bmp;
    }

    /// <summary>4: Schlechter Scan: vergilbt, schief, Schatten am Bund, Kaffeefleck, Rauschen, Unschärfe.</summary>
    private static Bitmap PageBadScan()
    {
        Bitmap content = NewPage(Color.FromArgb(242, 232, 200));
        using (Graphics g = G(content))
        {
            using (var f = new Font("Times New Roman", 44, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("Protokoll der Sitzung vom 3. März 1987", f, Brushes.Black, 120, 140);
            using (var f = new Font("Courier New", 25, GraphicsUnit.Pixel))
            using (var ink = new SolidBrush(Color.FromArgb(60, 50, 70)))
            {
                DrawParagraph(g, Text + " " + Text + " " + Text, f, ink, new RectangleF(120, 260, 1000, 900));
            }
            // Handschriftliche Randnotiz in Rot
            using (var f = new Font("Segoe Script", 30, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(190, 30, 30)))
                g.DrawString("bitte prüfen!", f, br, 780, 1220);
            using (var pen = new Pen(Color.FromArgb(190, 30, 30), 3)) g.DrawEllipse(pen, 760, 1200, 300, 90);
            // Blauer Stempel, schwach
            using (var pen = new Pen(Color.FromArgb(150, 40, 80, 170), 5)) g.DrawRectangle(pen, 140, 1300, 420, 160);
            using (var f = new Font("Arial", 40, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(150, 40, 80, 170)))
                g.DrawString("EINGEGANGEN\n12. MRZ 1987", f, br, 170, 1320);
        }

        // Schief einscannen (1,4°) auf etwas dunkleres Scannerglas
        Bitmap bmp = NewPage(Color.FromArgb(60, 60, 60));
        using (Graphics g = G(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TranslateTransform(W / 2f, H / 2f);
            g.RotateTransform(1.4f);
            g.TranslateTransform(-W / 2f + 15, -H / 2f + 10);
            g.DrawImage(content, 0, 0, W - 30, H - 20);
        }
        content.Dispose();

        var rnd = new Random(4);
        EditPixels(bmp, (x, y, c) =>
        {
            // Schatten am linken Bund, Vergilbung zum Rand, Kaffeefleck, Rauschen
            double shade = 1.0 - 0.55 * Math.Exp(-x / 90.0);
            double edge = 1.0 - 0.10 * Math.Pow(Math.Abs(y - H / 2.0) / (H / 2.0), 3);
            double dx = x - 950, dy = y - 420, d = Math.Sqrt(dx * dx + dy * dy);
            double ring = d < 150 ? (d > 130 ? 0.80 : 0.93) : 1.0;
            double n = (rnd.NextDouble() - 0.5) * 26;
            double r = c.R * shade * edge * ring + n;
            double gg = c.G * shade * edge * (ring < 1 ? ring - 0.04 : 1) + n;
            double b = c.B * shade * edge * (ring < 1 ? ring - 0.12 : 1) + n;
            return Color.FromArgb(Clip(r), Clip(gg), Clip(b));
        });
        BoxBlur(bmp);
        return bmp;
    }

    /// <summary>5: Helles, überbelichtetes Landschaftsfoto mit wenig Kontrast (synthetisch).</summary>
    private static Bitmap PageBrightPhoto()
    {
        Bitmap bmp = NewPage(Color.White);
        var rnd = new Random(5);
        double sunX = 900, sunY = 380;
        EditPixels(bmp, (x, y, c) =>
        {
            double horizon = 900 + 60 * Math.Sin(x / 210.0) + 25 * Math.Sin(x / 57.0);
            double r, g, b;
            if (y < horizon)
            {
                double t = y / horizon;
                r = 200 + 45 * t; g = 225 + 25 * t; b = 252;
                double ds = Math.Sqrt((x - sunX) * (x - sunX) + (y - sunY) * (y - sunY));
                double glow = Math.Exp(-ds / 260.0);
                r += 60 * glow; g += 50 * glow; b += 10 * glow;
                if (ds < 70) { r = 255; g = 252; b = 235; }
                // Schleierwolken
                double cl = Math.Sin(x / 90.0 + y / 40.0) * Math.Sin(x / 37.0 - y / 70.0);
                if (cl > 0.55 && y < 650) { r = r * 0.8 + 50; g = g * 0.8 + 50; b = b * 0.8 + 50; }
            }
            else if (y < horizon + 380)
            {
                // Hügel: helles Grün mit Rapsfeld-Streifen
                double t = (y - horizon) / 380.0;
                bool raps = ((int)((y - horizon) / 45 + Math.Sin(x / 150.0) * 2)) % 3 == 0;
                if (raps) { r = 250; g = 230 + 15 * t; b = 120; }
                else { r = 190 - 30 * t; g = 225 - 10 * t; b = 150 - 20 * t; }
            }
            else
            {
                // Vordergrund: heller Sandweg, Wiese
                double path = Math.Abs(x - 620 - (y - 1300) * 0.6);
                if (path < 60 + (y - 1300) * 0.25) { r = 245; g = 230; b = 205; }
                else { r = 175; g = 215; b = 140; }
            }
            double n = (rnd.NextDouble() - 0.5) * 10;
            return Color.FromArgb(Clip(r + n), Clip(g + n), Clip(b + n));
        });
        using (Graphics g = G(bmp))
        {
            // Bäume (hell, im Dunst) und ein rotes Haus
            using (var br = new SolidBrush(Color.FromArgb(120, 170, 110)))
                for (int i = 0; i < 6; i++) g.FillEllipse(br, 120 + i * 60, 760 + (i % 2) * 30, 110, 170);
            using (var br = new SolidBrush(Color.FromArgb(235, 120, 100))) g.FillRectangle(br, 700, 830, 160, 110);
            using (var br = new SolidBrush(Color.FromArgb(200, 80, 70)))
                g.FillPolygon(br, new[] { new Point(680, 830), new Point(780, 760), new Point(880, 830) });
            using (var br = new SolidBrush(Color.FromArgb(250, 250, 240))) g.FillRectangle(br, 740, 860, 40, 40);
            using (var f = new Font("Arial", 26, FontStyle.Italic, GraphicsUnit.Pixel))
                g.DrawString("Foto: Sommerlandschaft, überbelichtet", f, Brushes.DimGray, 60, 1690);
        }
        return bmp;
    }

    /// <summary>6: Dunkles Nachtfoto mit Mond, Sternen, Stadtsilhouette und farbigen Lichtern.</summary>
    private static Bitmap PageDarkPhoto()
    {
        Bitmap bmp = NewPage(Color.Black);
        var rnd = new Random(6);
        EditPixels(bmp, (x, y, c) =>
        {
            double t = y / (double)H;
            double r = 8 + 20 * t, g = 12 + 18 * t, b = 40 + 25 * (1 - t);
            double dm = Math.Sqrt((x - 950) * (x - 950) + (y - 300) * (y - 300));
            double glow = Math.Exp(-dm / 180.0);
            r += 60 * glow; g += 60 * glow; b += 70 * glow;
            if (dm < 80) { r = 235; g = 232; b = 210; }
            double n = (rnd.NextDouble() - 0.5) * 12;   // Bildrauschen wie bei hoher ISO
            return Color.FromArgb(Clip(r + n), Clip(g + n), Clip(b + n * 1.5));
        });
        using (Graphics g = G(bmp))
        {
            for (int i = 0; i < 260; i++)
            {
                int x = rnd.Next(W), y = rnd.Next(0, 900), s = rnd.Next(1, 4);
                int v = rnd.Next(120, 255);
                using (var br = new SolidBrush(Color.FromArgb(v, v, Math.Min(255, v + 20)))) g.FillEllipse(br, x, y, s, s);
            }
            // Stadtsilhouette
            int bx = 0;
            while (bx < W)
            {
                int bw = rnd.Next(60, 160), bh = rnd.Next(250, 750);
                using (var br = new SolidBrush(Color.FromArgb(14 + rnd.Next(10), 14 + rnd.Next(10), 22 + rnd.Next(10)))) g.FillRectangle(br, bx, H - 300 - bh, bw, bh + 300);
                for (int wy = H - 280 - bh; wy < H - 320; wy += 34)
                    for (int wx = bx + 10; wx < bx + bw - 20; wx += 26)
                    {
                        if (rnd.NextDouble() < 0.35)
                        {
                            Color wc = rnd.NextDouble() < 0.7 ? Color.FromArgb(255, 200, 90) : Color.FromArgb(140, 200, 255);
                            using (var br = new SolidBrush(wc)) g.FillRectangle(br, wx, wy, 12, 18);
                        }
                    }
                bx += bw + rnd.Next(0, 20);
            }
            // Straße mit farbigen Lichtspuren (rote Rücklichter, weiße Scheinwerfer, grüne Ampel)
            using (var br = new SolidBrush(Color.FromArgb(25, 25, 30))) g.FillRectangle(br, 0, H - 300, W, 300);
            for (int k = 0; k < 6; k++)
            {
                using (var pen = new Pen(Color.FromArgb(200, 255, 40, 30), 5)) g.DrawLine(pen, 0, H - 220 + k * 9, W, H - 240 + k * 9);
                using (var pen = new Pen(Color.FromArgb(200, 255, 250, 220), 4)) g.DrawLine(pen, 0, H - 120 + k * 8, W, H - 100 + k * 8);
            }
            using (var br = new SolidBrush(Color.FromArgb(40, 255, 120))) g.FillEllipse(br, 300, H - 420, 30, 30);
            using (var f = new Font("Arial", 26, FontStyle.Italic, GraphicsUnit.Pixel))
                g.DrawString("Foto: Stadt bei Nacht, unterbelichtet", f, new SolidBrush(Color.FromArgb(150, 150, 160)), 60, 1690);
        }
        return bmp;
    }

    /// <summary>7: Diagramme mit Farben, die gleich hell sind (Härtetest für die Graustufenumwandlung).</summary>
    private static Bitmap PageIsoluminantChart()
    {
        Bitmap bmp = NewPage(Color.White);
        // Farben mit nahezu gleicher Leuchtdichte (relative Leuchtdichte ≈ 0,17)
        Color[] iso = { Color.FromArgb(220, 40, 40), Color.FromArgb(0, 133, 0), Color.FromArgb(70, 100, 255), Color.FromArgb(160, 90, 0), Color.FromArgb(200, 0, 200), Color.FromArgb(0, 125, 125) };
        string[] names = { "Rot", "Grün", "Blau", "Braun", "Magenta", "Petrol" };
        using (Graphics g = G(bmp))
        {
            using (var f = new Font("Arial", 40, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("Diagramm mit gleich hellen Farben", f, Brushes.Black, 80, 70);
            using (var f = new Font("Arial", 22, GraphicsUnit.Pixel))
                g.DrawString("Alle Farben haben nahezu dieselbe Leuchtdichte – bei reiner Helligkeitsumwandlung werden sie zum selben Grau.", f, Brushes.DimGray, new RectangleF(80, 130, 1080, 60));

            // Balkendiagramm
            var rnd = new Random(7);
            using (var axis = new Pen(Color.Black, 2))
            {
                g.DrawLine(axis, 120, 700, 1140, 700);
                g.DrawLine(axis, 120, 700, 120, 220);
            }
            using (var f = new Font("Arial", 20, GraphicsUnit.Pixel))
                for (int q = 0; q < 4; q++)
                {
                    g.DrawString("Q" + (q + 1), f, Brushes.Black, 220 + q * 240, 710);
                    for (int s = 0; s < 6; s++)
                    {
                        int h = rnd.Next(120, 450);
                        using (var br = new SolidBrush(iso[s])) g.FillRectangle(br, 150 + q * 240 + s * 34, 700 - h, 30, h);
                    }
                }

            // Tortendiagramm
            float start = 0;
            float[] parts = { 28, 22, 18, 14, 10, 8 };
            for (int s = 0; s < 6; s++)
            {
                float sweep = parts[s] * 3.6f;
                using (var br = new SolidBrush(iso[s])) g.FillPie(br, 120, 820, 460, 460, start, sweep);
                start += sweep;
            }
            // Legende
            using (var f = new Font("Arial", 26, GraphicsUnit.Pixel))
                for (int s = 0; s < 6; s++)
                {
                    using (var br = new SolidBrush(iso[s])) g.FillRectangle(br, 680, 860 + s * 64, 44, 44);
                    g.DrawString(names[s] + " – " + parts[s] + " %", f, Brushes.Black, 740, 866 + s * 64);
                }

            // Liniendiagramm mit rot/grünen Linien
            using (var axis = new Pen(Color.Black, 2))
            {
                g.DrawLine(axis, 120, 1660, 1140, 1660);
                g.DrawLine(axis, 120, 1660, 120, 1360);
            }
            for (int s = 0; s < 3; s++)
            {
                var pts = Enumerable.Range(0, 12).Select(i => new PointF(120 + i * 90, 1620 - 60 * s - rnd.Next(0, 160))).ToArray();
                using (var pen = new Pen(iso[s], 6)) g.DrawLines(pen, pts);
            }
        }
        return bmp;
    }

    /// <summary>8: Testchart: Graukeil, Graustufen, Primär-/Sekundärfarben, Farbspektrum, Hauttöne.</summary>
    private static Bitmap PageTestChart()
    {
        Bitmap bmp = NewPage(Color.White);
        using (Graphics g = G(bmp))
        {
            using (var f = new Font("Arial", 40, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("Testchart Farbe → Graustufen", f, Brushes.Black, 80, 60);
        }
        // Stufenloser Graukeil und Farbspektrum pixelgenau
        EditPixels(bmp, (x, y, c) =>
        {
            if (x >= 80 && x < 1160)
            {
                double t = (x - 80) / 1079.0;
                if (y >= 160 && y < 260) { int v = (int)Math.Round(t * 255); return Color.FromArgb(v, v, v); }
                if (y >= 560 && y < 700) return Hsv(t * 360, 1, 1);
                if (y >= 700 && y < 800) return Hsv(t * 360, 0.5, 1);
                if (y >= 800 && y < 900) return Hsv(t * 360, 1, 0.5);
                if (y >= 1460 && y < 1560) { int v = (int)Math.Round(t * 255); return Color.FromArgb(v, 0, 0); }
                if (y >= 1560 && y < 1660) { int v = (int)Math.Round(t * 255); return Color.FromArgb(0, v, 0); }
                if (y >= 1660 && y < 1740) { int v = (int)Math.Round(t * 255); return Color.FromArgb(0, 0, v); }
            }
            return c;
        });
        using (Graphics g = G(bmp))
        {
            // 21 Graustufen
            for (int i = 0; i <= 20; i++)
            {
                int v = (int)Math.Round(i * 255 / 20.0);
                using (var br = new SolidBrush(Color.FromArgb(v, v, v))) g.FillRectangle(br, 80 + i * 51, 280, 51, 100);
            }
            using (var f = new Font("Arial", 14, GraphicsUnit.Pixel))
                for (int i = 0; i <= 20; i += 2)
                    g.DrawString((i * 5) + "%", f, Brushes.Black, 84 + i * 51, 385);

            // Primär- und Sekundärfarben
            Color[] prim = { Color.Red, Color.Lime, Color.Blue, Color.Cyan, Color.Magenta, Color.Yellow, Color.Orange, Color.Purple };
            string[] pn = { "Rot", "Grün", "Blau", "Cyan", "Magenta", "Gelb", "Orange", "Violett" };
            using (var f = new Font("Arial", 18, FontStyle.Bold, GraphicsUnit.Pixel))
                for (int i = 0; i < prim.Length; i++)
                {
                    using (var br = new SolidBrush(prim[i])) g.FillRectangle(br, 80 + i * 135, 420, 125, 120);
                    g.DrawString(pn[i], f, Brushes.Black, 84 + i * 135, 424);
                }

            // Farbfelder im Stil einer Farbkarte (24 Felder)
            Color[] patches =
            {
                Color.FromArgb(115, 82, 68), Color.FromArgb(194, 150, 130), Color.FromArgb(98, 122, 157), Color.FromArgb(87, 108, 67),
                Color.FromArgb(133, 128, 177), Color.FromArgb(103, 189, 170), Color.FromArgb(214, 126, 44), Color.FromArgb(80, 91, 166),
                Color.FromArgb(193, 90, 99), Color.FromArgb(94, 60, 108), Color.FromArgb(157, 188, 64), Color.FromArgb(224, 163, 46),
                Color.FromArgb(56, 61, 150), Color.FromArgb(70, 148, 73), Color.FromArgb(175, 54, 60), Color.FromArgb(231, 199, 31),
                Color.FromArgb(187, 86, 149), Color.FromArgb(8, 133, 161), Color.FromArgb(243, 243, 242), Color.FromArgb(200, 200, 200),
                Color.FromArgb(160, 160, 160), Color.FromArgb(122, 122, 121), Color.FromArgb(85, 85, 85), Color.FromArgb(52, 52, 52),
            };
            for (int i = 0; i < patches.Length; i++)
                using (var br = new SolidBrush(patches[i])) g.FillRectangle(br, 80 + (i % 6) * 180, 930 + (i / 6) * 120, 170, 110);

            using (var f = new Font("Arial", 13, GraphicsUnit.Pixel))
            {
                g.DrawString("Graukeil 0 … 255", f, Brushes.Black, 80, 143);
                g.DrawString("Farbspektrum: voll gesättigt / Pastell / dunkel", f, Brushes.Black, 80, 543);
                g.DrawString("Farbfelder", f, Brushes.Black, 80, 913);
                g.DrawString("Kanalverläufe Rot / Grün / Blau", f, Brushes.Black, 80, 1443);
            }
        }
        return bmp;
    }

    /// <summary>9: Formular mit blauem Kugelschreiber, rotem Stempel, gelbem und grünem Textmarker.</summary>
    private static Bitmap PageForm()
    {
        Bitmap bmp = NewPage(Color.White);
        using (Graphics g = G(bmp))
        {
            using (var br = new SolidBrush(Color.FromArgb(230, 240, 250))) g.FillRectangle(br, 60, 60, W - 120, 120);
            using (var f = new Font("Arial", 40, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(0, 70, 140)))
                g.DrawString("Antrag auf Kostenerstattung", f, br, 90, 95);

            string[] labels = { "Name, Vorname", "Straße, Hausnummer", "PLZ, Ort", "Telefon", "Personalnummer", "Betrag in Euro", "Datum" };
            string[] values = { "Beispiel, Erika", "Lindenweg 7", "54321 Beispielstadt", "0123 / 456789", "4711-08", "238,40", "08.12.2026" };
            using (var lf = new Font("Arial", 20, GraphicsUnit.Pixel))
            using (var hf = new Font("Segoe Script", 34, GraphicsUnit.Pixel))
            using (var ink = new SolidBrush(Color.FromArgb(25, 45, 170)))
            using (var boxPen = new Pen(Color.FromArgb(120, 150, 190), 2))
            using (var fill = new SolidBrush(Color.FromArgb(255, 250, 225)))
            {
                for (int i = 0; i < labels.Length; i++)
                {
                    int y = 230 + i * 110;
                    g.DrawString(labels[i], lf, Brushes.DimGray, 90, y);
                    g.FillRectangle(fill, 90, y + 28, 700, 64);
                    g.DrawRectangle(boxPen, 90, y + 28, 700, 64);
                    g.DrawString(values[i], hf, ink, 105, y + 32);
                }
                // Ankreuzfelder
                string[] opts = { "Reisekosten", "Fortbildung", "Arbeitsmittel", "Sonstiges" };
                for (int i = 0; i < opts.Length; i++)
                {
                    int y = 260 + i * 70;
                    g.DrawRectangle(boxPen, 850, y, 36, 36);
                    g.DrawString(opts[i], lf, Brushes.Black, 900, y + 6);
                }
                using (var pen = new Pen(Color.FromArgb(25, 45, 170), 4))
                {
                    g.DrawLines(pen, new[] { new Point(855, 340), new Point(868, 356), new Point(895, 318) });
                    g.DrawLines(pen, new[] { new Point(855, 480), new Point(868, 496), new Point(895, 458) });
                }
            }
            using (var f = new Font("Arial", 21, GraphicsUnit.Pixel))
            {
                var rect = new RectangleF(90, 1040, 1060, 260);
                // Textmarker unter dem Text (gelb und grün)
                using (var yellow = new SolidBrush(Color.FromArgb(255, 245, 60)))
                    g.FillRectangle(yellow, 88, 1040, 820, 30);
                using (var green = new SolidBrush(Color.FromArgb(140, 255, 120)))
                    g.FillRectangle(green, 88, 1100, 600, 30);
                using (var pink = new SolidBrush(Color.FromArgb(255, 150, 220)))
                    g.FillRectangle(pink, 300, 1160, 520, 30);
                DrawParagraph(g, Text + " " + Text, f, Brushes.Black, rect);
            }
            // Unterschriftszeile
            g.DrawLine(Pens.Black, 90, 1500, 600, 1500);
            using (var f = new Font("Arial", 18, GraphicsUnit.Pixel)) g.DrawString("Unterschrift Antragsteller/in", f, Brushes.DimGray, 90, 1505);
            using (var pen = new Pen(Color.FromArgb(25, 45, 170), 3))
            {
                g.DrawBezier(pen, 110, 1490, 170, 1400, 210, 1500, 260, 1450);
                g.DrawBezier(pen, 260, 1450, 300, 1400, 330, 1490, 450, 1440);
            }
            // Roter Stempel, gedreht, mit leicht unregelmäßiger Farbe
            var state = g.Save();
            g.TranslateTransform(900, 1460);
            g.RotateTransform(-12);
            using (var pen = new Pen(Color.FromArgb(210, 200, 20, 40), 8))
            {
                g.DrawEllipse(pen, -170, -120, 340, 240);
                g.DrawEllipse(pen, -150, -100, 300, 200);
            }
            using (var f = new Font("Arial", 46, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(210, 200, 20, 40)))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("GEPRÜFT", f, br, 0, -20, sf);
                using (var small = new Font("Arial", 24, FontStyle.Bold, GraphicsUnit.Pixel))
                    g.DrawString("09.12.2026", small, br, 0, 40, sf);
            }
            g.Restore(state);
        }
        return bmp;
    }

    /// <summary>10: Dunkle Präsentationsfolie mit heller Schrift, farbigen Akzenten und Diagramm.</summary>
    private static Bitmap PageDarkSlide()
    {
        Bitmap bmp = NewPage(Color.Black);
        using (Graphics g = G(bmp))
        {
            using (var bg = new LinearGradientBrush(new Rectangle(0, 0, W, H), Color.FromArgb(20, 30, 60), Color.FromArgb(5, 10, 25), 90f))
                g.FillRectangle(bg, 0, 0, W, H);
            using (var br = new SolidBrush(Color.FromArgb(255, 140, 0))) g.FillRectangle(br, 80, 120, 14, 110);
            using (var f = new Font("Segoe UI", 60, FontStyle.Bold, GraphicsUnit.Pixel))
                g.DrawString("Strategie 2027", f, Brushes.White, 110, 120);
            using (var f = new Font("Segoe UI", 30, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(150, 170, 200)))
                g.DrawString("Ziele, Maßnahmen und Kennzahlen", f, br, 112, 200);

            string[] bullets = { "Digitalisierung aller Eingangsdokumente", "Durchlaufzeit halbieren", "Kundenzufriedenheit über 90 %", "Kosten pro Vorgang −20 %" };
            Color[] dots = { Color.FromArgb(0, 200, 255), Color.FromArgb(120, 220, 80), Color.FromArgb(255, 200, 0), Color.FromArgb(255, 80, 120) };
            using (var f = new Font("Segoe UI", 38, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(230, 235, 245)))
                for (int i = 0; i < bullets.Length; i++)
                {
                    using (var d = new SolidBrush(dots[i])) g.FillEllipse(d, 110, 345 + i * 90, 28, 28);
                    g.DrawString(bullets[i], f, br, 160, 330 + i * 90);
                }

            // Balkendiagramm in Akzentfarben auf dunklem Grund
            int[] values = { 35, 55, 72, 90 };
            using (var f = new Font("Segoe UI", 26, GraphicsUnit.Pixel))
            using (var label = new SolidBrush(Color.FromArgb(200, 210, 225)))
                for (int i = 0; i < 4; i++)
                {
                    int h = values[i] * 7;
                    using (var br = new SolidBrush(dots[i])) g.FillRectangle(br, 160 + i * 250, 1420 - h, 170, h);
                    g.DrawString("202" + (4 + i), f, label, 205 + i * 250, 1430);
                    g.DrawString(values[i] + " %", f, label, 205 + i * 250, 1380 - h);
                }
            // Dunkler Text auf dunklem Grund (schwach sichtbar) und Fußzeile
            using (var f = new Font("Segoe UI", 22, GraphicsUnit.Pixel))
            {
                using (var br = new SolidBrush(Color.FromArgb(70, 80, 110)))
                    g.DrawString("Vertraulich – nur für den internen Gebrauch", f, br, 110, 1600);
                using (var br = new SolidBrush(Color.FromArgb(255, 140, 0)))
                    g.DrawString("Folie 7 / 24", f, br, 1020, 1600);
            }
        }
        return bmp;
    }

    // =====================================================================
    // Hilfsfunktionen
    // =====================================================================

    private static Bitmap NewPage(Color background)
    {
        var bmp = new Bitmap(W, H, PixelFormat.Format24bppRgb);
        bmp.SetResolution(Dpi, Dpi);
        using (Graphics g = Graphics.FromImage(bmp)) g.Clear(background);
        return bmp;
    }

    private static Graphics G(Bitmap bmp)
    {
        Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        return g;
    }

    private static void DrawParagraph(Graphics g, string text, Font font, Brush brush, RectangleF rect)
    {
        g.DrawString(text, font, brush, rect, new StringFormat { Trimming = StringTrimming.Word });
    }

    private static int Clip(double v)
    {
        return v < 0 ? 0 : v > 255 ? 255 : (int)(v + 0.5);
    }

    private static Color Hsv(double h, double s, double v)
    {
        h = (h % 360 + 360) % 360;
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        double r, g, b;
        if (h < 60) { r = c; g = x; b = 0; }
        else if (h < 120) { r = x; g = c; b = 0; }
        else if (h < 180) { r = 0; g = c; b = x; }
        else if (h < 240) { r = 0; g = x; b = c; }
        else if (h < 300) { r = x; g = 0; b = c; }
        else { r = c; g = 0; b = x; }
        return Color.FromArgb(Clip((r + m) * 255), Clip((g + m) * 255), Clip((b + m) * 255));
    }

    /// <summary>Wendet eine Funktion auf jedes Pixel an (zeilenweise, schnell über LockBits).</summary>
    private static void EditPixels(Bitmap bmp, Func<int, int, Color, Color> f)
    {
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
        try
        {
            var row = new byte[data.Stride];
            for (int y = 0; y < bmp.Height; y++)
            {
                IntPtr p = IntPtr.Add(data.Scan0, y * data.Stride);
                Marshal.Copy(p, row, 0, row.Length);
                for (int x = 0; x < bmp.Width; x++)
                {
                    int i = x * 3;
                    Color c = f(x, y, Color.FromArgb(row[i + 2], row[i + 1], row[i]));
                    row[i] = c.B; row[i + 1] = c.G; row[i + 2] = c.R;
                }
                Marshal.Copy(row, 0, p, row.Length);
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    /// <summary>3×3-Weichzeichner (Unschärfe eines schlechten Scanners).</summary>
    private static void BoxBlur(Bitmap bmp)
    {
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
        try
        {
            int stride = data.Stride, h = bmp.Height, w = bmp.Width;
            var src = new byte[stride * h];
            Marshal.Copy(data.Scan0, src, 0, src.Length);
            var dst = (byte[])src.Clone();
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                    for (int c = 0; c < 3; c++)
                    {
                        int sum = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                sum += src[(y + dy) * stride + (x + dx) * 3 + c];
                        dst[y * stride + x * 3 + c] = (byte)(sum / 9);
                    }
            Marshal.Copy(dst, 0, data.Scan0, dst.Length);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    /// <summary>Speichert die Seiten als mehrseitiges RGB-TIFF mit LZW-Kompression (GDI+).</summary>
    private static void SaveMultiPageTiff(string path, System.Collections.Generic.IList<Bitmap> pages)
    {
        ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/tiff");
        using (var ep = new EncoderParameters(3))
        {
            ep.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)EncoderValue.MultiFrame);
            ep.Param[1] = new EncoderParameter(Encoder.Compression, (long)EncoderValue.CompressionLZW);
            ep.Param[2] = new EncoderParameter(Encoder.ColorDepth, 24L);
            pages[0].Save(path, codec, ep);
            ep.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)EncoderValue.FrameDimensionPage);
            for (int i = 1; i < pages.Count; i++) pages[0].SaveAdd(pages[i], ep);
            ep.Param[0] = new EncoderParameter(Encoder.SaveFlag, (long)EncoderValue.Flush);
            pages[0].SaveAdd(ep);
        }
    }
}
