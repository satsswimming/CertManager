using System.Collections.Generic;

namespace CertManager.Models
{
    /// <summary>
    /// Holds field values for one participant certificate.
    /// </summary>
    public class CertRecord
    {
        public string Name          { get; set; } = "";
        public string AgeGroup      { get; set; } = "";
        public string Gender        { get; set; } = "";
        public string Representing  { get; set; } = "";
        public string Event         { get; set; } = "";
        public string Place         { get; set; } = "";
        public string Timing        { get; set; } = "";

        /// <summary>Convert to a string-keyed dictionary for generic rendering.</summary>
        public Dictionary<string, string> ToDictionary() => new()
        {
            ["Name"]         = Name,
            ["Age Group"]    = AgeGroup,
            ["Gender"]       = Gender,
            ["Representing"] = Representing,
            ["Event"]        = Event,
            ["Place"]        = Place,
            ["Timing"]       = Timing,
        };

        /// <summary>Populate from a string-keyed dictionary (case-insensitive keys).</summary>
        public static CertRecord FromDictionary(Dictionary<string, string> d)
        {
            string Get(string key)
            {
                foreach (var k in d.Keys)
                    if (string.Equals(k, key, System.StringComparison.OrdinalIgnoreCase))
                        return d[k];
                return "";
            }
            return new CertRecord
            {
                Name         = Get("Name"),
                AgeGroup     = Get("Age Group"),
                Gender       = Get("Gender"),
                Representing = Get("Representing"),
                Event        = Get("Event"),
                Place        = Get("Place"),
                Timing       = Get("Timing"),
            };
        }
    }
}
