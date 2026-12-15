using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Windows.Forms;
using VolumeGuard.Core.Models;
using VolumeGuard.Core.Services;

namespace VolumeGuard
{
    /// <summary>
    /// “向作者反馈”窗口：写问题描述、添加图片/文件、生成诊断报告，确认后发送到作者邮箱。
    /// </summary>
    public sealed class FeedbackForm : Form
    {
        private const string AuthorEmail = "2465620402@qq.com";

        private readonly List<string> _attachments = new List<string>();
        private readonly TextBox _descriptionBox;
        private readonly ListBox _attachmentList;
        private readonly TextBox _senderBox;
        private readonly TextBox _authCodeBox;
        private readonly Label _reportLabel;
        private readonly Label _statusLabel;

        public FeedbackForm(Exception crash = null)
        {
            _crash = crash;

            Text = "向作者反馈 / Feedback to author";
            ClientSize = new Size(640, 600);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

            Label tip = new Label
            {
                Text = "把遇到的问题或建议写下来 / Describe the problem or suggestion:",
                Location = new Point(20, 14),
                AutoSize = true
            };
            Controls.Add(tip);

            _descriptionBox = new TextBox
            {
                Location = new Point(20, 40),
                Size = new Size(600, 130),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true
            };
            Controls.Add(_descriptionBox);

            Button addImageButton = new Button
            {
                Text = "添加图片 / Add image",
                Location = new Point(20, 180),
                Size = new Size(140, 30)
            };
            addImageButton.Click += delegate { AddAttachment("图片 / Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp"); };
            Controls.Add(addImageButton);

            Button addFileButton = new Button
            {
                Text = "添加文件 / Add file",
                Location = new Point(170, 180),
                Size = new Size(140, 30)
            };
            addFileButton.Click += delegate { AddAttachment("所有文件 / All files|*.*"); };
            Controls.Add(addFileButton);

            Button removeButton = new Button
            {
                Text = "移除选中 / Remove",
                Location = new Point(320, 180),
                Size = new Size(140, 30)
            };
            removeButton.Click += delegate
            {
                if (_attachmentList.SelectedIndex >= 0)
                {
                    _attachments.RemoveAt(_attachmentList.SelectedIndex);
                    _attachmentList.Items.RemoveAt(_attachmentList.SelectedIndex);
                }
            };
            Controls.Add(removeButton);

            _attachmentList = new ListBox
            {
                Location = new Point(20, 220),
                Size = new Size(600, 60),
                HorizontalScrollbar = true
            };
            Controls.Add(_attachmentList);

            Button reportButton = new Button
            {
                Text = "生成诊断报告 / Generate diagnostic report",
                Location = new Point(20, 292),
                Size = new Size(250, 30)
            };
            reportButton.Click += OnGenerateReportClicked;
            Controls.Add(reportButton);

            _reportLabel = new Label
            {
                Text = "（未生成 / Not generated）",
                Location = new Point(280, 296),
                Size = new Size(340, 20),
                AutoEllipsis = true
            };
            Controls.Add(_reportLabel);

            Label senderTip = new Label
            {
                Text = "你的 QQ 邮箱 / Your QQ email",
                Location = new Point(20, 340),
                AutoSize = true
            };
            Controls.Add(senderTip);

            _senderBox = new TextBox
            {
                Location = new Point(20, 364),
                Size = new Size(280, 26)
            };
            Controls.Add(_senderBox);

            Label authTip = new Label
            {
                Text = "邮箱授权码 / Mail auth code",
                Location = new Point(320, 340),
                AutoSize = true
            };
            Controls.Add(authTip);

            _authCodeBox = new TextBox
            {
                Location = new Point(320, 364),
                Size = new Size(280, 26),
                PasswordChar = '*'
            };
            Controls.Add(_authCodeBox);

            Label authHint = new Label
            {
                Text = "发送时用你的 QQ 邮箱发出（授权码在 QQ 邮箱设置中生成），收件人是作者 2465620402@qq.com；只保存在本机。",
                Location = new Point(20, 396),
                AutoSize = true,
                ForeColor = Color.Gray
            };
            Controls.Add(authHint);

            Button sendButton = new Button
            {
                Text = "发送 / Send",
                Location = new Point(20, 470),
                Size = new Size(120, 34)
            };
            sendButton.Click += OnSendClicked;
            Controls.Add(sendButton);

            Button cancelButton = new Button
            {
                Text = "取消 / Cancel",
                Location = new Point(150, 470),
                Size = new Size(100, 34),
                DialogResult = DialogResult.Cancel
            };
            Controls.Add(cancelButton);

            // 公开用户的反馈入口：不需要作者授权码。
            Button githubButton = new Button
            {
                Text = "在 GitHub 反馈 / GitHub Issues",
                Location = new Point(300, 470),
                Size = new Size(180, 34)
            };
            githubButton.Click += OnGithubFeedbackClicked;
            Controls.Add(githubButton);

            Button mailAppButton = new Button
            {
                Text = "网页邮箱 / Web mail",
                Location = new Point(490, 470),
                Size = new Size(130, 34)
            };
            mailAppButton.Click += OnMailAppClicked;
            Controls.Add(mailAppButton);

            CancelButton = cancelButton;

            _statusLabel = new Label
            {
                Text = "",
                Location = new Point(20, 520),
                Size = new Size(600, 20)
            };
            Controls.Add(_statusLabel);

            // 载入已保存的授权码。
            try
            {
                AppSettings settings = SettingsStore.Load();
                _authCodeBox.Text = settings.FeedbackAuthCode ?? string.Empty;
                _senderBox.Text = settings.FeedbackSenderEmail ?? string.Empty;
            }
            catch (Exception)
            {
            }

            if (crash != null)
            {
                _descriptionBox.Text = "程序启动或运行出错：\r\n" + crash.Message;
                _statusLabel.Text = "已自动附带崩溃信息 / Crash details will be attached";
                _statusLabel.ForeColor = Color.Firebrick;
            }
        }

