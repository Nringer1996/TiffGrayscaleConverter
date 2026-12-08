using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TiffGrayscaleConverter.Core.Imaging;
using TiffGrayscaleConverter.Core.Output;

namespace TiffGrayscaleConverter.Core.Tiff
{
    /// <summary>
    /// Schreibt Graustufenseiten als mehrseitige TIFF-Datei (Photometric BlackIsZero, 2/4/8/16 Bit,
    /// unkomprimiert oder LZW, optional mit horizontalem Prädiktor). Eigene, rein verwaltete Implementierung:
    /// GDI+ kann weder 2/4/16-Bit-Graustufen noch Graustufen-LZW zuverlässig schreiben.
    /// Byte-Reihenfolge Little Endian („II“), Auflösung (DPI) jeder Seite bleibt erhalten.
    /// </summary>
    public static class TiffGrayWriter
    {
        private const ushort TypeAscii = 2, TypeShort = 3, TypeLong = 4, TypeRational = 5;
        private const int TargetStripBytes = 64 * 1024;

        /// <summary>Speichert die Seiten in eine Datei (zuerst in eine temporäre Datei, dann umbenennen).</summary>
        public static void Save(string filePath, IList<GrayPage> pages, OutputOptions options)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentNullException(nameof(filePath));
            string tmp = filePath + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            {
                Write(fs, pages, options);
            }
            if (File.Exists(filePath)) File.Delete(filePath);
            File.Move(tmp, filePath);
        }

        /// <summary>Schreibt die TIFF-Daten in einen beliebigen (beschreib- und positionierbaren) Stream.</summary>
        public static void Write(Stream output, IList<GrayPage> pages, OutputOptions options)
        {
            if (pages == null || pages.Count == 0) throw new ArgumentException("Keine Seiten zum Speichern.", nameof(pages));
            if (options == null) options = new OutputOptions();

            var bw = new BinaryWriter(output); // Little Endian
            bw.Write((byte)'I'); bw.Write((byte)'I'); bw.Write((ushort)42);
            long nextIfdPointer = output.Position;
            bw.Write(0u);

            for (int p = 0; p < pages.Count; p++)
            {
                GrayPage page = pages[p];
                bool lzw = options.Compression == TiffCompression.Lzw;
                bool predictor = lzw && options.UsePredictor && page.BitDepth >= 8;

                // --- Bilddaten in Streifen ---
                int rowBytes = RowBytes(page.Width, page.BitDepth);
                int rowsPerStrip = Math.Max(1, Math.Min(page.Height, TargetStripBytes / Math.Max(1, rowBytes)));
                int stripCount = (page.Height + rowsPerStrip - 1) / rowsPerStrip;
                var stripOffsets = new uint[stripCount];
                var stripCounts = new uint[stripCount];
                for (int s = 0; s < stripCount; s++)
                {
                    int y0 = s * rowsPerStrip, rows = Math.Min(rowsPerStrip, page.Height - y0);
                    byte[] raw = PackRows(page, y0, rows, rowBytes, predictor);
                    byte[] data = lzw ? Lzw.Encode(raw, 0, raw.Length) : raw;
                    stripOffsets[s] = (uint)output.Position;
                    stripCounts[s] = (uint)data.Length;
                    bw.Write(data);
                    Align(bw);
                }

                // --- IFD-Einträge (aufsteigend nach Tag) ---
                var entries = new List<Entry>
                {
                    Entry.Long(254, 2),                                       // NewSubfileType: Seite eines Mehrseiters
                    Entry.Long(256, (uint)page.Width),                        // ImageWidth
                    Entry.Long(257, (uint)page.Height),                       // ImageLength
                    Entry.Short(258, (ushort)page.BitDepth),                  // BitsPerSample
                    Entry.Short(259, (ushort)options.Compression),            // Compression: 1 = keine, 5 = LZW
                    Entry.Short(262, 1),                                      // Photometric: BlackIsZero
                    Entry.Longs(273, stripOffsets),                           // StripOffsets
                    Entry.Short(277, 1),                                      // SamplesPerPixel
                    Entry.Long(278, (uint)rowsPerStrip),                      // RowsPerStrip
                    Entry.Longs(279, stripCounts),                            // StripByteCounts
                    Entry.Rational(282, page.DpiX),                           // XResolution
                    Entry.Rational(283, page.DpiY),                           // YResolution
                    Entry.Short(284, 1),                                      // PlanarConfiguration: chunky
                    Entry.Short(296, 2),                                      // ResolutionUnit: Zoll
                    Entry.Shorts(297, (ushort)p, (ushort)pages.Count),        // PageNumber
                    Entry.Ascii(305, "TiffGrayscaleConverter"),               // Software
                };
                if (predictor) entries.Add(Entry.Short(317, 2));              // Predictor: horizontal

                // Werte, die nicht in 4 Byte passen, vor das IFD schreiben
                foreach (Entry e in entries)
                {
                    if (e.Data.Length > 4)
                    {
                        e.Offset = (uint)output.Position;
                        bw.Write(e.Data);
                        Align(bw);
                    }
                }

                uint ifdOffset = (uint)output.Position;
                Patch(bw, nextIfdPointer, ifdOffset);
                bw.Write((ushort)entries.Count);
                foreach (Entry e in entries)
                {
                    bw.Write(e.Tag);
                    bw.Write(e.Type);
                    bw.Write(e.Count);
                    if (e.Data.Length > 4) bw.Write(e.Offset);
                    else
                    {
                        bw.Write(e.Data);
                        for (int k = e.Data.Length; k < 4; k++) bw.Write((byte)0);
                    }
                }
                nextIfdPointer = output.Position;
                bw.Write(0u); // Zeiger auf nächstes IFD (wird ggf. überschrieben)
            }
            bw.Flush();
        }

