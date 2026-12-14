using System;
using System.IO;
using Microsoft.Win32;

namespace VolumeGuard
{
    /// <summary>
    /// 开机自启。
    ///
    /// 原来写 HKCU 的 Run 键，但实测会被安全软件在几秒内删掉，
    /// 所以改成在“当前用户启动文件夹”放一个快捷方式——这个位置不会被删。
    /// </summary>
    internal static class AutoStartManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "VolumeGuard";
        private const string NonAsciiShortcutName = "VolumeGuard Start.lnk";

        /// <summary>启动文件夹里快捷方式的完整路径。</summary>
        private static string ShortcutPath()
        {
            string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            return Path.Combine(startup, "VolumeGuard.lnk");
        }

        /// <summary>注册表里是否还有旧的自启项（用于兼容旧版本）。</summary>
        private static bool RunValueExists()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                {
                    return key != null && key.GetValue(RunValueName) != null;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>当前是否已启用开机自启（快捷方式或旧注册表项任一存在）。</summary>
        public static bool IsEnabled()
        {
            return File.Exists(ShortcutPath()) || RunValueExists();
        }

        /// <summary>已启用时，是否是后台启动。</summary>
        public static bool IsBackground()
        {
            try
            {
                string lnk = ShortcutPath();
                if (File.Exists(lnk))
                {
                    Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                    if (shellType == null)
                    {
                        return true;
                    }

                    dynamic shell = Activator.CreateInstance(shellType);
                    dynamic shortcut = shell.CreateShortcut(lnk);
                    string arguments = shortcut.Arguments as string;
                    return arguments == null
                        || arguments.IndexOf("--background", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                // 旧版注册表项
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                {
                    string value = key == null ? null : key.GetValue(RunValueName) as string;
                    return value == null
                        || value.IndexOf("--background", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>
        /// 启用开机自启：在启动文件夹写快捷方式。
        /// </summary>
        public static bool Enable(string exePath, bool background)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                {
                    return false;
                }

                string lnk = ShortcutPath();
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(lnk);
                shortcut.TargetPath = exePath;
                shortcut.Arguments = background ? "--background" : string.Empty;
                shortcut.WorkingDirectory = Path.GetDirectoryName(exePath);
                shortcut.Description = "VolumeGuard";
                shortcut.Save();

                // 顺手清掉旧版写在注册表里的自启项。
                RemoveRunValue();

                return File.Exists(lnk);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>关闭开机自启：删除快捷方式和旧注册表项。</summary>
        public static void Disable()
        {
            try
            {
                string lnk = ShortcutPath();
                if (File.Exists(lnk))
                {
                    File.Delete(lnk);
                }
            }
            catch (Exception)
            {
            }

            RemoveRunValue();
        }

        private static void RemoveRunValue()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
