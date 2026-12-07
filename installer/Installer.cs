using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class InstallerForm : Form
{
    private readonly string _targetDir;
    private Label _dotnetLabel;
    private LinkLabel _dotnetLink;
    private Label _timesyncLabel;
    private Label _pluginLabel;
    private CheckBox _pluginCheck;
    private CheckBox _desktopCheck;
    private CheckBox _launchCheck;
    private Button _installButton;
    private Button _cancelButton;
    private ProgressBar _progress;
    private Label _statusLabel;
    private string _pluginRoot;
    private bool _installing;

    public InstallerForm()
    {
        _targetDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Ranpin");

        Text = "Ranpin 安装程序";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(700, 560);
        Font = new Font("Microsoft YaHei UI", 9F);
        BackColor = Color.White;

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 92,
            BackColor = Color.FromArgb(32, 45, 66)
        };
        Controls.Add(header);

        var title = new Label
        {
            Text = "Ranpin 随机点名",
            ForeColor = Color.White,
            Font = new Font("Microsoft YaHei UI", 20F, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(26, 18)
        };
        header.Controls.Add(title);

        var subtitle = new Label
        {
            Text = "安装程序 · 适用于 Windows 10/11 64 位",
            ForeColor = Color.FromArgb(190, 205, 225),
            Font = new Font("Microsoft YaHei UI", 10F),
            AutoSize = true,
            Location = new Point(29, 56)
        };
        header.Controls.Add(subtitle);

        var intro = new Label
        {
            Text = "将 Ranpin 安装到所有用户可用的 Program Files 目录，并创建开始菜单和桌面快捷方式。",
            Location = new Point(28, 112),
            Size = new Size(644, 24)
        };
        Controls.Add(intro);

        var pathCaption = new Label
        {
            Text = "安装位置",
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold),
            Location = new Point(28, 150),
            AutoSize = true
        };
        Controls.Add(pathCaption);

        var pathBox = new TextBox
        {
            Text = _targetDir,
            ReadOnly = true,
            Location = new Point(28, 174),
            Width = 644,
            BackColor = Color.FromArgb(246, 248, 251)
        };
        Controls.Add(pathBox);

        var pathNote = new Label
        {
            Text = "为兼容“启动时校准 Internet 时间”的受保护脚本，安装路径固定为 Program Files\\Ranpin。",
            ForeColor = Color.FromArgb(100, 110, 125),
            Location = new Point(28, 202),
            Size = new Size(644, 20)
        };
        Controls.Add(pathNote);

        var checkCaption = new Label
        {
            Text = "环境检查",
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold),
            Location = new Point(28, 238),
            AutoSize = true
        };
        Controls.Add(checkCaption);

        _dotnetLabel = new Label
        {
            Location = new Point(28, 264),
            Size = new Size(600, 22)
        };
        Controls.Add(_dotnetLabel);

        _dotnetLink = new LinkLabel
        {
            Text = "下载 .NET 8 Desktop Runtime",
            Location = new Point(28, 286),
            AutoSize = true,
            Visible = false
        };
        _dotnetLink.LinkClicked += delegate
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0",
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        };
        Controls.Add(_dotnetLink);

        _timesyncLabel = new Label
        {
            Location = new Point(28, 310),
            Size = new Size(644, 22)
        };
        Controls.Add(_timesyncLabel);

        _pluginLabel = new Label
        {
            Location = new Point(28, 344),
            Size = new Size(644, 22)
        };
        Controls.Add(_pluginLabel);

        _pluginCheck = new CheckBox
        {
            Text = "安装 ClassIsland 插件（需要先退出 ClassIsland）",
            Location = new Point(48, 368),
            Width = 600,
            Enabled = false
        };
        Controls.Add(_pluginCheck);

        var optionsCaption = new Label
        {
            Text = "安装选项",
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold),
            Location = new Point(28, 402),
            AutoSize = true
        };
        Controls.Add(optionsCaption);

        _desktopCheck = new CheckBox
        {
            Text = "创建桌面快捷方式",
            Location = new Point(48, 426),
            Width = 250,
            Checked = true
        };
        Controls.Add(_desktopCheck);

        _launchCheck = new CheckBox
        {
            Text = "安装完成后启动 Ranpin",
            Location = new Point(310, 426),
            Width = 250,
            Checked = true
        };
        Controls.Add(_launchCheck);

        _progress = new ProgressBar
        {
            Location = new Point(28, 462),
            Width = 530,
            Height = 18,
            Style = ProgressBarStyle.Continuous
        };
        Controls.Add(_progress);

        _installButton = new Button
        {
            Text = "安装",
            Location = new Point(572, 458),
            Size = new Size(100, 26)
        };
        _installButton.Click += Install_Click;
        Controls.Add(_installButton);

        _cancelButton = new Button
        {
            Text = "取消",
            Location = new Point(572, 494),
            Size = new Size(100, 26)
        };
        _cancelButton.Click += delegate { Close(); };
        Controls.Add(_cancelButton);

        _statusLabel = new Label
        {
            Location = new Point(28, 492),
            Size = new Size(530, 40),
            ForeColor = Color.FromArgb(100, 110, 125)
        };
        Controls.Add(_statusLabel);

        Shown += delegate { RunChecks(); };
    }

    private void RunChecks()
    {
        if (!Environment.Is64BitOperatingSystem)
        {
            _dotnetLabel.Text = "✗ 当前是 32 位 Windows，Ranpin 只提供 64 位版本。";
            _dotnetLabel.ForeColor = Color.Firebrick;
            _installButton.Enabled = false;
            return;
        }

        if (IsDotNet8Installed())
        {
            _dotnetLabel.Text = "已检测到 .NET 8（或更高版本）运行时。";
            _dotnetLabel.ForeColor = Color.SeaGreen;
            _dotnetLink.Visible = false;
        }
        else
        {
            _dotnetLabel.Text = "未检测到 .NET 8 运行时，安装后首次启动会提示下载。";
            _dotnetLabel.ForeColor = Color.DarkOrange;
            _dotnetLink.Visible = true;
        }

        var missing = new List<string>();
        if (!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "w32tm.exe")))
        {
            missing.Add("w32tm.exe");
        }
        if (!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "wscript.exe")))
        {
            missing.Add("wscript.exe");
        }
        if (!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe")))
        {
            missing.Add("PowerShell");
        }
        using (var serviceKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\w32time"))
        {
            if (serviceKey == null)
            {
                missing.Add("Windows Time 服务");
            }
        }

        if (missing.Count == 0)
        {
            _timesyncLabel.Text = "对时组件完整：w32tm / wscript / PowerShell / Windows Time 服务。";
            _timesyncLabel.ForeColor = Color.SeaGreen;
        }
        else
        {
            _timesyncLabel.Text = "对时组件缺少：" + string.Join("、", missing.ToArray()) +
                                 "；对时功能可能不可用。";
            _timesyncLabel.ForeColor = Color.DarkOrange;
        }

        _pluginRoot = DetectClassIsland();
        if (_pluginRoot == null)
        {
            _pluginLabel.Text = "ClassIsland：未检测到，插件包仍会放入安装目录，可手动导入。";
            _pluginLabel.ForeColor = Color.FromArgb(100, 110, 125);
            _pluginCheck.Enabled = false;
            _pluginCheck.Checked = false;
        }
        else
        {
            _pluginLabel.Text = "ClassIsland：检测到插件目录 " + _pluginRoot;
            _pluginLabel.ForeColor = Color.SeaGreen;
            _pluginCheck.Enabled = true;
            _pluginCheck.Checked = true;
        }

        if (IsRunning("Ranpin.App") || IsRunning("ranpin"))
        {
            _statusLabel.Text = "Ranpin 正在运行；请先从托盘退出，再点击安装。";
            _statusLabel.ForeColor = Color.Firebrick;
        }
    }

    private void Install_Click(object sender, EventArgs e)
    {
        if (_installing)
        {
            return;
        }

        if (IsRunning("Ranpin.App") || IsRunning("ranpin"))
        {
            MessageBox.Show("请先从托盘退出 Ranpin，再安装。", "Ranpin 安装程序",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _installing = true;
        _installButton.Enabled = false;
        _cancelButton.Enabled = false;
        _progress.Style = ProgressBarStyle.Marquee;
        _statusLabel.ForeColor = Color.FromArgb(100, 110, 125);
        _statusLabel.Text = "正在安装，请稍候...";
        Application.DoEvents();

        try
        {
            Directory.CreateDirectory(_targetDir);
            ExtractPayload(_targetDir);
            Application.DoEvents();

            var pluginWarning = "";
            var pluginInstalled = false;
            if (_pluginCheck.Checked && _pluginCheck.Enabled && !string.IsNullOrEmpty(_pluginRoot))
            {
                try
                {
                    var source = Path.Combine(_targetDir, "plugin", "ranpin.classisland");
                    var destination = Path.Combine(_pluginRoot, "ranpin.classisland");
                    CopyDirectory(source, destination);
                    pluginInstalled = true;
                }
                catch (Exception ex)
                {
                    pluginWarning = "\r\nClassIsland 插件未能自动安装（通常是 ClassIsland 正在运行）：\r\n" +
                                     ex.Message + "\r\n可关闭 ClassIsland 后重新运行安装程序，或手动导入 Ranpin.CI.cipx。";
                }
            }

            try
            {
                var staging = Path.Combine(_targetDir, "plugin");
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, true);
                }
            }
            catch
            {
            }

            CreateShortcuts();
            WriteRegistry(pluginInstalled ? Path.Combine(_pluginRoot, "ranpin.classisland") : "");
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = 100;
            _statusLabel.Text = "安装完成。";
            _statusLabel.ForeColor = Color.SeaGreen;

            var message = "Ranpin 已安装到：\r\n" + _targetDir + "\r\n\r\n" +
                          "开始菜单中已创建快捷方式。";
            if (pluginWarning.Length > 0)
            {
                message += pluginWarning;
            }

            MessageBox.Show(message, "安装完成", MessageBoxButtons.OK, MessageBoxIcon.Information);

            if (_launchCheck.Checked)
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = Path.Combine(_targetDir, "ranpin.exe"),
                        WorkingDirectory = _targetDir,
                        UseShellExecute = true
                    });
                }
                catch
                {
                }
            }

            Close();
        }
        catch (Exception ex)
        {
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = 0;
            _statusLabel.Text = "安装失败：" + ex.Message;
            _statusLabel.ForeColor = Color.Firebrick;
            MessageBox.Show("安装失败：\r\n" + ex.Message, "Ranpin 安装程序",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            _installButton.Enabled = true;
            _cancelButton.Enabled = true;
            _installing = false;
        }
    }

    internal static void ExtractPayload(string target)
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        {
            if (stream == null)
            {
                throw new InvalidOperationException("安装包缺少 payload.zip。");
            }

            var targetFull = Path.GetFullPath(target).TrimEnd('\\') + "\\";
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        var dir = Path.GetFullPath(Path.Combine(target, entry.FullName.Replace('/', '\\')));
                        if (!dir.StartsWith(targetFull, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException("安装包路径无效。");
                        }

                        Directory.CreateDirectory(dir);
                        continue;
                    }

                    var destination = Path.GetFullPath(Path.Combine(target, entry.FullName.Replace('/', '\\')));
                    if (!destination.StartsWith(targetFull, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException("安装包路径无效。");
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    using (var input = entry.Open())
                    using (var output = File.Create(destination))
                    {
                        input.CopyTo(output);
                    }
                }
            }
        }
    }

    private void CreateShortcuts()
    {
        CreateShortcutsCore(_targetDir, _desktopCheck.Checked);
    }

    internal static void CreateShortcutsCore(string targetDir, bool desktop)
    {
        var startMenuDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", "Ranpin");
        Directory.CreateDirectory(startMenuDir);
        CreateShortcut(Path.Combine(startMenuDir, "Ranpin.lnk"),
            Path.Combine(targetDir, "ranpin.exe"), targetDir, "Ranpin 随机点名");
        CreateShortcut(Path.Combine(startMenuDir, "卸载 Ranpin.lnk"),
            Path.Combine(targetDir, "RanpinUninstall.exe"), targetDir, "卸载 Ranpin");

        if (desktop)
        {
            CreateShortcut(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Ranpin.lnk"),
                Path.Combine(targetDir, "ranpin.exe"), targetDir, "Ranpin 随机点名");
        }
    }

    internal static void CreateShortcut(string path, string target, string workingDirectory, string description)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        dynamic shell = Activator.CreateInstance(shellType);
        dynamic shortcut = shell.CreateShortcut(path);
        shortcut.TargetPath = target;
        shortcut.WorkingDirectory = workingDirectory;
        shortcut.IconLocation = target + ",0";
        shortcut.Description = description;
        shortcut.Save();
    }

    private void WriteRegistry(string pluginPath)
    {
        WriteRegistryCore(_targetDir, pluginPath);
    }

    internal static void WriteRegistryCore(string targetDir, string pluginPath)
    {
        using (var key = Registry.LocalMachine.CreateSubKey(@"Software\Ranpin"))
        {
            key.SetValue("InstallDir", targetDir);
            key.SetValue("PluginPath", pluginPath ?? "");
        }

        var uninstaller = Path.Combine(targetDir, "RanpinUninstall.exe");
        using (var key = Registry.LocalMachine.CreateSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Ranpin"))
        {
            key.SetValue("DisplayName", "Ranpin 随机点名");
            key.SetValue("DisplayVersion", "1.0.0");
            key.SetValue("Publisher", "Ranpin");
            key.SetValue("InstallLocation", targetDir);
            key.SetValue("DisplayIcon", Path.Combine(targetDir, "ranpin.exe") + ",0");
            key.SetValue("UninstallString", "\"" + uninstaller + "\"");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            try
            {
                long size = 0;
                foreach (var file in Directory.GetFiles(targetDir, "*", SearchOption.AllDirectories))
                {
                    size += new FileInfo(file).Length;
                }

                key.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
            }
            catch
            {
            }
        }
    }

    internal static void CopyDirectory(string source, string destination)
    {
        if (!Directory.Exists(source))
        {
            return;
        }

        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        }

        foreach (var dir in Directory.GetDirectories(source))
        {
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
        }
    }

    private static bool IsDotNet8Installed()
    {
        try
        {
            var shared = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "dotnet", "shared", "Microsoft.NETCore.App");
            if (!Directory.Exists(shared))
            {
                return false;
            }

            foreach (var dir in Directory.GetDirectories(shared))
            {
                Version version;
                if (Version.TryParse(Path.GetFileName(dir), out version) && version.Major >= 8)
                {
                    return true;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    private static string DetectClassIsland()
    {
        var candidates = new List<string>();
        candidates.Add(@"C:\Obslist\ClassIsland\data\Plugins");
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "ClassIsland", "data", "Plugins"));
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "ClassIsland", "data", "Plugins"));
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClassIsland", "data", "Plugins"));
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ClassIsland", "data", "Plugins"));
        candidates.Add(@"C:\ClassIsland\data\Plugins");

        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        var roots = new[]
        {
            @"C:\Obslist",
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs")
        };

        foreach (var root in roots)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                continue;
            }

            try
            {
                foreach (var dir in Directory.GetDirectories(root))
                {
                    if (File.Exists(Path.Combine(dir, "ClassIsland.Desktop.exe")))
                    {
                        var plugins = Path.Combine(dir, "data", "Plugins");
                        if (Directory.Exists(plugins))
                        {
                            return plugins;
                        }
                    }
                }
            }
            catch
            {
            }
        }

        return null;
    }

    private static bool IsRunning(string name)
    {
        try
        {
            return Process.GetProcessesByName(name).Length > 0;
        }
        catch
        {
            return false;
        }
    }
}

internal static class SilentInstaller
{
    public static int Run()
    {
        if (Process.GetProcessesByName("Ranpin.App").Length > 0 ||
            Process.GetProcessesByName("ranpin").Length > 0)
        {
            return 2;
        }

        var target = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Ranpin");
        try
        {
            Directory.CreateDirectory(target);
            InstallerForm.ExtractPayload(target);
            try
            {
                var staging = Path.Combine(target, "plugin");
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, true);
                }
            }
            catch
            {
            }

            InstallerForm.CreateShortcutsCore(target, true);
            InstallerForm.WriteRegistryCore(target, "");
            return 0;
        }
        catch
        {
            return 1;
        }
    }
}

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var principal = new WindowsPrincipal(WindowsIdentity.GetCurrent());
        if (!principal.IsInRole(WindowsBuiltInRole.Administrator))
        {
            MessageBox.Show("请以管理员身份运行安装程序。", "Ranpin 安装程序",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        foreach (var arg in args)
        {
            if (string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arg, "--silent", StringComparison.OrdinalIgnoreCase))
            {
                Environment.Exit(SilentInstaller.Run());
                return;
            }
        }

        Application.Run(new InstallerForm());
    }
}
