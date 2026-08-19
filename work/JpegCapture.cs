using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JpegCapture
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "JpegCapture_7A18C749_F820_4C85_9BF1_18C794FA4E36", out created))
            {
                if (!created)
                {
                    MessageBox.Show("JPEG 캡처가 이미 실행 중입니다.\n화면 오른쪽 아래 알림 영역을 확인해 주세요.",
                        "JPEG 캡처", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                bool startInBackground = args.Length > 0 &&
                    string.Equals(args[0], "--background", StringComparison.OrdinalIgnoreCase);
                Application.Run(new MainForm(startInBackground));
            }
        }
    }

    internal sealed class MainForm : Form
    {
        private const int WM_HOTKEY = 0x0312;
        private const int SaveHotkeyId = 7301;
        private const int ClipboardHotkeyId = 7302;
        private const int MOD_ALT = 0x0001;
        private const int MOD_CONTROL = 0x0002;
        private const int MOD_SHIFT = 0x0004;
        private const int MOD_WIN = 0x0008;
        private const int MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly CheckBox chkCtrl = new CheckBox();
        private readonly CheckBox chkShift = new CheckBox();
        private readonly CheckBox chkAlt = new CheckBox();
        private readonly CheckBox chkWin = new CheckBox();
        private readonly ComboBox cmbKey = new ComboBox();
        private readonly CheckBox chkClipboardCtrl = new CheckBox();
        private readonly CheckBox chkClipboardShift = new CheckBox();
        private readonly CheckBox chkClipboardAlt = new CheckBox();
        private readonly CheckBox chkClipboardWin = new CheckBox();
        private readonly ComboBox cmbClipboardKey = new ComboBox();
        private readonly TextBox txtFolder = new TextBox();
        private readonly CheckBox chkStartup = new CheckBox();
        private readonly Label lblStatus = new Label();
        private readonly Label lblHotkey = new Label();
        private readonly Label lblClipboardHotkey = new Label();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly string configPath;

        private int activeModifiers;
        private Keys activeKey;
        private bool hotkeyRegistered;
        private int activeClipboardModifiers;
        private Keys activeClipboardKey;
        private bool clipboardHotkeyRegistered;
        private bool exiting;
        private bool captureInProgress;
        private readonly bool startInBackground;
        private bool loadingSettings;

        public MainForm(bool startInBackground)
        {
            this.startInBackground = startInBackground;
            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JpegCapture");
            configPath = Path.Combine(appData, "settings.ini");

            Text = "JPEG 캡처";
            ClientSize = new Size(520, 505);
            MinimumSize = new Size(536, 544);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Malgun Gothic", 9F, FontStyle.Regular, GraphicsUnit.Point);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { Icon = SystemIcons.Application; }

            BuildInterface();
            LoadSettings();
            ConfigureTray();

            Shown += delegate
            {
                if (!ApplyHotkey(false))
                {
                    activeModifiers = MOD_CONTROL | MOD_SHIFT;
                    activeKey = Keys.S;
                    SetControlsFromHotkey(activeModifiers, activeKey);
                    ApplyHotkey(false);
                    lblStatus.Text = "저장된 단축키를 사용할 수 없어 기본 단축키로 변경했습니다.";
                    lblStatus.ForeColor = Color.Firebrick;
                }
                if (!ApplyClipboardHotkey(false))
                {
                    activeClipboardModifiers = MOD_CONTROL | MOD_SHIFT;
                    activeClipboardKey = Keys.C;
                    SetClipboardControlsFromHotkey(activeClipboardModifiers, activeClipboardKey);
                    if (!ApplyClipboardHotkey(false))
                    {
                        lblStatus.Text = "클립보드 단축키를 등록할 수 없습니다. 다른 조합을 선택해 주세요.";
                        lblStatus.ForeColor = Color.Firebrick;
                    }
                }
                if (this.startInBackground)
                    BeginInvoke(new MethodInvoker(delegate { HideToTray(false); }));
            };
        }

        private void BuildInterface()
        {
            Label title = new Label();
            title.Text = "화면 영역을 저장하거나 클립보드로 복사하세요";
            title.Font = new Font(Font.FontFamily, 14F, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(24, 20);
            Controls.Add(title);

            Label desc = new Label();
            desc.Text = "기능별 단축키를 누른 뒤 마우스로 원하는 영역을 드래그하세요.";
            desc.AutoSize = true;
            desc.ForeColor = Color.DimGray;
            desc.Location = new Point(27, 55);
            Controls.Add(desc);

            GroupBox hotkeyBox = new GroupBox();
            hotkeyBox.Text = "JPEG 저장 단축키";
            hotkeyBox.Location = new Point(24, 88);
            hotkeyBox.Size = new Size(472, 92);
            hotkeyBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(hotkeyBox);

            chkCtrl.Text = "Ctrl";
            chkCtrl.AutoSize = true;
            chkCtrl.Location = new Point(18, 30);
            hotkeyBox.Controls.Add(chkCtrl);

            chkShift.Text = "Shift";
            chkShift.AutoSize = true;
            chkShift.Location = new Point(78, 30);
            hotkeyBox.Controls.Add(chkShift);

            chkAlt.Text = "Alt";
            chkAlt.AutoSize = true;
            chkAlt.Location = new Point(145, 30);
            hotkeyBox.Controls.Add(chkAlt);

            chkWin.Text = "Win";
            chkWin.AutoSize = true;
            chkWin.Location = new Point(196, 30);
            hotkeyBox.Controls.Add(chkWin);

            cmbKey.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbKey.Location = new Point(260, 27);
            cmbKey.Size = new Size(82, 25);
            AddHotkeyChoices();
            hotkeyBox.Controls.Add(cmbKey);

            Button applyButton = new Button();
            applyButton.Text = "단축키 적용";
            applyButton.Location = new Point(352, 26);
            applyButton.Size = new Size(100, 29);
            applyButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            applyButton.Click += delegate { ApplyHotkey(true); };
            hotkeyBox.Controls.Add(applyButton);

            lblHotkey.AutoSize = true;
            lblHotkey.ForeColor = Color.RoyalBlue;
            lblHotkey.Location = new Point(18, 63);
            hotkeyBox.Controls.Add(lblHotkey);

            GroupBox clipboardHotkeyBox = new GroupBox();
            clipboardHotkeyBox.Text = "클립보드 복사 전용 단축키 (파일로 저장하지 않음)";
            clipboardHotkeyBox.Location = new Point(24, 191);
            clipboardHotkeyBox.Size = new Size(472, 92);
            clipboardHotkeyBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(clipboardHotkeyBox);

            chkClipboardCtrl.Text = "Ctrl";
            chkClipboardCtrl.AutoSize = true;
            chkClipboardCtrl.Location = new Point(18, 30);
            clipboardHotkeyBox.Controls.Add(chkClipboardCtrl);

            chkClipboardShift.Text = "Shift";
            chkClipboardShift.AutoSize = true;
            chkClipboardShift.Location = new Point(78, 30);
            clipboardHotkeyBox.Controls.Add(chkClipboardShift);

            chkClipboardAlt.Text = "Alt";
            chkClipboardAlt.AutoSize = true;
            chkClipboardAlt.Location = new Point(145, 30);
            clipboardHotkeyBox.Controls.Add(chkClipboardAlt);

            chkClipboardWin.Text = "Win";
            chkClipboardWin.AutoSize = true;
            chkClipboardWin.Location = new Point(196, 30);
            clipboardHotkeyBox.Controls.Add(chkClipboardWin);

            cmbClipboardKey.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbClipboardKey.Location = new Point(260, 27);
            cmbClipboardKey.Size = new Size(82, 25);
            clipboardHotkeyBox.Controls.Add(cmbClipboardKey);

            Button applyClipboardButton = new Button();
            applyClipboardButton.Text = "단축키 적용";
            applyClipboardButton.Location = new Point(352, 26);
            applyClipboardButton.Size = new Size(100, 29);
            applyClipboardButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            applyClipboardButton.Click += delegate { ApplyClipboardHotkey(true); };
            clipboardHotkeyBox.Controls.Add(applyClipboardButton);

            lblClipboardHotkey.AutoSize = true;
            lblClipboardHotkey.ForeColor = Color.RoyalBlue;
            lblClipboardHotkey.Location = new Point(18, 63);
            clipboardHotkeyBox.Controls.Add(lblClipboardHotkey);

            GroupBox saveBox = new GroupBox();
            saveBox.Text = "JPEG 저장 폴더";
            saveBox.Location = new Point(24, 294);
            saveBox.Size = new Size(472, 70);
            saveBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(saveBox);

            txtFolder.Location = new Point(18, 27);
            txtFolder.Size = new Size(260, 25);
            txtFolder.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            saveBox.Controls.Add(txtFolder);

            Button browseButton = new Button();
            browseButton.Text = "찾아보기";
            browseButton.Location = new Point(288, 25);
            browseButton.Size = new Size(76, 29);
            browseButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            browseButton.Click += BrowseFolder;
            saveBox.Controls.Add(browseButton);

            Button openFolderButton = new Button();
            openFolderButton.Text = "폴더 열기";
            openFolderButton.Location = new Point(374, 25);
            openFolderButton.Size = new Size(78, 29);
            openFolderButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            openFolderButton.Click += OpenSaveFolder;
            saveBox.Controls.Add(openFolderButton);

            GroupBox optionsBox = new GroupBox();
            optionsBox.Text = "옵션";
            optionsBox.Location = new Point(24, 375);
            optionsBox.Size = new Size(472, 58);
            optionsBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(optionsBox);

            chkStartup.Text = "Windows 로그인 시 자동으로 백그라운드 실행";
            chkStartup.AutoSize = true;
            chkStartup.Location = new Point(18, 25);
            chkStartup.CheckedChanged += StartupSettingChanged;
            optionsBox.Controls.Add(chkStartup);

            Button captureButton = new Button();
            captureButton.Text = "지금 캡처";
            captureButton.Location = new Point(24, 449);
            captureButton.Size = new Size(110, 34);
            captureButton.Click += delegate { BeginCapture(false); };
            Controls.Add(captureButton);

            Button hideButton = new Button();
            hideButton.Text = "알림 영역으로 숨기기";
            hideButton.Location = new Point(144, 449);
            hideButton.Size = new Size(150, 34);
            hideButton.Click += delegate { HideToTray(true); };
            Controls.Add(hideButton);

            lblStatus.Text = "준비됨";
            lblStatus.AutoEllipsis = true;
            lblStatus.TextAlign = ContentAlignment.MiddleRight;
            lblStatus.Location = new Point(305, 450);
            lblStatus.Size = new Size(191, 32);
            lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(lblStatus);

            Resize += delegate
            {
                if (WindowState == FormWindowState.Minimized)
                    HideToTray(false);
            };
            FormClosing += OnFormClosing;
        }

        private void AddHotkeyChoices()
        {
            for (char c = 'A'; c <= 'Z'; c++)
            {
                cmbKey.Items.Add(c.ToString());
                cmbClipboardKey.Items.Add(c.ToString());
            }
            for (int i = 0; i <= 9; i++)
            {
                cmbKey.Items.Add(i.ToString());
                cmbClipboardKey.Items.Add(i.ToString());
            }
            for (int i = 1; i <= 12; i++)
            {
                cmbKey.Items.Add("F" + i.ToString());
                cmbClipboardKey.Items.Add("F" + i.ToString());
            }
        }

        private void ConfigureTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem capture = new ToolStripMenuItem("영역 캡처 후 JPEG 저장");
            capture.Click += delegate { BeginCapture(false); };
            ToolStripMenuItem copy = new ToolStripMenuItem("영역 캡처 후 클립보드 복사");
            copy.Click += delegate { BeginCapture(true); };
            ToolStripMenuItem settings = new ToolStripMenuItem("설정 열기");
            settings.Click += delegate { ShowMainWindow(); };
            ToolStripMenuItem exit = new ToolStripMenuItem("종료");
            exit.Click += delegate { ExitApplication(); };
            menu.Items.Add(capture);
            menu.Items.Add(copy);
            menu.Items.Add(settings);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exit);

            tray.Icon = Icon;
            tray.Text = "JPEG 캡처";
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.DoubleClick += delegate { ShowMainWindow(); };
        }

        private void BrowseFolder(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "JPEG 캡처를 저장할 폴더를 선택하세요.";
                if (Directory.Exists(txtFolder.Text)) dialog.SelectedPath = txtFolder.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    txtFolder.Text = dialog.SelectedPath;
                    SaveSettings();
                }
            }
        }

        private void OpenSaveFolder(object sender, EventArgs e)
        {
            string folder = txtFolder.Text.Trim();
            if (folder.Length == 0)
            {
                MessageBox.Show(this, "먼저 저장 폴더를 선택해 주세요.", "JPEG 캡처",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                Directory.CreateDirectory(folder);
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = "explorer.exe";
                info.Arguments = "\"" + folder + "\"";
                info.UseShellExecute = true;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "저장 폴더를 열 수 없습니다.\n\n" + ex.Message,
                    "JPEG 캡처", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void StartupSettingChanged(object sender, EventArgs e)
        {
            if (loadingSettings) return;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                {
                    if (chkStartup.Checked)
                        key.SetValue("JpegCapture", "\"" + Application.ExecutablePath + "\" --background");
                    else
                        key.DeleteValue("JpegCapture", false);
                }
                lblStatus.Text = chkStartup.Checked ? "백그라운드 자동 실행을 켰습니다." : "백그라운드 자동 실행을 껐습니다.";
                lblStatus.ForeColor = Color.DarkGreen;
            }
            catch (Exception ex)
            {
                loadingSettings = true;
                chkStartup.Checked = !chkStartup.Checked;
                loadingSettings = false;
                MessageBox.Show(this, "자동 실행 설정을 변경할 수 없습니다.\n\n" + ex.Message,
                    "JPEG 캡처", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    return key != null && key.GetValue("JpegCapture") != null;
            }
            catch { return false; }
        }

        private void LoadSettings()
        {
            loadingSettings = true;
            string defaultFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "JPEG Captures");
            activeModifiers = MOD_CONTROL | MOD_SHIFT;
            activeKey = Keys.S;
            activeClipboardModifiers = MOD_CONTROL | MOD_SHIFT;
            activeClipboardKey = Keys.C;
            txtFolder.Text = defaultFolder;

            try
            {
                if (File.Exists(configPath))
                {
                    foreach (string raw in File.ReadAllLines(configPath, Encoding.UTF8))
                    {
                        int split = raw.IndexOf('=');
                        if (split <= 0) continue;
                        string name = raw.Substring(0, split).Trim();
                        string value = raw.Substring(split + 1).Trim();
                        int number;
                        if (name == "Modifiers" && int.TryParse(value, out number)) activeModifiers = number;
                        else if (name == "Key" && int.TryParse(value, out number)) activeKey = (Keys)number;
                        else if (name == "ClipboardModifiers" && int.TryParse(value, out number)) activeClipboardModifiers = number;
                        else if (name == "ClipboardKey" && int.TryParse(value, out number)) activeClipboardKey = (Keys)number;
                        else if (name == "Folder" && value.Length > 0) txtFolder.Text = value;
                    }
                }
            }
            catch { }
            SetControlsFromHotkey(activeModifiers, activeKey);
            SetClipboardControlsFromHotkey(activeClipboardModifiers, activeClipboardKey);
            chkStartup.Checked = IsStartupEnabled();
            loadingSettings = false;
        }

        private void SaveSettings()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(configPath));
                string contents = "Modifiers=" + activeModifiers + Environment.NewLine +
                                  "Key=" + (int)activeKey + Environment.NewLine +
                                  "ClipboardModifiers=" + activeClipboardModifiers + Environment.NewLine +
                                  "ClipboardKey=" + (int)activeClipboardKey + Environment.NewLine +
                                  "Folder=" + txtFolder.Text.Trim() + Environment.NewLine;
                File.WriteAllText(configPath, contents, new UTF8Encoding(false));
            }
            catch { }
        }

        private void SetControlsFromHotkey(int modifiers, Keys key)
        {
            chkCtrl.Checked = (modifiers & MOD_CONTROL) != 0;
            chkShift.Checked = (modifiers & MOD_SHIFT) != 0;
            chkAlt.Checked = (modifiers & MOD_ALT) != 0;
            chkWin.Checked = (modifiers & MOD_WIN) != 0;
            string keyText = KeyToText(key);
            int index = cmbKey.Items.IndexOf(keyText);
            cmbKey.SelectedIndex = index >= 0 ? index : cmbKey.Items.IndexOf("S");
            UpdateHotkeyLabel(modifiers, key);
        }

        private void SetClipboardControlsFromHotkey(int modifiers, Keys key)
        {
            chkClipboardCtrl.Checked = (modifiers & MOD_CONTROL) != 0;
            chkClipboardShift.Checked = (modifiers & MOD_SHIFT) != 0;
            chkClipboardAlt.Checked = (modifiers & MOD_ALT) != 0;
            chkClipboardWin.Checked = (modifiers & MOD_WIN) != 0;
            string keyText = KeyToText(key);
            int index = cmbClipboardKey.Items.IndexOf(keyText);
            cmbClipboardKey.SelectedIndex = index >= 0 ? index : cmbClipboardKey.Items.IndexOf("C");
            lblClipboardHotkey.Text = "현재: " + FormatHotkey(modifiers, key);
        }

        private static bool SameHotkey(int modifiers1, Keys key1, int modifiers2, Keys key2)
        {
            return modifiers1 == modifiers2 && key1 == key2;
        }

        private static string FormatHotkey(int modifiers, Keys key)
        {
            string text = "";
            if ((modifiers & MOD_CONTROL) != 0) text += "Ctrl + ";
            if ((modifiers & MOD_SHIFT) != 0) text += "Shift + ";
            if ((modifiers & MOD_ALT) != 0) text += "Alt + ";
            if ((modifiers & MOD_WIN) != 0) text += "Win + ";
            return text + KeyToText(key);
        }

        private bool ApplyHotkey(bool showMessages)
        {
            int requestedModifiers = 0;
            if (chkCtrl.Checked) requestedModifiers |= MOD_CONTROL;
            if (chkShift.Checked) requestedModifiers |= MOD_SHIFT;
            if (chkAlt.Checked) requestedModifiers |= MOD_ALT;
            if (chkWin.Checked) requestedModifiers |= MOD_WIN;

            if (requestedModifiers == 0)
            {
                if (showMessages) MessageBox.Show(this, "Ctrl, Shift, Alt, Win 중 하나 이상을 선택해 주세요.",
                    "단축키 설정", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (cmbKey.SelectedItem == null) return false;
            Keys requestedKey = TextToKey(cmbKey.SelectedItem.ToString());

            if (SameHotkey(requestedModifiers, requestedKey, activeClipboardModifiers, activeClipboardKey))
            {
                SetControlsFromHotkey(activeModifiers, activeKey);
                if (showMessages) MessageBox.Show(this,
                    "JPEG 저장 단축키와 클립보드 복사 단축키는 서로 달라야 합니다.",
                    "단축키 중복", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            int oldModifiers = activeModifiers;
            Keys oldKey = activeKey;
            if (hotkeyRegistered)
            {
                UnregisterHotKey(Handle, SaveHotkeyId);
                hotkeyRegistered = false;
            }

            if (!RegisterHotKey(Handle, SaveHotkeyId, requestedModifiers | MOD_NOREPEAT, (int)requestedKey))
            {
                if (oldKey != Keys.None)
                    hotkeyRegistered = RegisterHotKey(Handle, SaveHotkeyId, oldModifiers | MOD_NOREPEAT, (int)oldKey);
                SetControlsFromHotkey(oldModifiers, oldKey);
                if (showMessages) MessageBox.Show(this,
                    "이 단축키는 다른 프로그램에서 사용 중입니다.\n다른 조합을 선택해 주세요.",
                    "단축키 등록 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            activeModifiers = requestedModifiers;
            activeKey = requestedKey;
            hotkeyRegistered = true;
            UpdateHotkeyLabel(activeModifiers, activeKey);
            SaveSettings();
            lblStatus.Text = "단축키가 적용되었습니다.";
            lblStatus.ForeColor = Color.DarkGreen;
            return true;
        }

        private bool ApplyClipboardHotkey(bool showMessages)
        {
            int requestedModifiers = 0;
            if (chkClipboardCtrl.Checked) requestedModifiers |= MOD_CONTROL;
            if (chkClipboardShift.Checked) requestedModifiers |= MOD_SHIFT;
            if (chkClipboardAlt.Checked) requestedModifiers |= MOD_ALT;
            if (chkClipboardWin.Checked) requestedModifiers |= MOD_WIN;

            if (requestedModifiers == 0)
            {
                if (showMessages) MessageBox.Show(this, "Ctrl, Shift, Alt, Win 중 하나 이상을 선택해 주세요.",
                    "클립보드 단축키 설정", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (cmbClipboardKey.SelectedItem == null) return false;
            Keys requestedKey = TextToKey(cmbClipboardKey.SelectedItem.ToString());

            if (SameHotkey(requestedModifiers, requestedKey, activeModifiers, activeKey))
            {
                SetClipboardControlsFromHotkey(activeClipboardModifiers, activeClipboardKey);
                if (showMessages) MessageBox.Show(this,
                    "클립보드 복사 단축키와 JPEG 저장 단축키는 서로 달라야 합니다.",
                    "단축키 중복", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            int oldModifiers = activeClipboardModifiers;
            Keys oldKey = activeClipboardKey;
            if (clipboardHotkeyRegistered)
            {
                UnregisterHotKey(Handle, ClipboardHotkeyId);
                clipboardHotkeyRegistered = false;
            }

            if (!RegisterHotKey(Handle, ClipboardHotkeyId, requestedModifiers | MOD_NOREPEAT, (int)requestedKey))
            {
                if (oldKey != Keys.None)
                    clipboardHotkeyRegistered = RegisterHotKey(Handle, ClipboardHotkeyId,
                        oldModifiers | MOD_NOREPEAT, (int)oldKey);
                SetClipboardControlsFromHotkey(oldModifiers, oldKey);
                if (showMessages) MessageBox.Show(this,
                    "이 단축키는 다른 프로그램에서 사용 중입니다.\n다른 조합을 선택해 주세요.",
                    "클립보드 단축키 등록 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            activeClipboardModifiers = requestedModifiers;
            activeClipboardKey = requestedKey;
            clipboardHotkeyRegistered = true;
            lblClipboardHotkey.Text = "현재: " + FormatHotkey(activeClipboardModifiers, activeClipboardKey);
            SaveSettings();
            lblStatus.Text = "클립보드 복사 단축키가 적용되었습니다.";
            lblStatus.ForeColor = Color.DarkGreen;
            return true;
        }

        private void UpdateHotkeyLabel(int modifiers, Keys key)
        {
            lblHotkey.Text = "현재: " + FormatHotkey(modifiers, key);
        }

        private static string KeyToText(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9) return ((int)(key - Keys.D0)).ToString();
            return key.ToString();
        }

        private static Keys TextToKey(string text)
        {
            if (text.Length == 1 && char.IsDigit(text[0])) return Keys.D0 + (text[0] - '0');
            return (Keys)Enum.Parse(typeof(Keys), text, true);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == SaveHotkeyId)
            {
                BeginCapture(false);
                return;
            }
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == ClipboardHotkeyId)
            {
                BeginCapture(true);
                return;
            }
            base.WndProc(ref m);
        }

        private void BeginCapture(bool clipboardOnly)
        {
            if (captureInProgress) return;
            string folder = txtFolder.Text.Trim();
            if (!clipboardOnly && folder.Length == 0)
            {
                ShowMainWindow();
                MessageBox.Show(this, "저장 폴더를 선택해 주세요.", "JPEG 캡처",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (!clipboardOnly) Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                ShowMainWindow();
                MessageBox.Show(this, "저장 폴더를 만들 수 없습니다.\n\n" + ex.Message,
                    "JPEG 캡처", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (!clipboardOnly) SaveSettings();
            captureInProgress = true;
            Hide();
            WindowState = FormWindowState.Normal;

            System.Windows.Forms.Timer delay = new System.Windows.Forms.Timer();
            delay.Interval = 180;
            delay.Tick += delegate
            {
                delay.Stop();
                delay.Dispose();
                try
                {
                    using (CaptureOverlay overlay = new CaptureOverlay())
                    {
                        overlay.ShowDialog();
                        if (overlay.CapturedImage != null)
                        {
                            using (Bitmap image = overlay.CapturedImage)
                            {
                                if (clipboardOnly)
                                {
                                    CopyImageToClipboard(image);
                                    lblStatus.Text = "선택 영역을 클립보드에 복사했습니다.";
                                    lblStatus.ForeColor = Color.DarkGreen;
                                    tray.BalloonTipTitle = "클립보드 복사 완료";
                                    tray.BalloonTipText = "선택한 영역을 붙여넣을 수 있습니다.";
                                    tray.BalloonTipIcon = ToolTipIcon.Info;
                                    tray.ShowBalloonTip(1800);
                                }
                                else
                                {
                                    string savePath = ChooseSavePath(folder);
                                    if (savePath != null)
                                    {
                                        SaveJpeg(image, savePath);
                                        txtFolder.Text = Path.GetDirectoryName(savePath);
                                        SaveSettings();
                                        lblStatus.Text = "저장됨: " + Path.GetFileName(savePath);
                                        lblStatus.ForeColor = Color.DarkGreen;
                                        tray.BalloonTipTitle = "캡처 저장 완료";
                                        tray.BalloonTipText = savePath;
                                        tray.BalloonTipIcon = ToolTipIcon.Info;
                                        tray.ShowBalloonTip(2500);
                                    }
                                    else
                                    {
                                        lblStatus.Text = "저장이 취소되었습니다.";
                                        lblStatus.ForeColor = Color.DimGray;
                                    }
                                }
                            }
                        }
                        else
                        {
                            lblStatus.Text = "캡처가 취소되었습니다.";
                            lblStatus.ForeColor = Color.DimGray;
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(clipboardOnly ? "캡처를 클립보드에 복사하지 못했습니다.\n\n" + ex.Message
                                                  : "캡처를 저장하지 못했습니다.\n\n" + ex.Message,
                        "JPEG 캡처", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { captureInProgress = false; }
            };
            delay.Start();
        }

        private static void CopyImageToClipboard(Bitmap image)
        {
            using (Bitmap clipboardImage = new Bitmap(image))
                Clipboard.SetDataObject(clipboardImage, true);
        }

        private string ChooseSavePath(string folder)
        {
            string fileName = "Capture_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".jpg";
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "캡처 이미지 이름 지정";
                dialog.InitialDirectory = folder;
                dialog.FileName = fileName;
                dialog.Filter = "JPEG 이미지 (*.jpg)|*.jpg|JPEG 이미지 (*.jpeg)|*.jpeg";
                dialog.DefaultExt = "jpg";
                dialog.AddExtension = true;
                dialog.OverwritePrompt = true;
                dialog.RestoreDirectory = true;
                return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
            }
        }

        private static void SaveJpeg(Bitmap image, string path)
        {
            ImageCodecInfo encoder = null;
            foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
            {
                if (codec.FormatID == ImageFormat.Jpeg.Guid) { encoder = codec; break; }
            }
            if (encoder == null)
            {
                image.Save(path, ImageFormat.Jpeg);
                return;
            }
            using (EncoderParameters parameters = new EncoderParameters(1))
            {
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
                image.Save(path, encoder, parameters);
            }
        }

        private void HideToTray(bool showNotice)
        {
            Hide();
            WindowState = FormWindowState.Normal;
            if (showNotice)
            {
                tray.BalloonTipTitle = "JPEG 캡처 실행 중";
                tray.BalloonTipText = "설정한 단축키로 언제든 영역을 캡처할 수 있습니다.";
                tray.BalloonTipIcon = ToolTipIcon.Info;
                tray.ShowBalloonTip(2000);
            }
        }

        private void ShowMainWindow()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray(true);
            }
        }

        private void ExitApplication()
        {
            exiting = true;
            if (hotkeyRegistered) UnregisterHotKey(Handle, SaveHotkeyId);
            if (clipboardHotkeyRegistered) UnregisterHotKey(Handle, ClipboardHotkeyId);
            tray.Visible = false;
            tray.Dispose();
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !exiting)
            {
                if (hotkeyRegistered) UnregisterHotKey(Handle, SaveHotkeyId);
                if (clipboardHotkeyRegistered) UnregisterHotKey(Handle, ClipboardHotkeyId);
                tray.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class CaptureOverlay : Form
    {
        private readonly Bitmap desktopImage;
        private Point startPoint;
        private Point currentPoint;
        private bool selecting;
        private Rectangle selection;

        public Bitmap CapturedImage { get; private set; }

        public CaptureOverlay()
        {
            Rectangle virtualScreen = SystemInformation.VirtualScreen;
            desktopImage = new Bitmap(virtualScreen.Width, virtualScreen.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(desktopImage))
            {
                g.CopyFromScreen(virtualScreen.Left, virtualScreen.Top, 0, 0, virtualScreen.Size, CopyPixelOperation.SourceCopy);
            }

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Location = virtualScreen.Location;
            Size = virtualScreen.Size;
            TopMost = true;
            ShowInTaskbar = false;
            Cursor = Cursors.Cross;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = Color.Black;

            MouseDown += OverlayMouseDown;
            MouseMove += OverlayMouseMove;
            MouseUp += OverlayMouseUp;
            KeyDown += OverlayKeyDown;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawImageUnscaled(desktopImage, 0, 0);
            using (Brush dim = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
                e.Graphics.FillRectangle(dim, ClientRectangle);

            if (!selection.IsEmpty)
            {
                e.Graphics.DrawImage(desktopImage, selection, selection, GraphicsUnit.Pixel);
                using (Pen border = new Pen(Color.FromArgb(30, 144, 255), 2F))
                {
                    border.DashStyle = DashStyle.Solid;
                    e.Graphics.DrawRectangle(border, selection.X, selection.Y,
                        Math.Max(1, selection.Width - 1), Math.Max(1, selection.Height - 1));
                }

                string sizeText = selection.Width + " × " + selection.Height;
                SizeF textSize = e.Graphics.MeasureString(sizeText, Font);
                float tx = selection.X;
                float ty = selection.Y - textSize.Height - 8;
                if (ty < 4) ty = selection.Bottom + 5;
                if (tx + textSize.Width + 12 > ClientSize.Width) tx = ClientSize.Width - textSize.Width - 12;
                using (Brush box = new SolidBrush(Color.FromArgb(220, 20, 20, 20)))
                    e.Graphics.FillRectangle(box, tx, ty, textSize.Width + 12, textSize.Height + 4);
                using (Brush white = new SolidBrush(Color.White))
                    e.Graphics.DrawString(sizeText, Font, white, tx + 6, ty + 2);
            }
            else
            {
                const string help = "마우스로 캡처할 영역을 드래그하세요   ·   Esc 또는 오른쪽 클릭: 취소";
                using (Font helpFont = new Font("Malgun Gothic", 11F, FontStyle.Bold))
                {
                    SizeF s = e.Graphics.MeasureString(help, helpFont);
                    float x = (ClientSize.Width - s.Width) / 2F;
                    float y = 30F;
                    using (Brush box = new SolidBrush(Color.FromArgb(210, 20, 20, 20)))
                        e.Graphics.FillRectangle(box, x - 14, y - 8, s.Width + 28, s.Height + 16);
                    using (Brush white = new SolidBrush(Color.White))
                        e.Graphics.DrawString(help, helpFont, white, x, y);
                }
            }
        }

        private void OverlayMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            selecting = true;
            startPoint = ClampPoint(e.Location);
            currentPoint = startPoint;
            selection = Rectangle.Empty;
            Invalidate();
        }

        private void OverlayMouseMove(object sender, MouseEventArgs e)
        {
            if (!selecting) return;
            currentPoint = ClampPoint(e.Location);
            selection = MakeRectangle(startPoint, currentPoint);
            Invalidate();
        }

        private void OverlayMouseUp(object sender, MouseEventArgs e)
        {
            if (!selecting || e.Button != MouseButtons.Left) return;
            selecting = false;
            currentPoint = ClampPoint(e.Location);
            selection = MakeRectangle(startPoint, currentPoint);
            if (selection.Width < 3 || selection.Height < 3)
            {
                selection = Rectangle.Empty;
                Invalidate();
                return;
            }

            CapturedImage = new Bitmap(selection.Width, selection.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(CapturedImage))
                g.DrawImage(desktopImage, new Rectangle(0, 0, CapturedImage.Width, CapturedImage.Height), selection, GraphicsUnit.Pixel);
            DialogResult = DialogResult.OK;
            Close();
        }

        private void OverlayKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        private Point ClampPoint(Point p)
        {
            return new Point(Math.Max(0, Math.Min(ClientSize.Width, p.X)),
                             Math.Max(0, Math.Min(ClientSize.Height, p.Y)));
        }

        private static Rectangle MakeRectangle(Point a, Point b)
        {
            int left = Math.Min(a.X, b.X);
            int top = Math.Min(a.Y, b.Y);
            return new Rectangle(left, top, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) desktopImage.Dispose();
            base.Dispose(disposing);
        }
    }
}
