using System;

namespace TiffGrayscaleConverter.Core.Output
{
    /// <summary>Kompression der Graustufen-TIFF-Datei (beide verlustfrei).</summary>
    public enum TiffCompression
    {
        /// <summary>Unkomprimiert: maximal kompatibel, große Dateien.</summary>
        None = 1,
        /// <summary>LZW: verlustfrei, von praktisch allen Programmen lesbar.</summary>
        Lzw = 5,
    }

    /// <summary>Wie Grauwerte auf die Ausgabe-Bittiefe abgebildet werden.</summary>
    public enum QuantizationMode
    {
        /// <summary>Auf die nächste Stufe runden.</summary>
        Round,
        /// <summary>Fehlerdiffusion nach Floyd-Steinberg: weniger Stufen/Streifen in Verläufen, dafür feines Korn.</summary>
        FloydSteinberg,
    }

    /// <summary>Einstellungen für die Ausgabe: Bittiefe, Quantisierung, Kompression.</summary>
    public sealed class OutputOptions
    {
        private int _bitDepth = 8;

        /// <summary>Unterstützte Bittiefen.</summary>
        public static readonly int[] SupportedBitDepths = { 2, 4, 8, 16 };

        /// <summary>Bits pro Pixel: 2, 4, 8 (Standard) oder 16.</summary>
        public int BitDepth
        {
            get { return _bitDepth; }
            set
            {
                if (Array.IndexOf(SupportedBitDepths, value) < 0)
                    throw new ArgumentOutOfRangeException(nameof(value), "Erlaubt sind 2, 4, 8 und 16 Bit.");
                _bitDepth = value;
            }
        }

        /// <summary>Quantisierung. Bei 8 und 16 Bit hat Fehlerdiffusion kaum sichtbare Wirkung.</summary>
        public QuantizationMode Quantization { get; set; } = QuantizationMode.Round;

        /// <summary>Kompression beim Speichern.</summary>
        public TiffCompression Compression { get; set; } = TiffCompression.Lzw;

        /// <summary>
        /// Horizontaler Prädiktor (TIFF-Predictor 2) bei LZW und 8/16 Bit: speichert Differenzen zum linken
        /// Nachbarpixel und verkleinert Fotos deutlich. Verlustfrei.
        /// </summary>
        public bool UsePredictor { get; set; } = true;

        public OutputOptions Clone()
        {
            return (OutputOptions)MemberwiseClone();
        }

        public override string ToString()
        {
            string q = Quantization == QuantizationMode.FloydSteinberg ? "Floyd-Steinberg" : "Rundung";
            string c = Compression == TiffCompression.Lzw ? (UsePredictor && BitDepth >= 8 ? "LZW+Prädiktor" : "LZW") : "unkomprimiert";
            return BitDepth + " Bit, " + q + ", " + c;
        }
    }
}
