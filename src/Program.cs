using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Xml;

namespace AutoSave
{
    // ---------- 数据模型 ----------
    public class ProtectedApp
    {
        public string Name = "";
        public string ProgramPath = "";
        public List<string> ContentPaths = new List<string>();
    }

    // ---------- 路径管理 ----------
    public static class AppPaths
    {
        public static string ExeDir;
        public static string Root;        // Auto-Save
        public static string UserSet;     // Auto-Save\User-Set
        public static string ConfigFile;  // Auto-Save\User-Set\apps.xml
        public static string LogFile;     // Auto-Save\User-Set\backup.log.txt

        public static void Init()
        {
            ExeDir = AppDomain.CurrentDomain.BaseDirectory;
            Root = Path.Combine(ExeDir, "Auto-Save");
            UserSet = Path.Combine(Root, "User-Set");
            ConfigFile = Path.Combine(UserSet, "apps.xml");
            LogFile = Path.Combine(UserSet, "backup.log.txt");
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(UserSet);
        }

        public static string BackupDir(string name)
        {
            string dir = Path.Combine(Root, MakeSafeName(name));
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string MakeSafeName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            foreach (char c in name)
                sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
            string s = sb.ToString().Trim();
            return string.IsNullOrEmpty(s) ? "未命名" : s;
        }
    }

    // ---------- 配置存储 ----------
    public static class ConfigStore
    {
        public static List<ProtectedApp> Load()
        {
            var list = new List<ProtectedApp>();
            if (!File.Exists(AppPaths.ConfigFile)) return list;
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.Load(AppPaths.ConfigFile);
                foreach (XmlNode node in doc.SelectNodes("/Apps/App"))
                {
                    var app = new ProtectedApp();
                    if (node.Attributes["name"] != null) app.Name = node.Attributes["name"].Value;
                    if (node.Attributes["program"] != null) app.ProgramPath = node.Attributes["program"].Value;
                    foreach (XmlNode p in node.SelectNodes("Path"))
                        if (!string.IsNullOrWhiteSpace(p.InnerText)) app.ContentPaths.Add(p.InnerText);
                    list.Add(app);
                }
            }
            catch { }
            return list;
        }

        public static void Save(List<ProtectedApp> list)
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.AppendChild(doc.CreateXmlDeclaration("1.0", "utf-8", null));
                XmlElement root = doc.CreateElement("Apps");
                doc.AppendChild(root);
                foreach (var app in list)
                {
                    XmlElement e = doc.CreateElement("App");
                    e.SetAttribute("name", app.Name);
                    e.SetAttribute("program", app.ProgramPath);
                    foreach (var p in app.ContentPaths)
                    {
                        XmlElement pe = doc.CreateElement("Path");
                        pe.InnerText = p;
                        e.AppendChild(pe);
                    }
                    root.AppendChild(e);
                }
                doc.Save(AppPaths.ConfigFile);
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存配置失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    // ---------- 备份引擎 ----------
    public static class BackupEngine
    {
        public static string LastResult = "尚未保存";

