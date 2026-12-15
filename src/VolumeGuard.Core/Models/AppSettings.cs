using System;
using System.Collections.Generic;

namespace VolumeGuard.Core.Models
{
    /// <summary>
    /// 软件的全部设置。这个对象会被保存成 %LocalAppData%\VolumeGuard\settings.json。
    ///
    /// 所有属性都用简单类型（bool / int / Dictionary），
    /// 这样 JSON 文件长什么样、代码里怎么改，一眼就能对上。
    /// </summary>
    public sealed class AppSettings
    {
        /// <summary>配置格式版本。以后升级配置结构时用来做兼容。</summary>
        public int Version { get; set; } = 1;

        /// <summary>主开关：true = 保护生效；false = 完全不干预音量。</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>开机自启：true = 登录 Windows 后自动运行本软件。</summary>
        public bool AutoStart { get; set; } = true;

        /// <summary>开机启动方式：0=不启动，1=后台启动，2=前台启动。默认后台。</summary>
        public int AutoStartMode { get; set; } = 1;

        /// <summary>QQ 邮箱授权码（“向作者反馈”发送时使用，只存本机）。</summary>
        public string FeedbackAuthCode { get; set; } = string.Empty;

        /// <summary>用户自己的 QQ 邮箱（反馈发件人，只存本机）。</summary>
        public string FeedbackSenderEmail { get; set; } = string.Empty;

        /// <summary>
        /// 点右上角 X 时的行为：
        /// false（默认）= 最小化到任务栏；true = 隐藏到系统托盘。
        /// </summary>
        public bool CloseToTray { get; set; }

        /// <summary>是否启用全局热键（用来唤出窗口）。</summary>
        public bool HotkeyEnabled { get; set; } = true;

        /// <summary>
        /// 热键的修饰键组合。1=Alt，2=Ctrl，4=Shift，8=Win，可以按位相加。
        /// 默认 3 表示 Ctrl+Alt。
        /// </summary>
        public int HotkeyModifiers { get; set; } = 3;

        /// <summary>热键的主键（Windows 虚拟键码）。默认 0x56 表示 V。</summary>
        public int HotkeyKey { get; set; } = 0x56;

        /// <summary>
        /// 每个设备自己的音量上限：设备 ID → 百分比。
        /// 没记录的设备用默认值（扬声器 60，其余取 NewDeviceDefaultCap）。
        /// </summary>
        public Dictionary<string, int> DeviceCaps { get; set; }
            = new Dictionary<string, int>();

        /// <summary>首次连接的新设备默认上限（百分比），用户可以在界面里调整。</summary>
        public int NewDeviceDefaultCap { get; set; } = 10;

        /// <summary>扬声器类别的音量上限，单位百分比（0 到 100）。</summary>
        public int SpeakersCap { get; set; } = 60;

        /// <summary>耳机类别的音量上限，单位百分比。</summary>
        public int HeadphonesCap { get; set; } = 40;

        /// <summary>蓝牙类别的音量上限，单位百分比。</summary>
        public int BluetoothCap { get; set; } = 30;

        /// <summary>
        /// 用户手动指定过的设备类别。
        /// 键是设备唯一 ID（Windows 的 endpoint ID），值是类别。
        /// 自动识别不准时，用户改一次就会记在这里。
        /// </summary>
        public Dictionary<string, DeviceCategory> DeviceOverrides { get; set; }
            = new Dictionary<string, DeviceCategory>();

        /// <summary>暂停状态（定时暂停 / 永久暂停）。</summary>
        public PauseState Pause { get; set; } = new PauseState();

        /// <summary>
        /// 取某个设备的音量上限。
        /// 有记录用记录值；没记录时扬声器返回 60，其余用“新设备默认上限”。
        /// </summary>
        public int GetDeviceCap(string deviceId, bool isSpeaker)
        {
            if (!string.IsNullOrEmpty(deviceId)
                && DeviceCaps != null
                && DeviceCaps.ContainsKey(deviceId))
            {
                return DeviceCaps[deviceId];
            }

            return isSpeaker ? 60 : NewDeviceDefaultCap;
        }

