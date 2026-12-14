using System;

namespace VolumeGuard.Core.Models
{
    /// <summary>
    /// “暂停保护”的状态。
    ///
    /// 三种暂停方式：
    /// 1. 定时暂停：比如 30 分钟，到点自动恢复（UntilUtc 记录截止时间）。
    /// 2. 永久暂停：用户手动选择“永久”，直到再次点“恢复保护”为止（Forever = true）。
    /// 3. 定时暂停中被手动“暂停计时”：倒计时停住，保护仍然暂停着，
    ///    剩余秒数记在 PausedRemainingSeconds 里，点“继续”再接着走。
    /// </summary>
    public sealed class PauseState
    {
        /// <summary>手动暂停计时时，剩余多少秒；-1 表示没有手动暂停计时。</summary>
        public int PausedRemainingSeconds { get; set; } = -1;

        /// <summary>是否处于暂停状态。</summary>
        public bool Active { get; set; }

        /// <summary>
        /// 定时暂停的结束时间，用 UTC 时间保存，避免时区/夏令时问题。
        /// 永久暂停或手动暂停计时时这个值为 null。
        /// </summary>
        public DateTime? UntilUtc { get; set; }

        /// <summary>是否永久暂停（不会自动恢复）。</summary>
        public bool Forever { get; set; }

        /// <summary>
        /// 在指定时刻，保护是否处于“暂停中”。
        /// 定时暂停一旦过期，就自动返回 false，调用方不需要自己判断时间。
        /// </summary>
        public bool IsPausedAt(DateTime nowUtc)
        {
            if (!Active)
            {
                return false;
            }

            if (Forever)
            {
                return true;
            }

            // 手动暂停计时：保护仍然是暂停的，只是倒计时不走。
            if (PausedRemainingSeconds >= 0)
            {
                return true;
            }

            return UntilUtc.HasValue && UntilUtc.Value > nowUtc;
        }

        /// <summary>
        /// 距离自动恢复还剩多少时间；永久暂停或未暂停时返回 null。
        /// 界面上的倒计时就用它。
        /// </summary>
        public TimeSpan? GetRemaining(DateTime nowUtc)
        {
            if (!IsPausedAt(nowUtc) || Forever)
            {
                return null;
            }

            if (PausedRemainingSeconds >= 0)
            {
                return TimeSpan.FromSeconds(PausedRemainingSeconds);
            }

            if (!UntilUtc.HasValue)
            {
                return null;
            }

            TimeSpan remaining = UntilUtc.Value - nowUtc;
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }

        /// <summary>恢复保护：清空所有暂停标记。</summary>
        public void Resume()
        {
            Active = false;
            Forever = false;
            UntilUtc = null;
            PausedRemainingSeconds = -1;
        }

        /// <summary>暂停指定的时长；duration 必须大于零。</summary>
        public void PauseFor(TimeSpan duration, DateTime nowUtc)
        {
            if (duration <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException("duration", "暂停时长必须大于零。");
            }

            Active = true;
            Forever = false;
            PausedRemainingSeconds = -1;
            UntilUtc = nowUtc + duration;
        }

        /// <summary>永久暂停。</summary>
        public void PauseForever()
        {
            Active = true;
            Forever = true;
            UntilUtc = null;
            PausedRemainingSeconds = -1;
        }

        /// <summary>
        /// 手动暂停计时：把当前剩余秒数存起来，倒计时停住。
        /// 只有“定时暂停进行中”才有意义。
        /// </summary>
        public void SuspendCountdown(DateTime nowUtc)
        {
            if (!Active || Forever || PausedRemainingSeconds >= 0 || !UntilUtc.HasValue)
            {
                return;
            }

            int seconds = (int)Math.Floor((UntilUtc.Value - nowUtc).TotalSeconds);
            if (seconds < 0)
            {
                seconds = 0;
            }

            PausedRemainingSeconds = seconds;
            UntilUtc = null;
        }

        /// <summary>继续计时：从暂停时记录的剩余秒数接着走。</summary>
        public void ResumeCountdown(DateTime nowUtc)
        {
            if (PausedRemainingSeconds < 0)
            {
                return;
            }

            UntilUtc = nowUtc.AddSeconds(PausedRemainingSeconds);
            PausedRemainingSeconds = -1;
        }

        /// <summary>生成一份副本，避免配置对象被意外修改。</summary>
        public PauseState Clone()
        {
            return new PauseState
            {
                Active = Active,
                UntilUtc = UntilUtc,
                Forever = Forever,
                PausedRemainingSeconds = PausedRemainingSeconds
            };
        }
    }
}
