using System;
using System.Collections.Generic;

namespace NH44.Core
{
    public enum WorldEventKind
    {
        MarketFair = 0,
        TollCongestion = 1,
        MonsoonSurge = 2,
        AnomalyBloom = 3,
        TechEnclaveOpening = 4
    }

    [Serializable]
    public struct ActiveWorldEvent
    {
        public string EventId;
        public WorldEventKind Kind;
        public string RegionInternalId;
        public float RemainingMinutes;
        public float Severity01;
    }

    /// <summary>
    /// Deterministic scheduler managing regional dynamic world events with bounded duration.
    /// </summary>
    public sealed class WorldEventScheduler
    {
        private readonly List<ActiveWorldEvent> _active = new List<ActiveWorldEvent>();
        public IReadOnlyList<ActiveWorldEvent> ActiveEvents => _active;

        public void Trigger(ActiveWorldEvent evt)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].EventId == evt.EventId)
                {
                    _active[i] = evt;
                    return;
                }
            }
            _active.Add(evt);
        }

        public void AdvanceMinutes(float deltaMinutes)
        {
            if (deltaMinutes <= 0f) return;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                e.RemainingMinutes -= deltaMinutes;
                if (e.RemainingMinutes <= 0f)
                    _active.RemoveAt(i);
                else
                    _active[i] = e;
            }
        }
    }
}
