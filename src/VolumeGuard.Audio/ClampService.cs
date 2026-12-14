using System;
using System.Collections.Generic;
using VolumeGuard.Core.Models;
using VolumeGuard.Core.Policy;

namespace VolumeGuard.Audio
{
    /// <summary>
    /// 音量被夹紧时传给界面的信息。
    /// </summary>
    public sealed class ClampedEventArgs : EventArgs
    {
        public string DeviceId { get; set; }

        /// <summary>拉回之前的音量（这就是“用户想调到的值”）。</summary>
        public float OriginalVolume { get; set; }

        /// <summary>实际写入的音量（上限）。</summary>
        public float ClampedVolume { get; set; }

        public DeviceCategory Category { get; set; }
    }

    /// <summary>
    /// 夹紧服务：监听所有设备的音量变化，超过上限就拉回。
    ///
    /// 关键点是“防重入”：
    /// 我们主动写音量时会再次触发音量变化通知，
    /// 如果不拦住，就会无限循环。所以写之前先记下“这个设备正在被我们改”，
    /// 收到通知时发现标记就直接跳过。
    /// </summary>
    public sealed class ClampService : IDisposable
    {
        private readonly IAudioDeviceService _audioService;

        /// <summary>
        /// 每次判断都重新取一份设置，保证界面刚改的上限立刻生效。
        /// 返回的是副本，避免后台线程和界面线程同时改同一个对象。
        /// </summary>
        private readonly Func<AppSettings> _settingsProvider;

        /// <summary>正在被我们写入的设备，避免自己触发自己。</summary>
        private readonly HashSet<string> _applying =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly object _syncRoot = new object();

        private bool _disposed;

        /// <summary>发生了一次夹紧（用于界面提示和日志）。</summary>
        public event EventHandler<ClampedEventArgs> Clamped;

        public ClampService(IAudioDeviceService audioService, Func<AppSettings> settingsProvider)
        {
            if (audioService == null)
            {
                throw new ArgumentNullException("audioService");
            }

            if (settingsProvider == null)
            {
                throw new ArgumentNullException("settingsProvider");
            }

            _audioService = audioService;
            _settingsProvider = settingsProvider;
            _audioService.VolumeChanged += OnVolumeChanged;
        }

        /// <summary>
        /// 把当前所有超过上限的设备立刻拉回。
        /// 启动时、暂停结束、修改上限后都可以调用。
        /// </summary>
        public void ClampAll()
        {
            foreach (AudioDeviceInfo device in _audioService.GetActiveDevices())
            {
                TryClamp(device.Id, device.Volume);
            }
        }

        private void OnVolumeChanged(object sender, VolumeChangedEventArgs e)
        {
            TryClamp(e.DeviceId, e.Volume);
        }

        private void TryClamp(string deviceId, float volume)
        {
            if (_disposed || deviceId == null)
            {
                return;
            }

            AppSettings settings = _settingsProvider();
            if (settings == null)
            {
                return;
            }

            // 按设备自己的上限夹紧：扬声器默认 60%，其余设备用“新设备默认上限”。
            DeviceCategory category = _audioService.GetCategory(deviceId);
            bool isSpeaker = category == DeviceCategory.Speakers;

            float target;
            if (!ClampPolicy.ShouldClamp(settings, deviceId, isSpeaker, volume, DateTime.UtcNow, out target))
            {
                return;
            }

            lock (_syncRoot)
            {
                if (_applying.Contains(deviceId))
                {
                    return;
                }

                _applying.Add(deviceId);
            }

            try
            {
                if (_audioService.SetVolume(deviceId, target))
                {
                    RaiseClamped(deviceId, volume, target, category);
                }
            }
            finally
            {
                lock (_syncRoot)
                {
                    _applying.Remove(deviceId);
                }
            }
        }

        private void RaiseClamped(string deviceId, float original, float clamped, DeviceCategory category)
        {
            EventHandler<ClampedEventArgs> handler = Clamped;
            if (handler != null)
            {
                handler(this, new ClampedEventArgs
                {
                    DeviceId = deviceId,
                    OriginalVolume = original,
                    ClampedVolume = clamped,
                    Category = category
                });
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _audioService.VolumeChanged -= OnVolumeChanged;
        }
    }
}
