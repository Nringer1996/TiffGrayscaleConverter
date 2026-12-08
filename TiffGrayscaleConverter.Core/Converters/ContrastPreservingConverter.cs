using System;
using System.ComponentModel;
using System.Threading.Tasks;
using TiffGrayscaleConverter.Core.Imaging;

namespace TiffGrayscaleConverter.Core.Converters
{
    /// <summary>
    /// Farbkontrast erhaltende Umwandlung (angelehnt an „Decolorize“ von Grundland und Dodgson, 2007).
    ///
    /// Problem: Farben mit gleicher Helligkeit, aber unterschiedlichem Farbton (z. B. Rot und Grün in einem
    /// Diagramm) werden bei allen Helligkeitsverfahren zum selben Grau.
    ///
    /// Vorgehen:
    /// 1. Jedes Pixel wird nach CIELAB umgerechnet (a*/b* = Farbe); Basis ist die sRGB-kodierte Leuchtdichte.
    /// 2. Aus zufälligen Pixelpaaren wird die Hauptachse der Farbunterschiede im Bild bestimmt
    ///    (Hauptkomponente der a*/b*-Differenzen). Die Richtung wird so gewählt, dass sie möglichst
    ///    mit den Helligkeitsunterschieden übereinstimmt, damit Helligkeitsverläufe nicht umkippen.
    /// 3. Die Farbe jedes Pixels wird auf diese Achse projiziert und abgeschwächt zur Helligkeit addiert.
    ///    Der Zuschlag wird mit dem verbleibenden Spielraum bis Schwarz bzw. Weiß skaliert, daher bleiben
    ///    Weiß, Schwarz und alle unbunten Grautöne exakt erhalten.
    /// Das Ergebnis ist deterministisch (fester Zufallsstartwert).
    /// </summary>
    public sealed class ContrastPreservingConverter : GrayscaleConverterBase
    {
        private double _strength = 0.5;
        private int _neighborhood;

        public override string Name => "Farbkontrast erhaltend (Decolorize)";

        public override string Description =>
            "Leuchtdichte (wie „Luminanz linear“) plus ein Zuschlag aus der Farbe entlang der im Bild vorherrschenden Farbachse " +
            "(nach Grundland & Dodgson). Gleich helle, aber verschiedenfarbige Flächen (Diagramme, Ampelfarben, " +
            "Markierungen) bleiben unterscheidbar. Weiß, Schwarz und Grautöne bleiben unverändert. " +
            "Bei Fotos können bunte Flächen heller oder dunkler wirken als im Original.";

        [Category("Verfahren"), DisplayName("Stärke"), DefaultValue(0.5)]
        [Description("Wie stark Farbunterschiede in Helligkeitsunterschiede übersetzt werden (0 = reine Leuchtdichte, 1 = maximal).")]
        public double Strength
        {
            get { return _strength; }
            set
            {
                if (value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value), "Erlaubt: 0 … 1");
                _strength = value;
            }
        }

        [Category("Verfahren"), DisplayName("Nachbarschaft (px)"), DefaultValue(0)]
        [Description("Typischer Abstand der verglichenen Pixelpaare in Pixeln. 0 = automatisch (Wurzel aus 2 × kürzere Bildseite).")]
        public int Neighborhood
        {
            get { return _neighborhood; }
            set
            {
                if (value < 0 || value > 5000) throw new ArgumentOutOfRangeException(nameof(value), "Erlaubt: 0 … 5000");
                _neighborhood = value;
            }
        }

        protected override GrayImage ConvertCore(RgbImage image)
        {
            int w = image.Width, h = image.Height, n = image.PixelCount;
            var lightness = new float[n];
            var aStar = new float[n];
            var bStar = new float[n];
            ToLab(image, lightness, aStar, bStar);

            double e1, e2;
            PredominantAxis(w, h, lightness, aStar, bStar, out e1, out e2);

            var gray = new GrayImage(w, h);
            float[] dst = gray.Pixels;
            float strength = (float)_strength, fe1 = (float)e1, fe2 = (float)e2;
            Parallel.For(0, h, y =>
            {
                for (int i = y * w, end = i + w; i < end; i++)
                {
                    float l = lightness[i];
                    // Projektion der Farbe auf die Hauptachse, ca. -1 … 1
                    float c = (aStar[i] * fe1 + bStar[i] * fe2) / 100f;
                    if (c > 1f) c = 1f; else if (c < -1f) c = -1f;
                    float room = c > 0 ? 1f - l : l;   // Spielraum bis Weiß bzw. Schwarz
                    dst[i] = ColorMath.Clamp01(l + strength * c * room);
                }
            });
            return gray;
        }

