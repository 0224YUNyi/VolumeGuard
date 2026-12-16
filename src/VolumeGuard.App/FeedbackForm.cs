using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using VolumeGuard.Core.Services;

namespace VolumeGuard
{
    /// <summary>
    /// “向作者反馈”窗口。
    /// 只提供三种反馈途径：生成诊断报告、在 GitHub 反馈、网页邮箱反馈；另有取消。
    /// 报告生成在桌面，关闭窗口后自动删除。
    /// </summary>
    public sealed class FeedbackForm : Form
    {
        private const string AuthorEmail = "2465620402@qq.com";
        private const string IssuesUrl = "https://github.com/0224YUNyi/VolumeGuard/issues/new";
        private const string ReportPrefix = "VolumeGuard-Diagnostics-";

        private readonly Exception _crash;
        private readonly List<string> _reports = new List<string>();
        private readonly Label _reportLabel;
        private readonly Label _statusLabel;
        private string _reportPath;

        public FeedbackForm(Exception crash = null)
        {
            _crash = crash;

            Text = "向作者反馈 / Feedback to author";
            ClientSize = new Size(760, 440);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

            Label tip = new Label
            {
                Text = "选择一种方式把反馈发给作者 / Choose how to send feedback to the author:",
                Location = new Point(24, 20),
                AutoSize = true
            };
            Controls.Add(tip);

            Button reportButton = new Button
            {
                Text = "生成诊断报告 / Generate diagnostic report",
                Location = new Point(24, 56),
                Size = new Size(320, 38)
            };
            reportButton.Click += OnGenerateReportClicked;
            Controls.Add(reportButton);

            _reportLabel = new Label
            {
                Text = "（未生成 / Not generated）",
                Location = new Point(360, 64),
                Size = new Size(380, 22)
            };
            Controls.Add(_reportLabel);

            Label note = new Label
            {
                Text = "诊断报告生成在桌面，关闭本窗口后自动删除。\r\nThe report is generated on the desktop and deleted automatically when this window closes.",
                Location = new Point(24, 106),
                Size = new Size(700, 40),
                ForeColor = Color.FromArgb(90, 90, 90)
            };
            Controls.Add(note);

            Button githubButton = new Button
            {
                Text = "在 GitHub 反馈 / Send via GitHub Issues",
                Location = new Point(24, 168),
                Size = new Size(320, 38)
            };
            githubButton.Click += OnGithubFeedbackClicked;
            Controls.Add(githubButton);

            Label githubNote = new Label
            {
                Text = "打开 Issues 并预填报告（图片/文件需手动拖入）\r\nOpens Issues with the report pre-filled (attach images/files manually).",
                Location = new Point(360, 168),
                Size = new Size(380, 40),
                ForeColor = Color.FromArgb(90, 90, 90)
            };
            Controls.Add(githubNote);

            Button mailButton = new Button
            {
                Text = "网页邮箱 / Send via Web Mail",
                Location = new Point(24, 228),
                Size = new Size(320, 38)
            };
            mailButton.Click += OnMailWebClicked;
            Controls.Add(mailButton);

            Label mailNote = new Label
            {
                Text = "选择邮箱 → 登录后在写信页粘贴内容\r\nPick a mail service, sign in, then paste the copied text.",
                Location = new Point(360, 228),
                Size = new Size(380, 40),
                ForeColor = Color.FromArgb(90, 90, 90)
            };
            Controls.Add(mailNote);

            Button cancelButton = new Button
            {
                Text = "取消 / Cancel",
                Location = new Point(24, 300),
                Size = new Size(160, 38),
                DialogResult = DialogResult.Cancel
            };
            Controls.Add(cancelButton);

            CancelButton = cancelButton;

            _statusLabel = new Label
            {
                Text = "",
                Location = new Point(24, 362),
                Size = new Size(700, 40)
            };
            Controls.Add(_statusLabel);

            if (crash != null)
            {
                _statusLabel.ForeColor = Color.Firebrick;
                _statusLabel.Text = "启动失败信息已包含在诊断报告中 / Crash details are included in the report.";
            }

            // 关闭窗口（无论取消还是其他方式）时删除本次生成的报告。
            FormClosed += delegate { DeleteReports(); };
        }