        public static void BackupAll(List<ProtectedApp> apps)
        {
            StringBuilder log = new StringBuilder();
            log.AppendLine("==== 保存时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ====");
            int ok = 0, fail = 0;

            foreach (var app in apps)
            {
                string dest = AppPaths.BackupDir(app.Name);
                foreach (var src in app.ContentPaths)
                {
                    try
                    {
                        if (File.Exists(src))
                        {
                            string target = Path.Combine(dest, Path.GetFileName(src));
                            File.Copy(src, target, true);
                            ok++;
                            log.AppendLine("[OK] " + src + "  ->  " + target);
                        }
                        else if (Directory.Exists(src))
                        {
                            string dirName = Path.GetFileName(src.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                            if (string.IsNullOrEmpty(dirName)) dirName = "content";
                            string targetDir = Path.Combine(dest, dirName);
                            CopyDirectory(src, targetDir);
                            ok++;
                            log.AppendLine("[OK] " + src + "  ->  " + targetDir);
                        }
                        else
                        {
                            fail++;
                            log.AppendLine("[跳过] 路径不存在: " + src);
                        }
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        log.AppendLine("[失败] " + src + " : " + ex.Message);
                    }
                }
            }

            log.AppendLine("完成：成功 " + ok + " 项，失败/跳过 " + fail + " 项");
            log.AppendLine();
            LastResult = "保存完成：成功 " + ok + " / 失败 " + fail + "  (" + DateTime.Now.ToString("HH:mm:ss") + ")";
            try { File.AppendAllText(AppPaths.LogFile, log.ToString(), Encoding.UTF8); } catch { }
        }

        private static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
            {
                try { File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true); } catch { }
            }
            foreach (string dir in Directory.GetDirectories(src))
                CopyDirectory(dir, Path.Combine(dst, Path.GetFileName(dir)));
        }
    }

    // ---------- 主窗体 ----------
    public class MainForm : Form
    {
        private List<ProtectedApp> apps;
        private ListBox lstApps;
        private Label lblStatus;
        private Label lblHint;
        private bool exiting = false;

        public MainForm()
        {
            Text = "Auto Save";
            Width = 820;
            Height = 520;
            MinimumSize = new Size(680, 400);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei", 9F);

            // 主体：左列表 + 右按钮
            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.ColumnCount = 2;
            table.RowCount = 1;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190F));
            table.Padding = new Padding(12);

            Panel left = new Panel { Dock = DockStyle.Fill };
            Label title = new Label
            {
                Text = "受保护的应用",
                Dock = DockStyle.Top,
                Height = 30,
                Font = new Font("Microsoft YaHei", 10F, FontStyle.Bold)
            };
            lstApps = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            lstApps.DoubleClick += LstApps_DoubleClick;
            left.Controls.Add(lstApps);
            left.Controls.Add(title);
            table.Controls.Add(left, 0, 0);

            Panel right = new Panel { Dock = DockStyle.Fill };
            AddButton(right, "添加保护应用", 0, BtnAdd_Click);
            AddButton(right, "删除", 1, BtnDelete_Click);
            AddButton(right, "刷新", 2, BtnRefresh_Click);
            AddButton(right, "立刻保存", 3, BtnSave_Click);
            AddButton(right, "退出", 4, BtnExit_Click);
            table.Controls.Add(right, 1, 0);

            // 底部状态栏
            Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = 62, Padding = new Padding(12, 4, 12, 4) };
            lblStatus = new Label { Dock = DockStyle.Top, Height = 24, Text = "状态：" + BackupEngine.LastResult, AutoSize = false };
            lblHint = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 26,
                ForeColor = Color.Gray,
                Text = "数据目录：" + AppPaths.Root + "     （双击列表项可编辑）"
            };
            bottom.Controls.Add(lblStatus);
            bottom.Controls.Add(lblHint);

            Controls.Add(table);
            Controls.Add(bottom);

            apps = ConfigStore.Load();
            RefreshList();
        }

        private void AddButton(Panel parent, string text, int index, EventHandler handler)
        {
            Button b = new Button
            {
                Text = text,
                Size = new Size(166, 46),
                Location = new Point(12, 14 + index * 58),
                FlatStyle = FlatStyle.Standard
            };
            if (index == 3) b.BackColor = Color.FromArgb(230, 244, 255);
            if (index == 4) b.ForeColor = Color.FromArgb(180, 40, 40);
            b.Click += handler;
            parent.Controls.Add(b);
        }

        private void RefreshList()
        {
            lstApps.Items.Clear();
            foreach (var app in apps)
            {
                string detail = app.ContentPaths.Count + " 个保护路径";
                if (!string.IsNullOrEmpty(app.ProgramPath))
                    detail += "  ·  " + Path.GetFileName(app.ProgramPath);
                lstApps.Items.Add(app.Name + "    [" + detail + "]");
            }
            lblStatus.Text = "状态：" + BackupEngine.LastResult + "    共 " + apps.Count + " 个应用";
        }

        private void BtnAdd_Click(object sender, EventArgs e)
        {
            using (AddAppForm form = new AddAppForm(null))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    apps.Add(form.Result);
                    ConfigStore.Save(apps);
                    RefreshList();
                }
            }
        }

        private void LstApps_DoubleClick(object sender, EventArgs e)
        {
            int i = lstApps.SelectedIndex;
            if (i < 0 || i >= apps.Count) return;
            using (AddAppForm form = new AddAppForm(apps[i]))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    apps[i] = form.Result;
                    ConfigStore.Save(apps);
                    RefreshList();
                }
            }
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            int i = lstApps.SelectedIndex;
            if (i < 0)
            {
                MessageBox.Show("请先选择一个应用。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string name = apps[i].Name;
            if (MessageBox.Show("确定删除保护应用【" + name + "】的配置吗？\n（已保存的备份文件不会被删除）",
                "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                apps.RemoveAt(i);
                ConfigStore.Save(apps);
                RefreshList();
            }
        }

        private void BtnRefresh_Click(object sender, EventArgs e)
        {
            apps = ConfigStore.Load();
            RefreshList();
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            BackupEngine.BackupAll(apps);
            RefreshList();
            MessageBox.Show(BackupEngine.LastResult, "立刻保存", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void BtnExit_Click(object sender, EventArgs e)
        {
            DoExit();
        }

        private void DoExit()
        {
            if (exiting) return;
            BackupEngine.BackupAll(apps);   // 退出前调用一次立刻保存
            exiting = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting)
            {
                BackupEngine.BackupAll(apps);
                exiting = true;
            }
            base.OnFormClosing(e);
        }

    }

    // ---------- 添加/编辑保护应用窗体 ----------
    public class AddAppForm : Form
    {
        public ProtectedApp Result = new ProtectedApp();
        private TextBox txtName;
        private TextBox txtProgram;
        private ListBox lstPaths;

        public AddAppForm(ProtectedApp existing)
        {
            Text = existing == null ? "添加保护应用" : "编辑保护应用";
            Width = 620;
            Height = 520;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Microsoft YaHei", 9F);

            if (existing != null)
            {
                Result.Name = existing.Name;
                Result.ProgramPath = existing.ProgramPath;
                Result.ContentPaths.AddRange(existing.ContentPaths);
            }

            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.RowCount = 4;
            table.ColumnCount = 2;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 56F));
            table.Padding = new Padding(14);

            // 名称
            table.Controls.Add(new Label { Text = "应用名称：", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 0);
            txtName = new TextBox { Dock = DockStyle.Fill, Text = Result.Name };
            table.Controls.Add(txtName, 1, 0);

            // 主程序路径
            table.Controls.Add(new Label { Text = "主程序路径：", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 1);
            Panel progPanel = new Panel { Dock = DockStyle.Fill };
            txtProgram = new TextBox { Dock = DockStyle.Fill, Text = Result.ProgramPath, ReadOnly = true };
            Button btnBrowseProg = new Button { Text = "浏览", Dock = DockStyle.Right, Width = 70 };
            btnBrowseProg.Click += BtnBrowseProg_Click;
            progPanel.Controls.Add(txtProgram);
            progPanel.Controls.Add(btnBrowseProg);
            table.Controls.Add(progPanel, 1, 1);

            // 保护内容路径
            table.Controls.Add(new Label { Text = "保护内容路径：", TextAlign = ContentAlignment.TopLeft, Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) }, 0, 2);
            Panel pathArea = new Panel { Dock = DockStyle.Fill };
            lstPaths = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            foreach (var p in Result.ContentPaths) lstPaths.Items.Add(p);
            Panel pathButtons = new Panel { Dock = DockStyle.Right, Width = 96 };
            MakeSmallButton(pathButtons, "添加文件夹", 0, BtnAddFolder_Click);
            MakeSmallButton(pathButtons, "添加文件", 1, BtnAddFile_Click);
            MakeSmallButton(pathButtons, "移除", 2, BtnRemove_Click);
            ReorderSmall(pathButtons);
            pathArea.Controls.Add(lstPaths);
            pathArea.Controls.Add(pathButtons);
            table.Controls.Add(pathArea, 1, 2);

            // 保存 / 退出
            Panel actions = new Panel { Dock = DockStyle.Fill };
            Button btnSave = new Button { Text = "保存", DialogResult = DialogResult.OK, Width = 100, Height = 38, Dock = DockStyle.Right };
            Button btnCancel = new Button { Text = "退出", DialogResult = DialogResult.Cancel, Width = 100, Height = 38, Dock = DockStyle.Right, Margin = new Padding(0, 0, 12, 0) };
            btnSave.Click += BtnSave_Click;
            actions.Controls.Add(btnSave);
            actions.Controls.Add(btnCancel);
            table.Controls.Add(actions, 1, 3);

            Controls.Add(table);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private void MakeSmallButton(Panel parent, string text, int index, EventHandler handler)
        {
            Button b = new Button { Text = text, Dock = DockStyle.Top, Height = 34, Margin = new Padding(0, 0, 0, 6), Tag = index };
            b.Click += handler;
            parent.Controls.Add(b);
        }

        private void ReorderSmall(Panel parent)
        {
            var list = new List<Button>();
            foreach (Control c in parent.Controls) if (c is Button) list.Add((Button)c);
            list.Sort((a, b) => ((int)a.Tag).CompareTo((int)b.Tag));
            for (int i = list.Count - 1; i >= 0; i--) list[i].BringToFront();
        }

        private void BtnBrowseProg_Click(object sender, EventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog();
            ofd.Filter = "可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*";
            ofd.Title = "选择保护软件的主程序";
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                txtProgram.Text = ofd.FileName;
                if (string.IsNullOrWhiteSpace(txtName.Text))
                    txtName.Text = Path.GetFileNameWithoutExtension(ofd.FileName);
            }
        }

        private void BtnAddFolder_Click(object sender, EventArgs e)
        {
            FolderBrowserDialog fbd = new FolderBrowserDialog();
            fbd.Description = "选择保护内容所在的文件夹（可多次添加）";
            if (fbd.ShowDialog(this) == DialogResult.OK && !lstPaths.Items.Contains(fbd.SelectedPath))
                lstPaths.Items.Add(fbd.SelectedPath);
        }

        private void BtnAddFile_Click(object sender, EventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog();
            ofd.Multiselect = true;
            ofd.Title = "选择要保护的文件（可多选）";
            ofd.Filter = "所有文件 (*.*)|*.*";
            if (ofd.ShowDialog(this) == DialogResult.OK)
                foreach (string f in ofd.FileNames)
                    if (!lstPaths.Items.Contains(f)) lstPaths.Items.Add(f);
        }

        private void BtnRemove_Click(object sender, EventArgs e)
        {
            if (lstPaths.SelectedIndex >= 0) lstPaths.Items.RemoveAt(lstPaths.SelectedIndex);
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            string name = txtName.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
                name = string.IsNullOrWhiteSpace(txtProgram.Text)
                    ? "未命名"
                    : Path.GetFileNameWithoutExtension(txtProgram.Text);

            Result.Name = name;
            Result.ProgramPath = txtProgram.Text.Trim();
            Result.ContentPaths.Clear();
            foreach (object item in lstPaths.Items) Result.ContentPaths.Add(item.ToString());

            if (Result.ContentPaths.Count == 0)
            {
                if (MessageBox.Show("尚未添加任何保护内容路径，仍要保存吗？", "提示",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    DialogResult = DialogResult.None;
                    return;
                }
            }
        }
    }

    // ---------- 入口 ----------
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AppPaths.Init();                       // 首次运行创建 Auto-Save 与 User-Set
            Application.Run(new MainForm());
        }
    }
}
