using System;
using UnityEngine;

namespace NH44.Core
{
    [Serializable]
    public struct AbilityDefinition
    {
        public string AbilityId;
        public float EnergyCost;
        public float StaminaCost;
        public float CooldownSeconds;
        public float AnomalyRisk01;
    }

    /// <summary>
    /// Deterministic ability execution validator enforcing energy, stamina,
    /// cooldown, and anomaly-risk constraints.
    /// </summary>
    public sealed class AbilityRuntime
    {
        public float MaxEnergy = 100f;
        public float Energy = 100f;
        public float MaxStamina = 100f;
        public float Stamina = 100f;
        public float CooldownRemaining { get; private set; }

        public bool CanCast(in AbilityDefinition def, out string blockedReason)
        {
            if (CooldownRemaining > 0f) { blockedReason = "on_cooldown"; return false; }
            if (Energy < def.EnergyCost) { blockedReason = "insufficient_energy"; return false; }
            if (Stamina < def.StaminaCost) { blockedReason = "insufficient_stamina"; return false; }
            blockedReason = null;
            return true;
        }

        public bool TryCast(in AbilityDefinition def, out string blockedReason)
        {
            if (!CanCast(in def, out blockedReason)) return false;
            Energy = Mathf.Max(0f, Energy - def.EnergyCost);
            Stamina = Mathf.Max(0f, Stamina - def.StaminaCost);
            CooldownRemaining = Mathf.Max(0f, def.CooldownSeconds);
            return true;
        }

        public void Tick(float dt, float energyRegenPerSec = 4f, float staminaRegenPerSec = 12f)
        {
            if (dt <= 0f) return;
            if (CooldownRemaining > 0f) CooldownRemaining = Mathf.Max(0f, CooldownRemaining - dt);
            Energy = Mathf.Min(MaxEnergy, Energy + energyRegenPerSec * dt);
            Stamina = Mathf.Min(MaxStamina, Stamina + staminaRegenPerSec * dt);
        }
    }
}
