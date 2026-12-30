namespace NH44.Core
{
    public struct AiDebugSnapshot
    {
        public string NpcId;
        public string DisplayName;
        public AiLodTier LodTier;
        public string ActiveGoalId;
        public uint ApprovedActionId;
        public uint RequestedActionId;
        public bool WasOverridden;
        public string DecisionReason;
        public double InferenceUs;
        public int ShortTermMemoryCount;
        public int LongTermMemoryCount;

        public string FormatOneLine()
        {
            string ovr = WasOverridden ? $" [OVR:{RequestedActionId}->{ApprovedActionId} {DecisionReason}]" : "";
            return $"[{NpcId}/{DisplayName}] Tier={(int)LodTier} Goal={ActiveGoalId} Act={ApprovedActionId}{ovr} Inf={InferenceUs:F1}us Mem={ShortTermMemoryCount}/{LongTermMemoryCount}";
        }
    }
}
