using TiffGrayscaleConverter.Core.Imaging;

namespace TiffGrayscaleConverter.Core.Converters
{
    /// <summary>
    /// Gemeinsame Schnittstelle aller Graustufenverfahren.
    /// Eingabe ist ein RGB-Bild, Ausgabe ein Graustufenbild in Gleitkomma-Genauigkeit (0 … 1).
    /// Parameter sind als öffentliche Properties umgesetzt und können z. B. in einem PropertyGrid bearbeitet werden.
    /// </summary>
    public interface IGrayscaleConverter
    {
        /// <summary>Kurzer Anzeigename des Verfahrens.</summary>
        string Name { get; }

        /// <summary>Beschreibung, wofür sich das Verfahren eignet.</summary>
        string Description { get; }

        /// <summary>Führt die Umwandlung aus. Das Eingabebild wird nicht verändert.</summary>
        GrayImage Convert(RgbImage image);

        /// <summary>Lesbare Zusammenfassung der aktuellen Parameter, z. B. für das Log.</summary>
        string DescribeParameters();

        /// <summary>Kopie mit denselben Parametern (Momentaufnahme für eine Konvertierung).</summary>
        IGrayscaleConverter Clone();
    }
}
