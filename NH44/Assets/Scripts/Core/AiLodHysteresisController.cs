namespace NH44.Core
{
    public enum AiLodTier
    {
        Tier0FullNeural = 0,
        Tier1ReducedNeural = 1,
        Tier2SimplifiedNav = 2,
        Tier3AbstractSchedule = 3
    }

    /// <summary>
    /// Selects NPC AI LOD tier with hysteresis margins to prevent rapid tier thrashing
    /// at distance boundaries. Narrative/combat importance always forces Tier 0.
    /// </summary>
    public sealed class AiLodHysteresisController
    {
        public float Tier0MaxM = 25f;
        public float Tier1MaxM = 100f;
        public float Tier2MaxM = 300f;
        public float HysteresisM = 6f;

        public AiLodTier Evaluate(AiLodTier currentTier, float distanceM, bool isNarrativeOrCombatImportant)
        {
            if (isNarrativeOrCombatImportant)
                return AiLodTier.Tier0FullNeural;

            float t0Exit = currentTier == AiLodTier.Tier0FullNeural ? Tier0MaxM + HysteresisM : Tier0MaxM;
            float t1Exit = currentTier == AiLodTier.Tier1ReducedNeural ? Tier1MaxM + HysteresisM : Tier1MaxM;
            float t2Exit = currentTier == AiLodTier.Tier2SimplifiedNav ? Tier2MaxM + HysteresisM : Tier2MaxM;

            if (distanceM <= t0Exit) return AiLodTier.Tier0FullNeural;
            if (distanceM <= t1Exit) return AiLodTier.Tier1ReducedNeural;
            if (distanceM <= t2Exit) return AiLodTier.Tier2SimplifiedNav;
            return AiLodTier.Tier3AbstractSchedule;
        }
    }
}
