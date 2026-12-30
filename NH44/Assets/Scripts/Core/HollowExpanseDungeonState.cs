using System;
using System.Collections.Generic;

namespace NH44.Core
{
    public enum EncounterStage
    {
        Locked = 0,
        Discovered = 1,
        InProgress = 2,
        Cleared = 3
    }

    /// <summary>
    /// Persistent progression state for underground supernatural structures
    /// (The Hollow Expanse / The Aether Vault) keyed by immutable entity IDs.
    /// </summary>
    [Serializable]
    public sealed class HollowExpanseDungeonState
    {
        public string DungeonInternalId = "region.hollow_expanse";
        public EncounterStage BossStage = EncounterStage.Locked;
        public List<string> DiscoveredEntrances = new List<string>();
        public List<string> ClearedChambers = new List<string>();
        public List<string> ActivatedVaultNodes = new List<string>();

        public void DiscoverEntrance(string entranceId)
        {
            if (!string.IsNullOrEmpty(entranceId) && !DiscoveredEntrances.Contains(entranceId))
                DiscoveredEntrances.Add(entranceId);
            if (BossStage == EncounterStage.Locked && DiscoveredEntrances.Count > 0)
                BossStage = EncounterStage.Discovered;
        }

        public void MarkChamberCleared(string chamberId)
        {
            if (!string.IsNullOrEmpty(chamberId) && !ClearedChambers.Contains(chamberId))
                ClearedChambers.Add(chamberId);
        }

        public void ActivateVaultNode(string nodeId)
        {
            if (!string.IsNullOrEmpty(nodeId) && !ActivatedVaultNodes.Contains(nodeId))
                ActivatedVaultNodes.Add(nodeId);
        }
    }
}
