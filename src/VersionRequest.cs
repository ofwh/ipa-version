using System;
using System.Collections.Generic;
using System.Xml;

namespace iPaVersion
{
    // Only the outgoing request selects the package. The response describes what was served.
    internal sealed class VersionRequest
    {
        internal const string ITunesPurchase = "/WebObjects/MZBuy.woa/wa/buyProduct";
        const string Purchase = "/WebObjects/MZFinance.woa/wa/buyProduct";
        const string Download = "/WebObjects/MZFinance.woa/wa/volumeStoreDownloadProduct";
        const string Redownload = "/r/redownload";
        const string Update = "/up/updateProduct";
        internal static readonly string[] Paths = { ITunesPurchase, Purchase, Download, Redownload, Update };

        readonly string prefix;
        readonly XmlElement dictionary;
        readonly List<XmlElement> versions = new List<XmlElement>();
        string appId;
        bool hasSalableId;
        public string AppId { get { return appId; } }

        VersionRequest(string prefix, XmlElement dictionary)
        {
            this.prefix = prefix;
            this.dictionary = dictionary;
        }

        public static VersionRequest Parse(string body)
        {
            // Parse the plist without its external Apple DTD. Retain the original preamble.
            int start = body.IndexOf("<plist", StringComparison.Ordinal);
            if (start < 0) start = body.IndexOf("<dict>", StringComparison.Ordinal);
            if (start < 0 || body.IndexOf("<!ENTITY", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            var xml = new XmlDocument { PreserveWhitespace=true, XmlResolver=null };
            xml.LoadXml(body.Substring(start));
            XmlElement dict = xml.SelectSingleNode("/plist/dict | /dict") as XmlElement;
            if (dict == null) return null;
            var result = new VersionRequest(body.Substring(0,start),dict);
            // Match direct key/value siblings only. Ignore unrelated nested dictionaries.
            XmlNodeList entries = dict.SelectNodes("*");
            if (entries.Count % 2 != 0) return null;
            for (int i=0; i<entries.Count; i+=2)
            {
                if (entries[i].Name != "key") return null;
                string key = entries[i].InnerText.Trim().ToLowerInvariant();
                bool item = key == "salableadamid" || key == "itemid";
                if (!item && key != "appextvrsid" && key != "externalversionid") continue;
                var value = (XmlElement)entries[i+1];
                if (value.Name != "integer" && value.Name != "string") return null;
                string number = value.InnerText.Trim();
                if (!Config.Numeric(number) && (item || number != "")) return null;
                if (item)
                {
                    if (result.appId != null && result.appId != number) return null;
                    result.appId = number;
                    if (key == "salableadamid") result.hasSalableId = true;
                }
                else result.versions.Add(value);
            }
            return result.appId == null ? null : result;
        }

        public string Rewrite(string path, string target, out string previous)
        {
            previous = "";
            if (versions.Count == 0)
            {
                // An unpinned download can omit its optional version entirely.
                if (!hasSalableId || (path != Download && path != Redownload && path != Update)) return null;
                XmlDocument doc = dictionary.OwnerDocument;
                var key = doc.CreateElement("key");
                key.InnerText = path == Download ? "externalVersionId" : "appExtVrsId";
                dictionary.AppendChild(key);
                var value = doc.CreateElement("string");
                dictionary.AppendChild(value);
                versions.Add(value);
            }
            var old = new List<string>();
            foreach (XmlElement value in versions)
            {
                string number = value.InnerText.Trim();
                if (number == target) continue;
                if (!old.Contains(number)) old.Add(number);
                value.InnerText = target;
            }
            if (old.Count == 0) return null;
            previous = String.Join(",",old.ToArray());
            return prefix + dictionary.OwnerDocument.OuterXml;
        }
    }
}
