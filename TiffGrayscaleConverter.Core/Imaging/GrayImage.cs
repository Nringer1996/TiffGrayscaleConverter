using System;

namespace TiffGrayscaleConverter.Core.Imaging
{
    /// <summary>
    /// Graustufenbild in Gleitkomma-Genauigkeit (0 = schwarz, 1 = weiß), gammakodiert wie sRGB.
    /// Zwischenformat zwischen Verfahren und Quantisierung: Erst bei der Ausgabe wird auf die
    /// gewünschte Bittiefe gerundet, daher geht bei 16 Bit keine Genauigkeit verloren.
    /// </summary>
    public sealed class GrayImage
    {
        public int Width { get; }
        public int Height { get; }

        /// <summary>Pixelwerte 0 … 1, Index = y * Width + x.</summary>
        public float[] Pixels { get; }

        public float DpiX { get; set; } = 96f;
        public float DpiY { get; set; } = 96f;

        public GrayImage(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            Width = width;
            Height = height;
            Pixels = new float[checked(width * height)];
        }

        public float this[int x, int y]
        {
            get { return Pixels[y * Width + x]; }
            set { Pixels[y * Width + x] = value; }
        }

        /// <summary>Histogramm mit <paramref name="bins"/> Klassen über 0 … 1.</summary>
        public int[] Histogram(int bins = 4096)
        {
            var hist = new int[bins];
            var p = Pixels;
            for (int i = 0; i < p.Length; i++)
            {
                int b = (int)(p[i] * (bins - 1) + 0.5f);
                hist[b < 0 ? 0 : b >= bins ? bins - 1 : b]++;
            }
            return hist;
        }
    }
}
