using System;
using System.Runtime.InteropServices;

namespace nvidiaProfileInspector.Native.NVAPI2
{
    public partial class NvapiDrsWrapper
    {
        internal const int MaxDsrFactors = 10;
        private const uint DlScaling = 2;

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct NV_DSR_SETTINGS
        {
            public uint version;
            public uint count;
            public IntPtr factors;
            public uint smoothness;
            public IntPtr resolutions;
            public uint flags;
            public uint reserved1;
            public uint reserved2;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate NvAPI_Status DISP_GetGDIPrimaryDisplayIdDelegate(out uint displayId);
        private readonly DISP_GetGDIPrimaryDisplayIdDelegate DISP_GetGDIPrimaryDisplayId;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate NvAPI_Status DISP_GetDsrSettingsDelegate(uint displayId, ref NV_DSR_SETTINGS settings, uint available);
        private readonly DISP_GetDsrSettingsDelegate DISP_GetDsrSettings;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate NvAPI_Status DISP_SetDsrSettingsDelegate(uint displayId, uint mode, ref NV_DSR_SETTINGS settings);
        private readonly DISP_SetDsrSettingsDelegate DISP_SetDsrSettings;

        public bool GetDsrDisplay(out uint displayId)
        {
            displayId = 0;
            return DISP_GetGDIPrimaryDisplayId != null && DISP_GetDsrSettings != null && DISP_SetDsrSettings != null &&
                   DISP_GetGDIPrimaryDisplayId(out displayId) == NvAPI_Status.NVAPI_OK;
        }

        public bool ReadDsrFactors(uint displayId, bool dlScaling, bool available, out uint[] factors, out uint smoothness, out bool supportsDl)
        {
            factors = new uint[MaxDsrFactors];
            smoothness = 0;
            supportsDl = false;
            var buffer = GCHandle.Alloc(factors, GCHandleType.Pinned);
            try
            {
                var settings = new NV_DSR_SETTINGS
                {
                    version = MAKE_NVAPI_VERSION<NV_DSR_SETTINGS>(4),
                    flags = dlScaling ? DlScaling : 0,
                    count = MaxDsrFactors,
                    factors = buffer.AddrOfPinnedObject()
                };
                if (DISP_GetDsrSettings(displayId, ref settings, available ? 1u : 0u) != NvAPI_Status.NVAPI_OK ||
                    settings.count > MaxDsrFactors || settings.smoothness > 100)
                    return false;

                Array.Resize(ref factors, (int)settings.count);
                smoothness = settings.smoothness;
                supportsDl = (settings.flags & 1) != 0;
                return true;
            }
            finally
            {
                buffer.Free();
            }
        }

        public bool SetDsrSettings(uint displayId, bool dlScaling, uint[] factors, uint smoothness, bool smoothnessOnly)
        {
            if (factors.Length > MaxDsrFactors || smoothness > 100)
                return false;

            var buffer = GCHandle.Alloc(factors, GCHandleType.Pinned);
            try
            {
                var settings = new NV_DSR_SETTINGS
                {
                    version = MAKE_NVAPI_VERSION<NV_DSR_SETTINGS>(4),
                    flags = dlScaling ? DlScaling : 0,
                    count = smoothnessOnly ? 0 : (uint)factors.Length,
                    factors = smoothnessOnly || factors.Length == 0 ? IntPtr.Zero : buffer.AddrOfPinnedObject(),
                    smoothness = smoothness
                };
                return DISP_SetDsrSettings(displayId, smoothnessOnly ? 2u : 1u, ref settings) == NvAPI_Status.NVAPI_OK;
            }
            finally
            {
                buffer.Free();
            }
        }
    }
}
