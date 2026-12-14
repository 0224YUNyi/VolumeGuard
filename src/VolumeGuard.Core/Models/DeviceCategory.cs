using System;

namespace VolumeGuard.Core.Models
{
    /// <summary>
    /// 输出设备的三大类别。
    /// 为什么按“类别”而不是按“具体设备”设上限？
    /// 因为用户换一副耳机、换一个蓝牙音箱，希望新设备自动套用同样的上限，
    /// 而不是每插一个新设备都要重新设置一遍。
    /// </summary>
    public enum DeviceCategory
    {
        /// <summary>扬声器：桌面音箱、显示器自带喇叭、HDMI 电视等。</summary>
        Speakers = 0,

        /// <summary>耳机：3.5mm 有线耳机、USB 耳机、耳麦。</summary>
        Headphones = 1,

        /// <summary>蓝牙：蓝牙耳机、蓝牙音箱。</summary>
        Bluetooth = 2
    }

    /// <summary>
    /// 和设备类别有关的小工具方法。
    /// </summary>
    public static class DeviceCategoryExtensions
    {
        /// <summary>
        /// 把类别翻译成界面上显示的中文。
        /// </summary>
        public static string ToDisplayName(this DeviceCategory category)
        {
            switch (category)
            {
                case DeviceCategory.Speakers: return "扬声器 / Speakers";
                case DeviceCategory.Headphones: return "耳机 / Headphones";
                case DeviceCategory.Bluetooth: return "蓝牙 / Bluetooth";
                default: return "未知 / Unknown";
            }
        }

        /// <summary>
        /// 把配置里存的英文名（如 "headphones"）转回枚举。
        /// 解析失败时返回 <see cref="DeviceCategory.Speakers"/>，保证程序不崩。
        /// </summary>
        public static DeviceCategory ParseOrDefault(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return DeviceCategory.Speakers;
            }

            DeviceCategory parsed;
            if (Enum.TryParse(text, true, out parsed))
            {
                return parsed;
            }

            return DeviceCategory.Speakers;
        }
    }
}
