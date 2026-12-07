using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Program
{
    private static readonly string AppDir = Application.StartupPath;
    private const string TaskName = "RanpinTimeSync";

    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var silent = false;
        foreach (var arg in args)
        {
            if (string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arg, "--silent", StringComparison.OrdinalIgnoreCase))
            {
                silent = true;
            }
        }

        if (IsRunning("Ranpin.App") || IsRunning("ranpin"))
        {
            if (!silent)
            {
                MessageBox.Show("Ranpin 正在运行，请先从托盘退出后再卸载。", "卸载 Ranpin",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            return;
        }

        var result = DialogResult.Yes;
        if (!silent)
        {
            result = MessageBox.Show(
                "确定要卸载 Ranpin 吗？\r\n\r\n选择“是”：保留名单和设置（%AppData%\\Ranpin）。\r\n选择“否”：同时删除所有名单和设置。\r\n选择“取消”：不卸载。",
                "卸载 Ranpin",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);
            if (result == DialogResult.Cancel)
            {
                return;
            }
        }

        var deleteData = !silent && result == DialogResult.No;
        var errors = "";

        try
        {
            RunHidden("schtasks.exe", "/delete /tn \"" + TaskName + "\" /f");
            RunHidden("schtasks.exe", "/delete /tn \"" + TaskName + "Dev\" /f");
        }
        catch
        {
        }

        try
        {
            DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                "Programs", "Ranpin", "Ranpin.lnk"));
            DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                "Programs", "Ranpin", "卸载 Ranpin.lnk"));
            DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                "Ranpin.lnk"));
            DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                "Ranpin.lnk"));
            DeleteShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),
                "Ranpin.lnk"));

            var startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                "Programs", "Ranpin");
            if (Directory.Exists(startMenuDir))
            {
                Directory.Delete(startMenuDir, true);
            }
        }
        catch (Exception ex)
        {
            errors += "快捷方式：" + ex.Message + "\r\n";
        }

        try
        {
            using (var key = Registry.LocalMachine.OpenSubKey(@"Software\Ranpin"))
            {
                if (key != null)
                {
                    var pluginPath = key.GetValue("PluginPath") as string;
                    if (!string.IsNullOrEmpty(pluginPath) && Directory.Exists(pluginPath))
                    {
                        Directory.Delete(pluginPath, true);
                    }
                }
            }

            Registry.LocalMachine.DeleteSubKeyTree(@"Software\Ranpin", false);
            Registry.LocalMachine.DeleteSubKeyTree(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Ranpin", false);
        }
        catch (Exception ex)
        {
            errors += "注册表：" + ex.Message + "\r\n";
        }

        if (deleteData)
        {
            try
            {
                var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ranpin");
                if (Directory.Exists(data))
                {
                    Directory.Delete(data, true);
                }
            }
            catch (Exception ex)
            {
                errors += "用户数据：" + ex.Message + "\r\n";
            }
        }

        try
        {
            DeleteAppFiles(AppDir);
        }
        catch (Exception ex)
        {
            errors += "程序文件：" + ex.Message + "\r\n";
        }

        if (!silent && errors.Length > 0)
        {
            MessageBox.Show("卸载完成，但以下内容未能删除：\r\n\r\n" + errors,
                "卸载 Ranpin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        else if (!silent)
        {
            MessageBox.Show("Ranpin 已卸载。", "卸载 Ranpin",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // 卸载器还在运行，延迟到进程退出后再删掉整个目录。
        try
        {
            var command = "Start-Sleep -Seconds 3; Remove-Item -LiteralPath '" +
                          AppDir.Replace("'", "''") + "' -Recurse -Force";
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -Command \"" +
                            command + "\"",
                WorkingDirectory = Path.GetTempPath(),
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process.Start(psi);
        }
        catch
        {
        }
    }

    private static void DeleteAppFiles(string dir)
    {
        var self = Path.GetFullPath(Application.ExecutablePath);
        foreach (var file in Directory.GetFiles(dir))
        {
            if (string.Equals(Path.GetFullPath(file), self, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                File.Delete(file);
            }
            catch
            {
            }
        }

        foreach (var sub in Directory.GetDirectories(dir))
        {
            try
            {
                Directory.Delete(sub, true);
            }
            catch
            {
            }
        }
    }

    private static void DeleteShortcut(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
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

    private static void RunHidden(string file, string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = file,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using (var process = Process.Start(psi))
            {
                if (process != null)
                {
                    process.WaitForExit(4000);
                }
            }
        }
        catch
        {
        }
    }
}
