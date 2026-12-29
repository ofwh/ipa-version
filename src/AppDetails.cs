using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace iPaVersion
{
    // Current storefront metadata and historical version fields have different sources.
    internal sealed class AppDetails : FlowLayoutPanel
    {
        readonly PictureBox icon = new PictureBox { Size=new Size(76,76), SizeMode=PictureBoxSizeMode.Zoom };
        readonly Label name, store, version;
        string imageUrl;
        readonly Font heading;

        public AppDetails()
        {
            Font = SystemFonts.MessageBoxFont;
            Dock = DockStyle.Right;
            Width = 270;
            AutoScroll = true;
            WrapContents = false;
            FlowDirection = FlowDirection.TopDown;
            Padding = new Padding(8,0,0,0);
            heading = new Font(Font, FontStyle.Bold);
            name = Line(true);
            store = Line(false);
            version = Line(false);
            AddGroup("商店当前信息", icon, name, store);
            AddGroup("所选版本", version);
            ClearDetails();
        }

        void AddGroup(string title, params Control[] fields)
        {
            var group = new GroupBox {
                Text=title, AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink,
                MinimumSize=new Size(232,0), Padding=new Padding(8,5,8,8),
                Margin=new Padding(3,4,3,6)
            };
            var content = new FlowLayoutPanel {
                AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink,
                FlowDirection=FlowDirection.TopDown, WrapContents=false, Dock=DockStyle.Top
            };
            content.Controls.AddRange(fields);
            group.Controls.Add(content);
            Controls.Add(group);
        }

        Label Line(bool bold)
        {
            return new Label {
                AutoSize=true, MaximumSize=new Size(210,0), UseMnemonic=false,
                Font=bold ? heading : Font, Margin=new Padding(3,4,3,4)
            };
        }

        static string Field(string title, string value)
        {
            return String.IsNullOrEmpty(value) ? "" : title + "    " + value + "\r\n";
        }

        public void ClearDetails()
        {
            name.Text = "";
            store.Text = "查询后显示应用信息";
            SetImage(null);
            ShowVersion(null);
        }

        public void ShowStore(App app, Row current, string note)
        {
            name.Text = app.DisplayName();
            name.Visible = name.Text.Length > 0;
            SetImage(app.icon);
            store.Text = (Field("App ID", app.id) + (current == null ? note :
                Field("包名", current.bundle) + Field("开发商", current.seller) +
                Field("当前版本", current.app.version) + Field("文件大小", current.app.size) +
                Field("价格", current.price) + Field("最低 iOS", current.minimumOS))).TrimEnd();
        }

        public void ShowVersion(App app)
        {
            version.Text = app == null ? "请在左侧选择版本" :
                (Field("版本号", app.version) + Field("版本 ID", app.identifier) +
                 Field("文件大小", app.size) + Field("记录时间", app.releaseDate)).TrimEnd();
        }

        void SetImage(string url)
        {
            icon.Visible = !String.IsNullOrEmpty(url);
            if (url == imageUrl) return;
            imageUrl = url;
            Image old = icon.Image;
            icon.Image = null;
            if (old != null) old.Dispose();
            if (String.IsNullOrEmpty(url)) return;
            var worker = new BackgroundWorker();
            worker.DoWork += (sender,e) => e.Result = Api.Icon(url, new Size(76,76));
            worker.RunWorkerCompleted += (sender,e) => {
                worker.Dispose();
                if (e.Error != null)
                {
                    if (!IsDisposed && imageUrl == url) icon.Visible = false;
                    return;
                }
                var image = (Image)e.Result;
                if (IsDisposed || url != imageUrl || icon.Image != null) image.Dispose();
                else icon.Image = image;
            };
            worker.RunWorkerAsync();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (icon.Image != null) icon.Image.Dispose();
                heading.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
