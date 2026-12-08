using System;
using System.Collections.Generic;
using System.IO;
using TiffGrayscaleConverter.Core.Imaging;

namespace TiffGrayscaleConverter.Core.Tiff
{
    /// <summary>
    /// Liest Graustufen-TIFFs (1 Kanal, 2/4/8/16 Bit, unkomprimiert oder LZW, mit/ohne Prädiktor,
    /// BlackIsZero oder WhiteIsZero) verlustfrei in <see cref="GrayPage"/>-Objekte.
    /// Gegenstück zu <see cref="TiffGrayWriter"/>; GDI+ kann 16-Bit-Graustufen nicht verlustfrei lesen.
    /// </summary>
    public static class TiffGrayReader
    {
        public static IList<GrayPage> ReadAll(string filePath)
        {
            return ReadAll(File.ReadAllBytes(filePath));
        }

        public static IList<GrayPage> ReadAll(byte[] file)
        {
            if (file.Length < 8) throw new InvalidDataException("Keine TIFF-Datei.");
            bool le = file[0] == 'I' && file[1] == 'I';
            if (!le && !(file[0] == 'M' && file[1] == 'M')) throw new InvalidDataException("Keine TIFF-Datei.");
            var r = new Reader(file, le);
            if (r.U16(2) != 42) throw new InvalidDataException("Keine TIFF-Datei (Kennung ≠ 42).");

            var pages = new List<GrayPage>();
            uint ifd = r.U32(4);
            var visited = new HashSet<uint>();
            while (ifd != 0 && visited.Add(ifd))
            {
                pages.Add(ReadPage(r, ifd, out ifd));
            }
            return pages;
        }

        private static GrayPage ReadPage(Reader r, uint ifd, out uint next)
        {
            int n = r.U16(ifd);
            var tags = new Dictionary<int, uint[]>();
            var rationals = new Dictionary<int, double>();
            for (int i = 0; i < n; i++)
            {
                uint e = ifd + 2 + (uint)(12 * i);
                int tag = r.U16(e), type = r.U16(e + 2);
                uint count = r.U32(e + 4);
                uint size = type == 3 ? 2u : type == 4 ? 4u : type == 5 ? 8u : 1u;
                uint valuePos = size * count <= 4 ? e + 8 : r.U32(e + 8);
                if (type == 3 || type == 4)
                {
                    var values = new uint[count];
                    for (uint k = 0; k < count; k++)
                        values[k] = type == 3 ? (uint)r.U16(valuePos + 2 * k) : r.U32(valuePos + 4 * k);
                    tags[tag] = values;
                }
                else if (type == 5)
                {
                    uint den = r.U32(valuePos + 4);
                    rationals[tag] = den == 0 ? 0 : r.U32(valuePos) / (double)den;
                }
            }
            next = r.U32(ifd + 2 + (uint)(12 * n));

            int width = (int)Get(tags, 256, 0), height = (int)Get(tags, 257, 0);
            int bits = (int)Get(tags, 258, 1);
            int compression = (int)Get(tags, 259, 1);
            int photometric = (int)Get(tags, 262, 1);
            int spp = (int)Get(tags, 277, 1);
            int rowsPerStrip = (int)Math.Min(Get(tags, 278, uint.MaxValue), (uint)height);
            int predictor = (int)Get(tags, 317, 1);
            if (spp != 1 || (photometric != 0 && photometric != 1))
                throw new NotSupportedException("Nur einkanalige Graustufen-TIFFs werden unterstützt.");
            if (compression != 1 && compression != 5)
                throw new NotSupportedException("Kompression " + compression + " wird nicht unterstützt.");
            if (!tags.ContainsKey(273) || !tags.ContainsKey(279)) throw new InvalidDataException("Streifeninformationen fehlen.");

            uint[] offsets = tags[273], counts = tags[279];
            int rowBytes = TiffGrayWriter.RowBytes(width, bits);
            var samples = new ushort[width * height];
            int max = (1 << bits) - 1;

            for (int s = 0; s < offsets.Length; s++)
            {
                int y0 = s * rowsPerStrip;
                if (y0 >= height) break;
                int rows = Math.Min(rowsPerStrip, height - y0);
                var data = new byte[counts[s]];
                Buffer.BlockCopy(r.Data, (int)offsets[s], data, 0, data.Length);
                byte[] raw = compression == 5 ? Lzw.Decode(data, rows * rowBytes) : data;

                for (int row = 0; row < rows; row++)
                {
                    int src = row * rowBytes, dst = (y0 + row) * width;
                    for (int x = 0; x < width; x++)
                    {
                        int v;
                        if (bits == 16)
                        {
                            int b0 = raw[src + 2 * x], b1 = raw[src + 2 * x + 1];
                            v = r.LittleEndian ? b0 | (b1 << 8) : (b0 << 8) | b1;
                        }
                        else if (bits == 8) v = raw[src + x];
                        else
                        {
                            int perByte = 8 / bits;
                            int shift = 8 - bits * (x % perByte + 1);
                            v = (raw[src + x / perByte] >> shift) & max;
                        }
                        if (predictor == 2 && x > 0) v = (v + samples[dst + x - 1]) & max;
                        samples[dst + x] = (ushort)v;
                    }
                }
            }

            if (photometric == 0)
                for (int i = 0; i < samples.Length; i++) samples[i] = (ushort)(max - samples[i]);

            double dpiX, dpiY;
            rationals.TryGetValue(282, out dpiX);
            rationals.TryGetValue(283, out dpiY);
            if (Get(tags, 296, 2) == 3) { dpiX *= 2.54; dpiY *= 2.54; }
            return new GrayPage(width, height, bits, samples, (float)dpiX, (float)dpiY);
        }

        private static uint Get(Dictionary<int, uint[]> tags, int tag, uint fallback)
        {
            uint[] v;
            return tags.TryGetValue(tag, out v) && v.Length > 0 ? v[0] : fallback;
        }

        private sealed class Reader
        {
            public readonly byte[] Data;
            public readonly bool LittleEndian;

            public Reader(byte[] data, bool le) { Data = data; LittleEndian = le; }

            public int U16(uint pos)
            {
                return LittleEndian ? Data[pos] | (Data[pos + 1] << 8) : (Data[pos] << 8) | Data[pos + 1];
            }

            public uint U32(uint pos)
            {
                return LittleEndian
                    ? (uint)(Data[pos] | (Data[pos + 1] << 8) | (Data[pos + 2] << 16) | (Data[pos + 3] << 24))
                    : (uint)((Data[pos] << 24) | (Data[pos + 1] << 16) | (Data[pos + 2] << 8) | Data[pos + 3]);
            }
        }
    }
}
