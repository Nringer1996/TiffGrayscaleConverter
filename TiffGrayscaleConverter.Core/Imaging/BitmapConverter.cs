using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TiffGrayscaleConverter.Core.Imaging
{
    /// <summary>Umwandlung von System.Drawing.Bitmap in <see cref="RgbImage"/>.</summary>
    public static class BitmapConverter
    {
        /// <summary>
        /// Liest ein beliebiges Bitmap als RGB (8 Bit je Kanal). Transparente Bereiche werden auf Weiß verrechnet.
        /// Die Auflösung wird übernommen.
        /// </summary>
        public static RgbImage ToRgb(Bitmap source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            int w = source.Width, h = source.Height;
            var img = new RgbImage(w, h)
            {
                DpiX = source.HorizontalResolution > 0 ? source.HorizontalResolution : 96f,
                DpiY = source.VerticalResolution > 0 ? source.VerticalResolution : 96f,
            };
            BitmapData data = source.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[w * 4];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    int o = y * w;
                    for (int x = 0, i = 0; x < w; x++, i += 4)
                    {
                        // Speicherreihenfolge bei 32bppArgb: B, G, R, A
                        int b = row[i], g = row[i + 1], r = row[i + 2], a = row[i + 3];
                        if (a < 255)
                        {
                            r = (r * a + 255 * (255 - a) + 127) / 255;
                            g = (g * a + 255 * (255 - a) + 127) / 255;
                            b = (b * a + 255 * (255 - a) + 127) / 255;
                        }
                        img.R[o + x] = (byte)r;
                        img.G[o + x] = (byte)g;
                        img.B[o + x] = (byte)b;
                    }
                }
            }
            finally
            {
                source.UnlockBits(data);
            }
            return img;
        }
    }
}
