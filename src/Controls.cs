using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace iPaVersion
{
    internal static class Ui
    {
        public static Button Button(string title, Action action)
        {
            var button = new Button { Text=title, AutoSize=true, UseVisualStyleBackColor=true };
            button.Click += delegate { action(); };
            return button;
        }

        public static Label Caption(string text)
        {
            return new Label { Text=text, AutoSize=true, TextAlign=ContentAlignment.MiddleLeft };
        }

        public static FlowLayoutPanel Bar(params Control[] controls)
        {
            var bar = new FlowLayoutPanel { Dock=DockStyle.Top, AutoSize=true, Padding=new Padding(4) };
            foreach (Control control in controls)
            {
                // Left-only anchoring centers native controls vertically within a flow row.
                control.Anchor = AnchorStyles.Left;
                control.Margin = new Padding(4,3,4,3);
                bar.Controls.Add(control);
            }
            return bar;
        }

        // Run after WinForms has applied the design DPI. Native dropdown heights
        // are font-dependent and cannot be set directly in DropDownList mode.
        public static void AlignInputs(Control container, int height)
        {
            foreach (Control control in container.Controls)
            {
                var button = control as Button;
                var box = control as TextBox;
                if (button != null)
                {
                    int width = Math.Max(button.Width, button.GetPreferredSize(Size.Empty).Width);
                    button.AutoSize = false;
                    button.Size = new Size(width, height);
                }
                else if (box != null)
                {
                    box.AutoSize = false;
                    box.Height = Math.Max(box.PreferredHeight, height);
                }
                else if (control.HasChildren) AlignInputs(control, height);
            }
        }

        public static ComboBox Choice(int index, params string[] values)
        {
            var combo = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Width=110 };
            combo.Items.AddRange(values);
            combo.SelectedIndex = index >= 0 && index < values.Length ? index : 0;
            return combo;
        }
    }

    internal sealed class Grid : ListView
    {
        readonly bool showIcons;
        readonly ImageList icons = new ImageList { ImageSize=new Size(32,32), ColorDepth=ColorDepth.Depth32Bit };

        readonly int[] logicalWidths;
        float scale = 1;

        public void ShowColumn(int column, bool visible)
        {
            Columns[column].Width = visible ? (int)Math.Round(logicalWidths[column] * scale) : 0;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            using (Graphics graphics = CreateGraphics()) scale = graphics.DpiX / 96f;
            for (int i = 0; i < Columns.Count; i++)
                if (Columns[i].Width > 0) ShowColumn(i, true);
        }

        public Grid(params string[] names)
        {
            Dock = DockStyle.Fill;
            View = View.Details;
            HideSelection = false;
            FullRowSelect = true;
            MultiSelect = false;
            DoubleBuffered = true;
            ShowItemToolTips = true;
            logicalWidths = Array.ConvertAll(names, name =>
                name=="应用" || name=="应用名称" || name=="开发商" || name=="发布时间" ? 235 :
                name=="版本 ID" || name=="Bundle ID" ? 145 : 100);
            for (int i = 0; i < names.Length; i++) Columns.Add(names[i], logicalWidths[i]);
            // Details view uses the image cell height as the native minimum row height.
            // A narrow empty cell adds spacing without indenting the version IDs.
            showIcons = names[0] == "应用名称" || names[0] == "应用";
            if (!showIcons)
            {
                icons.ImageSize = new Size(1, Math.Min(256, Font.Height + 2));
                OwnerDraw = true;
                DrawColumnHeader += (sender, e) => e.DrawDefault = true;
                DrawSubItem += DrawVersionCell;
                GotFocus += delegate { Invalidate(); };
                LostFocus += delegate { Invalidate(); };
            }
            SmallImageList = icons;
        }

        protected override void WndProc(ref Message message)
        {
            // Native ListView also toggles the checkbox on a row double-click.
            const int DoubleClickMessage = 0x0203;
            if (CheckBoxes && message.Msg == DoubleClickMessage)
            {
                var hit = HitTest(PointToClient(Cursor.Position));
                if (hit.Item != null && (hit.Location & ListViewHitTestLocations.StateImage) == 0)
                {
                    hit.Item.Selected = true;
                    OnItemActivate(EventArgs.Empty);
                }
                return;
            }
            base.WndProc(ref message);
        }

        void DrawVersionCell(object sender, DrawListViewSubItemEventArgs e)
        {
            Rectangle bounds = e.Bounds;
            bounds.Width = Math.Min(bounds.Width, e.Header.Width);
            if (bounds.Width <= 0) return;

            // Paint the entire cell first so the 1px text inset never breaks selection.
            bool active = e.Item.Selected && (Focused || SystemInformation.HighContrast);
            Color background = active ? SystemColors.Highlight :
                e.Item.Selected ? SystemColors.Control : BackColor;
            Color foreground = active ? SystemColors.HighlightText :
                e.Item.Selected ? SystemColors.ControlText : ForeColor;
            using (var brush = new SolidBrush(background))
                e.Graphics.FillRectangle(brush, bounds);
            bounds.Inflate(-1, -1);
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Font, bounds, foreground,
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (!showIcons && SmallImageList != null)
                icons.ImageSize = new Size(1, Math.Min(256, Font.Height + 2));
        }

        public App Selected { get { return SelectedItems.Count == 0 ? null : (App)SelectedItems[0].Tag; } }

        public void Append(App app, params string[] cells)
        {
            InsertRow(-1, app, cells);
        }

        public void InsertRow(int index, App app, params string[] cells)
        {
            var item = new ListViewItem(cells) { Tag=app, ToolTipText=app.DisplayName() + "  " + app.id, Checked=CheckBoxes && app.enabled };
            if (index < 0) Items.Add(item);
            else Items.Insert(index, item);
            if (!showIcons || String.IsNullOrEmpty(app.icon)) return;
            if (icons.Images.ContainsKey(app.icon)) { item.ImageKey = app.icon; return; }
            Size cell = icons.ImageSize;
            ThreadPool.QueueUserWorkItem(delegate {
                Bitmap icon = null;
                try
                {
                    icon = Api.Icon(app.icon, cell);
                    Invoke((Action)delegate {
                        if (item.ListView != this) return;
                        if (!icons.Images.ContainsKey(app.icon))
                        {
                            IntPtr handle = icons.Handle;
                            icons.Images.Add(app.icon, icon);
                        }
                        item.ImageKey = app.icon;
                    });
                }
                catch (Exception) { /* Icons are optional. */ }
                finally { if (icon != null) icon.Dispose(); }
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) icons.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class Dashboard : UserControl
    {
        readonly Grid grid = new Grid("应用","Bundle ID","目标版本","版本 ID","大小") { CheckBoxes=true };
        readonly Config config;
        readonly Action save;
        bool updatingRows;

        public Dashboard(Config config, Action save)
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96,96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = SystemFonts.MessageBoxFont;
            this.config = config;
            this.save = save;
            Dock = DockStyle.Fill;
            var remove = Ui.Button("删除", Remove);
            remove.Enabled = false;
            grid.SelectedIndexChanged += delegate { remove.Enabled = grid.Selected != null; };
            grid.ItemCheck += (sender, e) => {
                if (updatingRows) return;
                App app = (App)grid.Items[e.Index].Tag;
                bool enabled = e.NewValue == CheckState.Checked;
                if (app.enabled == enabled) return;
                app.enabled = enabled;
                try { save(); }
                catch (Exception error)
                {
                    app.enabled = !enabled;
                    e.NewValue = e.CurrentValue;
                    MessageBox.Show(error.Message, Product.Name);
                }
            };
            grid.ItemActivate += delegate {
                if (grid.Selected != null) OpenPicker(grid.Selected);
            };
            Controls.Add(grid);
            var link = new LinkLabel {
                Text="配置文件", Image=Artwork.Folder, ImageAlign=ContentAlignment.MiddleLeft,
                Padding=new Padding(21,0,0,0), TextAlign=ContentAlignment.MiddleRight,
                AutoSize=true, Anchor=AnchorStyles.Right, Margin=new Padding(8,4,12,4)
            };
            link.LinkClicked += delegate {
                try { Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(Config.FileName) + "\""); }
                catch (Exception e) { MessageBox.Show(e.Message, Product.Name); }
            };
            var toolbar = new TableLayoutPanel { Dock=DockStyle.Top, AutoSize=true, ColumnCount=2, RowCount=1 };
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.Controls.Add(Ui.Bar(Ui.Button("添加", () => OpenPicker(null)), remove,
                Ui.Button("全选", () => SetChecks(false)), Ui.Button("反选", () => SetChecks(true))),0,0);
            toolbar.Controls.Add(link,1,0);
            Controls.Add(toolbar);
            ResumeLayout(true);
            Load += delegate {
                Ui.AlignInputs(toolbar, Math.Max(Font.Height + 8, remove.PreferredSize.Height));
                if (grid.Items.Count == 0)
                    foreach (App app in config.apps) ShowApp(app);
            };
        }

        void ShowApp(App app, int index = -1)
        {
            updatingRows = true;
            try { grid.InsertRow(index, app, app.DisplayName(), app.id, app.version, app.identifier, app.size ?? ""); }
            finally { updatingRows = false; }
        }

        void OpenPicker(App current)
        {
            using (var dialog = new Picker(config, save, current))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                int index = config.apps.IndexOf(dialog.Result);
                grid.BeginUpdate();
                try
                {
                    if (index < grid.Items.Count) grid.Items.RemoveAt(index);
                    ShowApp(dialog.Result, index);
                }
                finally { grid.EndUpdate(); }
                ListViewItem updated = grid.Items[index];
                updated.Selected = updated.Focused = true;
                grid.EnsureVisible(index);
                grid.Focus();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.A) || keyData == (Keys.Control | Keys.I))
            {
                SetChecks(keyData == (Keys.Control | Keys.I));
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void SetChecks(bool invert)
        {
            if (grid.Items.Count == 0) return;
            foreach (App app in config.apps) app.enabled = !invert || !app.enabled;
            try { save(); }
            catch (Exception error)
            {
                foreach (ListViewItem item in grid.Items) ((App)item.Tag).enabled = item.Checked;
                MessageBox.Show(error.Message, Product.Name);
                return;
            }
            updatingRows = true;
            grid.BeginUpdate();
            try
            {
                foreach (ListViewItem item in grid.Items) item.Checked = ((App)item.Tag).enabled;
            }
            finally { grid.EndUpdate(); updatingRows = false; }
            grid.Focus();
        }

        void Remove()
        {
            App app = grid.Selected;
            if (app == null) return;
            int index = config.apps.IndexOf(app);
            config.apps.RemoveAt(index);
            try { save(); }
            catch (Exception e)
            {
                config.apps.Insert(index, app);
                MessageBox.Show(e.Message, Product.Name);
                return;
            }
            grid.SelectedItems[0].Remove();
        }
    }
}
