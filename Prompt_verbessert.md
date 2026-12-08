# Prompt: WinForms-Tool „TiffGrayscaleConverter“ (Farb-TIFF → Graustufen-TIFF)

## 1. Rolle und Ziel
Du bist ein erfahrener C#-/.NET-Entwickler mit Erfahrung in Bildverarbeitung und Farbmetrik.
Erstelle die Desktop-Anwendung **TiffGrayscaleConverter**. Sie wandelt eine **mehrseitige TIFF-Datei mit Farbbildern**
in eine **mehrseitige TIFF-Datei mit Graustufenbildern** um.

Oberstes Ziel ist die **Qualität der Graustufenbilder**:
- Helligkeitseindruck des Originals bleibt erhalten (Fotos wirken natürlich, nicht flau oder zu dunkel)
- Text, Linien und Tabellen bleiben gut lesbar
- Farben, die sich nur im Farbton unterscheiden (z. B. Rot und Grün gleicher Helligkeit in Diagrammen), bleiben möglichst unterscheidbar

Als Vorbild dient das Projekt **TiffBwConverter** (https://github.com/Nringer1996/TiffBwConverter), das Farb-TIFFs nach
Schwarz-Weiß (1 Bit) wandelt. Aufbau, Code-Struktur, Oberfläche und Arbeitsweise sollen sich daran orientieren.

## 2. Technische Rahmenbedingungen
- WinForms-Anwendung in **C#** (LangVersion 7.3), Zielframework **.NET Framework 4.7.1**, klassische `.csproj`-Dateien
- Keine NuGet-Pakete, nur `System`, `System.Core`, `System.Drawing`, `System.Windows.Forms`
- Oberfläche, Kommentare, Log-Texte und Dokumentation auf **Deutsch**
- Konvertierung im Hintergrund; die Oberfläche bleibt bedienbar (Fortschrittsanzeige, Abbrechen)
- Ausgabe: mehrseitiges TIFF, Graustufen (Photometric BlackIsZero), verlustfrei komprimiert (LZW, wahlweise unkomprimiert),
  Auflösung (DPI) der Quelle bleibt erhalten

## 3. Konvertierungsverfahren
Biete **mehrere Verfahren zur Auswahl** an, damit die Ergebnisse verglichen werden können, mindestens:

| Verfahren | Idee | Geeignet für |
|---|---|---|
| Luminanz linear (sRGB/BT.709) | farbmetrisch korrekt, im linearen Licht gerechnet | Fotos, allgemeiner Standard |
| Luma BT.601 | klassische Gewichtung 0,299 R + 0,587 G + 0,114 B | Kompatibilität zu üblichen Programmen |
| Luma BT.709 | HDTV-Gewichtung auf gammakodierten Werten | Bildschirmgrafiken |
| CIE L* (Lab-Helligkeit) | wahrnehmungsgleichmäßige Helligkeit | Fotos, Dokumente |
| Mittelwert | (R + G + B) / 3 | Vergleich/Referenz |
| HSL-Helligkeit (Entsättigung) | (max + min) / 2 | Vergleich/Referenz |
| Kanalmixer | frei gewichtete Kanäle, z. B. nur Rotkanal | rote Stempel ausblenden, blaue Schrift betonen |
| Farbkontrast erhaltend | Helligkeit + Farbdifferenz entlang der Hauptfarbachse | Diagramme, farbige Markierungen |

Parameter der Verfahren (z. B. Kanalgewichte, Stärke) sind in der Oberfläche einstellbar und haben sinnvolle Standardwerte.
Optional für alle Verfahren: Nachbearbeitung mit automatischer Kontrastspreizung und Gamma.

## 4. Bittiefe
- Konfigurierbare Bittiefe der Ausgabe: **8 Bit (Standard)**, außerdem 2, 4 und 16 Bit
- Bei 16 Bit wird die volle Rechengenauigkeit gespeichert (keine 8-Bit-Zwischenstufe)
- Bei 2 und 4 Bit wahlweise Rundung oder Fehlerdiffusion (Floyd-Steinberg) gegen Streifenbildung

## 5. Benutzeroberfläche
Ein Tab-Control mit zwei Registerkarten.

**Tab 1 – Konvertierung**
1. Eingabedatei wählen (Dateidialog, Drag & Drop, Kommandozeile), Anzeige von Seitenzahl, Größe und Auflösung
2. Verfahren wählen, Parameter einstellen (Beschreibung des Verfahrens und der Parameter sichtbar)
3. Ausgabeoptionen wählen (Bittiefe, Quantisierung, Kompression)
4. Konvertierung starten (ein Verfahren oder alle Verfahren nacheinander), mit Fortschrittsanzeige, abbrechbar
5. Konvertierte Datei speichern (Dateidialog, sinnvoller Dateiname)
6. Im unteren Bereich ein **Protokoll**, das alle Vorgänge mit Zeitstempel aufzeichnet (Datei geladen, Seitenzahl,
   Verfahren und Parameter, Dauer, Fehler, Speichern mit Dateigröße)

**Tab 2 – Vergleich**
- Nach Abschluss der Konvertierung wechselt die Anwendung **automatisch** zu Tab 2
- Original (links) und Graustufen-Ergebnis (rechts) werden **nebeneinander** angezeigt
- **Pfeil links / Pfeil rechts** blättert; beide Seiten zeigen immer dieselbe Seitennummer; Anzeige „Seite x von n“
- Wurden mehrere Verfahren ausgeführt, kann man links und rechts zwischen Original und den Ergebnissen umschalten
  (so lassen sich auch zwei Verfahren direkt vergleichen)
- Ansicht „Einpassen“ und „100 %“ mit synchronem Scrollen

## 6. Code-Struktur
- Gesamte Konvertierungslogik in einer **eigenen Klassenbibliothek** ohne WinForms-Bezug, damit sie in andere Anwendungen
  übernommen werden kann
- Jedes Verfahren ist eine eigene Klasse hinter einer gemeinsamen Schnittstelle, mit einem Katalog aller Verfahren
- Quantisierung (Bittiefe), TIFF lesen und TIFF schreiben in eigenen Klassen
- README mit Aufbau, Bedienung, Verfahren, Build-Anleitung; `CLAUDE.md` mit Projektwissen

## 7. Testdaten (Zusatzaufgabe)
Erstelle eine mehrseitige Farb-TIFF-Datei mit **10 unterschiedlichen Seiten** für einen ersten Test:
viel Farbe, wenig Farbe, schlechte Scanqualität (vergilbt, schief, verrauscht, unscharf), helles Foto, dunkles Foto,
Tabelle, Diagramm mit gleich hellen Farben, Testchart mit Farbfeldern und Verläufen, Formular mit Stempel und Textmarker,
dunkle Präsentationsfolie. Der Generator liegt als Quellcode im Projekt, damit die Datei reproduzierbar ist.

## 8. Lieferumfang
1. Visual-Studio-Projektmappe (Anwendung, Klassenbibliothek, Tests, Kommandozeilenwerkzeug), kompilierbar
2. README und CLAUDE.md
3. Test-TIFF mit 10 Seiten und dessen Generator
4. Lokales Git-Repository, vorbereitet für https://github.com/Nringer1996/TiffGrayscaleConverter

## 9. Vorgehen
Erstelle zuerst einen Umsetzungsplan. Führe ihn in Schritten aus und prüfe nach jedem Schritt das Zwischenergebnis
(Kompilieren, Testlauf mit den Testdaten, Sichtprüfung der Ergebnisse). Den Upload nach GitHub erst nach Rückfrage durchführen.
