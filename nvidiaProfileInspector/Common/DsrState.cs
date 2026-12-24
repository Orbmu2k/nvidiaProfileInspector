namespace nvidiaProfileInspector.Common
{
    using nvidiaProfileInspector.Native.NVAPI2;
    using System;
    using System.Collections.Generic;
    using System.Linq;

    internal sealed class DsrState
    {
        public uint DisplayId;
        public uint[] Available;
        public uint[] AvailableDl = Array.Empty<uint>();
        public uint[] Factors;
        public uint[] DlFactors = Array.Empty<uint>();
        public uint Smoothness;

        public static DsrState Read()
        {
            var api = NvapiDrsWrapper.Instance;
            var state = new DsrState();
            if (!api.GetDsrDisplay(out state.DisplayId) ||
                !api.ReadDsrFactors(state.DisplayId, false, true, out state.Available, out _, out var supportsDl) ||
                state.Available.Length == 0 ||
                !api.ReadDsrFactors(state.DisplayId, false, false, out state.Factors, out state.Smoothness, out _))
                return null;

            if (supportsDl)
            {
                if (!api.ReadDsrFactors(state.DisplayId, true, true, out state.AvailableDl, out _, out _) ||
                    !api.ReadDsrFactors(state.DisplayId, true, false, out state.DlFactors, out var smoothness, out _))
                    return null;

                if (state.DlFactors.Length > 0 && state.Factors.Length == 0)
                    state.Smoothness = smoothness;
            }
            return state;
        }

        public bool Apply(HashSet<uint> legacy, HashSet<uint> dl, uint smoothness)
        {
            if (legacy.Overlaps(dl) || dl.Except(AvailableDl).Any())
                return false;

            var written = WriteFactors(legacy, dl, smoothness);
            var current = Read();
            if (current == null || current.DisplayId != DisplayId)
                return false;

            if (written && legacy.SetEquals(current.Factors) && dl.SetEquals(current.DlFactors) &&
                (legacy.Count + dl.Count == 0 || current.Smoothness == smoothness))
                return true;

            current.WriteFactors(new HashSet<uint>(Factors), new HashSet<uint>(DlFactors), Smoothness);
            return false;
        }

        private bool WriteFactors(HashSet<uint> legacy, HashSet<uint> dl, uint smoothness)
        {
            var api = NvapiDrsWrapper.Instance;
            var legacyChanged = !legacy.SetEquals(Factors);
            var dlChanged = !dl.SetEquals(DlFactors);
            var smoothnessChanged = smoothness != Smoothness;

            if (legacy.Overlaps(DlFactors) && dl.Overlaps(Factors))
            {
                var remaining = Factors.Where(f => !dl.Contains(f)).ToArray();
                if (!api.SetDsrSettings(DisplayId, false, remaining, Smoothness, false))
                    return false;
            }

            bool Write(bool useDl)
            {
                var factors = useDl ? dl : legacy;
                var changed = useDl ? dlChanged : legacyChanged;
                if (!changed && (!smoothnessChanged || factors.Count == 0))
                    return true;

                return api.SetDsrSettings(DisplayId, useDl, factors.OrderBy(f => f).ToArray(), smoothness, !changed);
            }

            var dlFirst = legacy.Overlaps(DlFactors);
            return Write(dlFirst) && Write(!dlFirst);
        }
    }
}