        /// <summary>在桌面生成诊断报告；同一窗口内只生成一份。</summary>
        private string EnsureReport()
        {
            if (_reportPath != null && File.Exists(_reportPath))
            {
                return _reportPath;
            }

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string path = Path.Combine(
                desktop,
                ReportPrefix + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");

            File.WriteAllText(path, DiagnosticsBuilder.Build(_crash), new UTF8Encoding(true));

            _reports.Add(path);
            _reportPath = path;
            _reportLabel.Text = Path.GetFileName(path);
            return path;
        }

        private void DeleteReports()
        {
            foreach (string path in _reports)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch (Exception)
                {
                }
            }

            _reports.Clear();
            _reportPath = null;
        }

        private void OnGenerateReportClicked(object sender, EventArgs e)
        {
            try
            {
                string path = EnsureReport();
                _statusLabel.ForeColor = Color.SeaGreen;
                _statusLabel.Text = "已生成到桌面：" + Path.GetFileName(path) + "（关闭窗口后自动删除）/ Report generated on desktop";
            }
            catch (Exception ex)
            {
                _statusLabel.ForeColor = Color.Firebrick;
                _statusLabel.Text = "生成失败 / Failed: " + ex.Message;
            }
        }

        private void OnGithubFeedbackClicked(object sender, EventArgs e)
        {
            try
            {
                string path = EnsureReport();
                string report = File.ReadAllText(path, Encoding.UTF8);

                // 完整报告复制到剪贴板；正文里放得下就放报告，放不下就截断并提示。
                try
                {
                    Clipboard.SetText(report);
                }
                catch (Exception)
                {
                }

                string body = report;
                if (body.Length > 1500)
                {
                    body = body.Substring(0, 1500)
                        + "\r\n\r\n...（完整诊断报告已复制到剪贴板，可粘贴到这里 / full report copied to clipboard）";
                }

                string url = IssuesUrl
                    + "?title=" + Uri.EscapeDataString("反馈 / Feedback")
                    + "&body=" + Uri.EscapeDataString(body);

                Process.Start(url);

                _statusLabel.ForeColor = Color.SeaGreen;
                _statusLabel.Text = "已打开 GitHub Issues 并预填报告；完整报告在剪贴板 / Issues opened, report pre-filled";
            }
            catch (Exception ex)
            {
                _statusLabel.ForeColor = Color.Firebrick;
                _statusLabel.Text = "打开失败 / Failed: " + ex.Message;
            }
        }

        private void OnMailWebClicked(object sender, EventArgs e)
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            AddMailItem(menu, "QQ 邮箱 / QQ Mail", "https://mail.qq.com/");
            AddMailItem(menu, "网易 163 / 163 Mail", "https://mail.163.com/");
            AddMailItem(menu, "网易 126 / 126 Mail", "https://mail.126.com/");
            AddMailItem(menu, "新浪邮箱 / Sina Mail", "https://mail.sina.com.cn/");
            AddMailItem(menu, "阿里邮箱 / Aliyun Mail", "https://mail.aliyun.com/");
            AddMailItem(menu, "Gmail", "https://mail.google.com/");
            AddMailItem(menu, "Outlook", "https://outlook.live.com/");
            AddMailItem(menu, "Yahoo Mail", "https://mail.yahoo.com/");
            AddMailItem(menu, "Proton Mail", "https://mail.proton.me/");

            menu.Show(Cursor.Position);
        }

        private void AddMailItem(ContextMenuStrip menu, string text, string url)
        {
            menu.Items.Add(text, null, delegate { OpenWebMail(url); });
        }

        private void OpenWebMail(string url)
        {
            try
            {
                string path = EnsureReport();
                string report = File.ReadAllText(path, Encoding.UTF8);

                string text = "收件人 / To: " + AuthorEmail + "\r\n"
                    + "主题 / Subject: VolumeGuard 反馈 / Feedback\r\n"
                    + "（请把下面内容粘贴到邮件正文；诊断报告在桌面，可手动作为附件添加）\r\n"
                    + "(Paste the content below into the mail body; the report is on the desktop and can be attached manually.)\r\n"
                    + "--------------------------------------------------\r\n"
                    + report;

                try
                {
                    Clipboard.SetText(text);
                }
                catch (Exception)
                {
                }

                Process.Start(url);

                _statusLabel.ForeColor = Color.SeaGreen;
                _statusLabel.Text = "已打开邮箱网页；收件人和报告已复制到剪贴板，登录后粘贴即可 / Mail page opened, content copied";
            }
            catch (Exception ex)
            {
                _statusLabel.ForeColor = Color.Firebrick;
                _statusLabel.Text = "打开失败 / Failed: " + ex.Message;
            }
        }
    }
}
