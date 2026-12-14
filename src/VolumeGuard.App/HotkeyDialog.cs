using System;
using System.Drawing;
using System.Windows.Forms;

namespace VolumeGuard
{
    /// <summary>
    /// 把“修饰键 + 主键”翻译成用户能看懂的文字，例如 "Ctrl+Alt+V"。
    /// 修饰键用位组合表示：1=Alt，2=Ctrl，4=Shift，8=Win。
    /// </summary>
    internal static class HotkeyText
    {
        public static string Describe(int modifiers, int key)
        {
            if (key == 0)
            {
                return "未设置 / Not set";
            }

            string text = string.Empty;

            if ((modifiers & 2) != 0)
            {
                text += "Ctrl+";
            }

            if ((modifiers & 1) != 0)
            {
                text += "Alt+";
            }

            if ((modifiers & 4) != 0)
            {
                text += "Shift+";
            }

            if ((modifiers & 8) != 0)
            {
                text += "Win+";
            }

            text += ((Keys)key).ToString();
            return text;
        }
    }

    /// <summary>
    /// 设置热键的小窗口：用户按下组合键，这里记录下来。
    /// </summary>
    public sealed class HotkeyDialog : Form
    {
        private readonly Label _preview;

        public HotkeyDialog(int modifiers, int key)
        {
            ResultModifiers = modifiers;
            ResultKey = key;

            Text = "设置全局热键 / Set hotkey";
            ClientSize = new Size(380, 170);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

            Label tip = new Label
            {
                Text = "请直接按下想用的组合键，建议包含 Ctrl 或 Alt\nPress a key combination with Ctrl or Alt",
                Location = new Point(16, 16),
                AutoSize = true,
                ForeColor = Color.Gray
            };
            Controls.Add(tip);

            _preview = new Label
            {
                Text = HotkeyText.Describe(modifiers, key),
                Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(16, 52),
                AutoSize = true
            };
            Controls.Add(_preview);

            Button okButton = new Button
            {
                Text = "确定 / OK",
                DialogResult = DialogResult.OK,
                Location = new Point(160, 120),
                Size = new Size(90, 30)
            };
            Controls.Add(okButton);

            Button cancelButton = new Button
            {
                Text = "取消 / Cancel",
                DialogResult = DialogResult.Cancel,
                Location = new Point(256, 120),
                Size = new Size(108, 30)
            };
            Controls.Add(cancelButton);

            AcceptButton = okButton;
            CancelButton = cancelButton;

            KeyDown += OnKeyDown;
        }

        /// <summary>用户选定的修饰键组合。</summary>
        public int ResultModifiers { get; private set; }

        /// <summary>用户选定的主键（虚拟键码）。</summary>
        public int ResultKey { get; private set; }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            // 只按修饰键时先不确认，等用户按主键。
            if (e.KeyCode == Keys.ControlKey
                || e.KeyCode == Keys.Menu
                || e.KeyCode == Keys.ShiftKey
                || e.KeyCode == Keys.LWin
                || e.KeyCode == Keys.RWin)
            {
                return;
            }

            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                return;
            }

            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab)
            {
                return;
            }

            int modifiers = 0;
            if (e.Control)
            {
                modifiers |= 2;
            }

            if (e.Alt)
            {
                modifiers |= 1;
            }

            if (e.Shift)
            {
                modifiers |= 4;
            }

            ResultModifiers = modifiers;
            ResultKey = (int)e.KeyCode;
            _preview.Text = HotkeyText.Describe(ResultModifiers, ResultKey);
            e.SuppressKeyPress = true;
        }
    }
}
