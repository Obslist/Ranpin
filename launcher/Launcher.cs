using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Ranpin Launcher")]
[assembly: AssemblyProduct("Ranpin")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace RanpinLauncher
{
    internal static class Program
    {
        internal const string DownloadUrl = "https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0";

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var app = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ranpin.App.exe");
            if (!File.Exists(app))
            {
                MessageBox.Show(
                    "找不到 Ranpin.App.exe。\n\n请把 ranpin.exe 和 Ranpin.App.exe 放在同一个文件夹中。",
                    "Ranpin",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            var status = DotNetRuntime.GetStatus();
            if (status == null)
            {
                Launch(app, args);
                return;
            }

            Application.Run(new MissingRuntimeForm(status, app, args));
        }

        internal static void Launch(string app, string[] args)
        {
            try
            {
                var allArgs = new List<string>();
                if (!args.Any(a => string.Equals(a, "--launcher", StringComparison.OrdinalIgnoreCase)))
                {
                    allArgs.Add("--launcher");
                }

                allArgs.AddRange(args);

                var startInfo = new ProcessStartInfo(app)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(app) ?? "",
                    Arguments = string.Join(" ", allArgs.Select(Quote))
                };
                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "启动 Ranpin 失败：\n" + ex.Message,
                    "Ranpin",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private static string Quote(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "\"\"";
            }

            return value.IndexOf(' ') >= 0 || value.IndexOf('"') >= 0
                ? "\"" + value.Replace("\"", "\\\"") + "\""
                : value;
        }
    }

    internal static class DotNetRuntime
    {
        public static string GetStatus()
        {
            var versions = new List<string>();
            AddDirectoryVersions(versions, Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "dotnet", "shared", "Microsoft.NETCore.App"));
            AddDirectoryVersions(versions, Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".dotnet", "shared", "Microsoft.NETCore.App"));
            AddRegistryVersions(versions, @"SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.NETCore.App");
            AddRegistryVersions(versions, @"SOFTWARE\WOW6432Node\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.NETCore.App");

            var distinct = versions
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(v => v)
                .ToList();

            var hasCompatible = distinct.Any(v =>
            {
                Version parsed;
                return Version.TryParse(v, out parsed) && parsed.Major >= 8;
            });

            if (hasCompatible)
            {
                return null;
            }

            if (distinct.Count == 0)
            {
                return "未检测到 .NET 运行时。Ranpin 需要 .NET 8 或更高版本。";
            }

            return "已检测到 .NET " + string.Join(" / ", distinct) + "，但 Ranpin 需要 .NET 8 或更高版本。";
        }

        private static void AddDirectoryVersions(List<string> versions, string path)
        {
            try
            {
                if (!Directory.Exists(path))
                {
                    return;
                }

                foreach (var directory in Directory.GetDirectories(path))
                {
                    versions.Add(Path.GetFileName(directory));
                }
            }
            catch
            {
                // 忽略无权限目录。
            }
        }

        private static void AddRegistryVersions(List<string> versions, string path)
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(path))
                {
                    if (key == null)
                    {
                        return;
                    }

                    foreach (var name in key.GetValueNames())
                    {
                        versions.Add(name);
                    }
                }
            }
            catch
            {
                // 忽略注册表访问失败。
            }
        }
    }

    internal sealed class MissingRuntimeForm : Form
    {
        private readonly string _app;
        private readonly string[] _args;
        private readonly Label _detail;

        public MissingRuntimeForm(string status, string app, string[] args)
        {
            _app = app;
            _args = args;

            Text = "Ranpin 启动器";
            Width = 560;
            Height = 320;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.White;
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // 忽略图标。
            }

            var title = new Label
            {
                Text = "需要安装 .NET 运行时",
                Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = true,
                Left = 26,
                Top = 24
            };

            var message = new Label
            {
                Text = "Ranpin 本体不包含 .NET 框架，运行时需要调用系统安装的 .NET 8（或更高版本）。",
                ForeColor = Color.FromArgb(51, 65, 85),
                AutoSize = false,
                Left = 28,
                Top = 72,
                Width = 500,
                Height = 44
            };

            _detail = new Label
            {
                Text = status,
                ForeColor = Color.FromArgb(185, 28, 28),
                AutoSize = false,
                Left = 28,
                Top = 118,
                Width = 500,
                Height = 40
            };

            var link = new LinkLabel
            {
                Text = "打开官方 .NET 8 下载页",
                AutoSize = true,
                Left = 28,
                Top = 168,
                LinkColor = Color.FromArgb(37, 99, 235)
            };
            link.LinkClicked += delegate { OpenDownloadPage(); };

            var downloadButton = new Button
            {
                Text = "下载 .NET 8",
                Left = 28,
                Top = 210,
                Width = 130,
                Height = 34
            };
            downloadButton.Click += delegate { OpenDownloadPage(); };

            var retryButton = new Button
            {
                Text = "重新检测",
                Left = 170,
                Top = 210,
                Width = 110,
                Height = 34
            };
            retryButton.Click += delegate
            {
                var newStatus = DotNetRuntime.GetStatus();
                if (newStatus == null)
                {
                    Program.Launch(_app, _args);
                    Close();
                }
                else
                {
                    _detail.Text = newStatus;
                }
            };

            var exitButton = new Button
            {
                Text = "退出",
                Left = 292,
                Top = 210,
                Width = 90,
                Height = 34,
                DialogResult = DialogResult.Cancel
            };

            Controls.Add(title);
            Controls.Add(message);
            Controls.Add(_detail);
            Controls.Add(link);
            Controls.Add(downloadButton);
            Controls.Add(retryButton);
            Controls.Add(exitButton);
            CancelButton = exitButton;
        }

        private static void OpenDownloadPage()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Program.DownloadUrl) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法打开下载页：\n" + ex.Message, "Ranpin");
            }
        }
    }
}
