using System;
using System.Collections.Generic;
using UnityEngine;

namespace NH44.Core
{
    /// <summary>
    /// Tracks Meridian Credit (MC) balance and faction reputation deltas with safe bounds.
    /// </summary>
    [Serializable]
    public sealed class EconomyLedger
    {
        public long BalanceMc { get; private set; }
        private readonly Dictionary<string, float> _factionReputation = new Dictionary<string, float>();

        public EconomyLedger(long startingBalanceMc = 0)
        {
            BalanceMc = Math.Max(0L, startingBalanceMc);
        }

        public bool TrySpend(long amountMc, out string error)
        {
            if (amountMc < 0) { error = "negative_amount"; return false; }
            if (BalanceMc < amountMc) { error = "insufficient_funds"; return false; }
            BalanceMc -= amountMc;
            error = null;
            return true;
        }

        public void Deposit(long amountMc)
        {
            if (amountMc > 0) BalanceMc += amountMc;
        }

        public float GetReputation(string factionInternalId)
        {
            if (string.IsNullOrEmpty(factionInternalId)) return 0f;
            return _factionReputation.TryGetValue(factionInternalId, out float val) ? val : 0f;
        }

        public void AdjustReputation(string factionInternalId, float delta)
        {
            if (string.IsNullOrEmpty(factionInternalId)) return;
            float next = Mathf.Clamp(GetReputation(factionInternalId) + delta, -100f, 100f);
            _factionReputation[factionInternalId] = next;
        }
    }
}
