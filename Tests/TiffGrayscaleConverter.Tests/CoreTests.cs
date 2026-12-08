using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using TiffGrayscaleConverter.Core;
using TiffGrayscaleConverter.Core.Converters;
using TiffGrayscaleConverter.Core.Imaging;
using TiffGrayscaleConverter.Core.Output;
using TiffGrayscaleConverter.Core.Tiff;

// Einfache Konsolen-Tests für die Kernbibliothek (ohne Test-Framework, damit überall lauffähig).
// Aufruf: TiffGrayscaleConverter.Tests.exe [pfad-zur-farb.tif]   Exitcode 0 = alle Tests bestanden.
internal static class CoreTests
{
    private static int _failures;

    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "  OK   " : "  FAIL ") + what);
        if (!ok) _failures++;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        Console.WriteLine("1) Grundeigenschaften aller Verfahren");
        RgbImage probe = MakeProbe();
        foreach (IGrayscaleConverter c in GrayscaleConverterCatalog.CreateAll())
        {
            GrayImage g = c.Convert(probe);
            bool range = g.Pixels.All(v => v >= 0f && v <= 1f);
            Check(range, c.Name + ": Werte im Bereich 0 … 1");
            Check(Math.Abs(g[0, 0] - 1f) < 0.002f, c.Name + ": Weiß bleibt weiß (" + g[0, 0].ToString("0.000") + ")");
            Check(Math.Abs(g[1, 0]) < 0.002f, c.Name + ": Schwarz bleibt schwarz (" + g[1, 0].ToString("0.000") + ")");
            // CIE L* speichert die Helligkeit wahrnehmungsgleichmäßig: Grau 128 wird bewusst zu ≈ 137 (Abschnitt 2)
            if (!(c is CieLightnessConverter))
                Check(Math.Abs(g[2, 0] - 128 / 255f) < 0.006f, c.Name + ": Neutralgrau 128 bleibt 128 (" + (g[2, 0] * 255).ToString("0.0") + ")");
            Check(c.DescribeParameters().Length > 0, c.Name + ": Parameter = " + c.DescribeParameters());
        }

        Console.WriteLine("2) Farbmetrik");
        GrayImage bt601 = new Bt601LumaConverter().Convert(probe);
        Check(Math.Abs(bt601[3, 0] - 0.299f) < 0.002f, "BT.601: Rot = 0,299 (ist " + bt601[3, 0].ToString("0.000") + ")");
        GrayImage linear = new LinearLuminanceConverter().Convert(probe);
        double expectGreen = ColorMath.LinearToSrgb(0.7152);
        Check(Math.Abs(linear[4, 0] - expectGreen) < 0.002, "Luminanz linear: Grün = sRGB(0,7152) = " + expectGreen.ToString("0.000") + " (ist " + linear[4, 0].ToString("0.000") + ")");
        GrayImage lstar = new CieLightnessConverter().Convert(probe);
        Check(Math.Abs(lstar[2, 0] * 100 - 53.585) < 0.3, "CIE L*: Grau 128 → L* ≈ 53,6 (ist " + (lstar[2, 0] * 100).ToString("0.0") + ")");
        var redOnly = new ChannelMixerConverter { Red = 100, Green = 0, Blue = 0 };
        Check(Math.Abs(redOnly.Convert(probe)[3, 0] - 1f) < 0.002f, "Kanalmixer Rotfilter: reines Rot wird weiß");

        Console.WriteLine("3) Farbkontrast erhaltend: gleich helles Rot und Grün");
        RgbImage iso = MakeIsoluminantChart();
        GrayImage isoLin = new LinearLuminanceConverter().Convert(iso);
        GrayImage isoCp = new ContrastPreservingConverter().Convert(iso);
        double dLin = Math.Abs(isoLin[10, 10] - isoLin[90, 10]) * 255;
        double dCp = Math.Abs(isoCp[10, 10] - isoCp[90, 10]) * 255;
        Console.WriteLine(string.Format("   Differenz Rot/Grün: Luminanz linear {0:0.0}, Farbkontrast erhaltend {1:0.0} Stufen", dLin, dCp));
        Check(dLin < 4, "Luminanz linear: Rot und Grün fast gleich (erwartet)");
        Check(dCp > 40, "Farbkontrast erhaltend: Rot und Grün deutlich unterscheidbar");
        Check(Math.Abs(isoCp[50, 30] - 1f) < 0.002f, "Farbkontrast erhaltend: weißer Hintergrund bleibt weiß");

        Console.WriteLine("4) Quantisierung");
        var ramp = new GrayImage(1024, 4);
        for (int y = 0; y < 4; y++) for (int x = 0; x < 1024; x++) ramp[x, y] = x / 1023f;
        foreach (int bits in OutputOptions.SupportedBitDepths)
        {
            GrayPage p = Quantizer.Quantize(ramp, bits, QuantizationMode.Round);
            Check(p.Samples.Max() == p.MaxValue && p.Samples.Min() == 0, bits + " Bit: Werte 0 … " + p.MaxValue);
            Check(p.CountDistinctValues() == Math.Min(1 << bits, 1024), bits + " Bit: " + p.CountDistinctValues() + " Stufen genutzt");
        }
        var flat = new GrayImage(200, 200);
        for (int i = 0; i < flat.Pixels.Length; i++) flat.Pixels[i] = 0.4f;
        GrayPage d2 = Quantizer.Quantize(flat, 2, QuantizationMode.FloydSteinberg);
        double mean = d2.Samples.Average(v => (double)v) / 3.0;
        Check(Math.Abs(mean - 0.4) < 0.01, "2 Bit Floyd-Steinberg: mittlere Helligkeit 0,4 bleibt erhalten (ist " + mean.ToString("0.000") + ")");
        GrayPage r2 = Quantizer.Quantize(flat, 2, QuantizationMode.Round);
        Check(Math.Abs(r2.Samples.Average(v => (double)v) / 3.0 - 1 / 3.0) < 1e-6, "2 Bit Rundung: 0,4 → Stufe 1 (0,333)");

        Console.WriteLine("5) Klonen = Momentaufnahme");
        var mixer = new ChannelMixerConverter { Red = 80 };
        var clone = (ChannelMixerConverter)mixer.Clone();
        mixer.Red = 10;
        Check(clone.Red == 80, "Klon behält Parameter");

        Console.WriteLine("6) LZW-Rundlauf");
        var rnd = new Random(1);
        foreach (int len in new[] { 0, 1, 2, 300, 5000, 200000 })
        {
            var data = new byte[len];
            for (int i = 0; i < len; i++) data[i] = (byte)(i % 3 == 0 ? rnd.Next(256) : (i / 7) & 0xFF);
            byte[] enc = Lzw.Encode(data, 0, len);
            byte[] dec = Lzw.Decode(enc, len);
            Check(data.SequenceEqual(dec), "LZW " + len + " Byte: identisch (komprimiert " + enc.Length + " Byte)");
        }

        Console.WriteLine("7) TIFF schreiben und lesen (eigener Leser + Windows-WIC-Decoder als unabhängige Prüfung)");
        var testImg = MakeTestGray(301, 157);
        foreach (int bits in OutputOptions.SupportedBitDepths)
        {
            foreach (TiffCompression comp in new[] { TiffCompression.None, TiffCompression.Lzw })
            {
                var opts = new OutputOptions { BitDepth = bits, Compression = comp, Quantization = bits < 8 ? QuantizationMode.FloydSteinberg : QuantizationMode.Round };
                var pages = new List<GrayPage> { Quantizer.Quantize(testImg, opts), Quantizer.Quantize(MakeTestGray(64, 333), opts) };
                string label = opts.ToString();
                string tmp = Path.Combine(Path.GetTempPath(), "tiffgray_test_" + bits + "_" + comp + ".tif");
                TiffGrayWriter.Save(tmp, pages, opts);

                IList<GrayPage> back = TiffGrayReader.ReadAll(tmp);
                bool same = back.Count == 2 && Enumerable.Range(0, 2).All(i =>
                    back[i].Width == pages[i].Width && back[i].Height == pages[i].Height && back[i].BitDepth == bits &&
                    back[i].Samples.SequenceEqual(pages[i].Samples) && Math.Abs(back[i].DpiX - 150) < 0.01);
                Check(same, label + ": eigener Leser liefert identische Pixel und 150 dpi");

                string wic = CheckWithWic(tmp, pages);
                Check(wic == null, label + ": WIC-Decoder " + (wic ?? "liest identische Pixel"));
                File.Delete(tmp);
            }
        }

        Console.WriteLine("8) Ganze Testdatei");
        string colorTif = args.Length > 0 ? args[0]
            : Path.Combine("..", "..", "..", "..", "Testdaten", "Testdaten_10_Seiten_Farbe.tif");
        if (!File.Exists(colorTif))
        {
            Console.WriteLine("  übersprungen – Testdatei nicht gefunden: " + colorTif);
        }
        else
        {
            int pageCount;
            using (var doc = new TiffDocument(colorTif)) pageCount = doc.PageCount;
            var opts = new OutputOptions();
            ConversionResult res = TiffGrayscaleConversion.ConvertFile(colorTif, new LinearLuminanceConverter(), opts);
            Check(res.Pages.Count == pageCount, "Seitenzahl " + res.Pages.Count + " = " + pageCount);
            string outTif = Path.Combine(Path.GetTempPath(), "tiffgray_test_file.tif");
            res.SaveAsTiff(outTif);
            string wic = CheckWithWic(outTif, res.Pages);
            Check(wic == null, "Ausgabe mit WIC lesbar und identisch" + (wic == null ? "" : ": " + wic));
            Console.WriteLine(string.Format("   {0} Seiten in {1:0.0} s, Ausgabe {2:0.0} MB", res.Pages.Count, res.Duration.TotalSeconds,
                new FileInfo(outTif).Length / 1048576.0));
            File.Delete(outTif);
        }

        Console.WriteLine();
        Console.WriteLine(_failures == 0 ? "ALLE TESTS BESTANDEN" : _failures + " TEST(S) FEHLGESCHLAGEN");
        return _failures == 0 ? 0 : 1;
    }

    /// <summary>Liest die Datei mit dem Windows-Imaging-Component-Decoder und vergleicht die Pixel. null = in Ordnung.</summary>
    private static string CheckWithWic(string path, IList<GrayPage> expected)
    {
        try
        {
            using (var fs = File.OpenRead(path))
            {
                var dec = new TiffBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                if (dec.Frames.Count != expected.Count) return "Seitenzahl " + dec.Frames.Count + " statt " + expected.Count;
                for (int f = 0; f < dec.Frames.Count; f++)
                {
                    BitmapFrame frame = dec.Frames[f];
                    GrayPage exp = expected[f];
                    if (frame.PixelWidth != exp.Width || frame.PixelHeight != exp.Height) return "Größe falsch";
                    if (Math.Abs(frame.DpiX - exp.DpiX) > 0.5) return "DPI " + frame.DpiX;
                    // WIC liefert 2-Bit-Graustufen als Gray4 (Werte × 5); dann skaliert vergleichen
                    int bpp = frame.Format.BitsPerPixel, scale = 1;
                    if (bpp != exp.BitDepth)
                    {
                        if (exp.BitDepth == 2 && bpp == 4) scale = 5;
                        else return "Format " + frame.Format + " statt " + exp.BitDepth + " Bit";
                    }
                    int stride = (exp.Width * bpp + 7) / 8;
                    var buf = new byte[stride * exp.Height];
                    frame.CopyPixels(buf, stride, 0);
                    for (int y = 0; y < exp.Height; y++)
                    {
                        for (int x = 0; x < exp.Width; x++)
                        {
                            int v;
                            if (exp.BitDepth == 16) v = buf[y * stride + 2 * x] | (buf[y * stride + 2 * x + 1] << 8);
                            else if (exp.BitDepth == 8) v = buf[y * stride + x];
                            else
                            {
                                int per = 8 / bpp;
                                v = (buf[y * stride + x / per] >> (8 - bpp * (x % per + 1))) & ((1 << bpp) - 1);
                            }
                            if (v != exp.Samples[y * exp.Width + x] * scale)
                                return string.Format("Seite {0}, Pixel ({1},{2}): {3} statt {4}", f + 1, x, y, v, exp.Samples[y * exp.Width + x]);
                        }
                    }
                }
            }
            return null;
        }
        catch (Exception ex)
        {
            return "Fehler: " + ex.Message;
        }
    }

    /// <summary>Weiß, Schwarz, Grau 128, Rot, Grün, Blau.</summary>
    private static RgbImage MakeProbe()
    {
        var img = new RgbImage(6, 1);
        img.SetPixel(0, 0, 255, 255, 255);
        img.SetPixel(1, 0, 0, 0, 0);
        img.SetPixel(2, 0, 128, 128, 128);
        img.SetPixel(3, 0, 255, 0, 0);
        img.SetPixel(4, 0, 0, 255, 0);
        img.SetPixel(5, 0, 0, 0, 255);
        return img;
    }

    /// <summary>Links Rot, rechts Grün mit gleicher Leuchtdichte, dazwischen weiß.</summary>
    private static RgbImage MakeIsoluminantChart()
    {
        var img = new RgbImage(100, 60);
        for (int y = 0; y < 60; y++)
            for (int x = 0; x < 100; x++)
            {
                if (y < 20 && x < 30) img.SetPixel(x, y, 220, 40, 40);        // Rot
                else if (y < 20 && x >= 70) img.SetPixel(x, y, 0, 133, 0);    // Grün, gleiche Leuchtdichte
                else img.SetPixel(x, y, 255, 255, 255);
            }
        return img;
    }

    private static GrayImage MakeTestGray(int w, int h)
    {
        var g = new GrayImage(w, h) { DpiX = 150, DpiY = 150 };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                g[x, y] = (float)(0.5 + 0.5 * Math.Sin(x * 0.05) * Math.Cos(y * 0.031) * (x % 17 == 0 ? 0.2 : 1));
        return g;
    }
}
