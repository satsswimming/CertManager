using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CertManager.Models;
using CertManager.Services;

namespace CertManager.Forms
{
    /// <summary>
    /// Certificate Generator and Printer form.
    ///
    /// Preview  : renders field values over the background image stored in the template.
    /// Save/Print: renders field values only (transparent background, same dimensions).
    /// </summary>
    public class CertPrinterForm : Form
    {
        // ---------------------------------------------------------------
        private readonly List<CertRecord> _records;
        private TemplateConfig?  _template;
        private Bitmap?          _preview;

        // Controls
        private Label                _templateLabel = null!;
        private DoubleBufferedPanel  _previewCanvas = null!;
        private ListBox  _recList       = null!;
        private readonly Dictionary<string, TextBox> _fields = new();
        private StatusStrip          _statusStrip = null!;
        private ToolStripStatusLabel _statusLabel = null!;

        // ---------------------------------------------------------------
        public CertPrinterForm(List<CertRecord> records)
        {
            _records      = records;
            Text          = "Certificate Generator & Printer";
            Size          = new Size(1150, 780);
            MinimumSize   = new Size(960, 640);
            StartPosition = FormStartPosition.CenterParent;
            BackColor     = ColorTranslator.FromHtml("#1a2a3a");
            BuildUi();
        }

        // ---------------------------------------------------------------
        // UI
        // ---------------------------------------------------------------
        private void BuildUi()
        {
            // Status bar - added first so Fill respects it
            _statusStrip = new StatusStrip { BackColor = ColorTranslator.FromHtml("#111d29") };
            _statusLabel = new ToolStripStatusLabel(
                "Choose a template JSON, fill fields, then Preview / Save / Print.")
                { ForeColor = ColorTranslator.FromHtml("#80cbc4") };
            _statusStrip.Items.Add(_statusLabel);
            Controls.Add(_statusStrip);

            // Main area - Fill, added before Top toolbar
            var main = new TableLayoutPanel
            {
                Dock        = DockStyle.Fill,
                ColumnCount = 2,
                RowCount    = 1,
                BackColor   = ColorTranslator.FromHtml("#1a2a3a"),
                Padding     = new Padding(8),
            };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,  100));
            Controls.Add(main);

            BuildLeftPanel(main);
            BuildPreviewPanel(main);

            // Toolbar - Top, added last
            var tb = new Panel
            {
                Dock      = DockStyle.Top,
                Height    = 44,
                BackColor = ColorTranslator.FromHtml("#243447"),
            };
            Controls.Add(tb);

            int bx = 4;
            Button TBtn(string t, EventHandler h, Color? c = null)
            {
                var b = new Button
                {
                    Text      = t,
                    Location  = new Point(bx, 7),
                    Size      = new Size(148, 30),
                    BackColor = c ?? ColorTranslator.FromHtml("#0077a8"),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor    = Cursors.Hand,
                };
                b.FlatAppearance.BorderSize = 0;
                b.Click += h;
                tb.Controls.Add(b);
                bx += 152;
                return b;
            }

            TBtn("Choose Template", BtnChooseTemplate_Click);
            _templateLabel = new Label
            {
                Location  = new Point(bx, 13),
                Size      = new Size(220, 20),
                ForeColor = ColorTranslator.FromHtml("#80cbc4"),
                Font      = new Font("Segoe UI", 9f),
                Text      = "(no template chosen)",
            };
            tb.Controls.Add(_templateLabel);
            bx += 224;

