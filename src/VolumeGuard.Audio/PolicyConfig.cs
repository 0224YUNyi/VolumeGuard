using System;
using System.Runtime.InteropServices;

namespace VolumeGuard.Audio
{
    /// <summary>
    /// Windows 没有公开的“设置默认音频设备”API，只能通过未公开的 IPolicyConfig COM 接口。
    /// 这个文件就是它的声明。方法顺序必须和系统接口一致，不能删减。
    /// </summary>
    internal static class PolicyConfig
    {
        [ComImport]
        [Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
        private class PolicyConfigClient
        {
        }

        [ComImport]
        [Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            int GetMixFormat(string pszDeviceName, IntPtr ppFormat);

            int GetDeviceFormat(string pszDeviceName, bool bDefault, IntPtr ppFormat);

            int ResetDeviceFormat(string pszDeviceName);

            int SetDeviceFormat(string pszDeviceName, IntPtr pEndpointFormat, IntPtr mixFormat);

            int GetProcessingPeriod(string pszDeviceName, bool bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);

            int SetProcessingPeriod(string pszDeviceName, IntPtr pmftPeriod);

            int GetShareMode(string pszDeviceName, IntPtr pMode);

            int SetShareMode(string pszDeviceName, IntPtr mode);

            int GetPropertyValue(string pszDeviceName, IntPtr key, IntPtr pv);

            int SetPropertyValue(string pszDeviceName, IntPtr key, IntPtr pv);

            int SetDefaultEndpoint(string pszDeviceName, int role);

            int SetEndpointVisibility(string pszDeviceName, bool bVisible);
        }

        /// <summary>
        /// 把指定设备设为系统默认输出设备（多媒体角色）。
        /// </summary>
        public static bool SetDefaultEndpoint(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId))
            {
                return false;
            }

            IPolicyConfig policy = null;
            try
            {
                policy = (IPolicyConfig)new PolicyConfigClient();
                int hr = policy.SetDefaultEndpoint(deviceId, 0);
                return hr == 0;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (policy != null)
                {
                    Marshal.ReleaseComObject(policy);
                }
            }
        }
    }
}
