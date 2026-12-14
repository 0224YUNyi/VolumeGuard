using System;
using System.Collections.Generic;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using VolumeGuard.Core.Models;

namespace VolumeGuard.Audio
{
    /// <summary>
    /// 某个设备的音量发生变化时，用这个对象把消息传出去。
    /// </summary>
    public sealed class VolumeChangedEventArgs : EventArgs
    {
        public string DeviceId { get; set; }

        public float Volume { get; set; }
    }

    /// <summary>
    /// 一个输出设备的“快照”，给界面显示用。
    /// </summary>
    public sealed class AudioDeviceInfo
    {
        public string Id { get; set; }

        public string Name { get; set; }

        public DeviceCategory DetectedCategory { get; set; }

        /// <summary>Windows 报告的设备类型名称（跟随系统识别结果）。</summary>
        public string TypeName { get; set; }

        public float Volume { get; set; }

        public bool IsDefault { get; set; }
    }

    /// <summary>
    /// 音频设备服务：负责和 Windows 的 Core Audio 打交道。
    ///
    /// 它做三件事：
    /// 1. 枚举当前活动的输出设备；
    /// 2. 读出每个设备的音量和类别；
    /// 3. 订阅音量变化，并允许写回音量（夹紧要用）。
    ///
    /// 注意：Windows 的音频对象必须一直持有，一旦释放就收不到通知了，
    /// 所以这里用字典把设备缓存起来，设备拔掉时才释放。
    /// </summary>
    public sealed class AudioDeviceService : IAudioDeviceService, IDisposable
    {
        private MMDeviceEnumerator _enumerator;

        /// <summary>设备 ID → 设备对象。整个服务共用一个缓存。</summary>
        private readonly Dictionary<string, DeviceEntry> _devices =
            new Dictionary<string, DeviceEntry>(StringComparer.OrdinalIgnoreCase);

        private readonly object _syncRoot = new object();

        private bool _disposed;

        /// <summary>任何一个设备的音量发生变化时触发（在后台线程）。</summary>
        public event EventHandler<VolumeChangedEventArgs> VolumeChanged;

        public AudioDeviceService()
        {
            _enumerator = new MMDeviceEnumerator();
        }

