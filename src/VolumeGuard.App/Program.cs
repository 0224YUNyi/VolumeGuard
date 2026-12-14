using System;
using System.Threading;
using System.Windows.Forms;
using VolumeGuard.Core.Models;
using VolumeGuard.Core.Services;

namespace VolumeGuard
{
    /// <summary>
    /// 程序的入口。
    /// 双击 exe 后，Windows 会先调用这里的 Main 方法。
    /// </summary>
    internal static class Program
    {
        /// <summary>
        /// 单实例锁的名字。
        /// “Local\” 表示只在当前 Windows 登录会话里生效，
        /// 同一台电脑的不同用户各自可以运行一份。
        /// </summary>
        private const string MutexName = @"Local\VolumeGuard.SingleInstance";

        /// <summary>
        /// 用来通知“已经运行的那个音量卫士”：把窗口显示出来。
        /// 第二个实例发现锁被占用时，就通过这个事件发信号。
        /// </summary>
        private const string ShowEventName = @"Local\VolumeGuard.ShowWindow";

        /// <summary>
        /// 主函数。STAThread 是 WinForms 的要求，照写即可。
        /// </summary>
        [STAThread]
        private static void Main(string[] args)
        {
            // 开机自启时带 --background 参数：后台启动，不弹窗口。
            bool startInBackground = false;
            if (args != null)
            {
                foreach (string arg in args)
                {
                    if (string.Equals(arg, "--background", StringComparison.OrdinalIgnoreCase))
                    {
                        startInBackground = true;
                    }
                }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                // 已经有另一个音量卫士在运行：
                // 不弹“已经在运行”，而是通知它把窗口显示出来，然后自己退出。
                if (!createdNew)
                {
                    SignalExistingInstance();
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                // 启动时先读配置；读失败会自动用默认值，不会导致启动不了。
                AppSettings settings = SettingsStore.Load();
                SimpleLogger.Info("程序启动，保护开关=" + settings.Enabled);

                using (EventWaitHandle showEvent = new EventWaitHandle(
                    false, EventResetMode.AutoReset, ShowEventName))
                {
                    MainForm form;
                    try
                    {
                        // 测试入口：模拟“主窗口创建失败”，用来验证启动失败时的反馈弹窗。
                        if (Array.IndexOf(args, "--test-startup-failure") >= 0)
                        {
                            throw new InvalidOperationException(
                                "模拟启动失败 / Simulated startup failure（测试用）");
                        }

                        form = new MainForm(settings);
                    }
                    catch (Exception ex)
                    {
                        SimpleLogger.Error("主窗口创建失败", ex);

                        // 启动失败时给用户一个反馈入口，把异常信息带过去。
                        DialogResult feedbackChoice = MessageBox.Show(
                            "程序启动失败。\r\n是否向作者反馈这个问题？\r\n\r\n"
                            + "VolumeGuard failed to start.\r\nSend feedback to the author?",
                            "音量卫士 / VolumeGuard",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Error);

                        if (feedbackChoice == DialogResult.Yes)
                        {
                            try
                            {
                                using (FeedbackForm feedback = new FeedbackForm(ex))
                                {
                                    feedback.ShowDialog();
                                }
                            }
                            catch (Exception)
                            {
                            }
                        }

                        throw;
                    }

                    using (form)
                    {
                    if (startInBackground)
                    {
                        // 不显示窗口、不占任务栏，只留热键和托盘唤出。
                        form.WindowState = FormWindowState.Minimized;
                        form.ShowInTaskbar = false;
                    }

                    StartShowWindowWatcher(showEvent, form);

                    try
                    {
                        Application.Run(form);
                    }
                    catch (Exception ex)
                    {
                        SimpleLogger.Error("主窗口异常退出", ex);
                        throw;
                    }
                }

                SimpleLogger.Info("程序退出");
            }
        }
    }

        /// <summary>
        /// 在后台等“显示窗口”的信号。
        /// 收到信号后，回到界面线程把窗口显示出来。
        /// </summary>
        private static void StartShowWindowWatcher(EventWaitHandle showEvent, MainForm form)
        {
            Thread watcher = new Thread(delegate()
            {
                while (true)
                {
                    try
                    {
                        showEvent.WaitOne();
                    }
                    catch (ObjectDisposedException)
                    {
                        return;
                    }

                    if (form.IsDisposed)
                    {
                        return;
                    }

                    try
                    {
                        form.BeginInvoke(new Action(form.ShowFromTray));
                    }
                    catch (ObjectDisposedException)
                    {
                        return;
                    }
                    catch (InvalidOperationException)
                    {
                        return;
                    }
                }
            });

            watcher.IsBackground = true;
            watcher.Name = "ShowWindowWatcher";
            watcher.Start();
        }

        /// <summary>
        /// 给已经运行的那个实例发一个“请显示窗口”的信号。
        /// </summary>
        private static void SignalExistingInstance()
        {
            try
            {
                EventWaitHandle handle;
                if (EventWaitHandle.TryOpenExisting(ShowEventName, out handle))
                {
                    using (handle)
                    {
                        handle.Set();
                    }
                }
            }
            catch (Exception ex)
            {
                SimpleLogger.Error("唤醒已有窗口失败", ex);
            }
        }
    }
}
