using System;
using VolumeGuard.Core.Models;

namespace VolumeGuard.Audio
{
    /// <summary>
    /// 根据设备信息猜测它属于哪一类（扬声器 / 耳机 / 蓝牙）。
    ///
    /// 为什么要猜：Windows 的音频接口只提供“外形类型”（FormFactor）和名称，
    /// 没有直接告诉你“这是蓝牙耳机”。所以这里用两条线索：
    /// 1. 名称里有没有 Bluetooth / 蓝牙；
    /// 2. FormFactor 是不是耳机/耳麦。
    ///
    /// 猜错也没关系：界面上允许用户手动改类别，改一次就会记住。
    /// </summary>
    public static class DeviceClassifier
    {
        // Windows 的 FormFactor 数值（来自 mmdeviceapi.h）
        private const int FormFactorSpeakers = 1;
        private const int FormFactorHeadphones = 3;
        private const int FormFactorHeadset = 5;

        /// <summary>
        /// 判断设备类别。
        /// </summary>
        /// <param name="name">设备显示名称，例如“耳机 (Realtek Audio)”。</param>
        /// <param name="formFactor">Windows 报告的外形类型，未知时传 -1。</param>
        public static DeviceCategory Classify(string name, int formFactor)
        {
            string text = (name ?? string.Empty).ToLowerInvariant();

            // 名称里明确写了蓝牙，优先归到蓝牙。
            if (text.Contains("bluetooth") || text.Contains("蓝牙"))
            {
                return DeviceCategory.Bluetooth;
            }

            // 外形是耳机或耳麦。
            if (formFactor == FormFactorHeadphones || formFactor == FormFactorHeadset)
            {
                return DeviceCategory.Headphones;
            }

            // 名称里有耳机字样（有些设备 FormFactor 报得不准）。
            if (text.Contains("headphone") || text.Contains("headset") || text.Contains("耳机"))
            {
                return DeviceCategory.Headphones;
            }

            // 名称里明确写了扬声器。
            if (text.Contains("speaker") || text.Contains("扬声器"))
            {
                return DeviceCategory.Speakers;
            }

            // 其余情况（HDMI、显示器、USB 音箱……）都当作扬声器。
            return DeviceCategory.Speakers;
        }
    }
}
