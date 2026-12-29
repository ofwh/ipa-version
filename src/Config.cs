using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace iPaVersion
{
    public class App
    {
        public string id, name, version, identifier, size, icon;
        public string searchTerm, sourceName, releaseDate;
        public int? platform, region;
        public bool enabled = true;
        internal App Snapshot() { return (App)MemberwiseClone(); }
        public string DisplayName() { return name == id ? "" : name ?? ""; }
    }

    public class Provider
    {
        public string name, url, path;
        public bool parseSize;
        public Dictionary<string,string> map;

        public static string ExpandId(string template, string id)
        {
            return Regex.Replace(template ?? "", "<(appid|bundleid)>", id, RegexOptions.IgnoreCase);
        }

        public string Url(string id, string country = "cn", int platform = 0)
        {
            string result = ExpandId(url, id);
            if (result == url) throw new Exception("接口地址缺少 <appid> 或 <bundleid>");
            result = result.Replace("<country>", country).Replace("<platform>", platform == 0 ? "iphone" : "ipad");
            Uri uri;
            if (!Uri.TryCreate(result, UriKind.Absolute, out uri) ||
                (uri.Scheme != "https" && uri.Scheme != "http"))
                throw new Exception("请填写含 <appid> 或 <bundleid> 的 HTTP(S) 地址");
            return result;
        }
    }

    public class Config
    {
        static readonly string LocalData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static readonly string FallbackFile = Path.Combine(Path.Combine(LocalData, Product.Name), "config.json");

        public static string FileName { get; private set; }
        public string sessionColor = "#EFE7FF";

        static string PreferredFile()
        {
            try
            {
                string file = Fiddler.CONFIG.GetPath("AutoResponderDefaultRules");
                if (Path.IsPathRooted(file) && String.Equals(Path.GetFileName(file), "AutoResponder.xml", StringComparison.OrdinalIgnoreCase))
                    return Path.Combine(Path.GetDirectoryName(file), Product.Name + ".json");
            }
            catch (Exception) { /* Older hosts may not expose the path. */ }
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return String.IsNullOrEmpty(docs) ? FallbackFile : Path.Combine(Path.Combine(docs, "Fiddler2"), Product.Name + ".json");
        }

        public string[] paths = (string[])VersionRequest.Paths.Clone();
        public List<App> apps = new List<App>();
        public int platform, region, provider;
        public int schemaVersion;
        public Provider[] versions = {
            new Provider { name="timbrd", url="https://api.timbrd.com/apple/app-version/index.php?id=<appid>",
                path="", parseSize=true, map=new Dictionary<string,string> {
                    {"version","bundle_version"}, {"identifier","external_identifier"}, {"size","size"}, {"datetime","created_at"} } },
            new Provider { name="AGZY", url="https://app.agzy.cn/searchVersion?appid=<appid>",
                path="data", parseSize=false, map=new Dictionary<string,string> {
                    {"version","version"}, {"identifier","versionId"}, {"size","size"}, {"datetime","createTime"} } },
            new Provider { name="Bilin", url="https://apis.bilin.eu.org/history/<appid>",
                path="data", parseSize=true, map=new Dictionary<string,string> {
                    {"version","bundle_version"}, {"identifier","external_identifier"}, {"size","size"}, {"datetime","created_at"} } }
        };

        public static bool Numeric(string s) { return s != null && Regex.IsMatch(s, @"\A[0-9]+\z"); }

        public static Config Load()
        {
            FileName = PreferredFile();
            // A previous run may have fallen back after the preferred directory became read-only.
            string source = FileName;
            if (File.Exists(FallbackFile) && (!File.Exists(source) ||
                File.GetLastWriteTimeUtc(FallbackFile) > File.GetLastWriteTimeUtc(source))) source = FallbackFile;
            if (!File.Exists(source))
            {
                // Only read these pre-rename paths during migration. All writes use the new name.
                source = Path.Combine(Path.GetDirectoryName(FileName), "iPaVersion.json");
                string legacy = Path.Combine(Path.Combine(LocalData, "iPaVer"), "config.json");
                if (File.Exists(legacy) && (!File.Exists(source) ||
                    File.GetLastWriteTimeUtc(legacy) > File.GetLastWriteTimeUtc(source))) source = legacy;
                if (!File.Exists(source)) return new Config();
            }
            Config c = new JavaScriptSerializer().Deserialize<Config>(File.ReadAllText(source));
            if (c == null || c.versions == null || c.versions.Length == 0 || c.apps == null || c.paths == null)
                throw new Exception("配置缺少必要字段");
            // Append only missing sources so saved selection indices and custom URLs survive.
            if (c.schemaVersion < 2)
            {
                var sources = new List<Provider>(c.versions);
                foreach (Provider builtin in new Config().versions)
                {
                    Provider existing = sources.Find(p => p != null &&
                        (String.Equals(p.name, builtin.name, StringComparison.OrdinalIgnoreCase) ||
                         String.Equals(p.url, builtin.url, StringComparison.Ordinal)));
                    if (existing == null) { sources.Add(builtin); continue; }
                    if (existing.map == null) existing.map = new Dictionary<string,string>();
                    foreach (var field in builtin.map)
                        if (!existing.map.ContainsKey(field.Key)) existing.map.Add(field.Key, field.Value);
                }
                c.versions = sources.ToArray();
            }
            if (c.schemaVersion < 3)
            {
                var sources = new List<Provider>(c.versions);
                Provider current = c.provider >= 0 && c.provider < sources.Count ? sources[c.provider] : null;
                sources.RemoveAll(p => p.name == "Apple (当前)" ||
                    (p.url ?? "").StartsWith("https://uclient-api.itunes.apple.com/", StringComparison.OrdinalIgnoreCase));
                if (sources.Count == 0) sources.AddRange(new Config().versions);
                c.versions = sources.ToArray();
                c.provider = Math.Max(0, sources.IndexOf(current));
                foreach (App app in c.apps)
                {
                    if (app.sourceName == "Apple (当前)") app.sourceName = null;
                    if (app.name == app.id) app.name = "";
                }
            }
            // Upgrade the old stock path list without overriding custom filters.
            if (c.schemaVersion < 4 && c.paths.Length == 1 && c.paths[0] == VersionRequest.ITunesPurchase)
                c.paths = (string[])VersionRequest.Paths.Clone();
            foreach (Provider p in c.versions)
            {
                p.Url("1");
                if (String.IsNullOrEmpty(p.name) || p.map == null) throw new Exception("接口缺少名称或映射");
            }
            return c;
        }

        public Dictionary<string,App> Save()
        {
            schemaVersion = Math.Max(schemaVersion, 4);
            var rules = new Dictionary<string,App>();
            foreach (App app in apps)
            {
                if (!Numeric(app.id) || !Numeric(app.identifier) || rules.ContainsKey(app.id))
                    throw new Exception("应用 ID 重复或 ID 格式无效");
                rules.Add(app.id, app.Snapshot());
            }
            try { Write(FileName); }
            catch (Exception e)
            {
                if (FileName == FallbackFile || !(e is IOException || e is UnauthorizedAccessException ||
                    e is System.Security.SecurityException)) throw;
                Write(FallbackFile);
                FileName = FallbackFile;
            }
            return rules;
        }

        void Write(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string json = new JavaScriptSerializer().Serialize(this).Replace("\\u003c","<").Replace("\\u003e",">");
            try
            {
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(tmp, file, null);
                else File.Move(tmp, file);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}
