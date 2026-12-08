using System;
using System.ComponentModel;
using TiffGrayscaleConverter.Core.Imaging;

namespace TiffGrayscaleConverter.Core.Converters
{
    /// <summary>
    /// Kanalmixer: frei gewichtete Summe der Farbkanäle, wahlweise im linearen Licht.
    /// Beispiele: nur Rot (100/0/0) blendet rote Stempel aus und macht blaue Schrift dunkel;
    /// nur Blau (0/0/100) macht gelbe Textmarker unsichtbar dunkel bzw. betont sie.
    /// </summary>
    public sealed class ChannelMixerConverter : PixelGrayscaleConverter
    {
        private double _red = 30, _green = 59, _blue = 11;

        public override string Name => "Kanalmixer (frei gewichtet)";

        public override string Description =>
            "Frei einstellbare Anteile von Rot, Grün und Blau, wie ein Farbfilter in der Schwarz-Weiß-Fotografie. " +
            "Rotfilter (100/0/0): rote Stempel verschwinden, blauer Himmel wird dunkel. Blaufilter (0/0/100): " +
            "gelbe Markierungen werden dunkel. Bei „Normieren“ ergibt die Summe immer 100 %.";

        [Category("Kanäle"), DisplayName("Rot %"), DefaultValue(30.0)]
        [Description("Anteil des Rotkanals in Prozent (-200 … 300).")]
        public double Red { get { return _red; } set { _red = CheckWeight(value); } }

        [Category("Kanäle"), DisplayName("Grün %"), DefaultValue(59.0)]
        [Description("Anteil des Grünkanals in Prozent (-200 … 300).")]
        public double Green { get { return _green; } set { _green = CheckWeight(value); } }

        [Category("Kanäle"), DisplayName("Blau %"), DefaultValue(11.0)]
        [Description("Anteil des Blaukanals in Prozent (-200 … 300).")]
        public double Blue { get { return _blue; } set { _blue = CheckWeight(value); } }

        [Category("Kanäle"), DisplayName("Normieren"), DefaultValue(true)]
        [Description("Teilt durch die Summe der Anteile, damit Weiß weiß bleibt.")]
        public bool Normalize { get; set; } = true;

        [Category("Kanäle"), DisplayName("Im linearen Licht rechnen"), DefaultValue(false)]
        [Description("Mischt die Kanäle im linearen Licht (physikalisch korrekt) statt auf den gammakodierten Werten.")]
        public bool Linear { get; set; }

        public override float ToGray(byte r, byte g, byte b)
        {
            double sum = _red + _green + _blue;
            double div = Normalize && Math.Abs(sum) > 1e-6 ? sum : 100.0;
            double wr = _red / div, wg = _green / div, wb = _blue / div;
            if (Linear)
            {
                float[] lin = ColorMath.SrgbToLinearLut;
                double y = wr * lin[r] + wg * lin[g] + wb * lin[b];
                return (float)ColorMath.LinearToSrgb(y);
            }
            return (float)((wr * r + wg * g + wb * b) / 255.0);
        }

        private static double CheckWeight(double v)
        {
            if (v < -200 || v > 300) throw new ArgumentOutOfRangeException(nameof(v), "Erlaubt: -200 … 300");
            return v;
        }
    }
}
