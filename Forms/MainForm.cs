using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CertManager.Models;
using CertManager.Services;

namespace CertManager.Forms
{
    /// <summary>
    /// Main window: participant entry form + records DataGridView +
    /// Import / Export + launch Template Designer and Certificate Printer.
    /// </summary>
    public class MainForm : Form
    {
        // ---------------------------------------------------------------
        // State
        // ---------------------------------------------------------------
        private readonly List<CertRecord> _records = new();

        // ---------------------------------------------------------------
        // Controls
        // ---------------------------------------------------------------
        private Panel        _titleBar   = null!;
        private Button       _btnDesigner = null!, _btnPrinter = null!;
        private Panel        _leftPanel  = null!;
        private DataGridView _grid       = null!;
        private StatusStrip  _status     = null!;
        private ToolStripStatusLabel _statusLabel = null!;
        private readonly Dictionary<string, TextBox> _fields = new();

        // ---------------------------------------------------------------
        public MainForm()
        {
            Text            = "Swimming Tournament Certificate Manager";
            Size            = new Size(1150, 720);
            MinimumSize     = new Size(900, 580);
            StartPosition   = FormStartPosition.CenterScreen;
            BackColor       = ColorTranslator.FromHtml("#1a2a3a");
            Font            = new Font("Segoe UI", 9f);

            BuildUi();
        }

        // ---------------------------------------------------------------
        // UI Construction
        // ---------------------------------------------------------------
        private void BuildUi()
        {
            BuildTitleBar();
            BuildStatusBar();

            var content = new TableLayoutPanel
            {
                Dock        = DockStyle.Fill,
                ColumnCount = 2,
                RowCount    = 1,
                BackColor   = ColorTranslator.FromHtml("#1a2a3a"),
                Padding     = new Padding(8),
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,  100));
            Controls.Add(content);

            BuildEntryPanel(content);
            BuildRecordsPanel(content);
        }

        private void BuildTitleBar()
        {
            _titleBar = new Panel
            {
                Dock      = DockStyle.Top,
                Height    = 46,
                BackColor = ColorTranslator.FromHtml("#00bcd4"),
            };
            Controls.Add(_titleBar);

            var lbl = new Label
            {
                Text      = "  Swimming Tournament Certificate Manager",
                ForeColor = Color.White,
                Font      = new Font("Segoe UI", 13f, FontStyle.Bold),
                AutoSize  = false,
                Dock      = DockStyle.Left,
                Width     = 540,
                TextAlign = ContentAlignment.MiddleLeft,
            };
            _titleBar.Controls.Add(lbl);

            _btnPrinter = TitleButton("Certificate Printer", ColorTranslator.FromHtml("#7a1a1a"));
            _btnPrinter.Click += (_, __) => new CertPrinterForm(_records).ShowDialog(this);
            _titleBar.Controls.Add(_btnPrinter);

            _btnDesigner = TitleButton("Template Designer", ColorTranslator.FromHtml("#007a3d"));
            _btnDesigner.Click += (_, __) => new TemplateDesignerForm().ShowDialog(this);
            _titleBar.Controls.Add(_btnDesigner);
        }

