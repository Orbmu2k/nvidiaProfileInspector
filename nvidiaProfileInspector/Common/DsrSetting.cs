namespace nvidiaProfileInspector.Common
{
    using nvidiaProfileInspector.Common.Meta;
    using nvidiaProfileInspector.Native.NVAPI2;
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    internal sealed class DsrSetting : SettingItem
    {
        private const string Off = "Off";
        private const string On = "On";
        private static readonly string[] CustomFactors =
        {
            "1.21x", "1.44x", "1.69x", "1.96x", "2.56x", "2.89x", "3.24x", "3.61x", "5.76x", "6.25x", "9.00x"
        };
        private const uint Smoothness = 0;
        private const uint Custom = 1;
        private readonly uint _displayId;
        private readonly uint _factor;
        private readonly bool _dl;
        private uint _originalCustomFactor;

        public List<SettingValue<string>> Values { get; }
        public string DefaultValue => _factor == Smoothness ? "33%" : Off;
        public string Description => _factor == Smoothness
            ? "Adjusts the smoothing filter for enabled DSR resolutions."
            : _factor == Custom
                ? "Select a legacy factor or type a value such as 1.44x. Separate multiple values with spaces. Select Off to remove this entry."
                : _dl
                    ? "Uses DLDSR to downsample the higher resolution. Enabling this factor turns off its legacy equivalent."
                    : "Uses legacy DSR to downsample the higher resolution. Select the new resolution in your game.";

        private DsrSetting(uint displayId, uint factor, string name, string value, IEnumerable<string> options, bool dl = false)
        {
            _displayId = displayId;
            _factor = factor;
            _dl = dl;
            SettingId = (dl ? 0xFFFD0000 : 0xFFFE0000) | factor;
            SettingText = "DSR - " + name;
            GroupName = "05 - Upscaling and Frame Generation";
            AlternateNames = dl ? "DLDSR, Deep Learning Dynamic Super Resolution" : "Dynamic Super Resolution";
            SettingType = NVDRS_SETTING_TYPE.NVDRS_WSTRING_TYPE;
            IsStringValue = true;
            Values = options.Select(text => new SettingValue<string>(SettingMetaSource.CustomSettings)
            {
                Value = text,
                ValueName = text
            }).ToList();
            ValueText = ValueRaw = value;
            State = value == DefaultValue ? SettingState.NotAssiged : SettingState.UserdefinedSetting;
        }

        public bool ConflictsWith(DsrSetting other)
        {
            return _factor > Custom && _factor == other._factor && _dl != other._dl;
        }

        private static string FormatFactor(uint factor)
        {
            var scale = factor / 10000.0;
            return FormattableString.Invariant($"{scale * scale:F2}x");
        }

        private static string FormatCustomFactor(uint factor)
        {
            var scale = factor / 10000.0;
            var value = Math.Round(scale * scale, 4);
            for (int digits = 2; digits < 4; digits++)
            {
                var rounded = Math.Round(value, digits);
                if (Math.Round(Math.Sqrt(rounded) * 10000) == factor)
                    return rounded.ToString("0.00##", CultureInfo.InvariantCulture) + "x";
            }
            return value.ToString("0.00##", CultureInfo.InvariantCulture) + "x";
        }

        public static IEnumerable<DsrSetting> GetSettings()
        {
            var state = DsrState.Read();
            if (state == null)
                yield break;

            foreach (var factor in state.AvailableDl)
                yield return new DsrSetting(state.DisplayId, factor, "DL scaling - " + FormatFactor(factor),
                    state.DlFactors.Contains(factor) ? On : Off, new[] { Off, On }, true);

            foreach (var factor in state.Available)
                yield return new DsrSetting(state.DisplayId, factor, "Legacy scaling - " + FormatFactor(factor),
                    state.Factors.Contains(factor) ? On : Off, new[] { Off, On });

            var custom = state.Factors.Except(state.Available).OrderBy(f => f).ToList();
            if (state.Factors.Length + state.DlFactors.Length < NvapiDrsWrapper.MaxDsrFactors)
                custom.Add(0);

            for (int i = 0; i < custom.Count; i++)
            {
                var factor = custom[i];
                var value = factor == 0 ? Off : FormatCustomFactor(factor);
                var used = custom.Where(f => f != 0 && f != factor).Select(FormatCustomFactor);
                var options = new[] { Off }.Concat(CustomFactors.Except(used)).Union(new[] { value });
                yield return new DsrSetting(state.DisplayId, Custom, $"Legacy scaling - Custom {i + 1}", value, options)
                {
                    SettingId = 0xFFFE0001 + (uint)i,
                    _originalCustomFactor = factor
                };
            }

            yield return new DsrSetting(state.DisplayId, Smoothness, "Smoothness", $"{state.Smoothness}%",
                Enumerable.Range(0, 101).Select(i => $"{i}%"));
        }

        private static bool TryParseCustom(string text, out HashSet<uint> factors)
        {
            factors = new HashSet<uint>();
            if (string.Equals(text, Off, StringComparison.OrdinalIgnoreCase))
                return true;

            foreach (var token in (text ?? "").Split(new[] { ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var number = token.EndsWith("x", StringComparison.OrdinalIgnoreCase) ? token.Substring(0, token.Length - 1) : token;
                if (!double.TryParse(number.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                    || !(value > 1 && value <= 16))
                    return false;

                var factor = (uint)Math.Round(Math.Sqrt(value) * 10000);
                if (factor <= 10000 || !factors.Add(factor))
                    return false;
            }
            return factors.Count > 0 && factors.Count <= NvapiDrsWrapper.MaxDsrFactors;
        }

        public bool Validate(string text, out string error)
        {
            error = null;
            if (_factor == Custom)
            {
                if (!TryParseCustom(text, out _))
                    error = "Enter Off or unique factors above 1x and up to 16x, separated by spaces.";
            }
            else if (!Values.Any(v => v.Value == text))
                error = "Select a value from the list.";

            return error == null;
        }

        public static bool Apply(Dictionary<DsrSetting, string> changes, out string error)
        {
            error = "Could not read DSR settings. Refresh the global profile.";
            var state = DsrState.Read();
            if (state == null || changes.Keys.Any(s => s._displayId != state.DisplayId))
                return false;

            var legacy = new HashSet<uint>(state.Factors);
            var dl = new HashSet<uint>(state.DlFactors);
            var smoothness = state.Smoothness;
            foreach (var setting in changes.Keys.Where(s => s._originalCustomFactor != 0))
                legacy.Remove(setting._originalCustomFactor);

            foreach (var change in changes)
            {
                if (!change.Key.Validate(change.Value, out error))
                    return false;

                var factor = change.Key._factor;
                if (factor == Smoothness)
                    smoothness = uint.Parse(change.Value.TrimEnd('%'), CultureInfo.InvariantCulture);
                else if (factor == Custom)
                {
                    TryParseCustom(change.Value, out var custom);
                    var presets = state.Available.Union(state.AvailableDl).Select(FormatFactor);
                    if (custom.Select(FormatFactor).Intersect(presets).Any())
                    {
                        error = "Use the individual DSR dropdowns for standard factors.";
                        return false;
                    }
                    if (custom.Overlaps(legacy))
                    {
                        error = "This custom factor is already enabled.";
                        return false;
                    }
                    legacy.UnionWith(custom);
                }
                else
                {
                    var target = change.Key._dl ? dl : legacy;
                    var other = change.Key._dl ? legacy : dl;
                    if (change.Value == On)
                    {
                        other.Remove(factor);
                        target.Add(factor);
                    }
                    else
                        target.Remove(factor);
                }
            }

            if (legacy.Count + dl.Count > NvapiDrsWrapper.MaxDsrFactors)
            {
                error = "Select up to 10 DSR factors.";
                return false;
            }
            if (legacy.Count + dl.Count == 0 && smoothness != state.Smoothness)
            {
                error = "Enable a DSR factor to adjust smoothness.";
                return false;
            }

            error = "The driver did not apply the requested DSR settings. Refresh to check the current values.";
            return state.Apply(legacy, dl, smoothness);
        }
    }
}
