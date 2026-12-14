using System;
using System.Collections.Generic;
using VolumeGuard.Core.Models;

namespace VolumeGuard.Audio
{
    /// <summary>
    /// 音频设备服务的接口。
    ///
    /// 为什么要抽接口：夹紧逻辑（ClampService）只关心“有哪些设备、音量多少、写回多少”，
    /// 不关心背后是不是真的声卡。抽出接口之后，单元测试可以塞一个假实现进去，
    /// 不需要真的插耳机也能验证夹紧逻辑。
    /// </summary>
    public interface IAudioDeviceService
    {
        /// <summary>取所有活动设备的快照。</summary>
        IList<AudioDeviceInfo> GetActiveDevices();

        /// <summary>取某个设备自动识别出来的类别。</summary>
        DeviceCategory GetCategory(string deviceId);

        /// <summary>把某个设备的音量设置为指定值（0.0 到 1.0）。</summary>
        bool SetVolume(string deviceId, float volume);

        /// <summary>任意设备的音量发生变化时触发。</summary>
        event EventHandler<VolumeChangedEventArgs> VolumeChanged;
    }
}
