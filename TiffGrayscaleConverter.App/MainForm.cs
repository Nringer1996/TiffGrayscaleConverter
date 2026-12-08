using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TiffGrayscaleConverter.Core;
using TiffGrayscaleConverter.Core.Converters;
using TiffGrayscaleConverter.Core.Output;
using TiffGrayscaleConverter.Core.Tiff;

namespace TiffGrayscaleConverter.App
{
    /// <summary>
    /// Hauptfenster. Enthält nur Oberflächenlogik; die Konvertierung liegt in TiffGrayscaleConverter.Core.
    /// Tab 1: Datei, Verfahren, Ausgabeoptionen, Konvertierung, Speichern, Protokoll.
    /// Tab 2: Vergleich Original / Graustufen (oder zwei Ergebnisse), Blättern mit Pfeil links / rechts.
    /// </summary>
    public sealed class MainForm : Form
    {
        // ----- Zustand -----
        private readonly IList<IGrayscaleConverter> _converters = GrayscaleConverterCatalog.CreateAll();
        private readonly List<ConversionResult> _results = new List<ConversionResult>();
        private CancellationTokenSource _cts;
        private TiffDocument _compareDoc;      // Original zum aktuell angezeigten Ergebnis
        private Bitmap _leftBitmap, _rightBitmap;
        private int _page;

        // ----- Steuerelemente Tab 1 -----
        private TabControl _tabs;
        private TabPage _tabConvert, _tabCompare;
        private TextBox _txtInput, _txtLog;
        private Label _lblInputInfo, _lblMethodDesc, _lblStatus;
        private Button _btnBrowse, _btnConvert, _btnConvertAll, _btnCancel, _btnSave;
        private ComboBox _cboMethod, _cboBitDepth, _cboQuantization, _cboCompression;
        private PropertyGrid _propParams;
        private ProgressBar _progress;

        // ----- Steuerelemente Tab 2 -----
        private ComboBox _cboLeft, _cboRight;
        private Button _btnPrev, _btnNext, _btnClearResults;
        private Label _lblPage, _lblLeft, _lblRight;
        private CheckBox _chkActualSize;
        private ImageViewer _viewLeft, _viewRight;

        /// <param name="initialFile">Optional: TIFF-Datei, die beim Start geladen wird (Kommandozeile / „Öffnen mit“).</param>
        public MainForm(string initialFile = null)
        {
            BuildUi();
            Log("Anwendung gestartet. Verfügbare Verfahren: " + string.Join(", ", _converters.Select(c => c.Name)));
            foreach (IGrayscaleConverter c in _converters) _cboMethod.Items.Add(c);
            _cboMethod.SelectedIndex = 0;
            UpdateButtons();
            if (!string.IsNullOrEmpty(initialFile) && File.Exists(initialFile)) SetInputFile(initialFile);
        }

        // =====================================================================
        // Aufbau der Oberfläche
        // =====================================================================
        private void BuildUi()
        {
            Text = "TiffGrayscaleConverter – TIFF Farbe → Graustufen";
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(1280, 860);
            MinimumSize = new Size(960, 680);
            // Auf kleineren bzw. skalierten Bildschirmen nicht über den Arbeitsbereich hinausragen
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            if (Width > work.Width || Height > work.Height)
            {
                Size = new Size(Math.Min(Width, work.Width), Math.Min(Height, work.Height));
                MinimumSize = new Size(Math.Min(MinimumSize.Width, work.Width), Math.Min(MinimumSize.Height, work.Height));
            }
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            AllowDrop = true;
            DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            DragDrop += (s, e) =>
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) SetInputFile(files[0]);
            };

            _tabs = new TabControl { Dock = DockStyle.Fill };
            _tabConvert = new TabPage("1 – Konvertierung") { Padding = new Padding(8) };
            _tabCompare = new TabPage("2 – Vergleich") { Padding = new Padding(4) };
            _tabs.TabPages.Add(_tabConvert);
            _tabs.TabPages.Add(_tabCompare);
            Controls.Add(_tabs);

