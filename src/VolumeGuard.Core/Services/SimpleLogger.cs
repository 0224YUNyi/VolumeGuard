using System;
using System.IO;

namespace VolumeGuard.Core.Services
{
    /// <summary>
    /// 极简日志：把发生的事情写到文本文件，出问题时方便排查。
    ///
    /// 位置：%LocalAppData%\VolumeGuard\logs\guard-年月日.log
    /// 设计原则：日志出任何错都不能影响主流程，所以所有异常都被吞掉。
    /// </summary>
    public static class SimpleLogger
    {
        private static readonly object SyncRoot = new object();

        /// <summary>日志文件夹。</summary>
        public static string FolderPath
        {
            get { return Path.Combine(SettingsStore.FolderPath, "logs"); }
        }

        /// <summary>写一条普通信息。</summary>
        public static void Info(string message)
        {
            Write("INFO", message);
        }

        /// <summary>写一条错误信息（带异常堆栈）。</summary>
        public static void Error(string message, Exception exception)
        {
            string text = message;
            if (exception != null)
            {
                text += " | " + exception.GetType().Name + ": " + exception.Message;
                text += Environment.NewLine + exception.StackTrace;
            }

            Write("ERROR", text);
        }

        private static void Write(string level, string message)
        {
            try
            {
                lock (SyncRoot)
                {
                    Directory.CreateDirectory(FolderPath);

                    string file = Path.Combine(
                        FolderPath,
                        "guard-" + DateTime.Now.ToString("yyyyMMdd") + ".log");

                    string line = string.Format(
                        "{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}",
                        DateTime.Now,
                        level,
                        message);

                    File.AppendAllText(file, line + Environment.NewLine);

                    // 日志文件超过 1MB 就清空重写，防止无限增长。
                    FileInfo info = new FileInfo(file);
                    if (info.Length > 1024 * 1024)
                    {
                        File.WriteAllText(file, line + Environment.NewLine);
                    }
                }
            }
            catch
            {
                // 日志失败不影响软件运行，这里故意什么都不做。
            }
        }
    }
}
