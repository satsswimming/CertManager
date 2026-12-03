using System.Collections.Generic;
using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.IO;

namespace CertManager.Models
{
    /// <summary>
    /// Per-field positioning and font settings (legacy - kept for backward compatibility).
    /// </summary>
    public class FieldConfig
    {
        [JsonPropertyName("x")]         public int    X        { get; set; }
        [JsonPropertyName("y")]         public int    Y        { get; set; }
        [JsonPropertyName("font_size")] public float  FontSize { get; set; } = 24f;
        [JsonPropertyName("font_name")] public string FontName { get; set; } = "Arial";
        [JsonPropertyName("color")]     public string Color    { get; set; } = "#000000";
        [JsonPropertyName("bold")]      public bool   Bold     { get; set; }

        public Color GetColor()
        {
            try { return ColorTranslator.FromHtml(Color); }
            catch { return System.Drawing.Color.Black; }
        }
    }

    /// <summary>
    /// A static text label (legacy - kept for backward compatibility).
    /// </summary>
    public class CustomTextEntry
    {
        [JsonPropertyName("text")]      public string Text     { get; set; } = "";
        [JsonPropertyName("x")]         public int    X        { get; set; }
        [JsonPropertyName("y")]         public int    Y        { get; set; }
        [JsonPropertyName("font_size")] public float  FontSize { get; set; } = 24f;
        [JsonPropertyName("font_name")] public string FontName { get; set; } = "Arial";
        [JsonPropertyName("color")]     public string Color    { get; set; } = "#000000";
        [JsonPropertyName("bold")]      public bool   Bold     { get; set; }

        public Color GetColor()
        {
            try { return ColorTranslator.FromHtml(Color); }
            catch { return System.Drawing.Color.Black; }
        }
    }

    /// <summary>
    /// A single placement of a field or custom text on the certificate canvas.
    /// Multiple placements of the same field/text are allowed, each with independent properties.
    /// X/Y are image-pixel coordinates.  Y is the bottom edge of the text line.
    /// Width is the maximum text width in image pixels (height is derived from the font at render time).
    /// CanvasHeight is only used by the designer for the visual bounding-box height; ignored by renderer.
    /// </summary>
    public class Placement
    {
        /// <summary>"field" or "custom"</summary>
        [JsonPropertyName("kind")]          public string Kind         { get; set; } = "field";
        /// <summary>Field name (e.g. "Name") or static text string.</summary>
        [JsonPropertyName("name")]          public string Name         { get; set; } = "";
        [JsonPropertyName("x")]             public int    X            { get; set; }
        [JsonPropertyName("y")]             public int    Y            { get; set; }
        [JsonPropertyName("width")]         public int    Width        { get; set; } = 300;
        [JsonPropertyName("canvas_height")] public int    CanvasHeight { get; set; } = 36;
        [JsonPropertyName("font_size")]     public float  FontSize     { get; set; } = 24f;
        [JsonPropertyName("font_name")]     public string FontName     { get; set; } = "Arial";
        [JsonPropertyName("color")]         public string Color        { get; set; } = "#000000";
        [JsonPropertyName("bold")]          public bool   Bold         { get; set; }

        public Color GetColor()
        {
            try { return ColorTranslator.FromHtml(Color); }
            catch { return System.Drawing.Color.Black; }
        }
    }

    /// <summary>
    /// Full template: background image path + list of placements.
    /// Legacy "fields" and "custom_texts" are retained for reading old JSON files.
    /// </summary>
    public class TemplateConfig
    {
        [JsonPropertyName("background")]   public string Background { get; set; } = "";

        /// <summary>Certificate image width in pixels (0 = unknown, read from image).</summary>
        [JsonPropertyName("image_width")]  public int ImageWidth  { get; set; }

        /// <summary>Certificate image height in pixels (0 = unknown, read from image).</summary>
        [JsonPropertyName("image_height")] public int ImageHeight { get; set; }

        /// <summary>New unified placement list (multi-instance per field/custom).</summary>
        [JsonPropertyName("placements")]   public List<Placement> Placements { get; set; } = new();

        /// <summary>Legacy field map - read-only for backward compat, not written by new designer.</summary>
        [JsonPropertyName("fields")]       public Dictionary<string, FieldConfig> Fields { get; set; } = new();

        /// <summary>Legacy custom texts - read-only for backward compat, not written by new designer.</summary>
        [JsonPropertyName("custom_texts")] public List<CustomTextEntry> CustomTexts { get; set; } = new();

        private static readonly JsonSerializerOptions _opts = new() { WriteIndented = true };

        public void SaveToFile(string path)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(this, _opts));
        }

        public static TemplateConfig LoadFromFile(string path)
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<TemplateConfig>(json, _opts)
                   ?? new TemplateConfig();
        }
    }
}