            BuildConvertTab();
            BuildCompareTab();
        }

        private void BuildConvertTab()
        {
            // Feste Bereiche oben, Verfahren und Protokoll teilen sich den restlichen Platz
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            _tabConvert.Controls.Add(layout);

            // --- 1. Eingabedatei ---
            var grpInput = new GroupBox { Text = "1. Eingabedatei (Farb-TIFF, auch per Drag && Drop)", Dock = DockStyle.Fill };
            var inputTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            inputTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inputTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            inputTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            inputTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _txtInput = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
            _btnBrowse = new Button { Text = "Durchsuchen …", Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 28 };
            _btnBrowse.Click += (s, e) => BrowseInput();
            _lblInputInfo = new Label { Text = "Keine Datei gewählt.", Dock = DockStyle.Fill, ForeColor = SystemColors.GrayText, AutoEllipsis = true };
            inputTable.Controls.Add(_txtInput, 0, 0);
            inputTable.Controls.Add(_btnBrowse, 1, 0);
            inputTable.Controls.Add(_lblInputInfo, 0, 1);
            inputTable.SetColumnSpan(_lblInputInfo, 2);
            grpInput.Controls.Add(inputTable);
            layout.Controls.Add(grpInput, 0, 0);

            // --- 2. Verfahren ---
            var grpMethod = new GroupBox { Text = "2. Konvertierungsverfahren und Parameter", Dock = DockStyle.Fill };
            var methodTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            methodTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            methodTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            methodTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            methodTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _cboMethod = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            _cboMethod.SelectedIndexChanged += (s, e) => OnMethodChanged();
            _lblMethodDesc = new Label { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 8, 0) };
            _propParams = new PropertyGrid
            {
                Dock = DockStyle.Fill,
                ToolbarVisible = false,
                HelpVisible = true,
                PropertySort = PropertySort.Categorized,
            };
            _propParams.PropertyValueChanged += (s, e) =>
                Log("Parameter geändert: " + e.ChangedItem.Label + " = " + e.ChangedItem.Value);
            methodTable.Controls.Add(_cboMethod, 0, 0);
            methodTable.Controls.Add(_lblMethodDesc, 0, 1);
            methodTable.Controls.Add(_propParams, 1, 0);
            methodTable.SetRowSpan(_propParams, 2);
            grpMethod.Controls.Add(methodTable);
            layout.Controls.Add(grpMethod, 0, 1);

            // --- 3. Ausgabe ---
            var grpOutput = new GroupBox { Text = "3. Ausgabe", Dock = DockStyle.Fill };
            var outFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            _cboBitDepth = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            _cboBitDepth.Items.AddRange(new object[] { "2 Bit (4 Stufen)", "4 Bit (16 Stufen)", "8 Bit (256 Stufen)", "16 Bit (65 536 Stufen)" });
            _cboBitDepth.SelectedIndex = 2;
            _cboBitDepth.SelectedIndexChanged += (s, e) => { Log("Bittiefe: " + _cboBitDepth.Text); UpdateButtons(); };
            _cboQuantization = new ComboBox { Width = 230, DropDownStyle = ComboBoxStyle.DropDownList };
            _cboQuantization.Items.AddRange(new object[] { "Runden", "Fehlerdiffusion (Floyd-Steinberg)" });
            _cboQuantization.SelectedIndex = 0;
            _cboQuantization.SelectedIndexChanged += (s, e) => Log("Quantisierung: " + _cboQuantization.Text);
            _cboCompression = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            _cboCompression.Items.AddRange(new object[] { "LZW mit Prädiktor", "LZW", "Unkomprimiert" });
            _cboCompression.SelectedIndex = 0;
            _cboCompression.SelectedIndexChanged += (s, e) => Log("Kompression: " + _cboCompression.Text);
            var tip = new ToolTip();
            tip.SetToolTip(_cboBitDepth, "8 Bit ist der Standard. 16 Bit speichert die volle Rechengenauigkeit, 2 und 4 Bit sparen Platz.");
            tip.SetToolTip(_cboQuantization, "Fehlerdiffusion verhindert Stufen in Verläufen bei 2 und 4 Bit (feines Korn statt Streifen).");
            tip.SetToolTip(_cboCompression, "Alle Varianten sind verlustfrei. Der Prädiktor verkleinert Fotos (8/16 Bit) deutlich.");
            outFlow.Controls.AddRange(new Control[]
            {
                MakeCaption("Bittiefe:"), _cboBitDepth,
                MakeCaption("Quantisierung:"), _cboQuantization,
                MakeCaption("Kompression:"), _cboCompression,
            });
            grpOutput.Controls.Add(outFlow);
            layout.Controls.Add(grpOutput, 0, 2);

            // --- 4. Aktionen ---
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
            _btnConvert = new Button { Text = "Konvertieren", Width = 120, Height = 30 };
            _btnConvert.Click += async (s, e) => await RunConversionAsync(new[] { SelectedConverter });
            _btnConvertAll = new Button { Text = "Alle Verfahren", Width = 120, Height = 30 };
            _btnConvertAll.Click += async (s, e) => await RunConversionAsync(_converters);
            _btnCancel = new Button { Text = "Abbrechen", Width = 100, Height = 30 };
            _btnCancel.Click += (s, e) => { _cts?.Cancel(); Log("Abbruch angefordert …"); };
            _btnSave = new Button { Text = "Speichern unter …", Width = 140, Height = 30 };
            _btnSave.Click += (s, e) => SaveSelectedResult();
            _progress = new ProgressBar { Width = 220, Height = 22, Margin = new Padding(12, 7, 3, 3) };
            _lblStatus = new Label { AutoSize = true, Margin = new Padding(6, 10, 3, 3) };
            actions.Controls.AddRange(new Control[] { _btnConvert, _btnConvertAll, _btnCancel, _btnSave, _progress, _lblStatus });
            layout.Controls.Add(actions, 0, 3);

            // --- Protokoll ---
            var grpLog = new GroupBox { Text = "Protokoll", Dock = DockStyle.Fill };
            _txtLog = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = new Font(FontFamily.GenericMonospace, 9f),
                BackColor = SystemColors.Window,
            };
            grpLog.Controls.Add(_txtLog);
            layout.Controls.Add(grpLog, 0, 4);
        }

        private static Label MakeCaption(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(12, 8, 3, 3) };
        }

        private void BuildCompareTab()
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, WrapContents = false, Padding = new Padding(0, 4, 0, 0) };
            _cboLeft = new ComboBox { Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
            _cboLeft.Items.Add("Original");
            _cboLeft.SelectedIndex = 0;
            _cboLeft.SelectedIndexChanged += (s, e) => ShowPage(_page);
            _cboRight = new ComboBox { Width = 330, DropDownStyle = ComboBoxStyle.DropDownList };
            _cboRight.SelectedIndexChanged += (s, e) => ShowPage(_page);
            _btnPrev = new Button { Text = "◀", Width = 40, Height = 28, Margin = new Padding(16, 3, 3, 3) };
            _btnPrev.Click += (s, e) => ShowPage(_page - 1);
            _lblPage = new Label { Text = "Seite – von –", AutoSize = true, Margin = new Padding(6, 8, 6, 3) };
            _btnNext = new Button { Text = "▶", Width = 40, Height = 28 };
            _btnNext.Click += (s, e) => ShowPage(_page + 1);
            _chkActualSize = new CheckBox { Text = "100 % (Pixel 1:1)", AutoSize = true, Margin = new Padding(16, 7, 3, 3) };
            _chkActualSize.CheckedChanged += (s, e) =>
            {
                _viewLeft.FitToWindow = _viewRight.FitToWindow = !_chkActualSize.Checked;
            };
            _btnClearResults = new Button { Text = "Ergebnisse verwerfen", Width = 160, Height = 28, Margin = new Padding(16, 3, 3, 3) };
            _btnClearResults.Click += (s, e) => ClearResults();
            var hint = new Label { Text = "Blättern: ← / →", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(16, 8, 3, 3) };
            bar.Controls.AddRange(new Control[]
            {
                MakeCaption("Links:"), _cboLeft, MakeCaption("Rechts:"), _cboRight,
                _btnPrev, _lblPage, _btnNext, _chkActualSize, _btnClearResults, hint,
            });

            // Zwei gleich breite Spalten: links Original (oder ein Ergebnis), rechts Graustufen
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var leftPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 2, 0) };
            var rightPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2, 0, 0, 0) };
            grid.Controls.Add(leftPanel, 0, 0);
            grid.Controls.Add(rightPanel, 1, 0);
            _viewLeft = new ImageViewer { Dock = DockStyle.Fill };
            _viewRight = new ImageViewer { Dock = DockStyle.Fill };
            _viewLeft.SyncPartner = _viewRight;
            _viewRight.SyncPartner = _viewLeft;
            _lblLeft = MakeHeader("Original");
            _lblRight = MakeHeader("Graustufen");
            leftPanel.Controls.Add(_viewLeft);
            leftPanel.Controls.Add(_lblLeft);
            rightPanel.Controls.Add(_viewRight);
            rightPanel.Controls.Add(_lblRight);

            _tabCompare.Controls.Add(grid);
            _tabCompare.Controls.Add(bar);
        }

        private static Label MakeHeader(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 0, 0),
                BackColor = SystemColors.ControlDark,
                ForeColor = Color.White,
                AutoEllipsis = true,
            };
        }

        // =====================================================================
        // Tab 1: Eingabe, Verfahren, Konvertierung, Speichern
        // =====================================================================
        private IGrayscaleConverter SelectedConverter => _cboMethod.SelectedItem as IGrayscaleConverter;

        /// <summary>Rechts angezeigtes Ergebnis; es wird auch gespeichert.</summary>
        private ConversionResult RightResult =>
            _cboRight.SelectedIndex >= 0 && _cboRight.SelectedIndex < _results.Count ? _results[_cboRight.SelectedIndex] : null;

        /// <summary>Links angezeigtes Ergebnis oder null für „Original“.</summary>
        private ConversionResult LeftResult =>
            _cboLeft.SelectedIndex > 0 && _cboLeft.SelectedIndex <= _results.Count ? _results[_cboLeft.SelectedIndex - 1] : null;

        private bool IsBusy => _cts != null;

        private OutputOptions CurrentOutputOptions()
        {
            return new OutputOptions
            {
                BitDepth = OutputOptions.SupportedBitDepths[_cboBitDepth.SelectedIndex],
                Quantization = _cboQuantization.SelectedIndex == 1 ? QuantizationMode.FloydSteinberg : QuantizationMode.Round,
                Compression = _cboCompression.SelectedIndex == 2 ? TiffCompression.None : TiffCompression.Lzw,
                UsePredictor = _cboCompression.SelectedIndex == 0,
            };
        }

        private void BrowseInput()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = "Farb-TIFF wählen",
                Filter = "TIFF-Dateien (*.tif;*.tiff)|*.tif;*.tiff|Alle Dateien (*.*)|*.*",
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) SetInputFile(dlg.FileName);
            }
        }

        private void SetInputFile(string path)
        {
            if (IsBusy) return;
            try
            {
                using (var doc = new TiffDocument(path))
                {
                    _txtInput.Text = path;
                    string info = string.Format("{0} Seite(n), {1:0.0} MB – Seite 1: {2}",
                        doc.PageCount, new FileInfo(path).Length / 1048576.0, doc.DescribePage(0));
                    _lblInputInfo.Text = info;
                    Log("Eingabedatei geladen: " + path);
                    Log("  " + info);
                }
            }
            catch (Exception ex)
            {
                _txtInput.Text = "";
                _lblInputInfo.Text = "Datei konnte nicht gelesen werden.";
                Log("FEHLER beim Laden von " + path + ": " + ex.Message);
                MessageBox.Show(this, "Die Datei konnte nicht als TIFF gelesen werden:\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            UpdateButtons();
        }

        private void OnMethodChanged()
        {
            IGrayscaleConverter c = SelectedConverter;
            if (c == null) return;
            _lblMethodDesc.Text = c.Description;
            _propParams.SelectedObject = c;
            Log("Verfahren gewählt: " + c.Name);
        }

        private async Task RunConversionAsync(IList<IGrayscaleConverter> methods)
        {
            string input = _txtInput.Text;
            if (IsBusy || string.IsNullOrEmpty(input) || methods.Count == 0) return;

            OutputOptions options = CurrentOutputOptions();
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            UpdateButtons();
            int firstNewIndex = _results.Count;

            try
            {
                for (int m = 0; m < methods.Count; m++)
                {
                    IGrayscaleConverter method = methods[m];
                    string prefix = methods.Count > 1 ? string.Format("[{0}/{1}] ", m + 1, methods.Count) : "";
                    Log(prefix + "Konvertierung gestartet: " + method.Name + " (" + method.DescribeParameters() + "), Ausgabe: " + options);
                    _progress.Value = 0;

                    var progress = new Progress<ConversionProgress>(p =>
                    {
                        _progress.Maximum = p.PageCount;
                        _progress.Value = p.Page;
                        _lblStatus.Text = prefix + "Seite " + p.Page + " / " + p.PageCount;
                        Log(string.Format("  Seite {0}/{1} fertig ({2:0} ms)", p.Page, p.PageCount, p.PageDuration.TotalMilliseconds));
                    });

                    ConversionResult result = await Task.Run(() => TiffGrayscaleConversion.ConvertFile(input, method, options, progress, token));
                    _results.Add(result);
                    string label = string.Format("{0}. {1} – {2} Bit – {3:HH:mm:ss}",
                        _results.Count, result.Converter.Name, result.Options.BitDepth, result.CreatedAt);
                    _cboLeft.Items.Add(label);
                    _cboRight.Items.Add(label);
                    Log(string.Format("{0}Fertig: {1}, {2} Seiten in {3:0.0} s ({4:0} ms/Seite)",
                        prefix, method.Name, result.Pages.Count, result.Duration.TotalSeconds,
                        result.Duration.TotalMilliseconds / Math.Max(1, result.Pages.Count)));
                }
                _lblStatus.Text = "Fertig.";
            }
            catch (OperationCanceledException)
            {
                Log("Konvertierung abgebrochen.");
                _lblStatus.Text = "Abgebrochen.";
            }
            catch (Exception ex)
            {
                Log("FEHLER bei der Konvertierung: " + ex);
                _lblStatus.Text = "Fehler.";
                MessageBox.Show(this, "Fehler bei der Konvertierung:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                UpdateButtons();
            }

            if (_results.Count > firstNewIndex)
            {
                _page = 0;
                _cboLeft.SelectedIndex = 0;                 // links das Original
                _cboRight.SelectedIndex = firstNewIndex;    // rechts das erste neue Ergebnis
                _tabs.SelectedTab = _tabCompare;            // automatisch zum Vergleich wechseln
                Log("Wechsel zur Vergleichsansicht.");
            }
        }

        private void SaveSelectedResult()
        {
            ConversionResult result = RightResult ?? _results.LastOrDefault();
            if (result == null) return;

            string baseName = Path.GetFileNameWithoutExtension(result.SourcePath);
            string method = new string(result.Converter.Name.TakeWhile(c => c != ' ' && c != '(').ToArray()).Replace("*", "");
            using (var dlg = new SaveFileDialog
            {
                Title = "Graustufen-TIFF speichern (" + result.Converter.Name + ", " + result.Options.BitDepth + " Bit)",
                Filter = "TIFF-Dateien (*.tif)|*.tif",
                FileName = baseName + "_grau_" + method + "_" + result.Options.BitDepth + "bit.tif",
                InitialDirectory = Path.GetDirectoryName(result.SourcePath),
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    result.SaveAsTiff(dlg.FileName);
                    long outSize = new FileInfo(dlg.FileName).Length;
                    long inSize = new FileInfo(result.SourcePath).Length;
                    Log(string.Format("Gespeichert: {0} ({1} Seiten, {2}, {3:0.00} MB, {4:0.0} % der Originalgröße)",
                        dlg.FileName, result.Pages.Count, result.Options, outSize / 1048576.0, 100.0 * outSize / Math.Max(1, inSize)));
                }
                catch (Exception ex)
                {
                    Log("FEHLER beim Speichern: " + ex.Message);
                    MessageBox.Show(this, "Fehler beim Speichern:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    Cursor = Cursors.Default;
                }
            }
        }

        private void UpdateButtons()
        {
            bool busy = IsBusy;
            bool hasInput = !string.IsNullOrEmpty(_txtInput.Text);
            _btnBrowse.Enabled = !busy;
            _cboMethod.Enabled = !busy;
            _propParams.Enabled = !busy;
            _cboBitDepth.Enabled = !busy;
            _cboQuantization.Enabled = !busy;
            _cboCompression.Enabled = !busy;
            _btnConvert.Enabled = !busy && hasInput;
            _btnConvertAll.Enabled = !busy && hasInput;
            _btnCancel.Enabled = busy;
            _btnSave.Enabled = !busy && _results.Count > 0;
            _btnClearResults.Enabled = !busy && _results.Count > 0;
        }

        private void Log(string message)
        {
            _txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + message + Environment.NewLine);
        }

        // =====================================================================
        // Tab 2: Vergleich
        // =====================================================================
        private void ShowPage(int index)
        {
            ConversionResult right = RightResult;
            if (right == null || right.Pages.Count == 0)
            {
                SetImages(null, null);
                _lblPage.Text = "Seite – von –";
                return;
            }

            index = Math.Max(0, Math.Min(right.Pages.Count - 1, index));
            try
            {
                ConversionResult left = LeftResult;
                Bitmap leftBmp;
                if (left == null)
                {
                    if (_compareDoc == null || !string.Equals(_compareDoc.FilePath, right.SourcePath, StringComparison.OrdinalIgnoreCase))
                    {
                        _compareDoc?.Dispose();
                        _compareDoc = new TiffDocument(right.SourcePath);
                    }
                    leftBmp = index < _compareDoc.PageCount ? _compareDoc.GetPage(index) : null;
                    _lblLeft.Text = "Original – " + Path.GetFileName(right.SourcePath);
                }
                else
                {
                    leftBmp = index < left.Pages.Count ? left.Pages[index].ToBitmap() : null;
                    _lblLeft.Text = Describe(left);
                }
                SetImages(leftBmp, right.Pages[index].ToBitmap());

                _page = index;
                _lblPage.Text = string.Format("Seite {0} von {1}", index + 1, right.Pages.Count);
                _lblRight.Text = Describe(right);
                _btnPrev.Enabled = index > 0;
                _btnNext.Enabled = index < right.Pages.Count - 1;
            }
            catch (Exception ex)
            {
                Log("FEHLER bei der Anzeige von Seite " + (index + 1) + ": " + ex.Message);
            }
        }

        private static string Describe(ConversionResult r)
        {
            return r.Converter.Name + " – " + r.Options + "  (" + r.Converter.DescribeParameters() + ")";
        }

        /// <summary>Setzt die angezeigten Bilder und gibt die vorherigen frei.</summary>
        private void SetImages(Bitmap left, Bitmap right)
        {
            Bitmap oldLeft = _leftBitmap, oldRight = _rightBitmap;
            _leftBitmap = left;
            _rightBitmap = right;
            _viewLeft.Image = left;
            _viewRight.Image = right;
            oldLeft?.Dispose();
            oldRight?.Dispose();
        }

        private void ClearResults()
        {
            if (IsBusy) return;
            SetImages(null, null);
            _compareDoc?.Dispose(); _compareDoc = null;
            _results.Clear();
            _cboRight.Items.Clear();
            while (_cboLeft.Items.Count > 1) _cboLeft.Items.RemoveAt(1);
            _cboLeft.SelectedIndex = 0;
            _lblPage.Text = "Seite – von –";
            Log("Alle Ergebnisse verworfen.");
            UpdateButtons();
        }

        /// <summary>Pfeiltasten im Vergleichs-Tab blättern immer, egal welches Element den Fokus hat.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_tabs.SelectedTab == _tabCompare && RightResult != null)
            {
                switch (keyData)
                {
                    case Keys.Left:
                    case Keys.PageUp:
                        ShowPage(_page - 1); return true;
                    case Keys.Right:
                    case Keys.PageDown:
                        ShowPage(_page + 1); return true;
                    case Keys.Home:
                        ShowPage(0); return true;
                    case Keys.End:
                        ShowPage(int.MaxValue); return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _cts?.Cancel();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _leftBitmap?.Dispose();
                _rightBitmap?.Dispose();
                _compareDoc?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
