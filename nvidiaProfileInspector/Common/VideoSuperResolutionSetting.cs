namespace nvidiaProfileInspector.Common
{
    using nvidiaProfileInspector.Common.Meta;
    using nvidiaProfileInspector.Native.NVAPI2;
    using System;
    using System.Collections.Generic;
    using System.Linq;

    internal sealed class VideoSuperResolutionSetting : SettingItem
    {
        private readonly IntPtr _display;

        public static readonly List<SettingValue<uint>> Values = Enumerable.Range(0, 5)
            .Select(level => new SettingValue<uint>(SettingMetaSource.CustomSettings)
            {
                Value = (uint)level,
                ValueName = level == 0 ? "Off" : $"Quality {level}"
            }).ToList();

        private VideoSuperResolutionSetting(IntPtr display, uint number, uint quality)
        {
            _display = display;
            SettingId = 0xFFFF0000 | number;
            SettingText = $"RTX Video Super Resolution (Display {number})";
            GroupName = "05 - Upscaling and Frame Generation";
            AlternateNames = "RTX VSR";
            SettingType = NVDRS_SETTING_TYPE.NVDRS_DWORD_TYPE;
            ValueRaw = $"0x{quality:X8}";
            ValueText = Values.FirstOrDefault(v => v.Value == quality)?.ValueName ?? ValueRaw;
            State = quality == 0 ? SettingState.NotAssiged : SettingState.UserdefinedSetting;
        }

        public static IEnumerable<VideoSuperResolutionSetting> GetSettings()
        {
            var api = NvapiDrsWrapper.Instance;
            foreach (var display in api.GetDisplays())
            {
                var quality = api.GetVideoSuperResolution(display.Handle);
                if (quality.HasValue && uint.TryParse(display.Name.Replace(@"\\.\DISPLAY", ""), out var number))
                    yield return new VideoSuperResolutionSetting(display.Handle, number, quality.Value);
            }
        }

        public bool Apply(string text)
        {
            var value = Values.FirstOrDefault(v => v.ValueName == text);
            return value != null && NvapiDrsWrapper.Instance.SetVideoSuperResolution(_display, value.Value) == NvAPI_Status.NVAPI_OK;
        }
    }
}
