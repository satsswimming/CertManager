using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.IO;
using CertManager.Models;

namespace CertManager.Services
{
    public static class CertRenderer
    {
        public static Bitmap Render(TemplateConfig template,
                                    Dictionary<string, string> fieldValues,
                                    string certImagePath)
        {
            if (!File.Exists(certImagePath))
                throw new FileNotFoundException($"Certificate image not found: {certImagePath}");

            Bitmap bmp;
            using (var src = new Bitmap(certImagePath))
                bmp = new Bitmap(src);

            using var g = Graphics.FromImage(bmp);
            g.PageUnit = GraphicsUnit.Pixel;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            StampAll(g, template, fieldValues);
            return bmp;
        }

        public static Bitmap RenderFieldsOnly(TemplateConfig template,
                                              Dictionary<string, string> fieldValues,
                                              string certImagePath)
        {
            int width = template.ImageWidth, height = template.ImageHeight;
            if (width <= 0 || height <= 0)
            {
                // Legacy template without stored dimensions: read from image.
                if (!File.Exists(certImagePath))
                    throw new FileNotFoundException($"Certificate image not found: {certImagePath}");
                using var src = new Bitmap(certImagePath);
                width = src.Width; height = src.Height;
            }

            var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.PageUnit = GraphicsUnit.Pixel;
            g.Clear(Color.Transparent);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            StampAll(g, template, fieldValues);
            return bmp;
        }

        public static void SaveToFile(TemplateConfig template,
                                      Dictionary<string, string> fieldValues,
                                      string certImagePath, string outputPath)
        {
            using var bmp = RenderFieldsOnly(template, fieldValues, certImagePath);
            var fmt = Path.GetExtension(outputPath).ToLowerInvariant() == ".jpg"
                      ? ImageFormat.Jpeg : ImageFormat.Png;
            bmp.Save(outputPath, fmt);
        }

        public static List<string> RenderBatch(TemplateConfig template,
                                               List<Dictionary<string, string>> records,
                                               string certImagePath,
                                               string outputDir, string ext = "png")
        {
            Directory.CreateDirectory(outputDir);
            ext = ext.TrimStart('.').ToLowerInvariant();
            var paths = new List<string>();
            for (int i = 0; i < records.Count; i++)
            {
                var rec      = records[i];
                var namePart = (rec.TryGetValue("Name", out var n) ? n : $"cert_{i + 1}")
                               .Replace(" ", "_");
                if (namePart.Length > 30) namePart = namePart[..30];
                var path = Path.Combine(outputDir, $"{i + 1:D3}_{namePart}.{ext}");
                SaveToFile(template, rec, certImagePath, path);
                paths.Add(path);
            }
            return paths;
        }

