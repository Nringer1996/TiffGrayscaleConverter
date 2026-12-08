# TiffGrayscaleConverter

WinForms-Anwendung (C#, .NET Framework 4.7.1), die mehrseitige Farb-TIFF-Dateien in mehrseitige
Graustufen-TIFF-Dateien umwandelt. Acht Verfahren stehen zur Auswahl, die Bittiefe ist einstellbar
(2, 4, **8** oder 16 Bit), die Ergebnisse lassen sich direkt mit dem Original und untereinander vergleichen.

## Projektmappe

| Projekt | Zweck |
|---|---|
| `TiffGrayscaleConverter.Core` | Klassenbibliothek mit der gesamten Konvertierungslogik, ohne WinForms-Bezug. In andere Anwendungen übernehmbar. |
| `TiffGrayscaleConverter.App` | WinForms-Oberfläche (`TiffGrayscaleConverter.exe`) |
| `Tests/TiffGrayscaleConverter.Tests` | Konsolentests (ohne Test-Framework), inkl. Gegenprüfung mit dem Windows-WIC-Decoder |
| `Tests/TiffGrayscaleConverter.Cli` | Kommandozeilenwerkzeug für Stapeltests |
| `Tests/TiffGrayscaleConverter.TestdataGenerator` | Erzeugt die Farb-Testdatei |

Öffnen mit Visual Studio 2017 oder neuer: `TiffGrayscaleConverter.sln`, Startprojekt `TiffGrayscaleConverter.App`.
Es werden keine NuGet-Pakete benötigt.

## Bedienung

**Tab 1 – Konvertierung**
1. Eingabedatei wählen (Schaltfläche, Drag & Drop oder als Kommandozeilenargument)
2. Verfahren wählen, Parameter im Eigenschaftenfeld anpassen (Beschreibung jedes Parameters unten im Feld)
3. Ausgabe wählen: Bittiefe, Quantisierung (Runden oder Fehlerdiffusion), Kompression
4. **Konvertieren** (ein Verfahren) oder **Alle Verfahren** (alle acht nacheinander, zum Vergleichen). Mit **Abbrechen** stoppen.
5. **Speichern unter …** speichert das im Vergleich rechts gewählte Ergebnis.
6. Das Protokoll unten zeichnet alle Vorgänge mit Zeitstempel auf.

**Tab 2 – Vergleich** (wird nach der Konvertierung automatisch geöffnet)
- links das Original, rechts das Graustufen-Ergebnis
- „Links“ kann statt des Originals auch ein anderes Ergebnis zeigen – so lassen sich zwei Verfahren direkt vergleichen
- Blättern mit **← / →** (auch Bild↑/Bild↓, Pos1, Ende)
- „100 % (Pixel 1:1)“: Detailansicht, beide Seiten scrollen synchron

## Verfahren

| Verfahren | Idee | Stärken | Schwächen |
|---|---|---|---|
| **Luminanz linear (sRGB/BT.709)** – Standard | Leuchtdichte im linearen Licht, wieder sRGB-kodiert | farbmetrisch korrekt, natürliche Fotos | gleich helle Farben werden gleiches Grau |
| CIE L* (Lab-Helligkeit) | L* direkt als Grauwert | wahrnehmungsgleichmäßig, hellt Schatten auf | Mitteltöne heller als im Original (Grau 128 → 137) |
| Luma BT.601 (klassisch) | 0,299 R + 0,587 G + 0,114 B auf Gammawerten | vertraut (JPEG, viele Programme) | Rot/Blau etwas zu hell |
| Luma BT.709 (HDTV) | BT.709-Gewichte auf Gammawerten | Bildschirmgrafiken | Rot/Blau dunkler |
| **Farbkontrast erhaltend (Decolorize)** | Leuchtdichte + Farbanteil entlang der Hauptfarbachse des Bildes (nach Grundland & Dodgson) | Diagramme, Ampelfarben, Markierungen bleiben unterscheidbar; Grau/Weiß/Schwarz unverändert | bunte Fotoflächen können heller/dunkler wirken |
| Kanalmixer (frei gewichtet) | eigene Anteile R/G/B, optional linear | Farbfilter: z. B. Rot 100 % blendet rote Stempel aus, Blau 100 % macht gelben Textmarker sichtbar | Einstellung nötig |
| Mittelwert (R+G+B)/3 | einfacher Mittelwert | Referenz | Blau zu hell, Grün zu dunkel |
| Entsättigung HSL (max+min)/2 | HSL-Helligkeit | Referenz | reine Farben werden alle mittelgrau |

Für alle Verfahren gibt es die **Nachbearbeitung** Auto-Kontrast (mit Beschnitt in %) und Gamma, standardmäßig aus.

Beobachtungen mit der Testdatei:
- Seite 7 (gleich helle Farben): Alle Helligkeitsverfahren machen aus dem Tortendiagramm eine graue Fläche,
  „Farbkontrast erhaltend“ trennt die Segmente deutlich.
- Seite 9 (Formular): Gelber Textmarker verschwindet bei den Helligkeitsverfahren fast vollständig (Gelb ist sehr hell).
  Abhilfe: Kanalmixer mit hohem Blauanteil.

## Bittiefe und Ausgabe

| Bittiefe | Stufen | Hinweis |
|---|---|---|
| 2 Bit | 4 | sehr kleine Dateien; Fehlerdiffusion empfohlen |
| 4 Bit | 16 | Fehlerdiffusion gegen Streifen in Verläufen |
| **8 Bit** | 256 | Standard |
| 16 Bit | 65 536 | volle Rechengenauigkeit ohne 8-Bit-Zwischenstufe (z. B. für Weiterverarbeitung) |

Ausgabe: mehrseitiges TIFF, Photometric BlackIsZero, LZW (mit horizontalem Prädiktor bei 8/16 Bit) oder unkomprimiert,
Auflösung (DPI) der Quelle bleibt erhalten. Alle Varianten sind verlustfrei. Der TIFF-Writer ist eine eigene, rein verwaltete
Implementierung (GDI+ kann 2/4/16-Bit-Graustufen nicht schreiben) und wird in den Tests gegen den Windows-WIC-Decoder geprüft.

## Bibliothek in anderen Anwendungen nutzen

```csharp
using TiffGrayscaleConverter.Core;
using TiffGrayscaleConverter.Core.Converters;
using TiffGrayscaleConverter.Core.Output;

// Ganze Datei
TiffGrayscaleConversion.ConvertFile(@"C:\in\farbe.tif", @"C:\out\grau.tif",
    new LinearLuminanceConverter(), new OutputOptions { BitDepth = 8 });

// Einzelne Seite (System.Drawing.Bitmap → Graustufenseite in der gewünschten Bittiefe)
GrayPage page = TiffGrayscaleConversion.ConvertPage(colorBitmap, new ContrastPreservingConverter { Strength = 0.6 },
    new OutputOptions { BitDepth = 16 });
using (Bitmap preview = page.ToBitmap()) { … }   // 8-Bit-Bitmap zur Anzeige
```

Eigene Verfahren: Klasse von `PixelGrayscaleConverter` (Grauwert hängt nur vom Pixel ab) oder `GrayscaleConverterBase`
ableiten und in `GrayscaleConverterCatalog.CreateAll()` eintragen. Öffentliche Properties erscheinen automatisch im Eigenschaftenfeld.

Wichtige Klassen:
- `Converters/*` – die Verfahren, `GrayscaleConverterCatalog` – Liste aller Verfahren
- `Imaging/BitmapConverter` – Bitmap → `RgbImage`; `GrayImage` – Graustufen in Gleitkomma; `GrayPage` – fertige Seite in Ausgabe-Bittiefe
- `Output/Quantizer` – Abbildung auf 2/4/8/16 Bit (Runden oder Floyd-Steinberg), `OutputOptions`
- `Tiff/TiffDocument` – Farb-TIFF lesen (GDI+, Datei wird nicht gesperrt)
- `Tiff/TiffGrayWriter`, `Tiff/TiffGrayReader`, `Tiff/Lzw` – Graustufen-TIFF schreiben/lesen

## Testdaten

`Testdaten/Testdaten_10_Seiten_Farbe.tif`: 10 Seiten, A4 bei 150 dpi, RGB, LZW (ca. 11 MB):
1. Flyer mit viel Farbe · 2. Geschäftsbrief mit wenig Farbe · 3. Tabelle mit Ampelfarben und roten Minuswerten ·
4. schlechter Scan (vergilbt, schief, Schatten am Bund, Kaffeefleck, Rauschen, Unschärfe) · 5. helles, überbelichtetes Foto ·
6. dunkles Nachtfoto · 7. Diagramme mit gleich hellen Farben · 8. Testchart (Graukeil, Farbfelder, Spektrum, Kanalverläufe) ·
9. Formular mit Kugelschreiber, rotem Stempel und Textmarkern · 10. dunkle Präsentationsfolie.

Neu erzeugen: `Tests\TiffGrayscaleConverter.TestdataGenerator\bin\Release\TiffGrayscaleConverter.TestdataGenerator.exe`
(reproduzierbar, feste Zufallsstartwerte).

## Bauen und testen

```bat
msbuild TiffGrayscaleConverter.sln /p:Configuration=Release
Tests\TiffGrayscaleConverter.Tests\bin\Release\TiffGrayscaleConverter.Tests.exe Testdaten\Testdaten_10_Seiten_Farbe.tif
Tests\TiffGrayscaleConverter.Cli\bin\Release\TiffGrayscaleConverter.Cli.exe Testdaten\Testdaten_10_Seiten_Farbe.tif aus.tif all
```

## Arbeiten mit Claude

Projektwissen, Konventionen und Build-/Testbefehle für Claude stehen in `CLAUDE.md`, die ursprüngliche
Anforderung in `Prompt_verbessert.md`.
