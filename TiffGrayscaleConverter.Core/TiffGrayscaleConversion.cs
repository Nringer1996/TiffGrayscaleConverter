using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using TiffGrayscaleConverter.Core.Converters;
using TiffGrayscaleConverter.Core.Imaging;
using TiffGrayscaleConverter.Core.Output;
using TiffGrayscaleConverter.Core.Tiff;

namespace TiffGrayscaleConverter.Core
{
    /// <summary>Fortschrittsinformation während einer Konvertierung.</summary>
    public sealed class ConversionProgress
    {
        public ConversionProgress(int page, int pageCount, TimeSpan pageDuration)
        {
            Page = page; PageCount = pageCount; PageDuration = pageDuration;
        }
        /// <summary>Fertige Seite (1-basiert).</summary>
        public int Page { get; }
        public int PageCount { get; }
        public TimeSpan PageDuration { get; }
    }

    /// <summary>Ergebnis einer Konvertierung: Graustufenseiten im Speicher plus Metadaten.</summary>
    public sealed class ConversionResult
    {
        public ConversionResult(string sourcePath, IGrayscaleConverter converter, OutputOptions options,
            IList<GrayPage> pages, TimeSpan duration)
        {
            SourcePath = sourcePath; Converter = converter; Options = options; Pages = pages; Duration = duration;
            CreatedAt = DateTime.Now;
        }

        public string SourcePath { get; }
        /// <summary>Momentaufnahme des Verfahrens mit den verwendeten Parametern.</summary>
        public IGrayscaleConverter Converter { get; }
        /// <summary>Momentaufnahme der Ausgabeoptionen.</summary>
        public OutputOptions Options { get; }
        public IList<GrayPage> Pages { get; }
        public TimeSpan Duration { get; }
        public DateTime CreatedAt { get; }

        /// <summary>Speichert alle Seiten als mehrseitiges Graustufen-TIFF.</summary>
        public void SaveAsTiff(string filePath)
        {
            TiffGrayWriter.Save(filePath, Pages, Options);
        }
    }

    /// <summary>
    /// Einstiegspunkt der Bibliothek: Konvertiert Seiten bzw. ganze TIFF-Dateien in Graustufen.
    /// Unabhängig von WinForms und daher in andere Anwendungen übernehmbar.
    /// </summary>
    public static class TiffGrayscaleConversion
    {
        /// <summary>Konvertiert ein Bitmap in ein Graustufenbild in Gleitkomma-Genauigkeit (DPI bleibt erhalten).</summary>
        public static GrayImage ConvertToGray(Bitmap source, IGrayscaleConverter converter)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (converter == null) throw new ArgumentNullException(nameof(converter));
            return converter.Convert(BitmapConverter.ToRgb(source));
        }

        /// <summary>Konvertiert eine einzelne Seite in die Ausgabe-Bittiefe.</summary>
        public static GrayPage ConvertPage(Bitmap source, IGrayscaleConverter converter, OutputOptions options)
        {
            return Quantizer.Quantize(ConvertToGray(source, converter), options ?? new OutputOptions());
        }

        /// <summary>
        /// Konvertiert alle Seiten einer TIFF-Datei. Verfahren und Optionen werden vorab geklont, damit spätere
        /// Parameteränderungen das Ergebnis nicht beeinflussen.
        /// </summary>
        public static ConversionResult ConvertFile(string inputPath, IGrayscaleConverter converter, OutputOptions options,
            IProgress<ConversionProgress> progress = null, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (converter == null) throw new ArgumentNullException(nameof(converter));
            IGrayscaleConverter snapshot = converter.Clone();
            OutputOptions opts = (options ?? new OutputOptions()).Clone();
            var total = Stopwatch.StartNew();
            var pages = new List<GrayPage>();
            using (var doc = new TiffDocument(inputPath))
            {
                for (int i = 0; i < doc.PageCount; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var sw = Stopwatch.StartNew();
                    using (Bitmap page = doc.GetPage(i))
                    {
                        pages.Add(ConvertPage(page, snapshot, opts));
                    }
                    progress?.Report(new ConversionProgress(i + 1, doc.PageCount, sw.Elapsed));
                }
            }
            return new ConversionResult(inputPath, snapshot, opts, pages, total.Elapsed);
        }

        /// <summary>Komplettfunktion: Datei lesen, konvertieren, als Graustufen-TIFF speichern.</summary>
        public static void ConvertFile(string inputPath, string outputPath, IGrayscaleConverter converter, OutputOptions options = null)
        {
            ConvertFile(inputPath, converter, options).SaveAsTiff(outputPath);
        }
    }
}