        public static void Print(TemplateConfig template,
                                 Dictionary<string, string> fieldValues,
                                 string certImagePath, string? printerName = null)
        {
            var tmp = Path.Combine(Path.GetTempPath(), $"cert_{Guid.NewGuid():N}.png");
            try
            {
                using var bmp = RenderFieldsOnly(template, fieldValues, certImagePath);
                bmp.Save(tmp, ImageFormat.Png);
                PrintFile(tmp, printerName);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        // ---------------------------------------------------------------
        // Core stamping logic - uses new Placements list, falls back to
        // legacy Fields / CustomTexts if Placements is empty.
        // ---------------------------------------------------------------
        private static void StampAll(Graphics g, TemplateConfig template,
                                     Dictionary<string, string> fieldValues)
        {
            if (template.Placements.Count > 0)
            {
                StampPlacements(g, template, fieldValues);
            }
            else
            {
                // Legacy path
                StampFieldsLegacy(g, template, fieldValues);
                StampCustomTextsLegacy(g, template);
            }
        }

        private static void StampPlacements(Graphics g, TemplateConfig template,
                                            Dictionary<string, string> fieldValues)
        {
            foreach (var p in template.Placements)
            {
                string text;
                if (p.Kind == "custom")
                {
                    text = p.Name;
                }
                else
                {
                    if (!fieldValues.TryGetValue(p.Name, out text!) ||
                        string.IsNullOrWhiteSpace(text))
                        continue;
                }

                if (string.IsNullOrWhiteSpace(text)) continue;

                var style    = p.Bold ? FontStyle.Bold : FontStyle.Regular;
                var fontName = string.IsNullOrWhiteSpace(p.FontName) ? "Arial" : p.FontName;
                using var font  = new Font(fontName, p.FontSize, style, GraphicsUnit.Pixel);
                using var brush = new SolidBrush(p.GetColor());

                // p.Y is the bottom edge; draw text so its top starts at Y - lineHeight
                float lineH = font.GetHeight(g);
                float drawY = p.Y - lineH;

                if (p.Width > 0)
                {
                    // Center-align text within the designer-specified width.
                    var layoutRect = new RectangleF(p.X, drawY, p.Width, lineH * 2);
                    using var sf = new StringFormat
                    {
                        Alignment   = StringAlignment.Center,
                        Trimming    = StringTrimming.EllipsisCharacter,
                        FormatFlags = StringFormatFlags.NoWrap,
                    };
                    g.DrawString(text, font, brush, layoutRect, sf);
                }
                else
                {
                    g.DrawString(text, font, brush, p.X, drawY);
                }
            }
        }

        // ---------------------------------------------------------------
        // Legacy renderers (old JSON format without placements)
        // ---------------------------------------------------------------
        private static void StampFieldsLegacy(Graphics g, TemplateConfig template,
                                              Dictionary<string, string> fieldValues)
        {
            foreach (var field in AppFields.All)
            {
                if (!fieldValues.TryGetValue(field, out var value) ||
                    string.IsNullOrWhiteSpace(value)) continue;
                if (!template.Fields.TryGetValue(field, out var cfg)) continue;

                var style    = cfg.Bold ? FontStyle.Bold : FontStyle.Regular;
                var fontName = string.IsNullOrWhiteSpace(cfg.FontName) ? "Arial" : cfg.FontName;
                using var font  = new Font(fontName, cfg.FontSize, style, GraphicsUnit.Pixel);
                using var brush = new SolidBrush(cfg.GetColor());
                float drawY = cfg.Y - font.GetHeight(g);
                g.DrawString(value, font, brush, cfg.X, drawY);
            }
        }

        private static void StampCustomTextsLegacy(Graphics g, TemplateConfig template)
        {
            foreach (var ct in template.CustomTexts)
            {
                if (string.IsNullOrWhiteSpace(ct.Text)) continue;
                var style    = ct.Bold ? FontStyle.Bold : FontStyle.Regular;
                var fontName = string.IsNullOrWhiteSpace(ct.FontName) ? "Arial" : ct.FontName;
                using var font  = new Font(fontName, ct.FontSize, style, GraphicsUnit.Pixel);
                using var brush = new SolidBrush(ct.GetColor());
                float drawY = ct.Y - font.GetHeight(g);
                g.DrawString(ct.Text, font, brush, ct.X, drawY);
            }
        }

        // ---------------------------------------------------------------
        private static void PrintFile(string imagePath, string? printerName)
        {
            using var bmp = new Bitmap(imagePath);
            var doc = new PrintDocument();
            if (!string.IsNullOrEmpty(printerName))
                doc.PrinterSettings.PrinterName = printerName;
            doc.PrintPage += (_, e) =>
            {
                if (e.Graphics == null) return;
                var bounds = e.PageBounds;
                float scale = Math.Min((float)bounds.Width / bmp.Width,
                                       (float)bounds.Height / bmp.Height);
                int w = (int)(bmp.Width * scale), h = (int)(bmp.Height * scale);
                int x = (bounds.Width - w) / 2,   y = (bounds.Height - h) / 2;
                e.Graphics.DrawImage(bmp, x, y, w, h);
            };
            doc.Print();
        }
    }
}
