using System;
using Xunit;
using VolumeGuard.Audio;
using VolumeGuard.Core.Models;

namespace VolumeGuard.Tests
{
    /// <summary>
    /// 针对夹紧服务（ClampService）的单元测试。
    /// 全部使用假的音频服务，不需要真实声卡。
    /// </summary>
    public class ClampServiceTests
    {
        private static AppSettings CreateSettings()
        {
            AppSettings settings = new AppSettings
            {
                Enabled = true,
                SpeakersCap = 60,
                HeadphonesCap = 40,
                BluetoothCap = 30
            };

            // 测试设备 dev1 用 40% 上限。
            settings.DeviceCaps["dev1"] = 40;
            return settings;
        }

        private static FakeAudioDeviceService CreateAudio(string deviceId)
        {
            FakeAudioDeviceService audio = new FakeAudioDeviceService();
            audio.Devices.Add(new AudioDeviceInfo { Id = deviceId, Volume = 0f });
            return audio;
        }

        [Fact]
        public void 超过上限时写回上限值()
        {
            AppSettings settings = CreateSettings();
            FakeAudioDeviceService audio = CreateAudio("dev1");
            audio.Categories["dev1"] = DeviceCategory.Headphones;

            using (ClampService clamp = new ClampService(audio, delegate { return settings; }))
            {
                audio.RaiseVolumeChanged("dev1", 0.8f);
            }

            Assert.Single(audio.SetVolumeCalls);
            Assert.Equal(0.4, audio.SetVolumeCalls[0].Volume, 3);
        }

        [Fact]
        public void 没有超过上限时不写回()
        {
            AppSettings settings = CreateSettings();
            FakeAudioDeviceService audio = CreateAudio("dev1");
            audio.Categories["dev1"] = DeviceCategory.Headphones;

            using (ClampService clamp = new ClampService(audio, delegate { return settings; }))
            {
                audio.RaiseVolumeChanged("dev1", 0.3f);
            }

            Assert.Empty(audio.SetVolumeCalls);
        }

        [Fact]
        public void 主开关关闭时不干预()
        {
            AppSettings settings = CreateSettings();
            settings.Enabled = false;

            FakeAudioDeviceService audio = CreateAudio("dev1");
            audio.Categories["dev1"] = DeviceCategory.Headphones;

            using (ClampService clamp = new ClampService(audio, delegate { return settings; }))
            {
                audio.RaiseVolumeChanged("dev1", 0.9f);
            }

            Assert.Empty(audio.SetVolumeCalls);
        }

        [Fact]
        public void 永久暂停时不干预()
        {
            AppSettings settings = CreateSettings();
            settings.Pause.PauseForever();

            FakeAudioDeviceService audio = CreateAudio("dev1");
            audio.Categories["dev1"] = DeviceCategory.Headphones;

            using (ClampService clamp = new ClampService(audio, delegate { return settings; }))
            {
                audio.RaiseVolumeChanged("dev1", 0.9f);
            }

            Assert.Empty(audio.SetVolumeCalls);
        }

        [Fact]
        public void 写回音量时的通知不会再次触发写回()
        {
            AppSettings settings = CreateSettings();
            FakeAudioDeviceService audio = CreateAudio("dev1");
            audio.Categories["dev1"] = DeviceCategory.Headphones;

            // 模拟真实环境：写回音量后，系统又会发一次“音量变化”通知，
            // 而且这次通知里还是超限的值。防重入必须拦住它，否则会无限递归。
            audio.AfterSetVolume = delegate(string id, float volume)
            {
                audio.RaiseVolumeChanged(id, 0.8f);
            };

            using (ClampService clamp = new ClampService(audio, delegate { return settings; }))
            {
                audio.RaiseVolumeChanged("dev1", 0.8f);
            }

            Assert.Single(audio.SetVolumeCalls);
        }

        [Fact]
        public void 巡检时把已经超限的设备拉回()
        {
            AppSettings settings = CreateSettings();
            FakeAudioDeviceService audio = new FakeAudioDeviceService();
            audio.Devices.Add(new AudioDeviceInfo { Id = "dev1", Volume = 0.9f });
            audio.Categories["dev1"] = DeviceCategory.Headphones;

            using (ClampService clamp = new ClampService(audio, delegate { return settings; }))
            {
                clamp.ClampAll();
            }

            Assert.Single(audio.SetVolumeCalls);
            Assert.Equal(0.4, audio.SetVolumeCalls[0].Volume, 3);
        }
    }
}
