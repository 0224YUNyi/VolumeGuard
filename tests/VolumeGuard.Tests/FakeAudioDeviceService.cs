using System;
using System.Collections.Generic;
using VolumeGuard.Audio;
using VolumeGuard.Core.Models;

namespace VolumeGuard.Tests
{
    /// <summary>
    /// 假的音频设备服务：不碰真实声卡，全部在内存里模拟。
    /// 用它就能测试“音量超限时会不会被写回”这类逻辑。
    /// </summary>
    internal sealed class FakeAudioDeviceService : IAudioDeviceService
    {
        public readonly List<AudioDeviceInfo> Devices = new List<AudioDeviceInfo>();

        public readonly Dictionary<string, DeviceCategory> Categories =
            new Dictionary<string, DeviceCategory>(StringComparer.OrdinalIgnoreCase);

        public readonly List<VolumeCall> SetVolumeCalls = new List<VolumeCall>();

        /// <summary>
        /// 设置音量时要不要顺便触发一次“音量变化”通知。
        /// 真实环境里写音量一定会再触发通知，这里用它来测试防重入。
        /// </summary>
        public Action<string, float> AfterSetVolume;

        public event EventHandler<VolumeChangedEventArgs> VolumeChanged;

        public IList<AudioDeviceInfo> GetActiveDevices()
        {
            return Devices;
        }

        public DeviceCategory GetCategory(string deviceId)
        {
            DeviceCategory category;
            if (deviceId != null && Categories.TryGetValue(deviceId, out category))
            {
                return category;
            }

            return DeviceCategory.Speakers;
        }

        public bool SetVolume(string deviceId, float volume)
        {
            SetVolumeCalls.Add(new VolumeCall { DeviceId = deviceId, Volume = volume });

            if (AfterSetVolume != null)
            {
                AfterSetVolume(deviceId, volume);
            }

            return true;
        }

        /// <summary>模拟“用户把音量调到了某个值”。</summary>
        public void RaiseVolumeChanged(string deviceId, float volume)
        {
            EventHandler<VolumeChangedEventArgs> handler = VolumeChanged;
            if (handler != null)
            {
                handler(this, new VolumeChangedEventArgs { DeviceId = deviceId, Volume = volume });
            }
        }

        public sealed class VolumeCall
        {
            public string DeviceId;
            public float Volume;
        }
    }
}
