using System;

namespace TiffGrayscaleConverter.Core.Imaging
{
    /// <summary>
    /// Farbbild mit 8 Bit je Kanal (sRGB-kodiert), getrennte Kanäle, zeilenweise ohne Padding.
    /// Eingabeformat aller Graustufenverfahren. Transparenz ist bereits auf Weiß verrechnet.
    /// </summary>
    public sealed class RgbImage
    {
        public int Width { get; }
        public int Height { get; }

        /// <summary>Kanäle, Index = y * Width + x.</summary>
        public byte[] R { get; }
        public byte[] G { get; }
        public byte[] B { get; }

        /// <summary>Auflösung in dpi (für die Ausgabe).</summary>
        public float DpiX { get; set; } = 96f;
        public float DpiY { get; set; } = 96f;

        public RgbImage(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            Width = width;
            Height = height;
            int n = checked(width * height);
            R = new byte[n];
            G = new byte[n];
            B = new byte[n];
        }

        public int PixelCount => R.Length;

        /// <summary>Setzt ein Pixel (vor allem für Tests).</summary>
        public void SetPixel(int x, int y, byte r, byte g, byte b)
        {
            int i = y * Width + x;
            R[i] = r; G[i] = g; B[i] = b;
        }
    }
}
