using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TiffGrayscaleConverter.Core.Imaging
{
    /// <summary>
    /// Fertige Graustufenseite in der Ausgabe-Bittiefe (2, 4, 8 oder 16 Bit).
    /// Die Werte liegen zwischen 0 (schwarz) und <see cref="MaxValue"/> (weiß).
    /// So wird die Seite auch gespeichert, die Anzeige zeigt also genau das gespeicherte Ergebnis.
    /// </summary>
    public sealed class GrayPage
    {
        public GrayPage(int width, int height, int bitDepth, ushort[] samples, float dpiX, float dpiY)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            if (bitDepth != 2 && bitDepth != 4 && bitDepth != 8 && bitDepth != 16)
                throw new ArgumentOutOfRangeException(nameof(bitDepth), "Erlaubt sind 2, 4, 8 und 16 Bit.");
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            if (samples.Length != width * height) throw new ArgumentException("Pixelanzahl passt nicht zur Bildgröße.", nameof(samples));
            Width = width; Height = height; BitDepth = bitDepth; Samples = samples;
            DpiX = dpiX > 0 ? dpiX : 96f;
            DpiY = dpiY > 0 ? dpiY : 96f;
        }

        public int Width { get; }
        public int Height { get; }
        public int BitDepth { get; }

        /// <summary>Werte 0 … MaxValue, Index = y * Width + x.</summary>
        public ushort[] Samples { get; }

        public float DpiX { get; }
        public float DpiY { get; }

        /// <summary>Größter Wert (= weiß), z. B. 255 bei 8 Bit.</summary>
        public int MaxValue => (1 << BitDepth) - 1;

        /// <summary>Anzahl unterschiedlicher Grauwerte, die tatsächlich vorkommen.</summary>
        public int CountDistinctValues()
        {
            var seen = new bool[MaxValue + 1];
            int n = 0;
            foreach (ushort v in Samples) if (!seen[v]) { seen[v] = true; n++; }
            return n;
        }

        /// <summary>
        /// Erzeugt ein 8-Bit-Bitmap mit Graupalette zur Anzeige. Bei 16 Bit wird für die Anzeige
        /// auf 8 Bit gerundet (Bildschirme zeigen ohnehin nur 8 Bit). Der Aufrufer gibt das Bitmap frei.
        /// </summary>
        public Bitmap ToBitmap()
        {
            var bmp = new Bitmap(Width, Height, PixelFormat.Format8bppIndexed);
            ColorPalette pal = bmp.Palette;
            for (int i = 0; i < 256; i++) pal.Entries[i] = Color.FromArgb(i, i, i);
            bmp.Palette = pal;
            bmp.SetResolution(DpiX, DpiY);

            var lut = new byte[MaxValue + 1];
            for (int v = 0; v <= MaxValue; v++) lut[v] = (byte)((v * 255 + MaxValue / 2) / MaxValue);

            BitmapData data = bmp.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            try
            {
                var row = new byte[Width];
                for (int y = 0; y < Height; y++)
                {
                    int o = y * Width;
                    for (int x = 0; x < Width; x++) row[x] = lut[Samples[o + x]];
                    Marshal.Copy(row, 0, IntPtr.Add(data.Scan0, y * data.Stride), Width);
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return bmp;
        }
    }
}
