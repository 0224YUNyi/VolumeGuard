using System;
using Xunit;
using VolumeGuard.Core.Models;
using VolumeGuard.Core.Policy;

namespace VolumeGuard.Tests
{
    /// <summary>
    /// 针对“要不要拉回音量”的判断逻辑做单元测试。
    /// 这些测试不需要声卡，打开电脑就能跑。
    /// </summary>
    public class ClampPolicyTests
    {
        /// <summary>造一份默认设置：扬声器 60%、耳机 40%、蓝牙 30%。</summary>
        private static AppSettings CreateSettings()
        {
            return new AppSettings
            {
                Enabled = true,
                SpeakersCap = 60,
                HeadphonesCap = 40,
                BluetoothCap = 30
            };
        }

        [Fact]
        public void 耳机音量80超过上限40_应该拉回到40()
        {
            AppSettings settings = CreateSettings();
            float target;

            bool needClamp = ClampPolicy.ShouldClamp(
                settings, DeviceCategory.Headphones, 0.80f, DateTime.UtcNow, out target);

            Assert.True(needClamp);
            Assert.Equal(0.40, (double)target, 3);
        }

        [Fact]
        public void 耳机音量30没有超过上限40_不应该动()
        {
            AppSettings settings = CreateSettings();
            float target;

            bool needClamp = ClampPolicy.ShouldClamp(
                settings, DeviceCategory.Headphones, 0.30f, DateTime.UtcNow, out target);

            Assert.False(needClamp);
            Assert.Equal(0.30, (double)target, 3);
        }

        [Fact]
        public void 主开关关闭_不干预()
        {
            AppSettings settings = CreateSettings();
            settings.Enabled = false;
            float target;

            bool needClamp = ClampPolicy.ShouldClamp(
                settings, DeviceCategory.Headphones, 1.0f, DateTime.UtcNow, out target);

            Assert.False(needClamp);
        }

        [Fact]
        public void 永久暂停_不干预()
        {
            AppSettings settings = CreateSettings();
            settings.Pause.PauseForever();
            float target;

            bool needClamp = ClampPolicy.ShouldClamp(
                settings, DeviceCategory.Headphones, 1.0f, DateTime.UtcNow, out target);

            Assert.False(needClamp);
        }

        [Fact]
        public void 定时暂停还没到点_不干预()
        {
            AppSettings settings = CreateSettings();
            DateTime now = DateTime.UtcNow;
            settings.Pause.PauseFor(TimeSpan.FromMinutes(30), now);
            float target;

            bool needClamp = ClampPolicy.ShouldClamp(
                settings, DeviceCategory.Headphones, 1.0f, now.AddMinutes(10), out target);

            Assert.False(needClamp);
        }

        [Fact]
        public void 定时暂停已经过期_恢复干预()
        {
            AppSettings settings = CreateSettings();
            DateTime now = DateTime.UtcNow;
            settings.Pause.PauseFor(TimeSpan.FromMinutes(30), now);
            float target;

            bool needClamp = ClampPolicy.ShouldClamp(
                settings, DeviceCategory.Headphones, 0.90f, now.AddMinutes(31), out target);

            Assert.True(needClamp);
            Assert.Equal(0.40, (double)target, 3);
        }

        [Fact]
        public void 上限100_任何音量都不触发()
        {
            AppSettings settings = CreateSettings();
            settings.SetCap(DeviceCategory.Speakers, 100);
            float target;

            bool needClamp = ClampPolicy.ShouldClamp(
                settings, DeviceCategory.Speakers, 0.99f, DateTime.UtcNow, out target);

            Assert.False(needClamp);
        }

        [Fact]
        public void 上限0_任何非零音量都拉到零()
        {
            AppSettings settings = CreateSettings();
            settings.SetCap(DeviceCategory.Bluetooth, 0);
            float target;

            bool needClamp = ClampPolicy.ShouldClamp(
                settings, DeviceCategory.Bluetooth, 0.50f, DateTime.UtcNow, out target);

            Assert.True(needClamp);
            Assert.Equal(0.0, (double)target, 3);
        }
    }
}
