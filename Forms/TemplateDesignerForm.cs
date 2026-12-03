using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CertManager.Models;

namespace CertManager.Forms
{
    /// <summary>
    /// Three-panel template designer:
    ///   LEFT   - Chip palette (field chips + custom text chips, fixed font, read-only display)
    ///   CENTRE - Certificate canvas (transparent dotted placement boxes, drag + resize)
    ///   RIGHT  - Properties panel (font / size / bold / color of the selected placement)
    ///
    /// The background image is scaled to fit the canvas (both axes, aspect-ratio preserved)
    /// and centred.  Placement coordinates are stored relative to the image origin so they
    /// map correctly to the rendered certificate regardless of canvas size.
    /// </summary>
    public class TemplateDesignerForm : Form
    {
        // ---------------------------------------------------------------
        // Layout constants
        // ---------------------------------------------------------------
        private const int PaletteW     = 180;
        private const int PropsW       = 268;
        private const int HandleSz     = 9;    // resize-handle square (bottom-right)
        private const int DefaultPlaceW = 200;
        private const int DefaultPlaceH = 36;

        // ---------------------------------------------------------------
        // State
        // ---------------------------------------------------------------
        private string?  _bgImagePath;
        private Bitmap?  _bgBitmap;
        // Canvas-to-image-pixel scale factors (updated every Paint)
        private float _scaleX = 1f, _scaleY = 1f;
        // Top-left pixel of the drawn image inside the canvas (centred letterbox)
        private int   _imgOffX = 0, _imgOffY = 0;

        private readonly List<PlacedItem> _items = new();
        private int _nextId = 1;

        // Interaction state
        private int    _selIdx      = -1;
        private bool   _dragging    = false;
        private bool   _resizing    = false;
        private PointF _dragOff;
        private PointF _resizeStart;
        private SizeF  _resizeOrigSz;

        private string? _paletteDragData;

        // ---------------------------------------------------------------
        // Controls
        // ---------------------------------------------------------------
        private Panel                _canvas      = null!;
        private StatusStrip          _statusStrip = null!;
        private ToolStripStatusLabel _statusLabel = null!;

        private ListBox       _fieldPalette    = null!;
        private TextBox       _customTextEntry = null!;
        private Button        _btnAddCustom    = null!;
        private ListBox       _customPalette   = null!;

        private ComboBox      _propFont   = null!;
        private NumericUpDown _propSize   = null!;
        private CheckBox      _propBold   = null!;
        private Panel         _propColor  = null!;
        private Button        _btnDelete  = null!;
        private TextBox       _coordBox   = null!;

        private bool _suppressProp = false;

        // ---------------------------------------------------------------
        private class PlacedItem
        {
            public int        Id;
            public string     Kind     = "field";
            public string     Name     = "";
            public RectangleF Rect;          // canvas coords (top-left + size)
            public float      FontSize = 24f;
            public bool       Bold;
            public string     HexColor = "#000000";
            public string     FontName = "Arial";
            public Color      Color    => ColorTranslator.FromHtml(HexColor);
        }

        // ---------------------------------------------------------------
        public TemplateDesignerForm()
        {
            Text          = "Certificate Template Designer";
            Size          = new Size(1280, 820);
            MinimumSize   = new Size(1050, 660);
            StartPosition = FormStartPosition.CenterParent;
            BackColor     = ColorTranslator.FromHtml("#1a2a3a");
            BuildUi();
        }

