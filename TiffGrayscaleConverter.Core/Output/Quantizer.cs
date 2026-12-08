using System;
using TiffGrayscaleConverter.Core.Imaging;

namespace TiffGrayscaleConverter.Core.Output
{
    /// <summary>
    /// Bildet ein Gleitkomma-Graustufenbild auf die Ausgabe-Bittiefe ab (2, 4, 8 oder 16 Bit).
    /// </summary>
    public static class Quantizer
    {
        public static GrayPage Quantize(GrayImage image, int bitDepth, QuantizationMode mode)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            if (Array.IndexOf(OutputOptions.SupportedBitDepths, bitDepth) < 0)
                throw new ArgumentOutOfRangeException(nameof(bitDepth), "Erlaubt sind 2, 4, 8 und 16 Bit.");

            int max = (1 << bitDepth) - 1;
            var samples = new ushort[image.Pixels.Length];
            if (mode == QuantizationMode.FloydSteinberg) Dither(image, max, samples);
            else Round(image, max, samples);
            return new GrayPage(image.Width, image.Height, bitDepth, samples, image.DpiX, image.DpiY);
        }

        public static GrayPage Quantize(GrayImage image, OutputOptions options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            return Quantize(image, options.BitDepth, options.Quantization);
        }

        private static void Round(GrayImage image, int max, ushort[] samples)
        {
            float[] p = image.Pixels;
            for (int i = 0; i < p.Length; i++)
            {
                int v = (int)(p[i] * max + 0.5f);
                samples[i] = (ushort)(v < 0 ? 0 : v > max ? max : v);
            }
        }

        /// <summary>
        /// Floyd-Steinberg-Fehlerdiffusion in Serpentinen-Reihenfolge (vermeidet Richtungsmuster).
        /// Rechnet in Einheiten der Ausgabestufen.
        /// </summary>
        private static void Dither(GrayImage image, int max, ushort[] samples)
        {
            int w = image.Width, h = image.Height;
            float[] p = image.Pixels;
            var cur = new float[w + 2];
            var next = new float[w + 2];
            for (int y = 0; y < h; y++)
            {
                Array.Clear(next, 0, next.Length);
                bool ltr = (y & 1) == 0;
                int o = y * w;
                for (int k = 0; k < w; k++)
                {
                    int x = ltr ? k : w - 1 - k;
                    int dir = ltr ? 1 : -1;
                    float want = p[o + x] * max + cur[x + 1];
                    int q = (int)(want + 0.5f);
                    if (q < 0) q = 0; else if (q > max) q = max;
                    samples[o + x] = (ushort)q;
                    float err = want - q;
                    cur[x + 1 + dir] += err * 7f / 16f;
                    next[x + 1 - dir] += err * 3f / 16f;
                    next[x + 1] += err * 5f / 16f;
                    next[x + 1 + dir] += err * 1f / 16f;
                }
                var t = cur; cur = next; next = t;
            }
        }
    }
}