        private readonly Exception _crash;

        private void AddAttachment(string filter)
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Filter = filter;
                dialog.Multiselect = true;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                foreach (string file in dialog.FileNames)
                {
                    if (!_attachments.Contains(file))
                    {
                        _attachments.Add(file);
                        _attachmentList.Items.Add(file);
                    }
                }
            }
        }

        private string ReportPath()
        {
            // 放在程序自己的配置目录下，避免某些环境不允许写系统临时目录。
            string dir = Path.Combine(SettingsStore.FolderPath, "feedback");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "VolumeGuard-Diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
            return path;
        }

        private void OnGenerateReportClicked(object sender, EventArgs e)
        {
            try
            {
                string path = ReportPath();
                File.WriteAllText(path, DiagnosticsBuilder.Build(_crash), new System.Text.UTF8Encoding(true));
                _reportLabel.Text = path;

                if (!_attachments.Contains(path))
                {
                    _attachments.Add(path);
                    _attachmentList.Items.Add(path);
                }

                _statusLabel.Text = "诊断报告已生成 / Report generated";
                _statusLabel.ForeColor = Color.SeaGreen;
            }
            catch (Exception ex)
            {
                _statusLabel.Text = "生成失败 / Failed: " + ex.Message;
                _statusLabel.ForeColor = Color.Firebrick;
            }
        }

        private void OnSendClicked(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_descriptionBox.Text) && _attachments.Count == 0)
            {
                MessageBox.Show(
                    "请先填写问题描述或添加附件 / Please describe the problem or add an attachment",
                    "向作者反馈 / Feedback",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            string senderEmail = _senderBox.Text.Trim();
            string authCode = _authCodeBox.Text.Trim();

            if (string.IsNullOrEmpty(senderEmail))
            {
                MessageBox.Show(
                    "请先填写你的 QQ 邮箱 / Please enter your QQ email",
                    "向作者反馈 / Feedback",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            if (string.IsNullOrEmpty(authCode))
            {
                MessageBox.Show(
                    "请先填写邮箱授权码 / Please enter the mail auth code",
                    "向作者反馈 / Feedback",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            DialogResult confirm = MessageBox.Show(
                "确认把反馈发送到作者邮箱 2465620402@qq.com 吗？\r\nSend this feedback to the author?",
                "确认发送 / Confirm",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
            {
                return;
            }

            try
            {
                _statusLabel.Text = "正在生成诊断报告 / Generating report...";
                _statusLabel.ForeColor = Color.Gray;
                Application.DoEvents();

                List<string> allFiles = new List<string>(_attachments);

                // 如果附件里已经有诊断报告，就刷新它的内容，不再生成第二份。
                string existingReport = allFiles.Find(delegate(string path)
                {
                    return Path.GetFileName(path).StartsWith(
                        "VolumeGuard-Diagnostics-", StringComparison.OrdinalIgnoreCase);
                });

                if (existingReport != null)
                {
                    File.WriteAllText(existingReport, DiagnosticsBuilder.Build(_crash), new System.Text.UTF8Encoding(true));
                }
                else
                {
                    string reportPath = ReportPath();
                    File.WriteAllText(reportPath, DiagnosticsBuilder.Build(_crash), new System.Text.UTF8Encoding(true));
                    allFiles.Add(reportPath);
                }

                SendEmail(senderEmail, authCode, allFiles);

                // 保存发件邮箱和授权码，下次不用重填。
                try
                {
                    AppSettings settings = SettingsStore.Load();
                    settings.FeedbackAuthCode = authCode;
                    settings.FeedbackSenderEmail = senderEmail;
                    SettingsStore.Save(settings);
                }
                catch (Exception)
                {
                }

                _statusLabel.Text = "已发送 / Sent";
                _statusLabel.ForeColor = Color.SeaGreen;

                MessageBox.Show(
                    "反馈已发送到作者邮箱，感谢！\r\nFeedback sent. Thank you!",
                    "向作者反馈 / Feedback",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                _statusLabel.Text = "发送失败 / Send failed";
                _statusLabel.ForeColor = Color.Firebrick;

                MessageBox.Show(
                    "发送失败 / Send failed:\r\n" + ex.Message,
                    "向作者反馈 / Feedback",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        /// <summary>把“描述 + 诊断报告”合并成一段可粘贴的文本。</summary>
        private string BuildShareText()
        {
            string description = _descriptionBox.Text.Trim();
            string report;
            try
            {
                report = DiagnosticsBuilder.Build(_crash);
            }
            catch (Exception)
            {
                report = "(诊断报告生成失败 / failed to build report)";
            }

            return "【问题描述 / Description】\r\n" + description
                + "\r\n\r\n【诊断报告 / Diagnostics】\r\n" + report;
        }

        /// <summary>打开 GitHub Issues 页面，并把“描述 + 诊断报告”复制到剪贴板。</summary>
        private void OnGithubFeedbackClicked(object sender, EventArgs e)
        {
            try
            {
                string text = BuildShareText();
                Clipboard.SetText(text);
                Process.Start("https://github.com/0224YUNyi/VolumeGuard/issues/new");

                _statusLabel.Text = "已打开 GitHub Issues，内容已复制（" + text.Length + " 字），粘贴即可 / Opened, content copied";
                _statusLabel.ForeColor = Color.SeaGreen;
            }
            catch (Exception ex)
            {
                _statusLabel.Text = "打开失败 / Failed: " + ex.Message;
                _statusLabel.ForeColor = Color.Firebrick;
            }
        }

        /// <summary>把内容复制到剪贴板并打开 QQ 邮箱网页版（无需邮件客户端和授权码）。</summary>
        private void OnMailAppClicked(object sender, EventArgs e)
        {
            try
            {
                string text = BuildShareText();
                Clipboard.SetText(text);
                Process.Start("https://mail.qq.com/");

                _statusLabel.Text = "已打开 QQ 邮箱网页版，内容已复制（" + text.Length + " 字），发到 2465620402@qq.com / Opened QQ web mail, content copied";
                _statusLabel.ForeColor = Color.SeaGreen;
            }
            catch (Exception ex)
            {
                _statusLabel.Text = "打开失败 / Failed: " + ex.Message;
                _statusLabel.ForeColor = Color.Firebrick;
            }
        }

        private void SendEmail(string senderEmail, string authCode, List<string> files)
        {
            using (SmtpClient client = new SmtpClient("smtp.qq.com", 587))
            {
                client.EnableSsl = true;
                client.Timeout = 30000;
                client.Credentials = new NetworkCredential(senderEmail, authCode);

                using (MailMessage message = new MailMessage(senderEmail, AuthorEmail))
                {
                    message.Subject = "VolumeGuard 反馈 / Feedback " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                    message.Body = _descriptionBox.Text;
                    message.IsBodyHtml = false;

                    foreach (string file in files)
                    {
                        if (File.Exists(file))
                        {
                            message.Attachments.Add(new Attachment(file));
                        }
                    }

                    client.Send(message);
                }
            }
        }
    }
}