        /// <summary>记录某个设备的音量上限。</summary>
        public void SetDeviceCap(string deviceId, int percent)
        {
            if (string.IsNullOrEmpty(deviceId))
            {
                return;
            }

            if (percent < 0)
            {
                percent = 0;
            }

            if (percent > 100)
            {
                percent = 100;
            }

            if (DeviceCaps == null)
            {
                DeviceCaps = new Dictionary<string, int>();
            }

            DeviceCaps[deviceId] = percent;
        }

        /// <summary>
        /// 取某个类别的上限（0 到 100 的整数）。
        /// </summary>
        public int GetCap(DeviceCategory category)
        {
            switch (category)
            {
                case DeviceCategory.Speakers: return SpeakersCap;
                case DeviceCategory.Headphones: return HeadphonesCap;
                case DeviceCategory.Bluetooth: return BluetoothCap;
                default: return 100;
            }
        }

        /// <summary>
        /// 设置某个类别的上限。
        /// 传入的值会被限制在 0 到 100 之间，防止界面传进来奇怪的数据。
        /// </summary>
        public void SetCap(DeviceCategory category, int percent)
        {
            if (percent < 0)
            {
                percent = 0;
            }

            if (percent > 100)
            {
                percent = 100;
            }

            switch (category)
            {
                case DeviceCategory.Speakers:
                    SpeakersCap = percent;
                    break;
                case DeviceCategory.Headphones:
                    HeadphonesCap = percent;
                    break;
                case DeviceCategory.Bluetooth:
                    BluetoothCap = percent;
                    break;
            }
        }

        /// <summary>
        /// 决定一个设备应该归到哪一类：
        /// 用户手动改过的（DeviceOverrides）优先，否则用自动识别的结果。
        /// </summary>
        public DeviceCategory ResolveCategory(string deviceId, DeviceCategory detected)
        {
            if (string.IsNullOrEmpty(deviceId))
            {
                return detected;
            }

            DeviceCategory saved;
            if (DeviceOverrides != null && DeviceOverrides.TryGetValue(deviceId, out saved))
            {
                return saved;
            }

            return detected;
        }

        /// <summary>
        /// 记录用户手动指定的设备类别。
        /// </summary>
        public void SetCategoryOverride(string deviceId, DeviceCategory category)
        {
            if (string.IsNullOrEmpty(deviceId))
            {
                return;
            }

            if (DeviceOverrides == null)
            {
                DeviceOverrides = new Dictionary<string, DeviceCategory>();
            }

            DeviceOverrides[deviceId] = category;
        }

        /// <summary>
        /// 复制一份设置，避免界面和后台线程同时改同一个对象。
        /// </summary>
        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings
            {
                Version = Version,
                Enabled = Enabled,
                AutoStart = AutoStart,
                AutoStartMode = AutoStartMode,
                FeedbackAuthCode = FeedbackAuthCode,
                FeedbackSenderEmail = FeedbackSenderEmail,
                CloseToTray = CloseToTray,
                HotkeyEnabled = HotkeyEnabled,
                HotkeyModifiers = HotkeyModifiers,
                HotkeyKey = HotkeyKey,
                NewDeviceDefaultCap = NewDeviceDefaultCap,
                DeviceCaps = new Dictionary<string, int>(),
                SpeakersCap = SpeakersCap,
                HeadphonesCap = HeadphonesCap,
                BluetoothCap = BluetoothCap,
                Pause = Pause != null ? Pause.Clone() : new PauseState(),
                DeviceOverrides = new Dictionary<string, DeviceCategory>()
            };

            if (DeviceOverrides != null)
            {
                foreach (KeyValuePair<string, DeviceCategory> pair in DeviceOverrides)
                {
                    copy.DeviceOverrides[pair.Key] = pair.Value;
                }
            }

            if (DeviceCaps != null)
            {
                foreach (KeyValuePair<string, int> pair in DeviceCaps)
                {
                    copy.DeviceCaps[pair.Key] = pair.Value;
                }
            }

            return copy;
        }
    }
}
