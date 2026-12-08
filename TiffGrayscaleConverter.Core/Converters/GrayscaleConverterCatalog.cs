using System.Collections.Generic;

namespace TiffGrayscaleConverter.Core.Converters
{
    /// <summary>Liste aller verfügbaren Verfahren mit Standardparametern. Das erste ist der empfohlene Standard.</summary>
    public static class GrayscaleConverterCatalog
    {
        public static IList<IGrayscaleConverter> CreateAll()
        {
            return new List<IGrayscaleConverter>
            {
                new LinearLuminanceConverter(),
                new CieLightnessConverter(),
                new Bt601LumaConverter(),
                new Bt709LumaConverter(),
                new ContrastPreservingConverter(),
                new ChannelMixerConverter(),
                new AverageConverter(),
                new DesaturateConverter(),
            };
        }
    }
}
