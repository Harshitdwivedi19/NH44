using System.Collections.Generic;

namespace NH44.Core
{
    /// <summary>
    /// Deterministic PRNG and manual-override store for procedural district generation
    /// so authored landmarks always supersede generated defaults.
    /// </summary>
    public sealed class DeterministicDistrictSeed
    {
        private ulong _state;
        private readonly Dictionary<string, string> _manualOverrides = new Dictionary<string, string>();

        public DeterministicDistrictSeed(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        }

        public ulong NextU64()
        {
            ulong z = (_state += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public float NextFloat01() => (NextU64() >> 40) * (1.0f / 16777216.0f);

        public void SetOverride(string slotKey, string assetInternalId)
        {
            if (!string.IsNullOrEmpty(slotKey))
                _manualOverrides[slotKey] = assetInternalId;
        }

        public bool TryGetOverride(string slotKey, out string assetInternalId)
        {
            return _manualOverrides.TryGetValue(slotKey, out assetInternalId);
        }
    }
}
