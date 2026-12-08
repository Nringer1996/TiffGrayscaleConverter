using System;

namespace TiffGrayscaleConverter.Core.Imaging
{
    /// <summary>
    /// Farbmetrische Hilfsfunktionen (sRGB-Gammakurve, CIE L*).
    /// Alle Werte sind auf 0 … 1 normiert.
    /// </summary>
    public static class ColorMath
    {
        /// <summary>sRGB-kodierter 8-Bit-Wert → lineares Licht (0 … 1).</summary>
        public static readonly float[] SrgbToLinearLut = BuildSrgbToLinear();

        /// <summary>8-Bit-Wert → 0 … 1.</summary>
        public static readonly float[] ByteToUnitLut = BuildByteToUnit();

        /// <summary>sRGB-Dekodierung (gammakodiert → linear).</summary>
        public static double SrgbToLinear(double v)
        {
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        /// <summary>sRGB-Kodierung (linear → gammakodiert).</summary>
        public static double LinearToSrgb(double v)
        {
            if (v <= 0) return 0;
            if (v >= 1) return 1;
            return v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1.0 / 2.4) - 0.055;
        }

        /// <summary>Relative Leuchtdichte Y (0 … 1) → CIE L* (0 … 100).</summary>
        public static double LuminanceToLStar(double y)
        {
            const double eps = 216.0 / 24389.0, kappa = 24389.0 / 27.0;
            if (y <= 0) return 0;
            return y <= eps ? y * kappa : 116.0 * Math.Pow(y, 1.0 / 3.0) - 16.0;
        }

        /// <summary>Begrenzt auf 0 … 1.</summary>
        public static float Clamp01(float v)
        {
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }

        private static float[] BuildSrgbToLinear()
        {
            var lut = new float[256];
            for (int i = 0; i < 256; i++) lut[i] = (float)SrgbToLinear(i / 255.0);
            return lut;
        }

        private static float[] BuildByteToUnit()
        {
            var lut = new float[256];
            for (int i = 0; i < 256; i++) lut[i] = i / 255f;
            return lut;
        }
    }
}
