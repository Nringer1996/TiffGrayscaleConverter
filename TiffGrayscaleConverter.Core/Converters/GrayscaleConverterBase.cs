using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TiffGrayscaleConverter.Core.Imaging;

namespace TiffGrayscaleConverter.Core.Converters
{
    /// <summary>
    /// Basisklasse mit gemeinsamer Logik: Parameterbeschreibung, Klonen und optionale Nachbearbeitung
    /// (automatische Kontrastspreizung, Gamma). Abgeleitete Klassen setzen nur <see cref="ConvertCore"/> um.
    /// </summary>
    public abstract class GrayscaleConverterBase : IGrayscaleConverter
    {
        private double _clipPercent = 0.5;
        private double _gamma = 1.0;

        [Browsable(false)] public abstract string Name { get; }
        [Browsable(false)] public abstract string Description { get; }

        [Category("Nachbearbeitung"), DisplayName("Auto-Kontrast"), DefaultValue(false)]
        [Description("Spreizt den Helligkeitsumfang, sodass die dunkelsten Pixel schwarz und die hellsten weiß werden. " +
                     "Hilft bei flauen, zu hellen oder zu dunklen Vorlagen; verändert aber die originale Helligkeit.")]
        public bool AutoContrast { get; set; }

        [Category("Nachbearbeitung"), DisplayName("Auto-Kontrast: Beschnitt %"), DefaultValue(0.5)]
        [Description("Anteil der dunkelsten bzw. hellsten Pixel (in Prozent), die beim Auto-Kontrast auf Schwarz bzw. Weiß gesetzt werden (0 … 10).")]
        public double ClipPercent
        {
            get { return _clipPercent; }
            set
            {
                if (value < 0 || value > 10) throw new ArgumentOutOfRangeException(nameof(value), "Erlaubt: 0 … 10");
                _clipPercent = value;
            }
        }

        [Category("Nachbearbeitung"), DisplayName("Gamma"), DefaultValue(1.0)]
        [Description("Helligkeitskorrektur der Mitteltöne: < 1 dunkler, > 1 heller, 1 = unverändert (0,2 … 5).")]
        public double Gamma
        {
            get { return _gamma; }
            set
            {
                if (value < 0.2 || value > 5) throw new ArgumentOutOfRangeException(nameof(value), "Erlaubt: 0,2 … 5");
                _gamma = value;
            }
        }

        /// <summary>Eigentliche Umwandlung des Verfahrens (ohne Nachbearbeitung).</summary>
        protected abstract GrayImage ConvertCore(RgbImage image);

        public GrayImage Convert(RgbImage image)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            GrayImage gray = ConvertCore(image);
            gray.DpiX = image.DpiX;
            gray.DpiY = image.DpiY;
            if (AutoContrast) StretchContrast(gray, ClipPercent);
            if (Math.Abs(Gamma - 1.0) > 1e-9) ApplyGamma(gray, Gamma);
            return gray;
        }

        public IGrayscaleConverter Clone()
        {
            return (IGrayscaleConverter)MemberwiseClone();
        }

        public string DescribeParameters()
        {
            var parts = GetType()
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && IsBrowsable(p))
                .Where(p => !IsDefaultPostProcessing(p))
                .Select(p => DisplayName(p) + "=" + string.Format(CultureInfo.InvariantCulture, "{0}", p.GetValue(this)));
            string s = string.Join(", ", parts);
            return s.Length == 0 ? "Standard" : s;
        }

        public override string ToString()
        {
            return Name;
        }

        // ---------- Hilfsfunktionen ----------

        /// <summary>Wendet eine Pixelfunktion parallel auf alle Zeilen an.</summary>
        protected static GrayImage MapPixels(RgbImage image, Func<byte, byte, byte, float> toGray)
        {
            var gray = new GrayImage(image.Width, image.Height);
            int w = image.Width;
            byte[] r = image.R, g = image.G, b = image.B;
            float[] dst = gray.Pixels;
            Parallel.For(0, image.Height, y =>
            {
                int o = y * w;
                for (int i = o; i < o + w; i++) dst[i] = ColorMath.Clamp01(toGray(r[i], g[i], b[i]));
            });
            return gray;
        }

        /// <summary>
        /// Kontrastspreizung: Die dunkelsten bzw. hellsten <paramref name="clipPercent"/> Prozent der Pixel
        /// werden auf 0 bzw. 1 gesetzt, der Rest linear dazwischen verteilt.
        /// </summary>
        public static void StretchContrast(GrayImage gray, double clipPercent)
        {
            const int bins = 4096;
            int[] hist = gray.Histogram(bins);
            long clip = (long)(gray.Pixels.Length * clipPercent / 100.0);

            int lo = 0; long acc = 0;
            while (lo < bins - 1 && acc + hist[lo] <= clip) acc += hist[lo++];
            int hi = bins - 1; acc = 0;
            while (hi > 0 && acc + hist[hi] <= clip) acc += hist[hi--];
            if (hi - lo < bins / 25) return; // fast einfarbig: nicht verändern

            float low = lo / (float)(bins - 1), scale = (bins - 1) / (float)(hi - lo);
            var p = gray.Pixels;
            for (int i = 0; i < p.Length; i++) p[i] = ColorMath.Clamp01((p[i] - low) * scale);
        }

        /// <summary>Gammakorrektur: Wert^(1/gamma).</summary>
        public static void ApplyGamma(GrayImage gray, double gamma)
        {
            double inv = 1.0 / gamma;
            var p = gray.Pixels;
            for (int i = 0; i < p.Length; i++) p[i] = (float)Math.Pow(p[i], inv);
        }

        private bool IsDefaultPostProcessing(PropertyInfo p)
        {
            // Nachbearbeitung nur im Log erwähnen, wenn sie aktiv ist
            if (p.Name == nameof(ClipPercent)) return !AutoContrast;
            if (p.Name == nameof(AutoContrast)) return !AutoContrast;
            if (p.Name == nameof(Gamma)) return Math.Abs(Gamma - 1.0) < 1e-9;
            return false;
        }

        private static bool IsBrowsable(PropertyInfo p)
        {
            var attr = p.GetCustomAttribute<BrowsableAttribute>();
            return attr == null || attr.Browsable;
        }

        private static string DisplayName(PropertyInfo p)
        {
            var attr = p.GetCustomAttribute<DisplayNameAttribute>();
            return attr != null ? attr.DisplayName : p.Name;
        }
    }

    /// <summary>
    /// Basis für Verfahren, bei denen jeder Grauwert nur vom Farbwert desselben Pixels abhängt.
    /// </summary>
    public abstract class PixelGrayscaleConverter : GrayscaleConverterBase
    {
        /// <summary>Grauwert (0 … 1) für einen sRGB-Farbwert.</summary>
        public abstract float ToGray(byte r, byte g, byte b);

        protected override GrayImage ConvertCore(RgbImage image)
        {
            return MapPixels(image, ToGray);
        }
    }
}
