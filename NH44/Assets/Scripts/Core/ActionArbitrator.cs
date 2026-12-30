using System;

namespace NH44.Core
{
    public struct ActionArbitrationContext
    {
        public float Health01;
        public float Energy01;
        public float Hunger01;
        public float Threat01;
        public float Anomaly01;
        public bool NavReachable;
        public bool HasTargetInteraction;
    }

    public struct ActionArbitrationResult
    {
        public uint ApprovedActionId;
        public uint RequestedActionId;
        public float ApprovedConfidence;
        public bool WasOverridden;
        public string Reason;
    }

    /// <summary>
    /// Deterministic validation layer sitting between the neural MLP output probabilities
    /// and NPC runtime state mutation. Prevents unconstrained neural outputs from causing
    /// invalid actions (e.g., attacking while incapacitated, navigating to unreachable points).
    /// </summary>
    public sealed class DeterministicActionArbitrator
    {
        // Action IDs matching nh44-sim/neural.blood
        public const uint ActIdle = 0;
        public const uint ActWalk = 1;
        public const uint ActWork = 2;
        public const uint ActRest = 3;
        public const uint ActEat = 4;
        public const uint ActInvestigate = 12;
        public const uint ActFlee = 13;
        public const uint ActHide = 14;
        public const uint ActDefend = 15;
        public const uint ActAttack = 16;
        public const uint ActExploreDungeon = 23;

        public ActionArbitrationResult Arbitrate(float[] actionProbs, in ActionArbitrationContext ctx)
        {
            if (actionProbs == null || actionProbs.Length == 0)
            {
                return Fallback(ActIdle, ActIdle, "empty_probabilities");
            }

            uint bestId = ActIdle;
            float bestProb = -1f;
            for (int i = 0; i < actionProbs.Length; i++)
            {
                float p = actionProbs[i];
                if (float.IsNaN(p) || float.IsInfinity(p)) continue;
                if (p > bestProb)
                {
                    bestProb = p;
                    bestId = (uint)i;
                }
            }

            if (bestProb < 0f)
                return Fallback(ActIdle, ActIdle, "invalid_nan_inf_outputs");

            // Hard safety overrides
            if (ctx.Health01 <= 0.15f && (bestId == ActAttack || bestId == ActExploreDungeon || bestId == ActInvestigate))
                return Override(ActFlee, bestId, bestProb, "low_health_flee_override");

            if (ctx.Threat01 >= 0.85f && (bestId == ActWork || bestId == ActEat || bestId == ActRest))
                return Override(ActFlee, bestId, bestProb, "critical_threat_override");

            // Precondition validation
            if (!ctx.NavReachable && (bestId == ActWalk || bestId == ActFlee || bestId == ActInvestigate || bestId == ActExploreDungeon))
                return Override(ActHide, bestId, bestProb, "nav_unreachable_fallback");

            if (ctx.Energy01 <= 0.08f && (bestId == ActWork || bestId == ActAttack))
                return Override(ActRest, bestId, bestProb, "exhaustion_rest_override");

            return new ActionArbitrationResult
            {
                ApprovedActionId = bestId,
                RequestedActionId = bestId,
                ApprovedConfidence = Math.Clamp(bestProb, 0f, 1f),
                WasOverridden = false,
                Reason = "approved"
            };
        }

        private static ActionArbitrationResult Fallback(uint approved, uint requested, string reason)
        {
            return new ActionArbitrationResult
            {
                ApprovedActionId = approved,
                RequestedActionId = requested,
                ApprovedConfidence = 0f,
                WasOverridden = true,
                Reason = reason
            };
        }

        private static ActionArbitrationResult Override(uint approved, uint requested, float prob, string reason)
        {
            return new ActionArbitrationResult
            {
                ApprovedActionId = approved,
                RequestedActionId = requested,
                ApprovedConfidence = Math.Clamp(prob, 0f, 1f),
                WasOverridden = true,
                Reason = reason
            };
        }
    }
}
