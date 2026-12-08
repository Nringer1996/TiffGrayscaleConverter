using System;
using TiffGrayscaleConverter.Core.Imaging;

namespace TiffGrayscaleConverter.Core.Converters
{
    /// <summary>
    /// Farbmetrisch korrekte Luminanz: sRGB wird linearisiert, mit den BT.709-/sRGB-Gewichten zur
    /// relativen Leuchtdichte Y verrechnet und wieder sRGB-kodiert. Ein Grauwert hat damit dieselbe
    /// physikalische Helligkeit wie die Originalfarbe.
    /// </summary>
    public sealed class LinearLuminanceConverter : PixelGrayscaleConverter
    {
        public override string Name => "Luminanz linear (sRGB/BT.709)";

        public override string Description =>
            "Farbmetrisch korrekt: Die Farben werden ins lineare Licht umgerechnet, mit 21 % Rot, 72 % Grün und 7 % Blau " +
            "gewichtet und wieder gammakodiert. Grauwert und Farbe haben dieselbe Leuchtdichte. " +
            "Empfohlener Standard für Fotos und gemischte Dokumente.";

        public override float ToGray(byte r, byte g, byte b)
        {
            float[] lin = ColorMath.SrgbToLinearLut;
            double y = 0.2126 * lin[r] + 0.7152 * lin[g] + 0.0722 * lin[b];
            return (float)ColorMath.LinearToSrgb(y);
        }
    }

    /// <summary>Klassische Luma nach ITU-R BT.601 auf gammakodierten Werten (wie viele Programme).</summary>
    public sealed class Bt601LumaConverter : PixelGrayscaleConverter
    {
        public override string Name => "Luma BT.601 (klassisch)";

        public override string Description =>
            "Klassische Formel 0,299 R + 0,587 G + 0,114 B auf den gammakodierten Werten (Fernsehnorm, JPEG, " +
            "Standard in vielen Programmen). Schnell und vertraut; gesättigte Rot- und Blautöne werden etwas heller " +
            "als in der farbmetrisch korrekten Variante.";

        public override float ToGray(byte r, byte g, byte b)
        {
            return (0.299f * r + 0.587f * g + 0.114f * b) / 255f;
        }
    }

    /// <summary>Luma nach ITU-R BT.709 auf gammakodierten Werten.</summary>
    public sealed class Bt709LumaConverter : PixelGrayscaleConverter
    {
        public override string Name => "Luma BT.709 (HDTV)";

        public override string Description =>
            "HDTV-Gewichtung 0,2126 R + 0,7152 G + 0,0722 B, aber auf den gammakodierten Werten. " +
            "Grün dominiert stärker, Rot und Blau werden dunkler als bei BT.601.";

        public override float ToGray(byte r, byte g, byte b)
        {
            return (0.2126f * r + 0.7152f * g + 0.0722f * b) / 255f;
        }
    }

    /// <summary>Helligkeit L* aus CIELAB, linear auf 0 … 1 abgebildet (wahrnehmungsgleichmäßig).</summary>
    public sealed class CieLightnessConverter : PixelGrayscaleConverter
    {
        public override string Name => "CIE L* (Lab-Helligkeit)";

        public override string Description =>
            "Helligkeit L* des CIELAB-Farbraums: Gleiche Wertabstände entsprechen gleich empfundenen Helligkeitsstufen. " +
            "Da L* direkt als Grauwert gespeichert wird, erscheinen Mitteltöne heller als bei „Luminanz linear“ " +
            "(Grau 128 → 137), Schatten werden aufgehellt. Gut für dunkle Vorlagen und als Basis für den Druck.";

        public override float ToGray(byte r, byte g, byte b)
        {
            float[] lin = ColorMath.SrgbToLinearLut;
            double y = 0.2126 * lin[r] + 0.7152 * lin[g] + 0.0722 * lin[b];
            return (float)(ColorMath.LuminanceToLStar(y) / 100.0);
        }
    }

    /// <summary>Arithmetischer Mittelwert der drei Kanäle.</summary>
    public sealed class AverageConverter : PixelGrayscaleConverter
    {
        public override string Name => "Mittelwert (R+G+B)/3";

        public override string Description =>
            "Einfacher Mittelwert der drei Kanäle, ohne Berücksichtigung der Helligkeitsempfindung. " +
            "Blau wirkt zu hell, Grün zu dunkel. Vor allem als Vergleich gedacht.";

        public override float ToGray(byte r, byte g, byte b)
        {
            return (r + g + b) / 765f;
        }
    }

    /// <summary>HSL-Helligkeit (Entsättigung): (max + min) / 2.</summary>
    public sealed class DesaturateConverter : PixelGrayscaleConverter
    {
        public override string Name => "Entsättigung HSL (max+min)/2";

        public override string Description =>
            "Helligkeit des HSL-Modells: Mittelwert aus hellstem und dunkelstem Kanal („Entsättigen“ in vielen " +
            "Bildprogrammen). Reine Farben werden alle zu mittlerem Grau, daher kontrastarm bei bunten Vorlagen. " +
            "Vor allem als Vergleich gedacht.";

        public override float ToGray(byte r, byte g, byte b)
        {
            int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            return (max + min) / 510f;
        }
    }
}
