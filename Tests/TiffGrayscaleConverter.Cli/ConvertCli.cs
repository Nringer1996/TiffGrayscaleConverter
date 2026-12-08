using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TiffGrayscaleConverter.Core;
using TiffGrayscaleConverter.Core.Converters;
using TiffGrayscaleConverter.Core.Output;

// Kommandozeilenwerkzeug für Stapeltests:
//   TiffGrayscaleConverter.Cli.exe <ein.tif> <aus.tif> <verfahren-index|all> [bittiefe] [dither] [none]
// Bei "all" wird <aus.tif> als Präfix genutzt: <aus>_<index>.tif
internal static class ConvertCli
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        IList<IGrayscaleConverter> all = GrayscaleConverterCatalog.CreateAll();
        if (args.Length < 3)
        {
            Console.WriteLine("Aufruf: TiffGrayscaleConverter.Cli <ein.tif> <aus.tif> <verfahren-index|all> [2|4|8|16] [dither] [none]");
            for (int i = 0; i < all.Count; i++) Console.WriteLine("  " + i + " = " + all[i].Name);
            return 2;
        }

        var options = new OutputOptions();
        for (int i = 3; i < args.Length; i++)
        {
            int bits;
            if (int.TryParse(args[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out bits)) options.BitDepth = bits;
            else if (args[i] == "dither") options.Quantization = QuantizationMode.FloydSteinberg;
            else if (args[i] == "none") options.Compression = TiffCompression.None;
        }

        var jobs = new List<KeyValuePair<IGrayscaleConverter, string>>();
        if (args[2] == "all")
        {
            string stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[1])), Path.GetFileNameWithoutExtension(args[1]));
            for (int i = 0; i < all.Count; i++) jobs.Add(new KeyValuePair<IGrayscaleConverter, string>(all[i], stem + "_" + i + ".tif"));
        }
        else
        {
            jobs.Add(new KeyValuePair<IGrayscaleConverter, string>(all[int.Parse(args[2], CultureInfo.InvariantCulture)], args[1]));
        }

        foreach (var job in jobs)
        {
            ConversionResult r = TiffGrayscaleConversion.ConvertFile(args[0], job.Key, options);
            r.SaveAsTiff(job.Value);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-38} {1} Seiten, {2:0.0} s, {3:0.00} MB, {4} -> {5}",
                job.Key.Name, r.Pages.Count, r.Duration.TotalSeconds, new FileInfo(job.Value).Length / 1048576.0, options, job.Value));
        }
        return 0;
    }
}