        /// <summary>Bytes pro Bildzeile (Zeilen beginnen immer an einer Byte-Grenze).</summary>
        public static int RowBytes(int width, int bitDepth)
        {
            return (width * bitDepth + 7) / 8;
        }

        /// <summary>Packt Zeilen in das TIFF-Format (MSB zuerst, 16 Bit Little Endian), optional mit Prädiktor.</summary>
        private static byte[] PackRows(GrayPage page, int y0, int rows, int rowBytes, bool predictor)
        {
            var buf = new byte[rowBytes * rows];
            int w = page.Width, bits = page.BitDepth;
            ushort[] s = page.Samples;
            for (int r = 0; r < rows; r++)
            {
                int src = (y0 + r) * w, dst = r * rowBytes;
                switch (bits)
                {
                    case 16:
                        for (int x = 0; x < w; x++)
                        {
                            int v = s[src + x];
                            if (predictor && x > 0) v = (v - s[src + x - 1]) & 0xFFFF;
                            buf[dst + 2 * x] = (byte)v;
                            buf[dst + 2 * x + 1] = (byte)(v >> 8);
                        }
                        break;
                    case 8:
                        for (int x = 0; x < w; x++)
                        {
                            int v = s[src + x];
                            if (predictor && x > 0) v = (v - s[src + x - 1]) & 0xFF;
                            buf[dst + x] = (byte)v;
                        }
                        break;
                    default: // 2 oder 4 Bit
                        int perByte = 8 / bits;
                        for (int x = 0; x < w; x++)
                        {
                            int shift = 8 - bits * (x % perByte + 1);
                            buf[dst + x / perByte] |= (byte)(s[src + x] << shift);
                        }
                        break;
                }
            }
            return buf;
        }

        private static void Align(BinaryWriter bw)
        {
            if ((bw.BaseStream.Position & 1) != 0) bw.Write((byte)0);
        }

        private static void Patch(BinaryWriter bw, long position, uint value)
        {
            long here = bw.BaseStream.Position;
            bw.BaseStream.Position = position;
            bw.Write(value);
            bw.BaseStream.Position = here;
        }

        /// <summary>Ein IFD-Eintrag mit fertig kodierten Werten (Little Endian).</summary>
        private sealed class Entry
        {
            public ushort Tag, Type;
            public uint Count, Offset;
            public byte[] Data;

            public static Entry Short(ushort tag, ushort v) => Shorts(tag, v);

            public static Entry Shorts(ushort tag, params ushort[] v)
            {
                var d = new byte[v.Length * 2];
                for (int i = 0; i < v.Length; i++) { d[2 * i] = (byte)v[i]; d[2 * i + 1] = (byte)(v[i] >> 8); }
                return new Entry { Tag = tag, Type = TypeShort, Count = (uint)v.Length, Data = d };
            }

            public static Entry Long(ushort tag, uint v) => Longs(tag, v);

            public static Entry Longs(ushort tag, params uint[] v)
            {
                var d = new byte[v.Length * 4];
                for (int i = 0; i < v.Length; i++) BitConverter.GetBytes(v[i]).CopyTo(d, 4 * i);
                return new Entry { Tag = tag, Type = TypeLong, Count = (uint)v.Length, Data = d };
            }

            public static Entry Rational(ushort tag, float dpi)
            {
                if (dpi <= 0) dpi = 96;
                var d = new byte[8];
                BitConverter.GetBytes((uint)Math.Round(dpi * 100)).CopyTo(d, 0);
                BitConverter.GetBytes(100u).CopyTo(d, 4);
                return new Entry { Tag = tag, Type = TypeRational, Count = 1, Data = d };
            }

            public static Entry Ascii(ushort tag, string text)
            {
                byte[] d = Encoding.ASCII.GetBytes(text + "\0");
                return new Entry { Tag = tag, Type = TypeAscii, Count = (uint)d.Length, Data = d };
            }
        }
    }
}
