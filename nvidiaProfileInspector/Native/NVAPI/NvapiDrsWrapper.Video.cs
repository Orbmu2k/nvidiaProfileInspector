using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace nvidiaProfileInspector.Native.NVAPI2
{
    public partial class NvapiDrsWrapper
    {
        private const uint VideoSuperResolution = 29;

        [StructLayout(LayoutKind.Explicit, Size = 128)]
        private struct VideoState
        {
            [FieldOffset(0)] public uint Version;
            [FieldOffset(4)] public uint SettingId;
            [FieldOffset(16)] public uint Enabled;
            [FieldOffset(44)] public uint Value;
        }

        [StructLayout(LayoutKind.Explicit, Size = 64)]
        private struct VideoStateUpdate
        {
            [FieldOffset(0)] public uint Version;
            [FieldOffset(4)] public uint SettingId;
            [FieldOffset(16)] public uint Enable;
            [FieldOffset(20)] public uint Value;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate NvAPI_Status EnumNvidiaDisplayHandleDelegate(uint index, out IntPtr display);
        private readonly EnumNvidiaDisplayHandleDelegate EnumNvidiaDisplayHandle;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate NvAPI_Status GetAssociatedNvidiaDisplayNameDelegate(IntPtr display, StringBuilder name);
        private readonly GetAssociatedNvidiaDisplayNameDelegate GetAssociatedNvidiaDisplayName;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate NvAPI_Status GetVideoStateExDelegate(IntPtr display, ref VideoState state);
        private readonly GetVideoStateExDelegate GetVideoStateEx;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate NvAPI_Status SetVideoStateExDelegate(IntPtr display, ref VideoStateUpdate state);
        private readonly SetVideoStateExDelegate SetVideoStateEx;

        public IEnumerable<(IntPtr Handle, string Name)> GetDisplays()
        {
            if (EnumNvidiaDisplayHandle == null || GetAssociatedNvidiaDisplayName == null)
                yield break;

            var name = new StringBuilder(64);
            for (uint i = 0; EnumNvidiaDisplayHandle(i, out var display) == NvAPI_Status.NVAPI_OK; i++)
            {
                if (GetAssociatedNvidiaDisplayName(display, name) == NvAPI_Status.NVAPI_OK)
                    yield return (display, name.ToString());
            }
        }

        public uint? GetVideoSuperResolution(IntPtr display)
        {
            var state = new VideoState
            {
                Version = MAKE_NVAPI_VERSION<VideoState>(1),
                SettingId = VideoSuperResolution
            };

            if (SetVideoStateEx == null || GetVideoStateEx?.Invoke(display, ref state) != NvAPI_Status.NVAPI_OK)
                return null;

            return state.Enabled == 0 ? 0 : state.Value;
        }

        public NvAPI_Status SetVideoSuperResolution(IntPtr display, uint quality)
        {
            var state = new VideoStateUpdate
            {
                Version = MAKE_NVAPI_VERSION<VideoStateUpdate>(1),
                SettingId = VideoSuperResolution,
                Enable = quality == 0 ? 0u : 1u,
                Value = quality
            };

            return SetVideoStateEx(display, ref state);
        }
    }
}
