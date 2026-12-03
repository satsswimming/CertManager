using System.Collections.Generic;
using System.Drawing;

namespace CertManager
{
    /// <summary>
    /// Central definition of all certificate fields.
    /// Add or rename fields here; the rest of the app follows automatically.
    /// </summary>
    public static class AppFields
    {
        public static readonly IReadOnlyList<string> All = new[]
        {
            "Name",
            "Age Group",
            "Gender",
            "Representing",
            "Event",
            "Place",
            "Timing",
        };

        // Default chip colour per field used in the Template Designer
        public static readonly IReadOnlyDictionary<string, Color> ChipColors =
            new Dictionary<string, Color>
            {
                ["Name"]         = Color.FromArgb(229,  57,  53),
                ["Age Group"]    = Color.FromArgb(142,  36, 170),
                ["Gender"]       = Color.FromArgb( 30, 136, 229),
                ["Representing"] = Color.FromArgb(  0, 137, 123),
                ["Event"]        = Color.FromArgb( 46, 125,  50),
                ["Place"]        = Color.FromArgb(244,  81,  30),
                ["Timing"]       = Color.FromArgb(109,  76,  65),
            };

        // Default hex colour strings written to template JSON
        public static string DefaultHexColor(string field) =>
            field switch
            {
                "Name"         => "#e53935",
                "Age Group"    => "#8e24aa",
                "Gender"       => "#1e88e5",
                "Representing" => "#00897b",
                "Event"        => "#2e7d32",
                "Place"        => "#f4511e",
                "Timing"       => "#6d4c41",
                _              => "#000000",
            };
    }
}
