# CLAUDE.md – TiffGrayscaleConverter

Anleitung für Claude (und andere Entwickler) zur Arbeit an diesem Projekt.

## Zweck
WinForms-Anwendung, die mehrseitige **Farb-TIFFs** in mehrseitige **Graustufen-TIFFs** (2/4/8/16 Bit) umwandelt.
Oberstes Ziel ist die **Bildqualität** der Graustufenseiten. Acht Verfahren sind wählbar, das Ergebnis wird neben dem
Original (oder einem anderen Ergebnis) angezeigt, Blättern mit ← / →. Anforderung: `Prompt_verbessert.md`, Bedienung: `README.md`.
Schwesterprojekt mit gleichem Aufbau: https://github.com/Nringer1996/TiffBwConverter (Farbe → 1 Bit S/W).

## Technische Rahmenbedingungen (nicht ändern ohne Rückfrage)
- C# mit **LangVersion 7.3**, **.NET Framework 4.7.1**, klassische (nicht SDK-style) `.csproj`-Dateien
- **Keine NuGet-Pakete**, nur `System`, `System.Core`, `System.Drawing`, `System.Windows.Forms`
  (Ausnahme: das Testprojekt nutzt `PresentationCore`/`WindowsBase` für die WIC-Gegenprüfung)
- Oberfläche, Kommentare, Logtexte und Doku auf **Deutsch**
- `TiffGrayscaleConverter.Core` darf **nicht** von WinForms abhängen

## Struktur
```
TiffGrayscaleConverter.sln
TiffGrayscaleConverter.Core/        Klassenbibliothek (gesamte Konvertierungslogik)
  TiffGrayscaleConversion.cs        Einstieg: ConvertPage, ConvertFile, ConversionResult
  Converters/                       IGrayscaleConverter, GrayscaleConverterBase, PixelGrayscaleConverter, 8 Verfahren, Katalog
  Imaging/                          RgbImage, GrayImage (float 0…1), GrayPage (Ausgabe-Bittiefe), ColorMath, BitmapConverter
  Output/                           OutputOptions, Quantizer (Runden / Floyd-Steinberg)
  Tiff/                             TiffDocument (Farbe lesen, GDI+), TiffGrayWriter, TiffGrayReader, Lzw
TiffGrayscaleConverter.App/         WinForms: MainForm (Tab 1 Konvertierung, Tab 2 Vergleich), ImageViewer
Tests/TiffGrayscaleConverter.Tests/ Konsolentests (Exitcode 0 = bestanden), prüft TIFFs zusätzlich mit WIC
Tests/TiffGrayscaleConverter.Cli/   <ein.tif> <aus.tif> <index|all> [2|4|8|16] [dither] [none]
Tests/TiffGrayscaleConverter.TestdataGenerator/   erzeugt Testdaten/Testdaten_10_Seiten_Farbe.tif
```

## Bauen und testen
```bat
"C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" TiffGrayscaleConverter.sln /p:Configuration=Release
Tests\TiffGrayscaleConverter.Tests\bin\Release\TiffGrayscaleConverter.Tests.exe Testdaten\Testdaten_10_Seiten_Farbe.tif
```
Ohne Argument sucht der Test die Testdatei relativ unter `..\..\..\..\Testdaten\`.

## Arbeitsweise
- Nach jeder Änderung: bauen, Tests laufen lassen, bei Verfahrensänderungen die Ergebnisse **ansehen**
  (v. a. Seiten 5, 6, 7, 9 mit allen Verfahren: `Cli … all`). Die Zahlen allein reichen nicht.
- Invarianten (Tests): Weiß → 1, Schwarz → 0, Neutralgrau bleibt erhalten (Ausnahme CIE L*, bewusst),
  „Farbkontrast erhaltend“ trennt gleich helles Rot/Grün.
- Kleine, nachvollziehbare Commits mit deutscher Beschreibung.

## Neues Verfahren hinzufügen
1. Klasse in `Converters/` von `PixelGrayscaleConverter` (`ToGray(r,g,b)`) oder `GrayscaleConverterBase` (`ConvertCore`) ableiten
2. `Name`, `Description` setzen; Ergebnis 0 … 1, gammakodiert wie sRGB
3. Parameter als öffentliche Properties mit `[Category]`, `[DisplayName]`, `[Description]`, `[DefaultValue]` und
   Wertebereichsprüfung im Setter. Sie erscheinen automatisch im PropertyGrid und im Log.
4. In `GrayscaleConverterCatalog.CreateAll()` eintragen, `CoreTests.cs` ergänzen

## Wichtige Details und Stolperstellen
- Rechnung intern in `float` (GrayImage); erst `Quantizer` rundet auf die Bittiefe. 16 Bit speichert daher echte Zwischenwerte.
- **TIFF schreiben** über den eigenen `TiffGrayWriter` (GDI+ kann 2/4/16-Bit-Graustufen nicht). Little Endian, BlackIsZero,
  Streifen à ca. 64 KB, LZW mit libtiff-kompatiblem „early change“, Prädiktor 2 nur bei 8/16 Bit (TIFF erlaubt ihn nicht < 8 Bit).
  Änderungen immer gegen WIC prüfen (Testabschnitt 7). WIC liefert 2-Bit-Dateien als Gray4 (Werte × 5) – das ist korrekt.
- `TiffDocument` liest die Datei in den Speicher (keine Dateisperre) und ist **nicht threadsicher**.
- `ConvertFile` klont Verfahren und `OutputOptions`. Parameteränderungen danach beeinflussen das Ergebnis nicht.
- Anzeige: `GrayPage.ToBitmap()` erzeugt bei jedem Seitenwechsel ein 8-Bit-Bitmap; `MainForm.SetImages` gibt alte frei.
- Pfeiltasten werden in `MainForm.ProcessCmdKey` abgefangen, auch wenn eine ComboBox den Fokus hat (dort ↑/↓ verwenden).
- „Farbkontrast erhaltend“: Basis ist die sRGB-kodierte Leuchtdichte (nicht L*), damit Grautöne exakt bleiben.
  Zuschlag = Stärke × Projektion(a*, b*) × Spielraum bis Weiß/Schwarz. Deterministisch (feste Zufallsstartwerte).
