using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace IpaToolGui.Services
{
    /// <summary>
    /// Reads XML property lists into the same shapes <see cref="Json"/> produces (dictionary, object array,
    /// string, long, double, bool), so the Str/Long/Objects helpers work on both.
    /// </summary>
    public static class Plist
    {
        /// <summary>Text around the plist (warnings printed by a tool) is ignored. Returns null when there is no valid plist.</summary>
        public static object Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var start = text.IndexOf("<plist", StringComparison.Ordinal);
            var end = text.LastIndexOf("</plist>", StringComparison.Ordinal);
            if (start < 0 || end < start) return null;

            try
            {
                // Starting at <plist> drops the DOCTYPE, so the reader never resolves Apple's DTD URL.
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                using (var reader = XmlReader.Create(new StringReader(text.Substring(start, end - start + "</plist>".Length)), settings))
                    return Value(XDocument.Load(reader).Root?.Elements().FirstOrDefault());
            }
            catch (XmlException)
            {
                return null;
            }
        }

        public static Dictionary<string, object> ParseDictionary(string text) =>
            Parse(text) as Dictionary<string, object> ?? new Dictionary<string, object>();

        private static object Value(XElement e)
        {
            switch (e?.Name.LocalName)
            {
                case "dict":
                    var dict = new Dictionary<string, object>();
                    string key = null;
                    foreach (var child in e.Elements())
                    {
                        if (child.Name.LocalName == "key") { key = child.Value; continue; }
                        if (key != null) dict[key] = Value(child);
                        key = null;
                    }
                    return dict;
                case "array": return e.Elements().Select(Value).ToArray();
                case "true": return true;
                case "false": return false;
                case "integer":
                    return long.TryParse(e.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : (object)e.Value;
                case "real":
                    return double.TryParse(e.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : (object)e.Value;
                default: return e?.Value; // string, date, data
            }
        }
    }
}
