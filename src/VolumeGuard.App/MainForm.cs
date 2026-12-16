using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
using VolumeGuard.Audio;
using VolumeGuard.Core.Models;
using VolumeGuard.Core.Services;

namespace VolumeGuard
{
    /// <summary>
    /// 主窗口。
    ///
    /// 因为部分电脑的安全软件会阻止未知程序的托盘图标，
    /// 所以这一版把“关闭窗口”改成最小化到任务栏（一定看得见），
    /// 并加了全局热键 Ctrl+Alt+V 随时唤出窗口。
    /// 托盘图标仍然会尝试创建，能显示就显示，不能显示也不影响使用。
    /// </summary>
    public sealed class MainForm : Form
    {
        // ---------- 全局热键需要的 Windows 接口 ----------
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int HotKeyId = 0x5A11;
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint VK_V = 0x56;

        /// <summary>程序运行期间使用的设置对象。</summary>
        private readonly AppSettings _settings;

        private readonly CheckBox _enabledCheckBox;
        private readonly NumericUpDown _speakersBox;
        private readonly NumericUpDown _headphonesBox;
        private readonly NumericUpDown _bluetoothBox;
        private readonly CheckBox _autoStartEnabledCheckBox;
        private readonly RadioButton _autoStartBackgroundRadio;
        private readonly RadioButton _autoStartForegroundRadio;
        private readonly CheckBox _closeToTrayCheckBox;
        private readonly CheckBox _hotkeyEnabledCheckBox;
        private readonly Label _hotkeyLabel;
        private readonly Label _statusLabel;
        private readonly Panel _pauseIdlePanel;
        private readonly Panel _pauseActivePanel;
        private readonly Label _pauseCountdownLabel;
        private readonly NumericUpDown _pauseHourBox;
        private readonly NumericUpDown _pauseMinuteBox;
        private readonly NumericUpDown _pauseSecondBox;
        private readonly Button _pauseStartButton;
        private readonly Button _pauseToggleButton;
        private readonly Button _pauseCancelButton;
        private readonly Panel _deviceRowsPanel;
        private readonly NumericUpDown _newDeviceCapBox;
        private readonly Dictionary<string, DeviceRow> _deviceRows = new Dictionary<string, DeviceRow>();
        private readonly Timer _deviceTimer;
        private readonly AudioDeviceService _deviceService = new AudioDeviceService();
        private ClampService _clampService;

        /// <summary>热键当前是否注册成功。</summary>
        private bool _hotkeyRegistered;

        /// <summary>独占模式检测计数（每 10 秒检查一次）。</summary>
        private int _exclusiveCheckTicks;

        /// <summary>自启状态同步计数（每 10 秒检查一次）。</summary>
        private int _autoStartCheckTicks;

        /// <summary>当前是否检测到独占模式。</summary>
        private bool _exclusiveMode;

        /// <summary>托盘图标，窗口显示后才创建。</summary>
        private NotifyIcon _trayIcon;

        /// <summary>true 表示用户真的点了“退出”，窗口可以关闭。</summary>
        private bool _reallyExiting;

        /// <summary>构造期间控件会触发事件，这时不保存。</summary>
        private bool _initializing = true;

