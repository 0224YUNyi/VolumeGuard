using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using VolumeGuard.Core.Services;

namespace VolumeGuard
{
    /// <summary>
    /// 生成诊断报告：把程序版本、系统信息、配置、日志和最近的错误事件收集成一个文本文件，
    /// 方便用户发给作者排查问题。
    /// </summary>
    internal static class DiagnosticsBuilder
    {
        public static string Build(Exception crash)
        {
            StringBuilder text = new StringBuilder();

            text.AppendLine("VolumeGuard 诊断报告 / Diagnostics Report");
            text.AppendLine("生成时间 / Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            text.AppendLine("==================================================");
            text.AppendLine();

            text.AppendLine("【程序 / Application】");
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                Version version = assembly.GetName().Version;
                text.AppendLine("版本 / Version: " + (version == null ? "未知" : version.ToString()));
                text.AppendLine("路径 / Path: " + assembly.Location);
                text.AppendLine("会话 / Session: " + System.Diagnostics.Process.GetCurrentProcess().SessionId);
                text.AppendLine("管理员 / Admin: " + IsAdministrator());
            }
            catch (Exception ex)
            {
                text.AppendLine("读取程序信息失败: " + ex.Message);
            }

            text.AppendLine();

            text.AppendLine("【系统 / System】");
            try
            {
                text.AppendLine("OS: " + Environment.OSVersion);
                text.AppendLine("64位系统 / 64-bit OS: " + Environment.Is64BitOperatingSystem);
                text.AppendLine(".NET: " + Environment.Version);
                text.AppendLine("CPU 核数 / Cores: " + Environment.ProcessorCount);
                text.AppendLine("用户名 / User: " + Environment.UserName);
                text.AppendLine("机器名 / Machine: " + Environment.MachineName);
            }
            catch (Exception ex)
            {
                text.AppendLine("读取系统信息失败: " + ex.Message);
            }

            text.AppendLine();

            text.AppendLine("【配置文件 / Config】");
            try
            {
                text.AppendLine("位置 / Path: " + SettingsStore.FilePath);
                if (File.Exists(SettingsStore.FilePath))
                {
                    text.AppendLine("内容 / Content:");
                    // 脱敏：不要把邮箱授权码写进诊断报告。
                    string config = File.ReadAllText(SettingsStore.FilePath, Encoding.UTF8);
                    config = System.Text.RegularExpressions.Regex.Replace(
                        config,
                        "\"FeedbackAuthCode\"\\s*:\\s*\"[^\"]*\"",
                        "\"FeedbackAuthCode\": \"***\"");
                    text.AppendLine(config);
                }
                else
                {
                    text.AppendLine("(配置文件不存在 / Config file not found)");
                }
            }
            catch (Exception ex)
            {
                text.AppendLine("读取配置失败: " + ex.Message);
            }

            text.AppendLine();

            if (crash != null)
            {
                text.AppendLine("【启动/运行异常 / Exception】");
                text.AppendLine(crash.ToString());
                text.AppendLine();
            }

            text.AppendLine("【最近日志 / Recent logs】");
            try
            {
                string logDir = Path.Combine(SettingsStore.FolderPath, "logs");
                if (Directory.Exists(logDir))
                {
                    FileInfo[] files = new DirectoryInfo(logDir)
                        .GetFiles("*.log")
                        .OrderByDescending(f => f.LastWriteTime)
                        .Take(3)
                        .ToArray();

                    if (files.Length == 0)
                    {
                        text.AppendLine("(没有日志文件 / No log files)");
                    }

                    foreach (FileInfo file in files)
                    {
                        text.AppendLine("--- " + file.Name + " ---");
                        string[] lines = File.ReadAllLines(file.FullName, Encoding.UTF8);
                        int start = Math.Max(0, lines.Length - 200);
                        for (int i = start; i < lines.Length; i++)
                        {
                            text.AppendLine(lines[i]);
                        }
                    }
                }
                else
                {
                    text.AppendLine("(没有日志目录 / No log directory)");
                }
            }
            catch (Exception ex)
            {
                text.AppendLine("读取日志失败: " + ex.Message);
            }

            return text.ToString();
        }

        private static string IsAdministrator()
        {
            try
            {
                using (System.Security.Principal.WindowsIdentity identity = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    System.Security.Principal.WindowsPrincipal principal =
                        new System.Security.Principal.WindowsPrincipal(identity);
                    return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)
                        ? "是 / Yes"
                        : "否 / No";
                }
            }
            catch (Exception)
            {
                return "未知 / Unknown";
            }
        }
    }
}