        /// <summary>sRGB → Leuchtdichte (sRGB-kodiert, 0 … 1) und CIELAB a*/b* (D65, Lab-Einheiten).</summary>
        private static void ToLab(RgbImage image, float[] lightness, float[] aStar, float[] bStar)
        {
            float[] lin = ColorMath.SrgbToLinearLut;
            int w = image.Width;
            Parallel.For(0, image.Height, y =>
            {
                for (int i = y * w, end = i + w; i < end; i++)
                {
                    double r = lin[image.R[i]], g = lin[image.G[i]], b = lin[image.B[i]];
                    // sRGB (D65) → XYZ, normiert auf den Weißpunkt
                    double x = (0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047;
                    double yy = 0.2126729 * r + 0.7151522 * g + 0.0721750 * b;
                    double z = (0.0193339 * r + 0.1191920 * g + 0.9503041 * b) / 1.08883;
                    double fx = F(x), fy = F(yy), fz = F(z);
                    // Basis-Helligkeit: Leuchtdichte, sRGB-kodiert (Grautöne bleiben exakt erhalten)
                    lightness[i] = (float)ColorMath.LinearToSrgb(yy);
                    aStar[i] = (float)(500.0 * (fx - fy));
                    bStar[i] = (float)(200.0 * (fy - fz));
                }
            });
        }

        private static double F(double t)
        {
            const double eps = 216.0 / 24389.0, kappa = 24389.0 / 27.0;
            return t > eps ? Math.Pow(t, 1.0 / 3.0) : (kappa * t + 16.0) / 116.0;
        }

        /// <summary>
        /// Hauptachse der Farbunterschiede aus Pixelpaaren (Hauptkomponente der Kovarianz von Δa*, Δb*).
        /// </summary>
        private void PredominantAxis(int w, int h, float[] l, float[] a, float[] b, out double e1, out double e2)
        {
            double sigma = _neighborhood > 0 ? _neighborhood : Math.Sqrt(2.0 * Math.Min(w, h));
            var rnd = new Random(20071);
            // Etwa 200 000 Stichproben unabhängig von der Bildgröße
            int step = Math.Max(1, (int)Math.Sqrt((double)w * h / 200000.0));
            double saa = 0, sab = 0, sbb = 0;

            for (int y = 0; y < h; y += step)
            {
                for (int x = 0; x < w; x += step)
                {
                    int x2 = x + (int)Math.Round(Gauss(rnd) * sigma);
                    int y2 = y + (int)Math.Round(Gauss(rnd) * sigma);
                    if (x2 < 0 || y2 < 0 || x2 >= w || y2 >= h) continue;
                    int i = y * w + x, j = y2 * w + x2;
                    double da = a[i] - a[j], db = b[i] - b[j];
                    saa += da * da; sab += da * db; sbb += db * db;
                }
            }

            // Größter Eigenvektor der symmetrischen 2×2-Matrix [[saa, sab], [sab, sbb]]
            if (saa + sbb < 1e-9)
            {
                e1 = 1; e2 = 0;   // praktisch unbunt: Achse spielt keine Rolle
                return;
            }
            double angle = 0.5 * Math.Atan2(2 * sab, saa - sbb);
            e1 = Math.Cos(angle);
            e2 = Math.Sin(angle);

            // Richtung so wählen, dass Farbunterschiede möglichst mit Helligkeitsunterschieden übereinstimmen
            double agreement = 0;
            rnd = new Random(20072);
            for (int y = 0; y < h; y += step)
            {
                for (int x = 0; x < w; x += step)
                {
                    int x2 = x + (int)Math.Round(Gauss(rnd) * sigma);
                    int y2 = y + (int)Math.Round(Gauss(rnd) * sigma);
                    if (x2 < 0 || y2 < 0 || x2 >= w || y2 >= h) continue;
                    int i = y * w + x, j = y2 * w + x2;
                    double dc = (a[i] - a[j]) * e1 + (b[i] - b[j]) * e2;
                    agreement += (l[i] - l[j]) * dc;
                }
            }
            // Keine eindeutige Tendenz: warme Farben (Rot/Gelb) heller darstellen
            if (Math.Abs(agreement) < 1e-6) agreement = e1 + e2;
            if (agreement < 0) { e1 = -e1; e2 = -e2; }
        }

        private static double Gauss(Random rnd)
        {
            // Box-Muller
            double u1 = 1.0 - rnd.NextDouble(), u2 = rnd.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }
    }
}