        public MainForm(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();

            Text = "音量卫士 / VolumeGuard";
            Icon = LoadAppIcon();

            ClientSize = new Size(760, 650);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

            // ---------- 标题 ----------
            Label titleLabel = new Label
            {
                Text = "音量卫士 / VolumeGuard",
                Font = new Font("Microsoft YaHei UI", 18F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(24, 18),
                AutoSize = true
            };
            Controls.Add(titleLabel);

            Label subtitleLabel = new Label
            {
                Text = "把音量限制在安全范围内，防止误触伤耳\nKeeps volume within a safe limit",
                ForeColor = Color.Gray,
                Location = new Point(26, 58),
                AutoSize = true
            };
            Controls.Add(subtitleLabel);

            Panel line = new Panel
            {
                Location = new Point(24, 108),
                Size = new Size(512, 1),
                BackColor = Color.FromArgb(220, 220, 220)
            };
            Controls.Add(line);

            // ---------- 主开关 ----------
            _enabledCheckBox = new CheckBox
            {
                Text = "启用音量保护 / Enable protection",
                Location = new Point(24, 124),
                Size = new Size(300, 24),
                Checked = _settings.Enabled
            };
            Controls.Add(_enabledCheckBox);

            // ---------- 已连接设备（含每个设备自己的上限） ----------
            GroupBox deviceGroup = new GroupBox
            {
                Text = "已连接设备 / Connected devices",
                Location = new Point(24, 150),
                Size = new Size(708, 240)
            };
            Controls.Add(deviceGroup);

            deviceGroup.Controls.Add(CreateHeaderLabel("设备 / Device", 12, 22, 180));
            deviceGroup.Controls.Add(CreateHeaderLabel("类型 / Type", 196, 22, 140));
            deviceGroup.Controls.Add(CreateHeaderLabel("音量 / Vol", 340, 22, 80));
            deviceGroup.Controls.Add(CreateHeaderLabel("上限 / Cap", 424, 22, 80));
            deviceGroup.Controls.Add(CreateHeaderLabel("当前输出 / Default", 510, 22, 150));

            _deviceRowsPanel = new Panel
            {
                Location = new Point(10, 44),
                Size = new Size(686, 148),
                AutoScroll = true
            };
            deviceGroup.Controls.Add(_deviceRowsPanel);

            // 表头下面的分隔线。
            deviceGroup.Controls.Add(new Panel
            {
                Location = new Point(10, 42),
                Size = new Size(686, 1),
                BackColor = Color.FromArgb(200, 200, 200)
            });

            Label newCapLabel = new Label
            {
                Text = "新设备默认上限 / Default for new devices",
                Location = new Point(12, 204),
                AutoSize = true
            };
            deviceGroup.Controls.Add(newCapLabel);

            _newDeviceCapBox = new NumericUpDown
            {
                Location = new Point(310, 200),
                Size = new Size(60, 26),
                Minimum = 0,
                Maximum = 100,
                Value = ClampPercent(_settings.NewDeviceDefaultCap),
                TextAlign = HorizontalAlignment.Right
            };
            _newDeviceCapBox.ValueChanged += OnNewDeviceCapChanged;
            deviceGroup.Controls.Add(_newDeviceCapBox);

            _deviceTimer = new Timer();
            _deviceTimer.Interval = 1000;
            _deviceTimer.Tick += delegate
            {
                RefreshDeviceList();

                if (_pauseActivePanel.Visible)
                {
                    UpdateCountdown();
                }

                CheckExclusiveModePeriodically();
                CheckAutoStartStatePeriodically();
            };

            // ---------- 开机自启（开关 + 后台/前台 二选一） ----------
            bool autoStartOn = AutoStartManager.IsEnabled();
            bool startInBackground = !autoStartOn || AutoStartManager.IsBackground();

            _autoStartEnabledCheckBox = new CheckBox
            {
                Text = "开机自启动 / Auto start",
                Location = new Point(24, 400),
                Size = new Size(200, 24),
                Checked = autoStartOn
            };
            Controls.Add(_autoStartEnabledCheckBox);

            _autoStartBackgroundRadio = new RadioButton
            {
                Text = "开机后台启动 / Start in background",
                Location = new Point(230, 400),
                Size = new Size(230, 24),
                Checked = startInBackground,
                Enabled = autoStartOn
            };
            Controls.Add(_autoStartBackgroundRadio);

            _autoStartForegroundRadio = new RadioButton
            {
                Text = "开机前台启动 / Start with window",
                Location = new Point(470, 400),
                Size = new Size(220, 24),
                Checked = !startInBackground,
                Enabled = autoStartOn
            };
            Controls.Add(_autoStartForegroundRadio);

            _closeToTrayCheckBox = new CheckBox
            {
                Text = "点 X 隐藏到托盘 / Hide to tray",
                Location = new Point(24, 428),
                Size = new Size(230, 24),
                Checked = _settings.CloseToTray
            };
            Controls.Add(_closeToTrayCheckBox);

            // ---------- 暂停保护 ----------
            Label pauseTitle = new Label
            {
                Text = "暂停保护 / Pause protection",
                Location = new Point(24, 454),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold, GraphicsUnit.Point)
            };
            Controls.Add(pauseTitle);

            _pauseIdlePanel = new Panel
            {
                Location = new Point(24, 474),
                Size = new Size(512, 30)
            };
            Controls.Add(_pauseIdlePanel);

            // 时 / 分 / 秒 输入
            _pauseHourBox = CreateTimeBox(0, 23);
            _pauseIdlePanel.Controls.Add(_pauseHourBox);
            _pauseIdlePanel.Controls.Add(CreateTimeCaption("时 / h", 56));

            _pauseMinuteBox = CreateTimeBox(78, 59);
            _pauseIdlePanel.Controls.Add(_pauseMinuteBox);
            _pauseIdlePanel.Controls.Add(CreateTimeCaption("分 / m", 134));

            _pauseSecondBox = CreateTimeBox(156, 59);
            _pauseIdlePanel.Controls.Add(_pauseSecondBox);
            _pauseIdlePanel.Controls.Add(CreateTimeCaption("秒 / s", 212));

            _pauseStartButton = new Button
            {
                Text = "开始 / Start",
                Location = new Point(236, 0),
                Size = new Size(90, 28)
            };
            _pauseStartButton.Click += OnPauseStartClicked;
            _pauseIdlePanel.Controls.Add(_pauseStartButton);

            Button foreverButton = new Button
            {
                Text = "永久 / Forever",
                Location = new Point(330, 0),
                Size = new Size(102, 28)
            };
            foreverButton.Click += OnPauseForeverClicked;
            _pauseIdlePanel.Controls.Add(foreverButton);

            _pauseActivePanel = new Panel
            {
                Location = new Point(24, 474),
                Size = new Size(512, 30),
                Visible = false
            };
            Controls.Add(_pauseActivePanel);

            _pauseCountdownLabel = new Label
            {
                Text = "00:00:00",
                Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point),
                Location = new Point(0, 2),
                AutoSize = true,
                ForeColor = Color.DarkOrange
            };
            _pauseActivePanel.Controls.Add(_pauseCountdownLabel);

