using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace iPaVersion
{
    internal class Row
    {
        public App app;
        public string price, seller, date, bundle, minimumOS;
    }

    internal static class Api
    {
        static byte[] Fetch(string url, int limit)
        {
            return WinHttp.Fetch(new Uri(url), limit);
        }

        public static Bitmap Icon(string url, Size cell)
        {
            using (var stream = new MemoryStream(Fetch(url, 1024*1024)))
            using (var image = Image.FromStream(stream))
            {
                // Transparent margins preserve the native full-row selection background.
                var bitmap = new Bitmap(cell.Width, cell.Height);
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.Transparent);
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(image, new Rectangle(1, 1, cell.Width - 2, cell.Height - 2));
                }
                return bitmap;
            }
        }

        static object Get(object obj, string path)
        {
            if (String.IsNullOrEmpty(path)) return obj;
            foreach (string key in path.Split('.'))
            {
                var array = obj as object[];
                if (array != null)
                {
                    int index;
                    if (!Int32.TryParse(key, out index) || index < 0 || index >= array.Length) return null;
                    obj = array[index];
                    continue;
                }
                var dict = obj as Dictionary<string,object>;
                if (dict == null || !dict.TryGetValue(key, out obj)) return null;
            }
            return obj;
        }

        static object[] Rows(string url, string path)
        {
            const int max = 8388608;
            string json = Encoding.UTF8.GetString(Fetch(url, max)).TrimStart('\uFEFF');
            object root = new JavaScriptSerializer { MaxJsonLength=max }.DeserializeObject(json);
            object value = Get(root, path);
            if (value is Dictionary<string,object>) return new [] { value };
            object[] rows = value as object[];
            if (rows == null) throw new Exception("接口未返回数据，请检查应用 ID、区域或 path。 " + Get(root, "msg"));
            return rows;
        }

        static string Size(string raw)
        {
            long bytes;
            return Int64.TryParse(raw, out bytes) && bytes > 0 ?
                (bytes/1048576d).ToString("0.##", CultureInfo.InvariantCulture) + "M" : "";
        }

        public static List<Row> Search(string term, string country, int platform, bool lookup)
        {
            string url = "https://itunes.apple.com/" + (lookup ? "lookup?id=" : "search?term=")
                + Uri.EscapeDataString(term) + "&country=" + country + "&limit=30"
                + (lookup ? "" : "&entity=" + (platform == 0 ? "software" : "iPadSoftware"));
            var list = new List<Row>();
            foreach (object item in Rows(url, "results"))
            {
                Func<string,string> field = key => Convert.ToString(Get(item, key));
                string id = field("trackId");
                if (!Config.Numeric(id) || (lookup && id != term)) continue;
                list.Add(new Row {
                    app = new App { id=id, name=field("trackName"), version=field("version"),
                        size=Size(field("fileSizeBytes")), icon=lookup && field("artworkUrl100") != "" ? field("artworkUrl100") : field("artworkUrl60") },
                    price=field("price") == "0" || field("price") == "0.0" ? "免费" : field("formattedPrice"),
                    seller=field("sellerName"), bundle=field("bundleId"), minimumOS=field("minimumOsVersion")
                });
            }
            return list;
        }

        public static List<Row> Versions(string url, Provider source, App app, bool requireAppId = false)
        {
            var list = new List<Row>();
            foreach (object item in Rows(url, Provider.ExpandId(source.path, app.id)))
            {
                Func<string,string> field = key => {
                    string path;
                    if (!source.map.TryGetValue(key, out path)) path = key;
                    return String.IsNullOrEmpty(path) ? "" : Convert.ToString(Get(item, path));
                };
                string itemAppId = Convert.ToString(Get(item, "appId"));
                if ((requireAppId || itemAppId != "") && itemAppId != app.id) continue;
                string id = field("identifier"), version = field("version");
                if (version == "") version = Convert.ToString(Get(item, "bundle_version"));
                if (!Config.Numeric(id) || version == "") continue;
                list.Add(new Row {
                    app=new App { id=app.id, name=app.name, icon=app.icon, identifier=id,
                        version=version, size=source.parseSize ? Size(field("size")) : field("size") },
                    date=field("datetime")
                });
            }
            return list;
        }

        public static void SortVersions(List<Row> list)
        {
            // Compare digit strings numerically without limiting the provider's ID width.
            list.Sort((a, b) => {
                string left = a.app.identifier.TrimStart('0');
                string right = b.app.identifier.TrimStart('0');
                int length = right.Length.CompareTo(left.Length);
                return length != 0 ? length : String.CompareOrdinal(right, left);
            });
        }
    }
}
