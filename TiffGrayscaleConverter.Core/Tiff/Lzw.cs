using System;
using System.Collections.Generic;
using System.IO;

namespace TiffGrayscaleConverter.Core.Tiff
{
    /// <summary>
    /// LZW-Kompression nach TIFF 6.0 (Codes 9 … 12 Bit, MSB zuerst, „early change“ wie libtiff).
    /// Rein verwaltete Implementierung, unabhängig vom GDI+-Encoder.
    /// </summary>
    public static class Lzw
    {
        private const int ClearCode = 256, EoiCode = 257, FirstCode = 258, MaxBits = 12;

        public static byte[] Encode(byte[] data, int offset, int count)
        {
            var output = new MemoryStream(count / 2 + 16);
            var writer = new BitWriter(output);
            var table = new Dictionary<int, int>(4096);
            int bits = 9, nextCode = FirstCode;

            writer.Write(ClearCode, bits);
            if (count == 0)
            {
                writer.Write(EoiCode, bits);
                writer.Flush();
                return output.ToArray();
            }

            int prefix = data[offset];
            for (int i = offset + 1, end = offset + count; i < end; i++)
            {
                int c = data[i];
                int key = (prefix << 8) | c;
                int code;
                if (table.TryGetValue(key, out code))
                {
                    prefix = code;
                    continue;
                }
                writer.Write(prefix, bits);
                table[key] = nextCode++;
                AfterAdd(writer, table, ref nextCode, ref bits);
                prefix = c;
            }
            writer.Write(prefix, bits);
            nextCode++;
            AfterAdd(writer, table, ref nextCode, ref bits);
            writer.Write(EoiCode, bits);
            writer.Flush();
            return output.ToArray();
        }

        /// <summary>Codebreite anpassen bzw. Tabelle zurücksetzen, sobald sie voll ist (Verhalten wie libtiff).</summary>
        private static void AfterAdd(BitWriter writer, Dictionary<int, int> table, ref int nextCode, ref int bits)
        {
            if (nextCode == (1 << MaxBits) - 2)
            {
                writer.Write(ClearCode, bits);
                table.Clear();
                nextCode = FirstCode;
                bits = 9;
            }
            else if (nextCode > (1 << bits) - 1)
            {
                bits++;
            }
        }

        /// <summary>Dekodiert LZW-Daten. <paramref name="expectedLength"/> begrenzt die Ausgabe.</summary>
        public static byte[] Decode(byte[] data, int expectedLength)
        {
            var result = new byte[expectedLength];
            int outPos = 0;
            var prefix = new int[4096];
            var suffix = new byte[4096];
            var length = new int[4096];
            for (int i = 0; i < 256; i++) { prefix[i] = -1; suffix[i] = (byte)i; length[i] = 1; }
            var stack = new byte[4096];

            var reader = new BitReader(data);
            int bits = 9, nextCode = FirstCode, old = -1;
            while (outPos < expectedLength)
            {
                int code = reader.Read(bits);
                if (code < 0 || code == EoiCode) break;
                if (code == ClearCode)
                {
                    bits = 9; nextCode = FirstCode; old = -1;
                    continue;
                }

                int emitCode;
                byte first;
                if (old < 0)
                {
                    emitCode = code;
                }
                else if (code < nextCode)
                {
                    emitCode = code;
                }
                else if (code == nextCode)
                {
                    emitCode = -1; // KwKwK-Fall: Eintrag = old + erstes Zeichen von old
                }
                else
                {
                    throw new InvalidDataException("Ungültiger LZW-Code " + code + ".");
                }

                // Zeichenkette ausgeben
                int src = emitCode >= 0 ? emitCode : old;
                int sp = 0;
                for (int c = src; c >= 0; c = prefix[c]) stack[sp++] = suffix[c];
                first = stack[sp - 1];
                while (sp > 0 && outPos < expectedLength) result[outPos++] = stack[--sp];
                if (emitCode < 0 && outPos < expectedLength) result[outPos++] = first;

                if (old >= 0 && nextCode < 4096)
                {
                    prefix[nextCode] = old;
                    suffix[nextCode] = first;
                    length[nextCode] = length[old] + 1;
                    nextCode++;
                    if (nextCode + 1 == (1 << bits) && bits < MaxBits) bits++;
                }
                old = code;
            }
            if (outPos < expectedLength) throw new InvalidDataException("LZW-Daten zu kurz.");
            return result;
        }

        private sealed class BitWriter
        {
            private readonly Stream _s;
            private uint _buffer;
            private int _count;

            public BitWriter(Stream s) { _s = s; }

            public void Write(int code, int bits)
            {
                _buffer = (_buffer << bits) | (uint)code;
                _count += bits;
                while (_count >= 8)
                {
                    _s.WriteByte((byte)(_buffer >> (_count - 8)));
                    _count -= 8;
                }
                _buffer &= (1u << _count) - 1;
            }

            public void Flush()
            {
                if (_count > 0) _s.WriteByte((byte)(_buffer << (8 - _count)));
                _count = 0; _buffer = 0;
            }
        }

        private sealed class BitReader
        {
            private readonly byte[] _data;
            private int _pos;
            private uint _buffer;
            private int _count;

            public BitReader(byte[] data) { _data = data; }

            public int Read(int bits)
            {
                while (_count < bits)
                {
                    if (_pos >= _data.Length) return -1;
                    _buffer = (_buffer << 8) | _data[_pos++];
                    _count += 8;
                }
                int code = (int)((_buffer >> (_count - bits)) & ((1u << bits) - 1));
                _count -= bits;
                return code;
            }
        }
    }
}
