using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace VolumeGuard.Core.Services
{
    using VolumeGuard.Core.Models;

    /// <summary>
    /// 负责把设置保存到磁盘、从磁盘读回来。
    ///
    /// 文件位置：%LocalAppData%\VolumeGuard\settings.json
    /// 选这个位置的原因：
    /// - 每个用户有自己的配置，不需要管理员权限；
    /// - 软件重装、升级时配置还在。
    /// </summary>
    public static class SettingsStore
    {
        /// <summary>
        /// 实际使用的配置目录。第一次访问时自动挑选一个“真的能写”的目录。
        /// 为什么要挑：有些安全软件会限制未签名程序写用户目录，
        /// 这时自动退到 exe 旁边的 data 目录，保证配置不丢。
        /// </summary>
        private static string _folderPath;

        private static readonly object ResolveLock = new object();

        /// <summary>配置文件夹（第一次访问时自动确定）。</summary>
        public static string FolderPath
        {
            get
            {
                if (_folderPath != null)
                {
                    return _folderPath;
                }

                lock (ResolveLock)
                {
                    if (_folderPath == null)
                    {
                        _folderPath = ResolveWritableFolder();
                    }
                }

                return _folderPath;
            }
        }

        /// <summary>
        /// 按优先级挑一个能真正写入的目录：
        /// 1. %LocalAppData%\VolumeGuard  （标准位置，卸载重装也保留）
        /// 2. exe 所在目录\VolumeGuard-data（绿色版位置）
        /// 3. 系统临时目录\VolumeGuard     （最后的兜底）
        /// </summary>
        private static string ResolveWritableFolder()
        {
            string[] candidates =
            {
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "VolumeGuard"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VolumeGuard-data"),
                Path.Combine(Path.GetTempPath(), "VolumeGuard")
            };

            foreach (string candidate in candidates)
            {
                try
                {
                    Directory.CreateDirectory(candidate);

                    // 真正写一个探针文件，确认不是“目录能建但文件写不了”。
                    string probe = Path.Combine(candidate, ".write-test");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);

                    return candidate;
                }
                catch
                {
                    // 这个位置不可写，试下一个。
                }
            }

            return candidates[candidates.Length - 1];
        }

        /// <summary>配置文件完整路径。</summary>
        public static string FilePath
        {
            get { return Path.Combine(FolderPath, "settings.json"); }
        }

        /// <summary>
        /// 读取设置。文件不存在、内容损坏、没有权限，都返回一份默认设置，
        /// 保证软件总能启动。
        /// </summary>
        public static AppSettings Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    return new AppSettings();
                }

                string json = File.ReadAllText(FilePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new AppSettings();
                }

                AppSettings settings = JsonConvert.DeserializeObject<AppSettings>(json, CreateJsonSettings());
                return settings ?? new AppSettings();
            }
            catch (Exception ex)
            {
                SimpleLogger.Error("读取设置失败，改用默认设置", ex);
                return new AppSettings();
            }
        }

        /// <summary>
        /// 保存设置。先写临时文件再替换，避免写到一半断电把配置写坏。
        /// </summary>
        public static void Save(AppSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(FolderPath);

                string json = JsonConvert.SerializeObject(settings, CreateJsonSettings());
                string tempPath = FilePath + ".tmp";
                File.WriteAllText(tempPath, json);

                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }

                File.Move(tempPath, FilePath);
            }
            catch (Exception ex)
            {
                SimpleLogger.Error("保存设置失败", ex);
            }
        }

        /// <summary>
        /// JSON 序列化的统一配置：缩进（人可读）+ 枚举写成文字。
        /// 这样 settings.json 里看到的是 "Bluetooth"，而不是数字 2。
        /// </summary>
        private static JsonSerializerSettings CreateJsonSettings()
        {
            JsonSerializerSettings jsonSettings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                NullValueHandling = NullValueHandling.Ignore
            };
            jsonSettings.Converters.Add(new StringEnumConverter());
            return jsonSettings;
        }
    }
}