            _pauseToggleButton = new Button
            {
                Text = "暂停 / Pause",
                Location = new Point(120, 0),
                Size = new Size(100, 28)
            };
            _pauseToggleButton.Click += OnPauseToggleClicked;
            _pauseActivePanel.Controls.Add(_pauseToggleButton);

            _pauseCancelButton = new Button
            {
                Text = "取消 / Cancel",
                Location = new Point(226, 0),
                Size = new Size(100, 28)
            };
            _pauseCancelButton.Click += OnPauseCancelClicked;
            _pauseActivePanel.Controls.Add(_pauseCancelButton);

            // ---------- 全局热键 ----------
            _hotkeyEnabledCheckBox = new CheckBox
            {
                Text = "启用全局热键 / Global hotkey",
                Location = new Point(24, 508),
                Size = new Size(230, 24),
                Checked = _settings.HotkeyEnabled
            };
            Controls.Add(_hotkeyEnabledCheckBox);

            _hotkeyLabel = new Label
            {
                Text = HotkeyText.Describe(_settings.HotkeyModifiers, _settings.HotkeyKey),
                Location = new Point(24, 540),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold, GraphicsUnit.Point)
            };
            Controls.Add(_hotkeyLabel);

            Button changeHotkeyButton = new Button
            {
                Text = "修改热键 / Change hotkey",
                Location = new Point(150, 535),
                Size = new Size(190, 26)
            };
            changeHotkeyButton.Click += OnChangeHotkeyClicked;
            Controls.Add(changeHotkeyButton);

            // ---------- 按钮 ----------
            Button openFolderButton = new Button
            {
                Text = "打开配置文件夹 / Open config folder",
                Location = new Point(24, 568),
                Size = new Size(210, 32)
            };
            openFolderButton.Click += OnOpenFolderClicked;
            Controls.Add(openFolderButton);

            ToolTip pathTip = new ToolTip();
            pathTip.SetToolTip(openFolderButton, SettingsStore.FolderPath);

            Button exitButton = new Button
            {
                Text = "退出程序 / Exit",
                Location = new Point(244, 568),
                Size = new Size(120, 32)
            };
            exitButton.Click += delegate { ExitApplication(); };
            Controls.Add(exitButton);

            Button feedbackButton = new Button
            {
                Text = "向作者反馈 / Feedback to author",
                Location = new Point(374, 568),
                Size = new Size(230, 32)
            };
            feedbackButton.Click += delegate
            {
                using (FeedbackForm feedback = new FeedbackForm())
                {
                    feedback.ShowDialog(this);
                }
            };
            Controls.Add(feedbackButton);

            _statusLabel = new Label
            {
                Text = "设置会自动保存 / Auto-saved",
                ForeColor = Color.Gray,
                Location = new Point(24, 606),
                AutoSize = true
            };
            Controls.Add(_statusLabel);

            // ---------- 事件绑定 ----------
            _enabledCheckBox.CheckedChanged += OnSettingChanged;
            _autoStartEnabledCheckBox.CheckedChanged += OnAutoStartEnabledChanged;
            _autoStartBackgroundRadio.CheckedChanged += OnAutoStartModeChanged;
            _autoStartForegroundRadio.CheckedChanged += OnAutoStartModeChanged;
            _closeToTrayCheckBox.CheckedChanged += OnSettingChanged;
            _hotkeyEnabledCheckBox.CheckedChanged += OnHotkeyEnabledChanged;

            _initializing = false;

            UpdateHotkeyLabel();

