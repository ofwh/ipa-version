using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Fiddler;

[assembly: RequiredVersion("2.4.8.0")]

namespace iPaVersion
{
    public sealed class Plugin : IFiddlerExtension, IAutoTamper
    {
        Config config;
        TabPage page;
        volatile Dictionary<string,App> rules;
        const string IconKey = Product.Name + ".Tab";

        public void OnLoad()
        {
            try
            {
                config = Config.Load();
                Save();
                var tabs = FiddlerApplication.UI.tabsViews;
                if (tabs.ImageList == null) tabs.ImageList = FiddlerApplication.UI.imglSessionIcons;
                if (!tabs.ImageList.Images.ContainsKey(IconKey))
                    tabs.ImageList.Images.Add(IconKey, Artwork.TabImage);
                page = new TabPage(Product.Name);
                page.Controls.Add(new Dashboard(config, Save));
                tabs.TabPages.Add(page);
                page.ImageIndex = tabs.ImageList.Images.IndexOfKey(IconKey);
            }
            catch (Exception e) { MessageBox.Show(Config.FileName + "\n" + e.Message, Product.Name); }
        }

        void Save()
        {
            var snapshot = config.Save();
            rules = config.apps.Exists(app => app.enabled) ? snapshot : null;
        }

        public void OnBeforeUnload()
        {
            rules = null;
            if (page != null) page.Dispose();
        }

        string MatchedPath(Session s)
        {
            Uri uri;
            return Uri.TryCreate(s.fullUrl, UriKind.Absolute, out uri) &&
                Array.IndexOf(config.paths, uri.AbsolutePath) >= 0 ? uri.AbsolutePath : null;
        }

        static void Log(string message)
        {
            FiddlerApplication.Log.LogString("[" + Product.Name + "] " + message.Replace('\r',' ').Replace('\n',' '));
        }

        public void AutoTamperRequestBefore(Session s)
        {
            var snapshot = rules;
            if (snapshot == null || !s.HTTPMethodIs("POST")) return;
            string path = MatchedPath(s);
            if (path == null) return;
            App app = null;
            try
            {
                VersionRequest request = VersionRequest.Parse(s.GetRequestBodyAsString());
                if (request == null) return;
                snapshot.TryGetValue(request.AppId, out app);
                if (app != null && !app.enabled) return;
                Log("POST " + path);
                if (app == null) return;

                string old;
                string changed = request.Rewrite(path,app.identifier,out old);
                if (changed == null) return;
                s.utilSetRequestBody(changed);
                if (!String.IsNullOrEmpty(config.sessionColor)) s["ui-backcolor"] = config.sessionColor;
                Log("App=[" + app.DisplayName() + "], BundleID=" + app.id + ", identifier=" + old +
                    " -> " + app.identifier + ", version=[" + app.version + "]");
            }
            catch (Exception e)
            {
                if (app != null && app.enabled) Log("Error=" + e.Message);
            }
        }

        public void AutoTamperResponseBefore(Session s) {}
        public void AutoTamperRequestAfter(Session s) {}
        public void AutoTamperResponseAfter(Session s) {}
        public void OnBeforeReturningError(Session s) {}
    }
}