        // ---------------------------------------------------------------
        // UI BUILD
        // ---------------------------------------------------------------
        private void BuildUi()
        {
            _statusStrip = new StatusStrip { BackColor = ColorTranslator.FromHtml("#111d29") };
            _statusLabel = new ToolStripStatusLabel(
                "Drag a chip from the left palette and drop it onto the certificate.")
            { ForeColor = ColorTranslator.FromHtml("#80cbc4") };
            _statusStrip.Items.Add(_statusLabel);
            Controls.Add(_statusStrip);

            var tb = new Panel { Dock = DockStyle.Top, Height = 42,
                                 BackColor = ColorTranslator.FromHtml("#243447") };
            Controls.Add(tb);
            AddToolBtn(tb, "Load Background",    BtnLoadBg_Click,   null, 4);
            AddToolBtn(tb, "Load Template JSON", BtnLoadJSON_Click, null, 170);
            AddToolBtn(tb, "Save Template JSON", BtnSaveJSON_Click,
                       ColorTranslator.FromHtml("#007a3d"), 336);
            AddToolBtn(tb, "Clear Canvas",       (_, __) => ClearCanvas(),
                       ColorTranslator.FromHtml("#7a3d00"), 502);

            var leftPanel = new Panel { Dock = DockStyle.Left, Width = PaletteW,
                                        BackColor = ColorTranslator.FromHtml("#1e3448") };
            Controls.Add(leftPanel);
            BuildPalettePanel(leftPanel);

            var rightPanel = new Panel { Dock = DockStyle.Right, Width = PropsW,
                                         BackColor = ColorTranslator.FromHtml("#243447"),
                                         Padding = new Padding(8), AutoScroll = true };
            Controls.Add(rightPanel);
            BuildPropsPanel(rightPanel);

            _canvas = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorTranslator.FromHtml("#0d1a26"),
                BorderStyle = BorderStyle.FixedSingle,
                AllowDrop = true,
            };
            Controls.Add(_canvas);
            _canvas.Paint     += Canvas_Paint;
            _canvas.MouseDown += Canvas_MouseDown;
            _canvas.MouseMove += Canvas_MouseMove;
            _canvas.MouseUp   += Canvas_MouseUp;
            _canvas.DragEnter += Canvas_DragEnter;
            _canvas.DragDrop  += Canvas_DragDrop;
            _canvas.Resize    += (_, __) => _canvas.Invalidate();
        }

