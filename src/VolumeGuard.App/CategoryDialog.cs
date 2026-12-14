using System;
using System.Drawing;
using System.Windows.Forms;
using VolumeGuard.Core.Models;

namespace VolumeGuard
{
    /// <summary>
    /// 选择设备类别的对话框。
    /// 自动识别不准时（比如蓝牙耳机被识别成耳机），用户在这里手动改。
    /// </summary>
    public sealed class CategoryDialog : Form
    {
        private readonly ComboBox _combo;

        public CategoryDialog(DeviceCategory current)
        {
            Result = current;

            Text = "更改设备类别 / Change device type";
            ClientSize = new Size(340, 170);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

            Label tip = new Label
            {
                Text = "选择这个设备的类别 / Choose a type:",
                Location = new Point(16, 16),
                AutoSize = true
            };
            Controls.Add(tip);

            _combo = new ComboBox
            {
                Location = new Point(16, 44),
                Size = new Size(300, 26),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _combo.Items.Add("扬声器 / Speakers");
            _combo.Items.Add("耳机 / Headphones");
            _combo.Items.Add("蓝牙 / Bluetooth");
            _combo.SelectedIndex = ClampIndex((int)current);
            Controls.Add(_combo);

            Button okButton = new Button
            {
                Text = "确定 / OK",
                Location = new Point(146, 100),
                Size = new Size(84, 30)
            };
            Controls.Add(okButton);

            Button cancelButton = new Button
            {
                Text = "取消 / Cancel",
                DialogResult = DialogResult.Cancel,
                Location = new Point(236, 100),
                Size = new Size(80, 30)
            };
            Controls.Add(cancelButton);

            AcceptButton = okButton;
            CancelButton = cancelButton;

            // 先在 Click 里取出选择，再关闭窗口，确保 Result 一定被写入。
            okButton.Click += delegate
            {
                Result = (DeviceCategory)_combo.SelectedIndex;
                DialogResult = DialogResult.OK;
            };
        }

        /// <summary>用户选定的类别；取消时保持原值。</summary>
        public DeviceCategory Result { get; private set; }

        private static int ClampIndex(int value)
        {
            if (value < 0)
            {
                return 0;
            }

            if (value > 2)
            {
                return 0;
            }

            return value;
        }
    }
}