        /// <summary>
        /// 重新枚举一遍设备，把新插上的加进来、拔掉的清理掉。
        /// 界面每秒调用一次，顺便让设备列表保持最新。
        /// </summary>
        public void Refresh()
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                RefreshCore();
            }
            catch (Exception exception)
            {
                if (!IsComFailure(exception))
                {
                    return;
                }

                // Windows 音频服务重启后，旧的 COM 对象会失效（报“RPC 服务器不可用”之类）。
                // 这时丢掉旧对象、重建枚举器，再枚举一次。
                RecreateEnumerator();

                try
                {
                    RefreshCore();
                }
                catch (Exception)
                {
                    // 还是失败就先放弃，下一秒定时器会再试。
                }
            }
        }

        /// <summary>真正做枚举和同步的地方。</summary>
        private void RefreshCore()
        {
            List<MMDevice> current = new List<MMDevice>();

            try
            {
                foreach (MMDevice device in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    current.Add(device);
                }
            }
            catch (Exception)
            {
                DisposeAll(current);
                throw;
            }

            string defaultDeviceId = GetDefaultDeviceId();

            lock (_syncRoot)
            {
                // 1. 清理已经拔掉的设备。
                List<string> removed = new List<string>();
                foreach (KeyValuePair<string, DeviceEntry> pair in _devices)
                {
                    if (!ContainsDevice(current, pair.Key))
                    {
                        removed.Add(pair.Key);
                    }
                }

                foreach (string id in removed)
                {
                    DeviceEntry entry = _devices[id];
                    _devices.Remove(id);
                    DisposeEntry(entry);
                }

                // 2. 加入新设备，并订阅它的音量变化。
                foreach (MMDevice device in current)
                {
                    if (_devices.ContainsKey(device.ID))
                    {
                        // 已经在缓存里了，这次枚举出来的包装对象用不上，释放掉。
                        device.Dispose();
                        continue;
                    }

                    string deviceId = device.ID;
                    int formFactor = GetFormFactor(device);
                    DeviceEntry entry = new DeviceEntry
                    {
                        Device = device,
                        Name = device.FriendlyName,
                        Category = DeviceClassifier.Classify(device.FriendlyName, formFactor),
                        FormFactor = formFactor,
                        Volume = device.AudioEndpointVolume
                    };

                    entry.NotificationHandler = delegate(AudioVolumeNotificationData data)
                    {
                        OnDeviceVolumeChanged(deviceId, data.MasterVolume);
                    };

                    entry.Volume.OnVolumeNotification += entry.NotificationHandler;
                    _devices[deviceId] = entry;
                }

                // 3. 更新“哪个是默认设备”。
                foreach (KeyValuePair<string, DeviceEntry> pair in _devices)
                {
                    pair.Value.IsDefault = string.Equals(
                        pair.Key, defaultDeviceId, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        /// <summary>
        /// 丢掉所有旧的 COM 对象，重新创建一个设备枚举器。
        /// 音频服务重启后必须这样做，否则调用的还是已经失效的对象。
        /// </summary>
        private void RecreateEnumerator()
        {
            lock (_syncRoot)
            {
                foreach (KeyValuePair<string, DeviceEntry> pair in _devices)
                {
                    DisposeEntry(pair.Value);
                }

                _devices.Clear();

                try
                {
                    _enumerator.Dispose();
                }
                catch (Exception)
                {
                }

                _enumerator = new MMDeviceEnumerator();
            }
        }

        /// <summary>
        /// 判断这个异常是不是“COM 对象失效”这一类。
        /// 音频服务重启、设备驱动崩溃时通常会是这几种。
        /// </summary>
        private static bool IsComFailure(Exception exception)
        {
            return exception is System.Runtime.InteropServices.COMException
                || exception is InvalidCastException
                || exception is NullReferenceException;
        }

        /// <summary>取所有活动设备的快照，给界面显示。</summary>
        public IList<AudioDeviceInfo> GetActiveDevices()
        {
            List<AudioDeviceInfo> result = new List<AudioDeviceInfo>();

            lock (_syncRoot)
            {
                foreach (KeyValuePair<string, DeviceEntry> pair in _devices)
                {
                    DeviceEntry entry = pair.Value;

                    float volume;
                    try
                    {
                        volume = entry.Volume.MasterVolumeLevelScalar;
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    result.Add(new AudioDeviceInfo
                    {
                        Id = pair.Key,
                        Name = entry.Name,
                        Volume = volume,
                        IsDefault = entry.IsDefault,
                        DetectedCategory = entry.Category,
                        TypeName = GetFormFactorName((int)entry.FormFactor)
                    });
                }
            }

            return result;
        }

        /// <summary>
        /// 取某个设备“自动识别”的类别（不含用户手动覆盖）。
        /// 找不到设备时返回扬声器。
        /// </summary>
        public DeviceCategory GetCategory(string deviceId)
        {
            lock (_syncRoot)
            {
                DeviceEntry entry;
                if (deviceId != null && _devices.TryGetValue(deviceId, out entry))
                {
                    return entry.Category;
                }
            }

            return DeviceCategory.Speakers;
        }

        /// <summary>
        /// 把某个设备的音量设为指定值（0.0 到 1.0）。
        /// 成功返回 true。
        /// </summary>
        public bool SetVolume(string deviceId, float volume)
        {
            if (deviceId == null)
            {
                return false;
            }

            if (volume < 0f)
            {
                volume = 0f;
            }

            if (volume > 1f)
            {
                volume = 1f;
            }

            DeviceEntry entry;
            lock (_syncRoot)
            {
                if (!_devices.TryGetValue(deviceId, out entry))
                {
                    return false;
                }
            }

            try
            {
                entry.Volume.MasterVolumeLevelScalar = volume;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 把某个设备设为系统默认输出设备。
        /// </summary>
        public bool SetDefaultDevice(string deviceId)
        {
            return PolicyConfig.SetDefaultEndpoint(deviceId);
        }

        /// <summary>
        /// 检测默认输出设备是否正被“独占模式”占用。
        ///
        /// 原理：独占模式的应用会独占设备，这时再以共享模式打开同一个设备会失败，
        /// 返回 AUDCLNT_E_DEVICE_IN_USE (0x8889000A)。
        /// 这个方法就用“能不能以共享模式打开”来判断。
        ///
        /// 注意：这是尽力而为的检测，个别驱动可能不按标准行为返回。
        /// </summary>
        public bool CheckExclusiveMode()
        {
            if (_disposed)
            {
                return false;
            }

            MMDevice device = null;

            try
            {
                device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

                using (WasapiLoopbackCapture capture = new WasapiLoopbackCapture(device))
                {
                    capture.StartRecording();
                    capture.StopRecording();
                }

                return false;
            }
            catch (System.Runtime.InteropServices.COMException exception)
            {
                // 0x8889000A = AUDCLNT_E_DEVICE_IN_USE
                return exception.HResult == unchecked((int)0x8889000A);
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (device != null)
                {
                    device.Dispose();
                }
            }
        }

        private void OnDeviceVolumeChanged(string deviceId, float volume)
        {
            EventHandler<VolumeChangedEventArgs> handler = VolumeChanged;
            if (handler != null)
            {
                handler(this, new VolumeChangedEventArgs { DeviceId = deviceId, Volume = volume });
            }
        }

        private static bool ContainsDevice(List<MMDevice> devices, string id)
        {
            foreach (MMDevice device in devices)
            {
                if (string.Equals(device.ID, id, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static void DisposeAll(List<MMDevice> devices)
        {
            foreach (MMDevice device in devices)
            {
                device.Dispose();
            }
        }

        private static void DisposeEntry(DeviceEntry entry)
        {
            try
            {
                if (entry.NotificationHandler != null)
                {
                    entry.Volume.OnVolumeNotification -= entry.NotificationHandler;
                }
            }
            catch (Exception)
            {
            }

            try
            {
                entry.Device.Dispose();
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// 把 Windows 的 FormFactor 数值翻译成类型名称。
        /// </summary>
        private static string GetFormFactorName(int formFactor)
        {
            switch (formFactor)
            {
                case 0: return "远程网络设备 / Remote";
                case 1: return "扬声器 / Speakers";
                case 2: return "线路输入 / LineLevel";
                case 3: return "耳机 / Headphones";
                case 4: return "麦克风 / Microphone";
                case 5: return "头戴式耳机 / Headset";
                case 6: return "手持设备 / Handset";
                case 7: return "数字直通 / Digital";
                case 8: return "SPDIF";
                case 9: return "数字显示音频 / Display";
                default: return "其他 / Other";
            }
        }

        private string GetDefaultDeviceId()
        {
            try
            {
                using (MMDevice device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia))
                {
                    return device.ID;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static int GetFormFactor(MMDevice device)
        {
            try
            {
                if (device.Properties.Contains(PropertyKeys.PKEY_AudioEndpoint_FormFactor))
                {
                    object value = device.Properties[PropertyKeys.PKEY_AudioEndpoint_FormFactor].Value;
                    return Convert.ToInt32(value);
                }
            }
            catch (Exception)
            {
            }

            return -1;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            lock (_syncRoot)
            {
                foreach (KeyValuePair<string, DeviceEntry> pair in _devices)
                {
                    DisposeEntry(pair.Value);
                }

                _devices.Clear();
            }

            _enumerator.Dispose();
        }

        /// <summary>缓存里的一台设备。</summary>
        private sealed class DeviceEntry
        {
            public MMDevice Device;
            public AudioEndpointVolume Volume;
            public AudioEndpointVolumeNotificationDelegate NotificationHandler;
            public DeviceCategory Category;
            public int FormFactor;
            public string Name;
            public bool IsDefault;
        }
    }
}