        private void BuildPalettePanel(Panel p)
        {
            int y = 8;
            PLabel(p, "FIELD CHIPS", ref y, "#00bcd4");

            _fieldPalette = new ListBox
            {
                Location = new Point(6, y), Size = new Size(p.Width - 12, 220),
                BackColor = ColorTranslator.FromHtml("#0d1a26"), ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BorderStyle = BorderStyle.None, SelectionMode = SelectionMode.One,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            foreach (var f in AppFields.All) _fieldPalette.Items.Add(f);
            _fieldPalette.MouseDown += PaletteMouse_Down;
            _fieldPalette.MouseMove += PaletteMouse_Move;
            p.Controls.Add(_fieldPalette);
            y += 228;

            PLabel(p, "CUSTOM TEXT CHIPS", ref y, "#00bcd4");

            _customTextEntry = new TextBox
            {
                Location = new Point(6, y), Size = new Size(p.Width - 12, 22),
                BackColor = ColorTranslator.FromHtml("#0d1a26"), ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f), BorderStyle = BorderStyle.FixedSingle,
                PlaceholderText = "Type static text...",
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            p.Controls.Add(_customTextEntry);
            y += 26;

            _btnAddCustom = new Button
            {
                Text = "+ Add", Location = new Point(6, y), Size = new Size(p.Width - 12, 24),
                BackColor = ColorTranslator.FromHtml("#2e7d32"), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            _btnAddCustom.FlatAppearance.BorderSize = 0;
            _btnAddCustom.Click += BtnAddCustomText_Click;
            p.Controls.Add(_btnAddCustom);
            y += 28;

            _customPalette = new ListBox
            {
                Location = new Point(6, y), Size = new Size(p.Width - 12, 200),
                BackColor = ColorTranslator.FromHtml("#0d1a26"), ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f), BorderStyle = BorderStyle.None,
                SelectionMode = SelectionMode.One,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            _customPalette.MouseDown += PaletteCustom_MouseDown;
            _customPalette.MouseMove += PaletteCustom_MouseMove;
            var ctx = new ContextMenuStrip();
            ctx.Items.Add("Remove from palette", null, (_, __) =>
            {
                int i = _customPalette.SelectedIndex;
                if (i >= 0) _customPalette.Items.RemoveAt(i);
            });
            _customPalette.ContextMenuStrip = ctx;
            p.Controls.Add(_customPalette);

            y += 208;
            p.Controls.Add(new Label
            {
                Text = "Drag chips onto the\ncertificate canvas.",
                Location = new Point(6, y), Size = new Size(p.Width - 12, 40),
                ForeColor = ColorTranslator.FromHtml("#607d8b"),
                Font = new Font("Segoe UI", 7.5f, FontStyle.Italic),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            });
        }

        private void BuildPropsPanel(Panel p)
        {
            int y = 6;
            var allFonts = FontFamily.Families.Select(f => f.Name).OrderBy(n => n).ToArray();

            PLabel(p, "PLACEMENT PROPERTIES", ref y, "#00bcd4");
            PLabel(p, "Font family", ref y, "#80cbc4");

            _propFont = new ComboBox
            {
                Location = new Point(8, y), Size = new Size(PropsW - 20, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = ColorTranslator.FromHtml("#0d1a26"), ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f), FlatStyle = FlatStyle.Flat,
            };
            _propFont.Items.AddRange(allFonts);
            if (_propFont.Items.Count > 0) _propFont.SelectedIndex = 0;
            p.Controls.Add(_propFont);
            y += 28;

            PLabel(p, "Font size (px)", ref y, "#80cbc4");
            _propSize = new NumericUpDown
            {
                Location = new Point(8, y), Size = new Size(90, 24),
                Minimum = 6, Maximum = 300, Value = 24,
                BackColor = ColorTranslator.FromHtml("#0d1a26"), ForeColor = Color.White,
            };
            p.Controls.Add(_propSize);
            y += 30;

            _propBold = new CheckBox
            {
                Text = "Bold", Location = new Point(8, y), ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f), AutoSize = true,
            };
            p.Controls.Add(_propBold);
            y += 26;

            PLabel(p, "Text color", ref y, "#80cbc4");
            _propColor = new Panel
            {
                Location = new Point(8, y), Size = new Size(40, 22),
                BackColor = Color.Black, BorderStyle = BorderStyle.FixedSingle,
                Cursor = Cursors.Hand,
            };
            _propColor.Click += PropColor_Click;
            p.Controls.Add(_propColor);
            y += 32;

            _propFont.SelectedIndexChanged += (_, __) => LiveUpdate();
            _propSize.ValueChanged         += (_, __) => LiveUpdate();
            _propBold.CheckedChanged       += (_, __) => LiveUpdate();

            p.Controls.Add(MkSep(y, PropsW - 16)); y += 14;

            _btnDelete = new Button
            {
                Text = "Delete Selected Placement",
                Location = new Point(8, y), Size = new Size(PropsW - 20, 28),
                BackColor = ColorTranslator.FromHtml("#7a1a1a"), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
            };
            _btnDelete.FlatAppearance.BorderSize = 0;
            _btnDelete.Click += (_, __) => DeleteSelected();
            p.Controls.Add(_btnDelete);
            y += 36;

            p.Controls.Add(MkSep(y, PropsW - 16)); y += 14;

            PLabel(p, "Image coordinates (px)", ref y, "#80cbc4");
            _coordBox = new TextBox
            {
                Location = new Point(8, y), Size = new Size(PropsW - 20, 140),
                Multiline = true, ReadOnly = true,
                BackColor = ColorTranslator.FromHtml("#0d1a26"),
                ForeColor = ColorTranslator.FromHtml("#80cbc4"),
                Font = new Font("Courier New", 7.5f), ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
            };
            p.Controls.Add(_coordBox);

            UpdatePropsPanel();
        }

        // ---------------------------------------------------------------
        // Double-buffered panel to prevent flicker and ghost images on resize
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

        // ---------------------------------------------------------------
        // COORDINATE HELPERS
        // Canvas coords  <->  Image-pixel coords
        // ---------------------------------------------------------------
        // Convert a canvas-X to image-pixel X
        private float CanvasToImgX(float cx) => (cx - _imgOffX) * _scaleX;
        // Convert a canvas-Y to image-pixel Y
        private float CanvasToImgY(float cy) => (cy - _imgOffY) * _scaleY;
        // Convert image-pixel X to canvas X
        private float ImgToCanvasX(float ix) => ix / _scaleX + _imgOffX;
        // Convert image-pixel Y to canvas Y
        private float ImgToCanvasY(float iy) => iy / _scaleY + _imgOffY;

        // ---------------------------------------------------------------
        // PALETTE DRAG
        // ---------------------------------------------------------------
        private PointF _palDragStart;
        private bool   _palDragging;

        private void PaletteMouse_Down(object? s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _palDragStart = e.Location; _palDragging = false; }
        }