            TBtn("Preview",  BtnPreview_Click, ColorTranslator.FromHtml("#00897b"));
            TBtn("Save PNG", (_, __) => Save("png"));
            TBtn("Print",    BtnPrint_Click,   ColorTranslator.FromHtml("#7a1a1a"));
        }

        private void BuildLeftPanel(TableLayoutPanel parent)
        {
            var panel = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = ColorTranslator.FromHtml("#243447"),
                Padding   = new Padding(12),
            };
            parent.Controls.Add(panel, 0, 0);

            int y = 10;
            void SectionLabel(string t)
            {
                panel.Controls.Add(new Label
                {
                    Text      = t,
                    ForeColor = ColorTranslator.FromHtml("#00bcd4"),
                    Font      = new Font("Segoe UI", 10f, FontStyle.Bold),
                    AutoSize  = true,
                    Location  = new Point(12, y),
                });
                y += 24;
            }

            SectionLabel("Field Values");

            foreach (var field in AppFields.All)
            {
                panel.Controls.Add(new Label
                {
                    Text      = field,
                    ForeColor = ColorTranslator.FromHtml("#e8f4f8"),
                    Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                    AutoSize  = true,
                    Location  = new Point(12, y),
                });
                y += 18;
                var tb = new TextBox
                {
                    Location    = new Point(12, y),
                    Width       = 250,
                    BackColor   = ColorTranslator.FromHtml("#0d1a26"),
                    ForeColor   = ColorTranslator.FromHtml("#e8f4f8"),
                    Font        = new Font("Segoe UI", 10f),
                    BorderStyle = BorderStyle.FixedSingle,
                };
                panel.Controls.Add(tb);
                _fields[field] = tb;
                y += 28;
            }

            y += 6;
            panel.Controls.Add(new Label
            {
                BorderStyle = BorderStyle.Fixed3D,
                Size        = new Size(256, 2),
                Location    = new Point(12, y),
            });
            y += 10;

            SectionLabel("Load from Records");

            _recList = new ListBox
            {
                Location      = new Point(12, y),
                Size          = new Size(256, 110),
                BackColor     = ColorTranslator.FromHtml("#0d1a26"),
                ForeColor     = ColorTranslator.FromHtml("#80cbc4"),
                Font          = new Font("Segoe UI", 9f),
                BorderStyle   = BorderStyle.FixedSingle,
                SelectionMode = SelectionMode.One,
            };
            RefreshRecordList();
            panel.Controls.Add(_recList);
            y += 118;

            var btnLoad = StyledBtn("Load Selected", ColorTranslator.FromHtml("#0077a8"),
                                    new Point(12, y), 256);
            btnLoad.Click += BtnLoadRecord_Click;
            panel.Controls.Add(btnLoad);
            y += 36;

            var btnBatch = StyledBtn("Batch Generate All", ColorTranslator.FromHtml("#007a3d"),
                                     new Point(12, y), 256);
            btnBatch.Click += BtnBatch_Click;
            panel.Controls.Add(btnBatch);
        }

        private void BuildPreviewPanel(TableLayoutPanel parent)
        {
            var panel = new Panel
            {
                Dock      = DockStyle.Fill,
                BackColor = ColorTranslator.FromHtml("#0d1a26"),
                Padding   = new Padding(6),
            };
            parent.Controls.Add(panel, 1, 0);

            panel.Controls.Add(new Label
            {
                Text      = "Certificate Preview  (background shown for reference only)",
                ForeColor = ColorTranslator.FromHtml("#00bcd4"),
                Font      = new Font("Segoe UI", 10f, FontStyle.Bold),
                AutoSize  = true,
                Location  = new Point(6, 6),
            });

            _previewCanvas = new DoubleBufferedPanel
            {
                BackColor   = ColorTranslator.FromHtml("#0d1a26"),
                BorderStyle = BorderStyle.FixedSingle,
                Location    = new Point(6, 32),
            };
            _previewCanvas.Paint += PreviewCanvas_Paint;
            panel.Controls.Add(_previewCanvas);

            panel.Resize += (_, __) =>
            {
                _previewCanvas.Size = new Size(panel.Width - 12, panel.Height - 40);
                _previewCanvas.Invalidate();
            };
        }

        private static Button StyledBtn(string text, Color back, Point loc, int w)
        {
            var b = new Button
            {
                Text      = text,
                Location  = loc,
                Size      = new Size(w, 30),
                BackColor = back,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font      = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor    = Cursors.Hand,
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        // ---------------------------------------------------------------
        // Preview rendering
        // ---------------------------------------------------------------
        private void PreviewCanvas_Paint(object? s, PaintEventArgs e)
        {
            if (_preview == null) return;
            var g  = e.Graphics;
            var cw = _previewCanvas.Width;
            var ch = _previewCanvas.Height;
            float sc = Math.Min((float)cw / _preview.Width,
                                (float)ch / _preview.Height);
            int dw = (int)(_preview.Width  * sc);
            int dh = (int)(_preview.Height * sc);
            g.DrawImage(_preview, (cw - dw) / 2, (ch - dh) / 2, dw, dh);
        }

        // ---------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------
        private Dictionary<string, string> GetFieldValues() =>
            AppFields.All.ToDictionary(f => f, f => _fields[f].Text.Trim());

        private void RefreshRecordList()
        {
            _recList.Items.Clear();
            for (int i = 0; i < _records.Count; i++)
                _recList.Items.Add(
                    $"{i + 1}. {_records[i].Name} - {_records[i].Place}");
        }

        private bool EnsureTemplate()
        {
            if (_template != null) return true;
            MessageBox.Show("Please choose a template JSON first.",
                            "No Template", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private bool EnsureBackground()
        {
            if (_template == null) return false;
            if (!string.IsNullOrEmpty(_template.Background) &&
                File.Exists(_template.Background))
                return true;
            MessageBox.Show(
                "The template does not contain a valid background image path.\n" +
                "Open the Template Designer, load the background, and re-save the template.",
                "No Background Image", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        // ---------------------------------------------------------------
        // Event handlers
        // ---------------------------------------------------------------
        private void BtnChooseTemplate_Click(object? s, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title  = "Choose template JSON",
                Filter = "Template JSON|*.json|All|*.*",
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            _template           = TemplateConfig.LoadFromFile(dlg.FileName);
            _templateLabel.Text = Path.GetFileName(dlg.FileName);
            _statusLabel.Text   = $"Template: {Path.GetFileName(dlg.FileName)}";
        }

        private void BtnPreview_Click(object? s, EventArgs e)
        {
            if (!EnsureTemplate() || !EnsureBackground()) return;
            try
            {
                _preview?.Dispose();
                // Preview: use background image from template
                _preview = CertRenderer.Render(
                    _template!, GetFieldValues(), _template!.Background);
                _previewCanvas.Invalidate();
                _statusLabel.Text = "Preview generated (background for reference only).";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Render Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Save(string ext)
        {
            if (!EnsureTemplate()) return;
            // For Save we only need the template background to get image dimensions
            if (!EnsureBackground()) return;
            using var dlg = new SaveFileDialog
            {
                Title      = $"Save certificate as {ext.ToUpper()}",
                Filter     = $"{ext.ToUpper()} files|*.{ext}",
                DefaultExt = ext,
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            try
            {
                // Save fields-only (no background)
                CertRenderer.SaveToFile(
                    _template!, GetFieldValues(), _template!.Background, dlg.FileName);
                MessageBox.Show($"Certificate saved to:\n{dlg.FileName}", "Saved",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                _statusLabel.Text = $"Saved: {Path.GetFileName(dlg.FileName)}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Save Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnPrint_Click(object? s, EventArgs e)
        {
            if (!EnsureTemplate() || !EnsureBackground()) return;
            try
            {
                // Print fields-only (no background)
                CertRenderer.Print(
                    _template!, GetFieldValues(), _template!.Background);
                _statusLabel.Text = "Sent to printer.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Print Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnLoadRecord_Click(object? s, EventArgs e)
        {
            if (_recList.SelectedIndex < 0) return;
            var rec = _records[_recList.SelectedIndex];
            _fields["Name"].Text         = rec.Name;
            _fields["Age Group"].Text    = rec.AgeGroup;
            _fields["Gender"].Text       = rec.Gender;
            _fields["Representing"].Text = rec.Representing;
            _fields["Event"].Text        = rec.Event;
            _fields["Place"].Text        = rec.Place;
            _fields["Timing"].Text       = rec.Timing;
            _statusLabel.Text = $"Loaded: {rec.Name}";
        }

        private void BtnBatch_Click(object? s, EventArgs e)
        {
            if (_records.Count == 0)
            {
                MessageBox.Show("No records in the main window.", "No Records",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!EnsureTemplate() || !EnsureBackground()) return;

            using var dlg = new FolderBrowserDialog
                { Description = "Select output folder for batch certificates" };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            try
            {
                var dicts = _records.Select(r => r.ToDictionary()).ToList();
                // Batch: fields-only (no background)
                var paths = CertRenderer.RenderBatch(
                    _template!, dicts, _template!.Background, dlg.SelectedPath);
                MessageBox.Show($"{paths.Count} certificates saved to:\n{dlg.SelectedPath}",
                                "Batch Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _statusLabel.Text = $"Batch: {paths.Count} certs in {dlg.SelectedPath}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Batch Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ---------------------------------------------------------------
        // Double-buffered panel - eliminates ghost image on resize
        // ---------------------------------------------------------------
        private sealed class DoubleBufferedPanel : Panel
        {
            public DoubleBufferedPanel()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.AllPaintingInWmPaint  |
                         ControlStyles.UserPaint, true);
                UpdateStyles();
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _preview?.Dispose();
            base.OnFormClosed(e);
        }
    }
}
