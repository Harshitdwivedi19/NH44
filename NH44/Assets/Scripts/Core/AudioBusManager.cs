using System;
using UnityEngine;

namespace NH44.Core
{
    public enum AudioBus
    {
        Master = 0,
        Music = 1,
        Dialogue = 2,
        Environment = 3,
        Vehicles = 4,
        Gameplay = 5,
        Interface = 6
    }

    /// <summary>
    /// Independent volume bus controller matching NH44's seven-bus audio architecture.
    /// </summary>
    public sealed class AudioBusManager
    {
        private readonly float[] _busVolumes = { 1f, 0.7f, 1f, 0.85f, 0.8f, 0.9f, 0.75f };

        public float GetVolume(AudioBus bus)
        {
            int idx = (int)bus;
            return (idx >= 0 && idx < _busVolumes.Length) ? _busVolumes[idx] : 1f;
        }

        public void SetVolume(AudioBus bus, float linear01)
        {
            int idx = (int)bus;
            if (idx < 0 || idx >= _busVolumes.Length) return;
            _busVolumes[idx] = Mathf.Clamp01(linear01);
            if (bus == AudioBus.Master)
                AudioListener.volume = _busVolumes[idx];
        }

        public float GetEffectiveGain(AudioBus bus)
        {
            if (bus == AudioBus.Master) return _busVolumes[0];
            return _busVolumes[0] * GetVolume(bus);
        }
    }
}
