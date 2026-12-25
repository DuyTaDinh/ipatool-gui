using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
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
        /// <summary>Far more than anything real. Reading a plist that is nested without end would end the app, and one can come from the network.</summary>
        private const int MaxDepth = 64;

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
                var xml = text.Substring(start, end - start + "</plist>".Length);
                using (var reader = XmlReader.Create(new StringReader(xml), settings))
                    while (reader.Read())
                        if (reader.Depth > MaxDepth) return null;
                using (var reader = XmlReader.Create(new StringReader(xml), settings))
                    return Value(XDocument.Load(reader).Root?.Elements().FirstOrDefault());
            }
            catch (XmlException)
            {
                return null;
            }
        }

        public static Dictionary<string, object> ParseDictionary(string text) =>
            Parse(text) as Dictionary<string, object> ?? new Dictionary<string, object>();

        /// <summary>A plist with one dictionary of texts, numbers and yes/no values.</summary>
        public static string Write(params (string Key, object Value)[] entries)
        {
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?><plist version=\"1.0\"><dict>");
            foreach (var (key, value) in entries)
            {
                sb.Append(new XElement("key", key).ToString(SaveOptions.DisableFormatting));
                if (value is bool b) sb.Append(b ? "<true/>" : "<false/>");
                else sb.Append(new XElement(value is int || value is long ? "integer" : "string", value).ToString(SaveOptions.DisableFormatting));
            }
            return sb.Append("</dict></plist>").ToString();
        }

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