        private static Button TitleButton(string text, Color back)
        {
            var b = new Button
            {
                Text      = text,
                BackColor = back,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                Size      = new Size(160, 30),
                Cursor    = Cursors.Hand,
                Dock      = DockStyle.Right,
                Margin    = new Padding(4, 8, 6, 8),
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void BuildStatusBar()
        {
            _status = new StatusStrip { BackColor = ColorTranslator.FromHtml("#111d29") };
            _statusLabel = new ToolStripStatusLabel("Ready.")
                { ForeColor = ColorTranslator.FromHtml("#80cbc4") };
            _status.Items.Add(_statusLabel);
            Controls.Add(_status);
        }

        // --- Left panel: entry form ---
        private void BuildEntryPanel(TableLayoutPanel parent)
        {
            _leftPanel = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = ColorTranslator.FromHtml("#243447"),
                Padding   = new Padding(14),
            };
            parent.Controls.Add(_leftPanel, 0, 0);

            var titleLbl = new Label
            {
                Text      = "Participant Entry",
                ForeColor = ColorTranslator.FromHtml("#00bcd4"),
                Font      = new Font("Segoe UI", 11f, FontStyle.Bold),
                AutoSize  = true,
                Margin    = new Padding(0, 0, 0, 8),
            };
            _leftPanel.Controls.Add(titleLbl);
            titleLbl.Location = new Point(14, 12);

            int y = 44;
            foreach (var field in AppFields.All)
            {
                var lbl = new Label
                {
                    Text      = field,
                    ForeColor = ColorTranslator.FromHtml("#e8f4f8"),
                    Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                    AutoSize  = true,
                    Location  = new Point(14, y),
                };
                _leftPanel.Controls.Add(lbl);
                y += 20;

                var tb = new TextBox
                {
                    BackColor  = ColorTranslator.FromHtml("#0d1a26"),
                    ForeColor  = ColorTranslator.FromHtml("#e8f4f8"),
                    Font       = new Font("Segoe UI", 10f),
                    BorderStyle= BorderStyle.FixedSingle,
                    Width      = 270,
                    Location   = new Point(14, y),
                };
                _leftPanel.Controls.Add(tb);
                _fields[field] = tb;
                y += 34;
            }

            y += 8;
            var btnAdd = StyledButton("Add Record", ColorTranslator.FromHtml("#007a3d"), new Point(14, y), 130);
            btnAdd.Click += BtnAdd_Click;
            _leftPanel.Controls.Add(btnAdd);

            var btnUpdate = StyledButton("Update Selected", ColorTranslator.FromHtml("#0077a8"), new Point(152, y), 132);
            btnUpdate.Click += BtnUpdate_Click;
            _leftPanel.Controls.Add(btnUpdate);

            y += 38;
            var btnClear = StyledButton("Clear Form", ColorTranslator.FromHtml("#7a3d00"), new Point(14, y), 270);
            btnClear.Click += (_, __) => ClearForm();
            _leftPanel.Controls.Add(btnClear);

            y += 46;
            var sep = new Label
            {
                BorderStyle = BorderStyle.Fixed3D,
                Size        = new Size(270, 2),
                Location    = new Point(14, y),
            };
            _leftPanel.Controls.Add(sep);

            y += 10;
            var impLbl = new Label
            {
                Text      = "Import Records",
                ForeColor = ColorTranslator.FromHtml("#00bcd4"),
                Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize  = true,
                Location  = new Point(14, y),
            };
            _leftPanel.Controls.Add(impLbl);

            y += 22;
            var btnCsv = StyledButton("Import CSV", ColorTranslator.FromHtml("#0077a8"), new Point(14, y), 130);
            btnCsv.Click += BtnImportCsv_Click;
            _leftPanel.Controls.Add(btnCsv);

            var btnXls = StyledButton("Import Excel", ColorTranslator.FromHtml("#0077a8"), new Point(152, y), 132);
            btnXls.Click += BtnImportExcel_Click;
            _leftPanel.Controls.Add(btnXls);
        }

        // --- Right panel: DataGridView ---
        private void BuildRecordsPanel(TableLayoutPanel parent)
        {
            var panel = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = ColorTranslator.FromHtml("#243447"),
                Padding   = new Padding(10),
            };
            parent.Controls.Add(panel, 1, 0);

            var titleLbl = new Label
            {
                Text      = "Participant Records",
                ForeColor = ColorTranslator.FromHtml("#00bcd4"),
                Font      = new Font("Segoe UI", 11f, FontStyle.Bold),
                AutoSize  = true,
                Location  = new Point(10, 10),
            };
            panel.Controls.Add(titleLbl);

            _grid = new DataGridView
            {
                Location              = new Point(10, 38),
                Anchor                = AnchorStyles.Top | AnchorStyles.Left |
                                        AnchorStyles.Right | AnchorStyles.Bottom,
                BackgroundColor       = ColorTranslator.FromHtml("#1e3040"),
                GridColor             = ColorTranslator.FromHtml("#243447"),
                BorderStyle           = BorderStyle.None,
                ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = ColorTranslator.FromHtml("#00bcd4"),
                    ForeColor = Color.White,
                    Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                },
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = ColorTranslator.FromHtml("#1e3040"),
                    ForeColor = ColorTranslator.FromHtml("#e8f4f8"),
                    Font      = new Font("Segoe UI", 9f),
                },
                AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = ColorTranslator.FromHtml("#253d50"),
                    ForeColor = ColorTranslator.FromHtml("#e8f4f8"),
                },
                SelectionMode             = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect               = false,
                ReadOnly                  = true,
                AllowUserToAddRows        = false,
                AllowUserToDeleteRows     = false,
                RowHeadersVisible         = false,
                AutoSizeColumnsMode       = DataGridViewAutoSizeColumnsMode.Fill,
            };
            panel.Controls.Add(_grid);
            _grid.SelectionChanged += Grid_SelectionChanged;

            // Columns
            foreach (var f in AppFields.All)
                _grid.Columns.Add(f.Replace(" ", ""), f);

            // Bottom bar - size relative to panel
            var bar = new FlowLayoutPanel
            {
                Anchor    = AnchorStyles.Bottom | AnchorStyles.Left,
                AutoSize  = true,
                BackColor = ColorTranslator.FromHtml("#243447"),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents  = false,
            };
            panel.Controls.Add(bar);

            var btnDel  = StyledButton("Delete Row",   ColorTranslator.FromHtml("#7a1a1a"), Point.Empty, 120);
            var btnECsv = StyledButton("Export CSV",   ColorTranslator.FromHtml("#0077a8"), Point.Empty, 120);
            var btnEXls = StyledButton("Export Excel", ColorTranslator.FromHtml("#0077a8"), Point.Empty, 120);
            btnDel .Click += BtnDelete_Click;
            btnECsv.Click += BtnExportCsv_Click;
            btnEXls.Click += BtnExportExcel_Click;
            bar.Controls.AddRange(new Control[] { btnDel, btnECsv, btnEXls });

            // Position bottom bar after grid is laid out
            panel.Resize += (_, __) =>
            {
                int bh = bar.Height + 4;
                _grid.Size   = new Size(panel.Width - 20,
                                        panel.Height - 38 - bh - 10);
                bar.Location = new Point(10, panel.Height - bh - 4);
            };
        }

        private static Button StyledButton(string text, Color back, Point loc, int width)
        {
            var b = new Button
            {
                Text      = text,
                BackColor = back,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                Size      = new Size(width, 30),
                Location  = loc,
                Cursor    = Cursors.Hand,
                Margin    = new Padding(0, 0, 6, 0),
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        // ---------------------------------------------------------------
        // Data helpers
        // ---------------------------------------------------------------
        private void RefreshGrid()
        {
            _grid.Rows.Clear();
            foreach (var r in _records)
                _grid.Rows.Add(r.Name, r.AgeGroup, r.Gender,
                               r.Representing, r.Event, r.Place, r.Timing);
            _statusLabel.Text = $"Records: {_records.Count}";
        }

        private CertRecord ReadForm() => new()
        {
            Name         = _fields["Name"].Text.Trim(),
            AgeGroup     = _fields["Age Group"].Text.Trim(),
            Gender       = _fields["Gender"].Text.Trim(),
            Representing = _fields["Representing"].Text.Trim(),
            Event        = _fields["Event"].Text.Trim(),
            Place        = _fields["Place"].Text.Trim(),
            Timing       = _fields["Timing"].Text.Trim(),
        };

        private void PopulateForm(CertRecord r)
        {
            _fields["Name"].Text         = r.Name;
            _fields["Age Group"].Text    = r.AgeGroup;
            _fields["Gender"].Text       = r.Gender;
            _fields["Representing"].Text = r.Representing;
            _fields["Event"].Text        = r.Event;
            _fields["Place"].Text        = r.Place;
            _fields["Timing"].Text       = r.Timing;
        }

        private void ClearForm()
        {
            foreach (var tb in _fields.Values) tb.Clear();
        }

        // ---------------------------------------------------------------
        // Event handlers
        // ---------------------------------------------------------------
        private void BtnAdd_Click(object? s, EventArgs e)
        {
            var rec = ReadForm();
            if (string.IsNullOrWhiteSpace(rec.Name) &&
                string.IsNullOrWhiteSpace(rec.AgeGroup))
            {
                MessageBox.Show("Fill in at least Name or Age Group.",
                                "Empty Record", MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);
                return;
            }
            _records.Add(rec);
            RefreshGrid();
            ClearForm();
        }

        private void BtnUpdate_Click(object? s, EventArgs e)
        {
            if (_grid.CurrentRow == null) return;
            int idx = _grid.CurrentRow.Index;
            _records[idx] = ReadForm();
            RefreshGrid();
            _statusLabel.Text = $"Record {idx + 1} updated.";
        }

        private void Grid_SelectionChanged(object? s, EventArgs e)
        {
            if (_grid.CurrentRow is DataGridViewRow row && row.Index >= 0 &&
                row.Index < _records.Count)
                PopulateForm(_records[row.Index]);
        }

        private void BtnDelete_Click(object? s, EventArgs e)
        {
            if (_grid.CurrentRow == null) return;
            _records.RemoveAt(_grid.CurrentRow.Index);
            RefreshGrid();
            ClearForm();
        }

        // --- Import ---
        private void BtnImportCsv_Click(object? s, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title  = "Import CSV",
                Filter = "CSV files|*.csv|All files|*.*",
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            try
            {
                var lines = File.ReadAllLines(dlg.FileName, Encoding.UTF8);
                if (lines.Length < 2) return;
                var headers = CsvSplit(lines[0]);
                for (int i = 1; i < lines.Length; i++)
                {
                    var vals = CsvSplit(lines[i]);
                    var dict = new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase);
                    for (int c = 0; c < headers.Count && c < vals.Count; c++)
                        dict[headers[c]] = vals[c];
                    _records.Add(CertRecord.FromDictionary(dict));
                }
                RefreshGrid();
                _statusLabel.Text = $"Imported. Total: {_records.Count}";
            }
            catch (Exception ex) { Error(ex.Message); }
        }

        private void BtnImportExcel_Click(object? s, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title  = "Import Excel",
                Filter = "Excel files|*.xlsx;*.xls|All files|*.*",
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            try
            {
                using var wb = new ClosedXML.Excel.XLWorkbook(dlg.FileName);
                var ws      = wb.Worksheets.First();
                var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
                var lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 1;

                // Read header row
                var headers = new List<string>();
                for (int c = 1; c <= lastCol; c++)
                    headers.Add(ws.Cell(1, c).GetString());

                for (int r = 2; r <= lastRow; r++)
                {
                    var dict = new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase);
                    for (int c = 1; c <= lastCol; c++)
                        dict[headers[c - 1]] = ws.Cell(r, c).GetString();
                    _records.Add(CertRecord.FromDictionary(dict));
                }
                RefreshGrid();
                _statusLabel.Text = $"Imported. Total: {_records.Count}";
            }
            catch (Exception ex) { Error(ex.Message); }
        }

        // --- Export ---
        private void BtnExportCsv_Click(object? s, EventArgs e)
        {
            if (_records.Count == 0) { MessageBox.Show("No records."); return; }
            using var dlg = new SaveFileDialog
            {
                Title  = "Save CSV",
                Filter = "CSV files|*.csv",
                DefaultExt = "csv",
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            try
            {
                RecordExporter.ExportCsv(_records, dlg.FileName);
                _statusLabel.Text = $"CSV saved: {dlg.FileName}";
            }
            catch (Exception ex) { Error(ex.Message); }
        }

        private void BtnExportExcel_Click(object? s, EventArgs e)
        {
            if (_records.Count == 0) { MessageBox.Show("No records."); return; }
            using var dlg = new SaveFileDialog
            {
                Title  = "Save Excel",
                Filter = "Excel files|*.xlsx",
                DefaultExt = "xlsx",
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            try
            {
                RecordExporter.ExportExcel(_records, dlg.FileName);
                _statusLabel.Text = $"Excel saved: {dlg.FileName}";
            }
            catch (Exception ex) { Error(ex.Message); }
        }

        // ---------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------
        private static List<string> CsvSplit(string line)
        {
            var result = new List<string>();
            bool inQ = false;
            var cur  = new StringBuilder();
            foreach (char c in line)
            {
                if (c == '"') { inQ = !inQ; }
                else if (c == ',' && !inQ) { result.Add(cur.ToString()); cur.Clear(); }
                else cur.Append(c);
            }
            result.Add(cur.ToString());
            return result;
        }

        private static void Error(string msg) =>
            MessageBox.Show(msg, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
