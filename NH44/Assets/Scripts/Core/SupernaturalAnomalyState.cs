using System;
using UnityEngine;

namespace NH44.Core
{
    public enum AnomalyContainmentState
    {
        Dormant = 0,
        Active = 1,
        Surging = 2,
        Stabilized = 3
    }

    /// <summary>
    /// Original supernatural anomaly state model contrasting with ordinary Meridian Corridor life.
    /// Tracks energy intensity, stability, and environmental influence radius using immutable IDs.
    /// </summary>
    [Serializable]
    public sealed class SupernaturalAnomalyState
    {
        public string AnomalyInternalId;
        public string RegionInternalId;
        public AnomalyContainmentState State = AnomalyContainmentState.Active;
        public float Intensity01 = 0.5f;
        public float Stability01 = 0.7f;
        public float InfluenceRadiusM = 45f;

        public void ApplyWorldSurge(float magicSurge01)
        {
            float clamped = Mathf.Clamp01(magicSurge01);
            Intensity01 = Mathf.Clamp01(0.35f + clamped * 0.65f);
            if (State == AnomalyContainmentState.Stabilized) return;
            State = Intensity01 >= 0.8f ? AnomalyContainmentState.Surging : AnomalyContainmentState.Active;
        }

        public float SampleExposure(float distanceM)
        {
            if (InfluenceRadiusM <= 0.01f || distanceM >= InfluenceRadiusM) return 0f;
            float falloff = 1f - (distanceM / InfluenceRadiusM);
            return Mathf.Clamp01(falloff * Intensity01);
        }
    }
}
