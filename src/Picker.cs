using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace iPaVersion
{
    internal sealed class Picker : Form
    {
        readonly Config config;
        readonly Action save;
        readonly TabControl tabs = new TabControl { Dock=DockStyle.Fill };
        readonly TextBox term = new TextBox { Width=200 };
        readonly TextBox id = new TextBox { Width=155, MaxLength=20 };
        readonly ComboBox platform, country, source;
        readonly Grid apps = new Grid("应用名称","最新版本","价格","大小","开发商");
        readonly Grid versions = new Grid("版本 ID","版本号","文件大小","发布时间");
        readonly AppDetails details = new AppDetails();
        int generation;
        bool requestedSizes, awaitingMetadata;
        readonly Button search, query, settings;
        readonly ToolTip hints = new ToolTip();
        bool saveWhenReady;
        readonly App original;
        App selected;
        public App Result { get; private set; }

        public Picker(Config config, Action save, App original = null)
        {
            SuspendLayout();
            Font = SystemFonts.MessageBoxFont;
            AutoScaleDimensions = new SizeF(96,96);
            AutoScaleMode = AutoScaleMode.Dpi;
            this.config = config;
            this.save = save;
            this.original = original;
            Text = Product.Name + (original == null ? " · 添加应用" : " · 编辑应用 · " + original.name);
            Icon = Artwork.Logo;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(940,600);
            MinimumSize = new Size(760,460);
            int sourceIndex = original == null ? -1 : Array.FindIndex(config.versions,
                p => String.Equals(p.name, original.sourceName, StringComparison.OrdinalIgnoreCase));
            platform = Ui.Choice(original == null ? config.platform : original.platform ?? config.platform, "iPhone","iPad");
            country = Ui.Choice(original == null ? config.region : original.region ?? config.region, "中国 cn","美国 us","中国香港 hk","中国台湾 tw",
                "中国澳门 mo","日本 jp","韩国 kr","英国 gb","加拿大 ca","新加坡 sg","澳大利亚 au",
                "德国 de","法国 fr","印度 in","土耳其 tr","巴西 br","马来西亚 my","泰国 th","越南 vn");
            source = Ui.Choice(sourceIndex < 0 ? config.provider : sourceIndex, Array.ConvertAll(config.versions, p => p.name));
            search = Ui.Button("搜索", Search);
            query = Ui.Button("查询", Query);
            settings = Ui.Button("", EditProviders);
            settings.AccessibleName = "配置接口";
            settings.Image = Artwork.Settings;
            hints.SetToolTip(settings, "配置接口");
            Disposed += delegate { hints.Dispose(); };
            var first = new TabPage("查询应用");
            first.Controls.Add(apps);
            first.Controls.Add(Ui.Bar(Ui.Caption("应用名称"),term,Ui.Caption("类型"),platform,
                Ui.Caption("区域"),country,search));
            var second = new TabPage("应用版本");
            var body = new Panel { Dock=DockStyle.Fill };
            body.Controls.Add(versions);
            body.Controls.Add(details);
            second.Controls.Add(body);
            second.Controls.Add(Ui.Bar(Ui.Caption("Bundle ID"),id,Ui.Caption("接口"),source,query,settings));
            tabs.TabPages.AddRange(new [] {first, second});
            Controls.Add(tabs);
            AcceptButton = search;
            tabs.SelectedIndexChanged += delegate { AcceptButton = tabs.SelectedIndex == 1 ? query : search; };
            versions.MouseDoubleClick += (sender,e) => {
                var item = versions.HitTest(e.Location).Item;
                if (e.Button != MouseButtons.Left || item == null || !item.Selected) return;
                if (awaitingMetadata)
                {
                    saveWhenReady = true;
                    tabs.Enabled = false;
                    UseWaitCursor = true;
                }
                else SaveVersion();
            };
            ResetVersions();
            apps.DoubleClick += delegate {
                if (apps.Selected == null) return;
                id.Text = apps.Selected.id;
                selected = apps.Selected;
                ResetVersions();
                tabs.SelectedIndex = 1;
                Query();
            };
            id.KeyPress += (sender,e) => e.Handled = !Char.IsControl(e.KeyChar) && (e.KeyChar<'0' || e.KeyChar>'9');
            id.TextChanged += delegate {
                selected = null;
                if (id.Text.Length > 0 && !Config.Numeric(id.Text)) id.Clear();
                ResetVersions();
            };
            country.SelectedIndexChanged += delegate { selected = null; ResetVersions(); apps.Items.Clear(); };
            platform.SelectedIndexChanged += delegate { selected = null; ResetVersions(); apps.Items.Clear(); };
            source.SelectedIndexChanged += delegate { ResetVersions(); };
            versions.SelectedIndexChanged += delegate {
                App row = versions.Selected;
                details.ShowVersion(row);
                if (row != null && String.IsNullOrEmpty(row.size) && tabs.Enabled) SupplementSizes(row.id);
            };
            if (original != null)
            {
                term.Text = original.searchTerm ?? "";
                id.Text = original.id;
                selected = original;
                tabs.SelectedIndex = 1;
                Shown += delegate {
                    versions.ShowColumn(2, !String.IsNullOrEmpty(original.size));
                    versions.ShowColumn(3, !String.IsNullOrEmpty(original.releaseDate));
                    ShowVersion(original);
                    LoadVersions(true);
                    SelectOriginal();
                };
            }
            ResumeLayout(true);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Ui.AlignInputs(this, Math.Max(platform.Height, Math.Max(source.Height, country.Height)));
            settings.Width = settings.Height + 6;
            Rectangle work = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, work.Width), Math.Min(MinimumSize.Height, work.Height));
            Size = new Size(Math.Min(Width, work.Width), Math.Min(Height, work.Height));
            Left = Math.Max(work.Left, Math.Min(Left, work.Right - Width));
            Top = Math.Max(work.Top, Math.Min(Top, work.Bottom - Height));
        }

        void ShowVersion(App app)
        {
            versions.Append(app, app.identifier, app.version,
                app.size ?? "", app.releaseDate ?? "");
        }

        void SelectOriginal()
        {
            if (original == null || original.id != id.Text) return;
            foreach (ListViewItem item in versions.Items)
            {
                if (((App)item.Tag).identifier != original.identifier) continue;
                item.Selected = item.Focused = true;
                item.EnsureVisible();
                break;
            }
        }

        Provider Current { get { return config.versions[source.SelectedIndex]; } }
        string Country { get { return country.Text.Substring(country.Text.Length-2); } }

        void ResetVersions()
        {
            generation++;
            requestedSizes = awaitingMetadata = false;
            details.ClearDetails();
            versions.Items.Clear();
            versions.ShowColumn(2, false);
            versions.ShowColumn(3, false);
            saveWhenReady = false;
        }

        void EditProviders()
        {
            using (var editor = new ProviderEditor(config,source.SelectedIndex,save))
            {
                if (editor.ShowDialog(this) != DialogResult.OK) return;
                source.BeginUpdate();
                source.Items.Clear();
                source.Items.AddRange(Array.ConvertAll(config.versions, p => p.name));
                source.SelectedIndex = config.provider;
                source.EndUpdate();
                ResetVersions();
            }
        }

        bool Persist()
        {
            int device = config.platform, region = config.region, provider = config.provider;
            try
            {
                config.platform = platform.SelectedIndex;
                config.region = country.SelectedIndex;
                config.provider = source.SelectedIndex;
                save();
                return true;
            }
            catch (Exception e)
            {
                config.platform = device;
                config.region = region;
                config.provider = provider;
                MessageBox.Show(this, e.Message, Product.Name);
                return false;
            }
        }

        void Run(Func<List<Row>> request, Action<List<Row>> display)
        {
            tabs.Enabled = false;
            UseWaitCursor = true;
            var worker = new BackgroundWorker();
            worker.DoWork += (sender,e) => e.Result = request();
            worker.RunWorkerCompleted += (sender,e) => {
                worker.Dispose();
                if (IsDisposed || Disposing) return;
                tabs.Enabled = true;
                UseWaitCursor = false;
                if (e.Error != null) { MessageBox.Show(this,e.Error.Message,Product.Name); return; }
                var rows = (List<Row>)e.Result;
                if (rows.Count == 0) MessageBox.Show(this,"没有可用结果，请检查查询条件或接口映射",Product.Name);
                display(rows);
            };
            worker.RunWorkerAsync();
        }

        void Search()
        {
            string name = term.Text.Trim(), region = Country;
            if (name == "") { term.Focus(); return; }
            if (!Persist()) return;
            int device = platform.SelectedIndex;
            apps.Items.Clear();
            apps.SmallImageList.Images.Clear();
            Run(() => Api.Search(name,region,device,false), rows => {
                foreach (Row row in rows)
                {
                    row.app.searchTerm = name;
                    apps.Append(row.app,row.app.name,row.app.version,row.price,row.app.size,row.seller);
                }
            });
        }

        void Query() { LoadVersions(false); }

        void LoadVersions(bool opening)
        {
            if (!opening) ResetVersions();
            string key = id.Text, region = Country;
            if (!Config.Numeric(key)) { id.Focus(); return; }
            if (!opening && !Persist()) return;
            Provider provider = Current;
            string endpoint = provider.Url(key, region, platform.SelectedIndex);
            App app = selected != null && selected.id == key ? selected.Snapshot() : new App { id=key };
            details.ShowStore(app, null, "正在查询商店…");
            awaitingMetadata = String.IsNullOrEmpty(app.name);
            Lookup(app, region, platform.SelectedIndex);
            // Each worker gets its own metadata copy. Only the UI thread updates the rows.
            App seed = app.Snapshot();
            Run(() => Api.Versions(endpoint, provider, seed), rows => {
                if (opening && rows.Count == 0) return;
                if (opening && !rows.Exists(r => r.app.identifier == original.identifier))
                    rows.Add(new Row { app=original, date=original.releaseDate ?? "" });
                Api.SortVersions(rows);
                versions.Items.Clear();

                versions.BeginUpdate();
                foreach (Row row in rows)
                {
                    if (row.app != original)
                    {
                        row.app.name = app.name;
                        row.app.icon = app.icon;
                        row.app.searchTerm = app.searchTerm;
                        row.app.releaseDate = row.date;
                    }
                    if (original != null && row.app.id == original.id && row.app.identifier == original.identifier &&
                        String.IsNullOrEmpty(row.app.size)) row.app.size = original.size;
                    ShowVersion(row.app);
                }
                versions.ShowColumn(2, rows.Exists(r => !String.IsNullOrEmpty(r.app.size)));
                versions.ShowColumn(3, rows.Exists(r => !String.IsNullOrEmpty(r.date)));
                versions.EndUpdate();
                SelectOriginal();
            });
        }

        void Lookup(App app, string region, int device)
        {
            int ticket = generation;
            var worker = new BackgroundWorker();
            worker.DoWork += (sender,e) => e.Result = Api.Search(app.id,region,device,true);
            worker.RunWorkerCompleted += (sender,e) => {
                worker.Dispose();
                if (IsDisposed || Disposing || ticket != generation) return;
                awaitingMetadata = false;
                var rows = e.Error == null ? (List<Row>)e.Result : null;
                if (rows == null || rows.Count == 0)
                {
                    details.ShowStore(app,null,rows == null ? "商店查询失败" : "当前区域没有此应用");
                    FinishPendingSave();
                    return;
                }
                Row current = rows[0];
                app.name = current.app.name;
                app.icon = current.app.icon;
                details.ShowStore(app,current,null);
                foreach (ListViewItem item in versions.Items)
                {
                    App row = (App)item.Tag;
                    if (row == original) continue;
                    row.name = app.name;
                    row.icon = app.icon;
                    item.ToolTipText = app.DisplayName() + "  " + app.id;
                }
                FinishPendingSave();
            };
            worker.RunWorkerAsync();
        }

        // Fetch at most one secondary history per query, only for the built-in sources.
        void SupplementSizes(string key)
        {
            if (requestedSizes || (Current.name != "timbrd" && Current.name != "Bilin")) return;
            Provider agzy = Array.Find(config.versions, p => p.name == "AGZY" &&
                p.url == "https://app.agzy.cn/searchVersion?appid=<appid>");
            if (agzy == null) return;
            requestedSizes = true;
            int ticket = generation;
            var worker = new BackgroundWorker();
            worker.DoWork += (sender,e) => {
                var sizes = new Dictionary<string,string>();
                foreach (Row row in Api.Versions(agzy.Url(key),agzy,new App { id=key }, true))
                    if (!String.IsNullOrEmpty(row.app.size)) sizes[row.app.identifier] = row.app.size;
                e.Result = sizes;
            };
            worker.RunWorkerCompleted += (sender,e) => {
                worker.Dispose();
                if (IsDisposed || Disposing || ticket != generation || e.Error != null) return;
                var sizes = (Dictionary<string,string>)e.Result;
                foreach (ListViewItem item in versions.Items)
                {
                    App row = (App)item.Tag;
                    string size;
                    if (row.id != key || !String.IsNullOrEmpty(row.size) ||
                        !sizes.TryGetValue(row.identifier,out size)) continue;
                    if (row == original) item.Tag = row = row.Snapshot();
                    row.size = size;
                    item.SubItems[2].Text = size;
                    if (versions.Columns[2].Width == 0) versions.ShowColumn(2, true);
                }
                details.ShowVersion(versions.Selected);
            };
            worker.RunWorkerAsync();
        }

        void FinishPendingSave()
        {
            if (!saveWhenReady) return;
            saveWhenReady = false;
            UseWaitCursor = false;
            tabs.Enabled = true;
            SaveVersion();
        }

        void SaveVersion()
        {
            App app = versions.Selected;
            if (app == null || !tabs.Enabled) return;
            if (app == original) { Result = original; DialogResult = DialogResult.OK; return; }
            App existing = config.apps.Find(a => a.id == app.id);
            if (original != null && existing != null && existing != original)
            {
                MessageBox.Show(this,"该 ID 已有另一条规则，请编辑对应行",Product.Name);
                return;
            }
            App previous = original ?? existing;
            if (previous != null)
            {
                app.enabled = previous.enabled;
                if (app.id == previous.id)
                {
                    if (String.IsNullOrEmpty(app.name)) app.name = previous.name;
                    if (String.IsNullOrEmpty(app.icon)) app.icon = previous.icon;
                    if (app.identifier == previous.identifier && String.IsNullOrEmpty(app.size))
                        app.size = previous.size;
                }
            }
            app.sourceName = Current.name;
            app.region = country.SelectedIndex;
            app.platform = platform.SelectedIndex;
            int index = previous == null ? config.apps.Count : config.apps.IndexOf(previous);
            if (previous == null) config.apps.Add(app);
            else config.apps[index] = app;
            if (!Persist())
            {
                if (previous == null) config.apps.RemoveAt(index);
                else config.apps[index] = previous;
                return;
            }
            Result = app;
            DialogResult = DialogResult.OK;
        }
    }
}
