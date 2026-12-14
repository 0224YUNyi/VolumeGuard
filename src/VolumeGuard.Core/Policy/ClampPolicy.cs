using System;

namespace VolumeGuard.Core.Policy
{
    using VolumeGuard.Core.Models;

    /// <summary>
    /// 核心判断：这一刻要不要把音量拉回来？
    ///
    /// 这个类故意做成“纯函数”：
    /// - 不读文件、不碰声卡、不弹窗口；
    /// - 输入是设置 + 类别 + 当前音量 + 当前时间；
    /// - 输出是“是否需要写入”和“写到多少”。
    ///
    /// 这样就能用单元测试覆盖所有边界情况，不需要真的插耳机。
    /// </summary>
    public static class ClampPolicy
    {
        /// <summary>
        /// 浮点比较的容差。音量是 0.0 到 1.0 的小数，
        /// 避免 0.40000001 这种误差导致反复触发。
        /// </summary>
        public const float Epsilon = 0.001f;

        /// <summary>
        /// 判断当前音量是否超过上限（按设备上限）。
        /// </summary>
        /// <param name="settings">当前设置。</param>
        /// <param name="deviceId">设备唯一 ID。</param>
        /// <param name="isSpeaker">这个设备是不是扬声器（决定没记录时用 60 还是默认值）。</param>
        /// <param name="currentVolume">当前音量，0.0 到 1.0。</param>
        /// <param name="nowUtc">当前 UTC 时间。</param>
        /// <param name="targetVolume">需要写入的目标音量；不需要写入时等于当前音量。</param>
        /// <returns>true 表示需要把音量拉回。</returns>
        public static bool ShouldClamp(
            AppSettings settings,
            string deviceId,
            bool isSpeaker,
            float currentVolume,
            DateTime nowUtc,
            out float targetVolume)
        {
            targetVolume = currentVolume;

            // 没有设置对象，或者主开关关着：不干预。
            if (settings == null || !settings.Enabled)
            {
                return false;
            }

            // 暂停中（定时未到或永久暂停）：不干预。
            if (settings.Pause != null && settings.Pause.IsPausedAt(nowUtc))
            {
                return false;
            }

            // 按设备取上限，百分比转成 0.0 到 1.0。
            float cap = settings.GetDeviceCap(deviceId, isSpeaker) / 100f;

            // 当前音量没有超过上限（留一点误差）：不干预。
            if (currentVolume <= cap + Epsilon)
            {
                return false;
            }

            targetVolume = cap;
            return true;
        }

        /// <summary>
        /// 旧版按类别的判断，保留给旧测试使用。
        /// </summary>
        public static bool ShouldClamp(
            AppSettings settings,
            DeviceCategory category,
            float currentVolume,
            DateTime nowUtc,
            out float targetVolume)
        {
            targetVolume = currentVolume;

            if (settings == null || !settings.Enabled)
            {
                return false;
            }

            if (settings.Pause != null && settings.Pause.IsPausedAt(nowUtc))
            {
                return false;
            }

            float cap = settings.GetCap(category) / 100f;

            if (currentVolume <= cap + Epsilon)
            {
                return false;
            }

            targetVolume = cap;
            return true;
        }
    }
}