            if (!File.Exists(SettingsStore.FilePath))
            {
                _statusLabel.Text = "首次运行，使用默认设置 / First run, defaults loaded";
            }
        }

        // ------------------------------------------------------------------
        // 全局热键：Ctrl+Alt+V 把窗口叫出来
        // ------------------------------------------------------------------

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            ApplyHotkey();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            UnregisterHotKey(Handle, HotKeyId);
            base.OnHandleDestroyed(e);
        }

        /// <summary>
        /// 处理窗口消息。收到热键消息时把窗口显示出来。
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotKeyId)
            {
                ShowFromTray();
                return;
            }

            base.WndProc(ref m);
        }

        /// <summary>
        /// 按当前设置注册（或注销）全局热键。
        /// 注册失败通常表示这个组合键已经被其他程序占用了。
        /// </summary>
        private void ApplyHotkey()
        {
            if (_hotkeyRegistered)
            {
                UnregisterHotKey(Handle, HotKeyId);
                _hotkeyRegistered = false;
            }

            if (!_settings.HotkeyEnabled || _settings.HotkeyKey == 0)
            {
                return;
            }

            _hotkeyRegistered = RegisterHotKey(
                Handle,
                HotKeyId,
                (uint)_settings.HotkeyModifiers,
                (uint)_settings.HotkeyKey);
        }

        private void OnHotkeyEnabledChanged(object sender, EventArgs e)
        {
            if (_initializing)
            {
                return;
            }

            _settings.HotkeyEnabled = _hotkeyEnabledCheckBox.Checked;
            SettingsStore.Save(_settings);
            ApplyHotkey();
            UpdateHotkeyLabel();
        }

        private void OnChangeHotkeyClicked(object sender, EventArgs e)
        {
            using (HotkeyDialog dialog = new HotkeyDialog(_settings.HotkeyModifiers, _settings.HotkeyKey))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                _settings.HotkeyModifiers = dialog.ResultModifiers;
                _settings.HotkeyKey = dialog.ResultKey;
                SettingsStore.Save(_settings);
                ApplyHotkey();
                UpdateHotkeyLabel();

                if (_settings.HotkeyEnabled && !_hotkeyRegistered)
                {
                    MessageBox.Show(
                        "这个组合键可能已经被其他程序占用，请换一个试试。\nThis hotkey may be taken by another program, please try another.",
                        "音量卫士 / VolumeGuard",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
        }

        private void UpdateHotkeyLabel()
        {
            _hotkeyLabel.Text = _settings.HotkeyEnabled
                ? HotkeyText.Describe(_settings.HotkeyModifiers, _settings.HotkeyKey)
                : "已关闭 / Off";
        }

        private NumericUpDown CreatePercentBox(int x, int y, int value)
        {
            NumericUpDown box = new NumericUpDown
            {
                Location = new Point(x + 130, y - 2),
                Size = new Size(72, 26),
                Minimum = 0,
                Maximum = 100,
                Value = ClampPercent(value),
                TextAlign = HorizontalAlignment.Right
            };
            return box;
        }

        private static Label CreateCaption(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true
            };
        }

        private static Label CreateUnitLabel(int x, int y)
        {
            return new Label
            {
                Text = "%",
                Location = new Point(x + 208, y),
                AutoSize = true,
                ForeColor = Color.Gray
            };
        }

        private static int ClampPercent(int value)
        {
            if (value < 0)
            {
                return 0;
            }

            if (value > 100)
            {
                return 100;
            }

            return value;
        }

        private void OnSettingChanged(object sender, EventArgs e)
        {
            if (_initializing)
            {
                return;
            }

            _settings.Enabled = _enabledCheckBox.Checked;
            _settings.CloseToTray = _closeToTrayCheckBox.Checked;

            SettingsStore.Save(_settings);

            if (File.Exists(SettingsStore.FilePath))
            {
                _statusLabel.Text = "已自动保存 / Saved " + DateTime.Now.ToString("HH:mm:ss");
                _statusLabel.ForeColor = Color.SeaGreen;
            }
            else
            {
                _statusLabel.Text = "保存失败 / Save failed";
                _statusLabel.ForeColor = Color.Firebrick;
            }

            // 刚改完上限：如果当前音量已经超过新上限，立刻拉回来。
            if (_clampService != null)
            {
                _clampService.ClampAll();
            }
        }

        /// <summary>当前是否正在程序内部更新行控件（避免触发保存）。</summary>
        private bool _updatingRows;

        /// <summary>
        /// 刷新“已连接设备”行。
        /// 只在设备增删时重建行；每秒只更新名称/类型/音量文字，避免打断数字框输入。
        /// </summary>
        private void RefreshDeviceList()
        {
            try
            {
                _deviceService.Refresh();
                IList<AudioDeviceInfo> devices = _deviceService.GetActiveDevices();

                // 1. 移除已经不存在的设备行。
                List<string> removeIds = new List<string>();
                foreach (KeyValuePair<string, DeviceRow> pair in _deviceRows)
                {
                    bool exists = false;
                    foreach (AudioDeviceInfo device in devices)
                    {
                        if (string.Equals(device.Id, pair.Key, StringComparison.OrdinalIgnoreCase))
                        {
                            exists = true;
                            break;
                        }
                    }

                    if (!exists)
                    {
                        removeIds.Add(pair.Key);
                    }
                }

                foreach (string id in removeIds)
                {
                    DeviceRow row = _deviceRows[id];
                    _deviceRowsPanel.Controls.Remove(row.Root);
                    row.Root.Dispose();
                    _deviceRows.Remove(id);
                }

                // 单选钮分散在各自的 Panel 里，不会自动互斥，这里手动保证只有一个选中。
                _updatingRows = true;
                foreach (DeviceRow existing in _deviceRows.Values)
                {
                    existing.DefaultRadio.Checked = false;
                }
                _updatingRows = false;

                // 2. 更新或新增。
                int index = 0;
                foreach (AudioDeviceInfo device in devices)
                {
                    bool isSpeaker = device.DetectedCategory == DeviceCategory.Speakers;

                    // 首次见到的设备：写入默认上限（扬声器 60%，其余用新设备默认值）。
                    if (!_settings.DeviceCaps.ContainsKey(device.Id))
                    {
                        _settings.SetDeviceCap(device.Id, isSpeaker ? 60 : _settings.NewDeviceDefaultCap);
                        SettingsStore.Save(_settings);
                    }

                    DeviceRow row;
                    if (!_deviceRows.TryGetValue(device.Id, out row))
                    {
                        row = CreateDeviceRow(device);
                        _deviceRows[device.Id] = row;
                        _deviceRowsPanel.Controls.Add(row.Root);
                    }

                    row.Root.Top = index * 46;
                    row.NameLabel.Text = device.Name;
                    row.TypeLabel.Text = string.IsNullOrEmpty(device.TypeName)
                        ? device.DetectedCategory.ToDisplayName()
                        : device.TypeName;

                    // 正在编辑的框不覆盖，避免打断输入。
                    _updatingRows = true;

                    if (!row.VolumeBox.Focused)
                    {
                        row.VolumeBox.Value = ClampPercent((int)Math.Round(device.Volume * 100));
                    }

                    if (!row.CapBox.Focused)
                    {
                        row.CapBox.Value = ClampPercent(_settings.GetDeviceCap(device.Id, isSpeaker));
                    }

                    row.DefaultRadio.Checked = device.IsDefault;

                    _updatingRows = false;

                    index++;
                }

                // 3. 设备变化后套用一次上限。
                if (_clampService != null)
                {
                    _clampService.ClampAll();
                }
            }
            catch (Exception)
            {
                // 刷新失败不能影响主界面，下一秒会自动再试。
            }
        }

        /// <summary>创建一个设备行（名称 / 类型 / 音量 / 行内上限数字框）。</summary>
        private DeviceRow CreateDeviceRow(AudioDeviceInfo device)
        {
            Panel root = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(660, 44)
            };

            // 名称和类型允许显示两行，避免长文本被裁掉。
            Label nameLabel = new Label
            {
                Text = device.Name,
                Location = new Point(2, 4),
                Size = new Size(180, 36),
                TextAlign = ContentAlignment.MiddleLeft
            };
            root.Controls.Add(nameLabel);

            Label typeLabel = new Label
            {
                Location = new Point(186, 4),
                Size = new Size(140, 36),
                TextAlign = ContentAlignment.MiddleLeft
            };
            root.Controls.Add(typeLabel);

            string deviceId = device.Id;

            // 音量：可以直接在这里调整这台设备的实时音量。
            NumericUpDown volumeBox = new NumericUpDown
            {
                Location = new Point(330, 10),
                Size = new Size(80, 24),
                Minimum = 0,
                Maximum = 100,
                TextAlign = HorizontalAlignment.Right
            };
            volumeBox.ValueChanged += delegate
            {
                if (_updatingRows)
                {
                    return;
                }

                _deviceService.SetVolume(deviceId, (float)volumeBox.Value / 100f);
            };
            root.Controls.Add(volumeBox);

            NumericUpDown capBox = new NumericUpDown
            {
                Location = new Point(414, 10),
                Size = new Size(80, 24),
                Minimum = 0,
                Maximum = 100,
                TextAlign = HorizontalAlignment.Right
            };

            capBox.ValueChanged += delegate
            {
                if (_updatingRows)
                {
                    return;
                }

                _settings.SetDeviceCap(deviceId, (int)capBox.Value);
                SettingsStore.Save(_settings);

                if (_clampService != null)
                {
                    _clampService.ClampAll();
                }
            };
            root.Controls.Add(capBox);

            // 当前输出设备：点这个单选钮把该设备设为系统默认。
            RadioButton defaultRadio = new RadioButton
            {
                Location = new Point(565, 10),
                Size = new Size(20, 20)
            };
            defaultRadio.CheckedChanged += delegate
            {
                if (_updatingRows || !defaultRadio.Checked)
                {
                    return;
                }

                if (_deviceService.SetDefaultDevice(deviceId))
                {
                    _statusLabel.Text = "已切换输出设备 / Output device switched";
                    _statusLabel.ForeColor = Color.SeaGreen;
                }
                else
                {
                    _statusLabel.Text = "切换失败 / Switch failed";
                    _statusLabel.ForeColor = Color.Firebrick;
                }
            };
            root.Controls.Add(defaultRadio);

            // 行底部的分隔线。
            Panel separator = new Panel
            {
                Location = new Point(0, 43),
                Size = new Size(660, 1),
                BackColor = Color.FromArgb(225, 225, 225)
            };
            root.Controls.Add(separator);

            return new DeviceRow
            {
                Root = root,
                NameLabel = nameLabel,
                TypeLabel = typeLabel,
                VolumeBox = volumeBox,
                CapBox = capBox,
                DefaultRadio = defaultRadio
            };
        }

        /// <summary>新设备默认上限改变时保存。</summary>
        private void OnNewDeviceCapChanged(object sender, EventArgs e)
        {
            _settings.NewDeviceDefaultCap = (int)_newDeviceCapBox.Value;
            SettingsStore.Save(_settings);
        }

        private static Label CreateHeaderLabel(string text, int x, int y, int width)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, 18),
                Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point),
                AutoEllipsis = true
            };
        }

        /// <summary>设备行里的控件。</summary>
        private sealed class DeviceRow
        {
            public Panel Root;
            public Label NameLabel;
            public Label TypeLabel;
            public NumericUpDown VolumeBox;
            public NumericUpDown CapBox;
            public RadioButton DefaultRadio;
        }

        /// <summary>创建一个时/分/秒数字框。</summary>
        private NumericUpDown CreateTimeBox(int x, int max)
        {
            return new NumericUpDown
            {
                Location = new Point(x, 0),
                Size = new Size(54, 26),
                Minimum = 0,
                Maximum = max,
                TextAlign = HorizontalAlignment.Center
            };
        }

        private static Label CreateTimeCaption(string text, int x)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, 6),
                AutoSize = true
            };
        }

        private void OnPauseStartClicked(object sender, EventArgs e)
        {
            int totalSeconds = (int)_pauseHourBox.Value * 3600
                + (int)_pauseMinuteBox.Value * 60
                + (int)_pauseSecondBox.Value;

            if (totalSeconds <= 0)
            {
                MessageBox.Show(
                    "请先设置要暂停的时长 / Please set a duration first",
                    "音量卫士 / VolumeGuard",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            _settings.Pause.PauseFor(TimeSpan.FromSeconds(totalSeconds), DateTime.UtcNow);
            SettingsStore.Save(_settings);
            UpdatePauseUi();

            _statusLabel.Text = "已暂停保护 / Paused";
            _statusLabel.ForeColor = Color.DarkOrange;
        }

        private void OnPauseForeverClicked(object sender, EventArgs e)
        {
            _settings.Pause.PauseForever();
            SettingsStore.Save(_settings);
            UpdatePauseUi();

            _statusLabel.Text = "已永久暂停 / Paused forever";
            _statusLabel.ForeColor = Color.DarkOrange;
        }

        private void OnPauseToggleClicked(object sender, EventArgs e)
        {
            // 暂停中：继续计时；计时中：暂停计时。
            if (_settings.Pause.PausedRemainingSeconds >= 0)
            {
                _settings.Pause.ResumeCountdown(DateTime.UtcNow);
            }
            else
            {
                _settings.Pause.SuspendCountdown(DateTime.UtcNow);
            }

            SettingsStore.Save(_settings);
            UpdatePauseUi();
        }

        private void OnPauseCancelClicked(object sender, EventArgs e)
        {
            _settings.Pause.Resume();
            SettingsStore.Save(_settings);
            UpdatePauseUi();

            if (_clampService != null)
            {
                _clampService.ClampAll();
            }

            _statusLabel.Text = "已恢复保护 / Protection resumed";
            _statusLabel.ForeColor = Color.SeaGreen;
        }

        /// <summary>根据暂停状态切换两套按钮的显示。</summary>
        private void UpdatePauseUi()
        {
            bool paused = _settings.Pause.IsPausedAt(DateTime.UtcNow);
            _pauseIdlePanel.Visible = !paused;
            _pauseActivePanel.Visible = paused;

            if (!paused)
            {
                return;
            }

            _pauseToggleButton.Text = _settings.Pause.PausedRemainingSeconds >= 0
                ? "继续 / Resume"
                : "暂停 / Pause";

            // 永久暂停没有“暂停/继续”的意义，直接隐藏这个按钮。
            _pauseToggleButton.Visible = !_settings.Pause.Forever;

            UpdateCountdown();
        }

        /// <summary>刷新倒计时文字；定时暂停到点后自动切回可暂停状态。</summary>
        private void UpdateCountdown()
        {
            if (!_settings.Pause.IsPausedAt(DateTime.UtcNow))
            {
                _pauseIdlePanel.Visible = true;
                _pauseActivePanel.Visible = false;
                _pauseToggleButton.Text = "暂停 / Pause";
                return;
            }

            if (_settings.Pause.Forever)
            {
                _pauseCountdownLabel.Text = "永久 / Forever";
                return;
            }

            TimeSpan? remaining = _settings.Pause.GetRemaining(DateTime.UtcNow);
            if (remaining.HasValue)
            {
                string text = ((int)remaining.Value.TotalHours).ToString("00") + ":"
                    + remaining.Value.Minutes.ToString("00") + ":"
                    + remaining.Value.Seconds.ToString("00");

                _pauseCountdownLabel.Text = text;
            }
        }

        /// <summary>
        /// 每 10 秒检测一次是否有应用以独占模式占用默认设备。
        /// 独占模式会绕过 Windows 音量，夹紧对它的效果不可靠，所以检测到就提示用户。
        /// </summary>
        private void CheckExclusiveModePeriodically()
        {
            _exclusiveCheckTicks++;
            if (_exclusiveCheckTicks < 10)
            {
                return;
            }

            _exclusiveCheckTicks = 0;

            bool exclusive;
            try
            {
                exclusive = _deviceService.CheckExclusiveMode();
            }
            catch (Exception)
            {
                return;
            }

            if (exclusive == _exclusiveMode)
            {
                return;
            }

            _exclusiveMode = exclusive;

            if (_exclusiveMode)
            {
                _statusLabel.Text = "独占模式：保护可能失效 / Exclusive mode";
                _statusLabel.ForeColor = Color.Firebrick;
                SimpleLogger.Info("检测到独占模式，保护可能失效");
            }
            else
            {
                _statusLabel.Text = "保护正常 / Protection active";
                _statusLabel.ForeColor = Color.SeaGreen;
                SimpleLogger.Info("独占模式已解除");
            }
        }

        /// <summary>
        /// 双击设备行时弹出类别选择框。
        /// 参数直接来自鼠标位置，不依赖当前选中项。
        /// </summary>
        private void ShowCategoryDialogFor(ListViewItem item)
        {
            if (item == null)
            {
                return;
            }

            string deviceId = item.Tag as string;
            if (string.IsNullOrEmpty(deviceId))
            {
                return;
            }

            DeviceCategory detected = _deviceService.GetCategory(deviceId);
            DeviceCategory current = _settings.ResolveCategory(deviceId, detected);

            using (CategoryDialog dialog = new CategoryDialog(current))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                _settings.SetCategoryOverride(deviceId, dialog.Result);
                SettingsStore.Save(_settings);
                RefreshDeviceList();

                if (_clampService != null)
                {
                    _clampService.ClampAll();
                }

                _statusLabel.Text = "已修改设备类别 / Device type changed";
                _statusLabel.ForeColor = Color.SeaGreen;
            }
        }

        /// <summary>每 10 秒核对一次自启项是否还在。</summary>
        private void CheckAutoStartStatePeriodically()
        {
            _autoStartCheckTicks++;

            if (_autoStartCheckTicks < 10)
            {
                return;
            }

            _autoStartCheckTicks = 0;
            SyncAutoStartState();
        }

        /// <summary>
        /// 让界面上的“开机自启动”开关跟注册表/启动文件夹里的实际状态一致。
        /// 启动项被安全软件删掉时，这里会把开关自动关掉。
        /// </summary>
        private void SyncAutoStartState()
        {
            bool actual = AutoStartManager.IsEnabled();

            if (actual == _autoStartEnabledCheckBox.Checked)
            {
                return;
            }

            bool previousInitializing = _initializing;
            _initializing = true;

            try
            {
                _autoStartEnabledCheckBox.Checked = actual;
                _autoStartBackgroundRadio.Enabled = actual;
                _autoStartForegroundRadio.Enabled = actual;
            }
            finally
            {
                _initializing = previousInitializing;
            }

            if (!actual)
            {
                _settings.AutoStartMode = 0;
                SettingsStore.Save(_settings);
                _statusLabel.Text = "启动项已不存在，已同步关闭 / Auto start removed";
                _statusLabel.ForeColor = Color.Firebrick;
            }
        }

        /// <summary>开关“开机自启动”：关闭时同时清掉启动项。</summary>
        private void OnAutoStartEnabledChanged(object sender, EventArgs e)
        {
            if (_initializing)
            {
                return;
            }

            bool on = _autoStartEnabledCheckBox.Checked;
            _autoStartBackgroundRadio.Enabled = on;
            _autoStartForegroundRadio.Enabled = on;

            ApplyAutoStart();
        }

        /// <summary>切换开机启动方式：后台 / 前台。</summary>
        private void OnAutoStartModeChanged(object sender, EventArgs e)
        {
            if (_initializing || !_autoStartEnabledCheckBox.Checked)
            {
                return;
            }

            ApplyAutoStart();
        }

        /// <summary>按当前开关和单选状态写入或删除注册表启动项。</summary>
        private void ApplyAutoStart()
        {
            bool on = _autoStartEnabledCheckBox.Checked;
            bool background = _autoStartBackgroundRadio.Checked;

            _settings.AutoStart = on;
            _settings.AutoStartMode = on ? (background ? 1 : 2) : 0;
            SettingsStore.Save(_settings);

            if (!on)
            {
                AutoStartManager.Disable();
                _statusLabel.Text = "已关闭开机自启 / Auto start off";
                _statusLabel.ForeColor = Color.Gray;
                return;
            }

            bool ok = AutoStartManager.Enable(Application.ExecutablePath, background);

            if (ok)
            {
                _statusLabel.Text = background
                    ? "已设置开机后台启动 / Auto start: background"
                    : "已设置开机前台启动 / Auto start: window";
                _statusLabel.ForeColor = Color.SeaGreen;
            }
            else
            {
                _statusLabel.Text = "写入启动项失败（可能被安全软件拦截）/ Auto start blocked";
                _statusLabel.ForeColor = Color.Firebrick;

                // 写入失败：把开关退回关闭状态，别让界面显示“已开启”。
                bool previousInitializing = _initializing;
                _initializing = true;

                try
                {
                    _autoStartEnabledCheckBox.Checked = false;
                    _autoStartBackgroundRadio.Enabled = false;
                    _autoStartForegroundRadio.Enabled = false;
                }
                finally
                {
                    _initializing = previousInitializing;
                }

                _settings.AutoStartMode = 0;
                SettingsStore.Save(_settings);
            }
        }

        private void OnOpenFolderClicked(object sender, EventArgs e)
        {
            try
            {
                Directory.CreateDirectory(SettingsStore.FolderPath);
                Process.Start("explorer.exe", "\"" + SettingsStore.FolderPath + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "打开配置文件夹失败 / Failed to open config folder:\n" + ex.Message,
                    "音量卫士 / VolumeGuard",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        /// <summary>把窗口叫出来（热键、托盘双击、再次启动 exe 都会调用）。</summary>
        public void ShowFromTray()
        {
            // 后台启动时窗口不在任务栏，唤出时要恢复显示。
            ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        private void ExitApplication()
        {
            _reallyExiting = true;

            _deviceTimer.Stop();

            if (_clampService != null)
            {
                _clampService.Dispose();
                _clampService = null;
            }

            _deviceService.Dispose();

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }

            Close();
        }

        /// <summary>
        /// 点右上角的 X：最小化到任务栏，不退出。
        /// 为什么不是隐藏到托盘：部分电脑的安全软件会拦截未知程序的托盘图标，
        /// 最小化到任务栏能保证用户一定找得到窗口。
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_reallyExiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;

                // 按用户的设置决定：隐藏到托盘，还是最小化到任务栏。
                if (_settings.CloseToTray)
                {
                    Hide();
                }
                else
                {
                    WindowState = FormWindowState.Minimized;
                }

                if (_trayIcon != null)
                {
                    _trayIcon.Visible = true;

                    try
                    {
                        _trayIcon.ShowBalloonTip(
                            2000,
                            "音量卫士 / VolumeGuard",
                            _settings.CloseToTray
                                ? "已隐藏到托盘 / Hidden to tray. Press Ctrl+Alt+V to open."
                                : "已最小化到任务栏 / Minimized to taskbar. Press Ctrl+Alt+V to open.",
                            ToolTipIcon.Info);
                    }
                    catch
                    {
                        // 气泡失败不影响最小化/隐藏。
                    }
                }

                return;
            }

            base.OnFormClosing(e);
        }

        /// <summary>窗口第一次显示时创建托盘图标（能显示就显示，不能显示也不影响使用）。</summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CreateTrayIcon();

            // 先把设备枚举出来，再启动夹紧服务。
            _deviceService.Refresh();

            _clampService = new ClampService(_deviceService, delegate { return _settings.Clone(); });
            _clampService.Clamped += OnClamped;

            // 启动时立刻检查一遍：如果现在音量已经超过上限，先生拉回来。
            _clampService.ClampAll();

            // 保证注册表启动项与设置一致（旧版本可能没写进去）。
            try
            {
                if (_settings.AutoStartMode > 0)
                {
                    AutoStartManager.Enable(Application.ExecutablePath, _settings.AutoStartMode == 1);
                }
            }
            catch (Exception)
            {
            }

            RefreshDeviceList();
            UpdatePauseUi();
            _deviceTimer.Start();

            // 启动时核对一次自启项的实际情况。
            SyncAutoStartState();
        }

        /// <summary>
        /// 发生夹紧时（后台线程回调）刷新界面状态。
        /// </summary>
        private void OnClamped(object sender, ClampedEventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action(delegate
                {
                    _statusLabel.Text = "已拉回 / Clamped " + DateTime.Now.ToString("HH:mm:ss");
                    _statusLabel.ForeColor = Color.SeaGreen;
                }));
            }
            catch (Exception)
            {
                // 窗口已关闭时忽略。
            }
        }

        private void CreateTrayIcon()
        {
            if (_trayIcon != null)
            {
                return;
            }

            ContextMenuStrip trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("打开设置 / Open", null, delegate { ShowFromTray(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出 / Exit", null, delegate { ExitApplication(); });

            _trayIcon = new NotifyIcon
            {
                Icon = this.Icon,
                Text = "音量卫士 / VolumeGuard",
                Visible = true,
                ContextMenuStrip = trayMenu
            };
            _trayIcon.DoubleClick += delegate { ShowFromTray(); };
        }

        /// <summary>当前进程是否以管理员权限运行。</summary>
        private static bool IsRunningAsAdmin()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>取 exe 自带的图标，失败则用系统盾牌图标兜底。</summary>
        private static System.Drawing.Icon LoadAppIcon()
        {
            try
            {
                System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null)
                {
                    return icon;
                }
            }
            catch
            {
            }

            return SystemIcons.Shield;
        }
    }
}