        private void PaletteMouse_Move(object? s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _palDragging) return;
            if (Math.Abs(e.X - _palDragStart.X) < 4 && Math.Abs(e.Y - _palDragStart.Y) < 4) return;
            int idx = _fieldPalette.IndexFromPoint(e.Location);
            if (idx < 0) return;
            _palDragging     = true;
            _paletteDragData = $"field:{_fieldPalette.Items[idx]}";
            _fieldPalette.DoDragDrop(_paletteDragData, DragDropEffects.Copy);
        }

        private void BtnAddCustomText_Click(object? s, EventArgs e)
        {
            var txt = _customTextEntry.Text.Trim();
            if (string.IsNullOrEmpty(txt)) return;
            if (!_customPalette.Items.Contains(txt)) _customPalette.Items.Add(txt);
            _customTextEntry.Clear();
        }

        private PointF _custDragStart;
        private bool   _custDragging;

        private void PaletteCustom_MouseDown(object? s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _custDragStart = e.Location; _custDragging = false; }
        }

        private void PaletteCustom_MouseMove(object? s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _custDragging) return;
            if (Math.Abs(e.X - _custDragStart.X) < 4 && Math.Abs(e.Y - _custDragStart.Y) < 4) return;
            int idx = _customPalette.IndexFromPoint(e.Location);
            if (idx < 0) return;
            _custDragging    = true;
            _paletteDragData = $"custom:{_customPalette.Items[idx]}";
            _customPalette.DoDragDrop(_paletteDragData, DragDropEffects.Copy);
        }

        // ---------------------------------------------------------------
        // CANVAS DRAG-DROP
        // ---------------------------------------------------------------
        private void Canvas_DragEnter(object? s, DragEventArgs e)
        {
            if (e.Data?.GetDataPresent(DataFormats.StringFormat) == true)
                e.Effect = DragDropEffects.Copy;
        }

        private void Canvas_DragDrop(object? s, DragEventArgs e)
        {
            var data = e.Data?.GetData(DataFormats.StringFormat) as string;
            if (data == null) return;
            var pt = _canvas.PointToClient(new Point(e.X, e.Y));
            int colon = data.IndexOf(':');
            if (colon < 0) return;
            string kind = data[..colon];
            string name = data[(colon + 1)..];

            _items.Add(new PlacedItem
            {
                Id       = _nextId++,
                Kind     = kind,
                Name     = name,
                Rect     = new RectangleF(pt.X - DefaultPlaceW / 2f,
                                          pt.Y - DefaultPlaceH / 2f,
                                          DefaultPlaceW, DefaultPlaceH),
                FontSize = 24f,
                HexColor = kind == "field" ? AppFields.DefaultHexColor(name) : "#1a237e",
                FontName = "Arial",
            });
            _selIdx = _items.Count - 1;
            UpdatePropsPanel();
            _canvas.Invalidate();
            _statusLabel.Text =
                $"Placed: {(kind == "custom" ? $"\"{name}\"" : name)}  — drag to position, pull corner to resize.";
        }

        // ---------------------------------------------------------------
        // CANVAS PAINT
        // ---------------------------------------------------------------
        private void Canvas_Paint(object? s, PaintEventArgs e)
        {
            var g = e.Graphics;

            if (_bgBitmap != null)
            {
                int cw = _canvas.ClientSize.Width;
                int ch = _canvas.ClientSize.Height;
                float sc = Math.Min((float)cw / _bgBitmap.Width,
                                    (float)ch / _bgBitmap.Height);
                int dw = (int)(_bgBitmap.Width  * sc);
                int dh = (int)(_bgBitmap.Height * sc);
                _imgOffX = (cw - dw) / 2;
                _imgOffY = (ch - dh) / 2;
                _scaleX  = (float)_bgBitmap.Width  / dw;
                _scaleY  = (float)_bgBitmap.Height / dh;
                g.DrawImage(_bgBitmap, _imgOffX, _imgOffY, dw, dh);
            }
            else
            {
                _scaleX = _scaleY = 1f;
                _imgOffX = _imgOffY = 0;
            }

            using var sf = new StringFormat
            {
                Alignment     = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming      = StringTrimming.EllipsisCharacter,
                FormatFlags   = StringFormatFlags.NoWrap,
            };

            for (int i = 0; i < _items.Count; i++)
                DrawPlacement(g, _items[i], i == _selIdx, sf);

            UpdateCoordBox();
        }

        private void DrawPlacement(Graphics g, PlacedItem item, bool selected, StringFormat sf)
        {
            var r = item.Rect;

            using var dashPen = new Pen(selected ? Color.Yellow : Color.White,
                                        selected ? 2f : 1f)
            {
                DashStyle   = DashStyle.Dash,
                DashPattern = new float[] { 4f, 3f },
            };
            g.DrawRectangle(dashPen, r.X, r.Y, r.Width, r.Height);

            float previewPt = Math.Max(5f, Math.Min(item.FontSize / _scaleY, r.Height - 4f));
            var   style     = item.Bold ? FontStyle.Bold : FontStyle.Regular;
            using var font  = CreateSafeFont(item.FontName, previewPt, style);
            using var brush = new SolidBrush(item.Color);
            string label    = item.Kind == "custom" ? $"\"{item.Name}\"" : item.Name;
            g.DrawString(label, font, brush,
                         new RectangleF(r.X + 3, r.Y, r.Width - 6, r.Height), sf);

            if (selected)
            {
                var h = GetHandleRect(item);
                g.FillRectangle(Brushes.Yellow, h);
                g.DrawRectangle(Pens.DarkGoldenrod, h.X, h.Y, h.Width, h.Height);
            }
        }

        private static RectangleF GetHandleRect(PlacedItem item)
        {
            var r = item.Rect;
            return new RectangleF(r.Right - HandleSz, r.Bottom - HandleSz, HandleSz, HandleSz);
        }

        // ---------------------------------------------------------------
        // CANVAS MOUSE
        // ---------------------------------------------------------------
        private void Canvas_MouseDown(object? s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            var pt = new PointF(e.X, e.Y);

            if (_selIdx >= 0 && GetHandleRect(_items[_selIdx]).Contains(pt))
            {
                _resizing = true; _resizeStart = pt;
                _resizeOrigSz = _items[_selIdx].Rect.Size;
                return;
            }

            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (!_items[i].Rect.Contains(pt)) continue;
                _selIdx   = i;
                _dragging = true;
                _dragOff  = new PointF(pt.X - _items[i].Rect.X, pt.Y - _items[i].Rect.Y);
                UpdatePropsPanel();
                _canvas.Invalidate();
                return;
            }

            _selIdx = -1;
            UpdatePropsPanel();
            _canvas.Invalidate();
        }

        private void Canvas_MouseMove(object? s, MouseEventArgs e)
        {
            var pt = new PointF(e.X, e.Y);

            if (_selIdx >= 0 && !_dragging && !_resizing)
            {
                var h = GetHandleRect(_items[_selIdx]);
                _canvas.Cursor = h.Contains(pt) ? Cursors.SizeNWSE :
                                 _items[_selIdx].Rect.Contains(pt) ? Cursors.SizeAll :
                                 Cursors.Default;
            }

            if (_resizing && _selIdx >= 0)
            {
                float nw = Math.Max(20f, _resizeOrigSz.Width  + pt.X - _resizeStart.X);
                float nh = Math.Max(14f, _resizeOrigSz.Height + pt.Y - _resizeStart.Y);
                var r = _items[_selIdx].Rect;
                _items[_selIdx].Rect = new RectangleF(r.X, r.Y, nw, nh);
                _canvas.Invalidate();
                return;
            }

            if (_dragging && _selIdx >= 0)
            {
                var r = _items[_selIdx].Rect;
                _items[_selIdx].Rect = new RectangleF(
                    pt.X - _dragOff.X, pt.Y - _dragOff.Y, r.Width, r.Height);
                _canvas.Invalidate();
            }
        }

        private void Canvas_MouseUp(object? s, MouseEventArgs e)
        {
            _dragging = _resizing = false;
            _canvas.Cursor = Cursors.Default;
        }

        // ---------------------------------------------------------------
        // PROPERTIES
        // ---------------------------------------------------------------
        private void LiveUpdate()
        {
            if (_suppressProp || _selIdx < 0 || _selIdx >= _items.Count) return;
            var item = _items[_selIdx];
            item.FontName = _propFont.SelectedItem?.ToString() ?? "Arial";
            item.FontSize = (float)_propSize.Value;
            item.Bold     = _propBold.Checked;
            item.HexColor = ColorTranslator.ToHtml(_propColor.BackColor);
            _canvas.Invalidate();
        }

        private void PropColor_Click(object? s, EventArgs e)
        {
            using var dlg = new ColorDialog { Color = _propColor.BackColor };
            if (dlg.ShowDialog() == DialogResult.OK) { _propColor.BackColor = dlg.Color; LiveUpdate(); }
        }

        private void UpdatePropsPanel()
        {
            bool has = _selIdx >= 0 && _selIdx < _items.Count;
            _propFont.Enabled  = has;
            _propSize.Enabled  = has;
            _propBold.Enabled  = has;
            _propColor.Enabled = has;
            _btnDelete.Enabled = has;

            if (!has) { UpdateCoordBox(); return; }

            var item = _items[_selIdx];
            _suppressProp        = true;
            _propSize.Value      = (decimal)Math.Clamp(item.FontSize, 6f, 300f);
            _propBold.Checked    = item.Bold;
            _propColor.BackColor = item.Color;
            SelectCombo(_propFont, item.FontName);
            _suppressProp        = false;
            UpdateCoordBox();
        }

        private void DeleteSelected()
        {
            if (_selIdx < 0 || _selIdx >= _items.Count) return;
            _items.RemoveAt(_selIdx);
            _selIdx = _items.Count > 0 ? Math.Min(_selIdx, _items.Count - 1) : -1;
            UpdatePropsPanel();
            _canvas.Invalidate();
        }

        private void UpdateCoordBox()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                var r    = item.Rect;
                // Convert canvas rect to image-pixel coordinates
                int ix = (int)CanvasToImgX(r.X);
                int iy = (int)CanvasToImgY(r.Y + r.Height); // bottom edge = text baseline Y
                int iw = (int)(r.Width * _scaleX);
                string mark = i == _selIdx ? "*" : " ";
                string lbl  = item.Kind == "custom"
                              ? (item.Name.Length > 8 ? item.Name[..8] : item.Name)
                              : item.Name;
                sb.AppendLine($"{mark}{lbl,-10} x={ix,4} y={iy,4} w={iw,4}");
            }
            _coordBox.Text = sb.ToString();
        }

        // ---------------------------------------------------------------
        // TOOLBAR
        // ---------------------------------------------------------------
        private void BtnLoadBg_Click(object? s, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Select blank certificate image",
                Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tiff|All|*.*",
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            _bgBitmap?.Dispose();
            _bgBitmap    = new Bitmap(dlg.FileName);
            _bgImagePath = dlg.FileName;
            _canvas.Invalidate();
            _statusLabel.Text = $"Background: {Path.GetFileName(dlg.FileName)}  " +
                                 $"({_bgBitmap.Width} x {_bgBitmap.Height} px)";
        }

        private void BtnSaveJSON_Click(object? s, EventArgs e)
        {
            using var dlg = new SaveFileDialog
            { Title = "Save template JSON", Filter = "JSON|*.json", DefaultExt = "json" };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            _canvas.Refresh(); // ensure _scaleX/Y and _imgOff are up-to-date

            var template = new TemplateConfig
            {
                Background = _bgImagePath ?? "",
                ImageWidth  = _bgBitmap?.Width  ?? 0,
                ImageHeight = _bgBitmap?.Height ?? 0,
            };
            foreach (var item in _items)
            {
                var r = item.Rect;
                // FontSize is stored as canvas-display points; multiply by _scaleY to
                // convert to image-pixel size so the renderer draws text at the right scale.
                template.Placements.Add(new Placement
                {
                    Kind         = item.Kind,
                    Name         = item.Name,
                    X            = (int)CanvasToImgX(r.X),
                    Y            = (int)CanvasToImgY(r.Y + r.Height),
                    Width        = (int)(r.Width  * _scaleX),
                    CanvasHeight = (int)r.Height,
                    FontSize     = item.FontSize * _scaleY,
                    FontName     = item.FontName,
                    Color        = item.HexColor,
                    Bold         = item.Bold,
                });
            }

            template.SaveToFile(dlg.FileName);
            MessageBox.Show($"Template saved:\n{dlg.FileName}", "Saved",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            _statusLabel.Text = $"Saved: {Path.GetFileName(dlg.FileName)}";
        }

        private void BtnLoadJSON_Click(object? s, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            { Title = "Load template JSON", Filter = "JSON|*.json|All|*.*" };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            var template = TemplateConfig.LoadFromFile(dlg.FileName);

            if (!string.IsNullOrEmpty(template.Background) && File.Exists(template.Background))
            {
                _bgBitmap?.Dispose();
                _bgBitmap    = new Bitmap(template.Background);
                _bgImagePath = template.Background;
            }

            _canvas.Refresh(); // ensure _scaleX/Y and _imgOff are up-to-date

            _items.Clear();
            _selIdx = -1;

            if (template.Placements.Count > 0)
            {
                foreach (var p in template.Placements)
                {
                    float canvasH = p.CanvasHeight > 0 ? p.CanvasHeight : DefaultPlaceH;
                    float canvasW = p.Width > 0 ? p.Width / _scaleX : DefaultPlaceW;
                    float canvasX = ImgToCanvasX(p.X);
                    float canvasY = ImgToCanvasY(p.Y) - canvasH; // top = bottom - height
                    _items.Add(new PlacedItem
                    {
                        Id       = _nextId++, Kind = p.Kind, Name = p.Name,
                        Rect     = new RectangleF(canvasX, canvasY, canvasW, canvasH),
                        // Divide stored image-pixel size back to canvas-display points
                        FontSize = _scaleY > 0 ? p.FontSize / _scaleY : p.FontSize, Bold = p.Bold,
                        HexColor = p.Color,
                        FontName = string.IsNullOrEmpty(p.FontName) ? "Arial" : p.FontName,
                    });
                }
            }
            else if (template.Fields.Count > 0 || template.CustomTexts.Count > 0)
            {
                // Legacy format
                foreach (var (field, cfg) in template.Fields)
                {
                    float canvasH = DefaultPlaceH;
                    _items.Add(new PlacedItem
                    {
                        Id       = _nextId++, Kind = "field", Name = field,
                        Rect     = new RectangleF(ImgToCanvasX(cfg.X),
                                                   ImgToCanvasY(cfg.Y) - canvasH,
                                                   DefaultPlaceW, canvasH),
                        FontSize = cfg.FontSize, Bold = cfg.Bold,
                        HexColor = cfg.Color,
                        FontName = string.IsNullOrEmpty(cfg.FontName) ? "Arial" : cfg.FontName,
                    });
                }
                foreach (var ct in template.CustomTexts)
                {
                    float canvasH = DefaultPlaceH;
                    if (!_customPalette.Items.Contains(ct.Text))
                        _customPalette.Items.Add(ct.Text);
                    _items.Add(new PlacedItem
                    {
                        Id       = _nextId++, Kind = "custom", Name = ct.Text,
                        Rect     = new RectangleF(ImgToCanvasX(ct.X),
                                                   ImgToCanvasY(ct.Y) - canvasH,
                                                   DefaultPlaceW, canvasH),
                        FontSize = ct.FontSize, Bold = ct.Bold,
                        HexColor = ct.Color,
                        FontName = string.IsNullOrEmpty(ct.FontName) ? "Arial" : ct.FontName,
                    });
                }
            }

            UpdatePropsPanel();
            _canvas.Invalidate();
            _statusLabel.Text = $"Loaded: {Path.GetFileName(dlg.FileName)}  ({_items.Count} placements)";
        }

        private void ClearCanvas()
        {
            if (_items.Count == 0) return;
            if (MessageBox.Show("Remove all placements?", "Clear Canvas",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _items.Clear();
            _selIdx = -1;
            UpdatePropsPanel();
            _canvas.Invalidate();
        }

        // ---------------------------------------------------------------
        // HELPERS
        // ---------------------------------------------------------------
        private static Font CreateSafeFont(string name, float size, FontStyle style)
        {
            if (size < 1f) size = 1f;
            try   { return new Font(name,       size, style); }
            catch { return new Font("Segoe UI", size, style); }
        }

        private static void SelectCombo(ComboBox cb, string name)
        {
            int idx = cb.Items.IndexOf(name);
            cb.SelectedIndex = idx >= 0 ? idx : 0;
        }

        private static void AddToolBtn(Panel tb, string text, EventHandler h, Color? back, int x)
        {
            var b = new Button
            {
                Text = text, Location = new Point(x, 6), Size = new Size(160, 30),
                BackColor = back ?? ColorTranslator.FromHtml("#0077a8"),
                ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand,
            };
            b.FlatAppearance.BorderSize = 0;
            b.Click += h;
            tb.Controls.Add(b);
        }

        private static void PLabel(Panel p, string text, ref int y, string hex)
        {
            p.Controls.Add(new Label
            {
                Text = text, Location = new Point(6, y),
                ForeColor = ColorTranslator.FromHtml(hex),
                Font = new Font("Segoe UI", 8f, FontStyle.Bold), AutoSize = true,
            });
            y += 20;
        }

        private static Label MkSep(int y, int w) => new()
        {
            BorderStyle = BorderStyle.Fixed3D, Size = new Size(w, 2),
            Location = new Point(8, y),
        };

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _bgBitmap?.Dispose();
            base.OnFormClosed(e);
        }
    }
}
