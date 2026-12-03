using System.Collections.Generic;
using System.IO;
using System.Text;
using ClosedXML.Excel;
using CertManager.Models;

namespace CertManager.Services
{
    /// <summary>
    /// Exports a list of CertRecords to CSV or Excel (.xlsx).
    /// </summary>
    public static class RecordExporter
    {
        public static void ExportCsv(IList<CertRecord> records, string filePath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Name,Age Group,Gender,Representing,Place,Timing");
            foreach (var r in records)
                sb.AppendLine(
                    $"{Esc(r.Name)},{Esc(r.AgeGroup)},{Esc(r.Gender)}," +
                    $"{Esc(r.Representing)},{Esc(r.Place)},{Esc(r.Timing)}");
            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        }

        public static void ExportExcel(IList<CertRecord> records, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Certificates");

            // Header row
            string[] headers = { "Name","Age Group","Gender","Representing","Place","Timing" };
            for (int c = 0; c < headers.Length; c++)
            {
                ws.Cell(1, c + 1).Value = headers[c];
                ws.Cell(1, c + 1).Style.Font.Bold = true;
                ws.Cell(1, c + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#00bcd4");
                ws.Cell(1, c + 1).Style.Font.FontColor = XLColor.White;
            }

            // Data rows
            for (int r = 0; r < records.Count; r++)
            {
                var rec = records[r];
                ws.Cell(r + 2, 1).Value = rec.Name;
                ws.Cell(r + 2, 2).Value = rec.AgeGroup;
                ws.Cell(r + 2, 3).Value = rec.Gender;
                ws.Cell(r + 2, 4).Value = rec.Representing;
                ws.Cell(r + 2, 5).Value = rec.Place;
                ws.Cell(r + 2, 6).Value = rec.Timing;
            }

            ws.Columns().AdjustToContents();
            ws.SheetView.FreezeRows(1);
            wb.SaveAs(filePath);
        }

        // Wrap value in quotes if it contains a comma or quote; escape inner quotes
        private static string Esc(string v)
        {
            if (v.Contains(',') || v.Contains('"') || v.Contains('\n'))
                return $"\"{v.Replace("\"", "\"\"")}\"";
            return v;
        }
    }
}
