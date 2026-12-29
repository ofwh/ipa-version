using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace iPaVersion
{
    internal sealed class ProviderEditor : Form
    {
        readonly Config config;
        readonly Action save;
        readonly List<Provider> drafts = new List<Provider>();
        readonly Dictionary<string,Provider> originals =
            new Dictionary<string,Provider>(StringComparer.OrdinalIgnoreCase);
        readonly ListBox list = new ListBox { Dock=DockStyle.Fill, IntegralHeight=false, HorizontalScrollbar=true };
        readonly TextBox title = new TextBox(), url = new TextBox(), path = new TextBox();
        readonly Dictionary<string,TextBox> fields = new Dictionary<string,TextBox>();
        readonly CheckBox bytes = new CheckBox { Text="将字节数换算为 MB", AutoSize=true };
        readonly Button remove;
        Provider current;

        public ProviderEditor(Config config, int index, Action save)
        {
            this.config = config;
            this.save = save;
            SuspendLayout();
            Text = Product.Name + " · 配置接口";
            Icon = Artwork.Logo;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleDimensions = new SizeF(96,96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(770,430);
            MinimumSize = new Size(630,390);
            Padding = new Padding(10);

            foreach (Provider item in config.versions)
            {
                var draft = new Provider { name=item.name, url=item.url, path=item.path,
                    parseSize=item.parseSize, map=new Dictionary<string,string>(item.map) };
                drafts.Add(draft);
                originals[item.name] = draft;
                list.Items.Add(item.name);
            }

            var left = new Panel { Dock=DockStyle.Left, Width=192 };
            left.Controls.Add(list);
            remove = Ui.Button("删除", Delete);
            var actions = Ui.Bar(Ui.Button("新增", Create),remove);
            actions.Dock = DockStyle.Bottom;
            left.Controls.Add(actions);

            var editor = new TableLayoutPanel {
                Dock=DockStyle.Fill, AutoScroll=true, ColumnCount=2, Padding=new Padding(10,0,0,0)
            };
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            AddRow(editor,"接口名称",title);
            AddRow(editor,"请求 URL",url);
            AddRow(editor,"",Hint("应用 ID 用 <appid> 或 <bundleid>，可选 <country>、<platform>"));
            AddRow(editor,"数据路径",path);
            AddRow(editor,"",Hint("根数组留空，嵌套字段用点分隔，例如 data.list"));
            AddField(editor,"版本 ID","identifier");
            AddField(editor,"版本号","version");
            AddField(editor,"文件大小","size");
            AddField(editor,"发布时间","datetime");
            AddRow(editor,"大小处理",bytes);

            var commit = Ui.Button("保存", Commit);
            var cancel = Ui.Button("取消", Close);
            var footer = Ui.Bar(cancel,commit);
            footer.FlowDirection = FlowDirection.RightToLeft;
            footer.Dock = DockStyle.Bottom;
            AcceptButton = commit;
            CancelButton = cancel;
            Controls.Add(editor);
            Controls.Add(left);
            Controls.Add(footer);

            list.SelectedIndexChanged += delegate { SelectDraft(); };
            title.TextChanged += delegate {
                if (current == null || list.SelectedIndex < 0) return;
                current.name = title.Text.Trim();
                list.Items[list.SelectedIndex] = current.name == "" ? "未命名接口" : current.name;
            };
            list.SelectedIndex = index;
            ResumeLayout(true);
        }

        static Label Hint(string text)
        {
            return new Label { Text=text, AutoSize=true, ForeColor=SystemColors.GrayText,
                MaximumSize=new Size(420,0), Margin=new Padding(4,0,4,8) };
        }

        static void AddRow(TableLayoutPanel panel, string caption, Control input)
        {
            int row = panel.RowCount++;
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var label = Ui.Caption(caption);
            label.Anchor = AnchorStyles.Left;
            input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            panel.Controls.Add(label,0,row);
            panel.Controls.Add(input,1,row);
        }

        void AddField(TableLayoutPanel panel, string caption, string key)
        {
            var input = new TextBox();
            fields.Add(key,input);
            AddRow(panel,caption,input);
        }

        void CaptureDraft()
        {
            if (current == null) return;
            current.name = title.Text.Trim();
            current.url = url.Text.Trim();
            current.path = path.Text.Trim();
            current.parseSize = bytes.Checked;
            foreach (var field in fields) current.map[field.Key] = field.Value.Text.Trim();
        }

        void SelectDraft()
        {
            int index = list.SelectedIndex;
            if (index < 0 || drafts[index] == current) return;
            CaptureDraft();
            Provider draft = drafts[index];
            current = null;
            title.Text = draft.name;
            url.Text = draft.url;
            path.Text = draft.path;
            bytes.Checked = draft.parseSize;
            foreach (var field in fields)
            {
                string value;
                field.Value.Text = draft.map.TryGetValue(field.Key,out value) ? value : field.Key;
            }
            current = draft;
            remove.Enabled = drafts.Count > 1;
        }

        void Create()
        {
            var draft = new Provider { name="新接口", url="https://", map=new Dictionary<string,string>() };
            drafts.Add(draft);
            list.SelectedIndex = list.Items.Add(draft.name);
            title.Focus();
            title.SelectAll();
        }

        void Delete()
        {
            if (drafts.Count <= 1 || list.SelectedIndex < 0) return;
            int index = list.SelectedIndex;
            current = null;
            list.SelectedIndex = -1;
            drafts.RemoveAt(index);
            list.Items.RemoveAt(index);
            list.SelectedIndex = Math.Min(index, drafts.Count-1);
        }

        void Commit()
        {
            CaptureDraft();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < drafts.Count; i++)
            {
                Provider draft = drafts[i];
                try
                {
                    if (String.IsNullOrEmpty(draft.name) || !names.Add(draft.name))
                        throw new Exception("请填写不重复的接口名称");
                    draft.Url("1");
                    foreach (string key in new [] { "identifier", "version" })
                        if (draft.map.ContainsKey(key) && String.IsNullOrEmpty(draft.map[key]))
                            throw new Exception("请填写版本 ID 与版本号的字段映射");
                }
                catch (Exception error)
                {
                    list.SelectedIndex = i;
                    MessageBox.Show(this,error.Message,Product.Name);
                    return;
                }
            }

            Provider[] before = config.versions;
            int oldIndex = config.provider;
            var oldNames = new Dictionary<App,string>();
            foreach (App app in config.apps)
            {
                Provider draft;
                if (app.sourceName == null || !originals.TryGetValue(app.sourceName,out draft)) continue;
                oldNames[app] = app.sourceName;
                app.sourceName = drafts.Contains(draft) ? draft.name : null;
            }
            config.versions = drafts.ToArray();
            config.provider = list.SelectedIndex;
            try { save(); }
            catch (Exception error)
            {
                config.versions = before;
                config.provider = oldIndex;
                foreach (var entry in oldNames) entry.Key.sourceName = entry.Value;
                MessageBox.Show(this,error.Message,Product.Name);
                return;
            }
            DialogResult = DialogResult.OK;
        }
    }
}
