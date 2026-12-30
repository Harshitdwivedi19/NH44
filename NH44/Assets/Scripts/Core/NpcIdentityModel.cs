using System;
using System.Collections.Generic;

namespace NH44.Core
{
    public struct NpcMemoryEntry
    {
        public string EventTag;
        public string EntityId;
        public uint Day;
        public float Importance01;
    }

    /// <summary>
    /// Persistent NPC identity model with bounded short-term and long-term memory
    /// so world history never grows unbounded per citizen.
    /// </summary>
    [Serializable]
    public sealed class NpcIdentityRecord
    {
        public const int MaxShortTermMemories = 8;
        public const int MaxLongTermMemories = 12;

        public string PersistentId;
        public string DisplayName;
        public string OccupationId;
        public string ResidenceLocationId;
        public string WorkplaceLocationId;
        public string FactionId;
        public float Courage01 = 0.5f;
        public float Curiosity01 = 0.5f;
        public float Empathy01 = 0.5f;
        public string CurrentGoalId = "goal.routine";

        private readonly List<NpcMemoryEntry> _shortTerm = new List<NpcMemoryEntry>(MaxShortTermMemories);
        private readonly List<NpcMemoryEntry> _longTerm = new List<NpcMemoryEntry>(MaxLongTermMemories);

        public IReadOnlyList<NpcMemoryEntry> ShortTermMemories => _shortTerm;
        public IReadOnlyList<NpcMemoryEntry> LongTermMemories => _longTerm;

        public void RecordMemory(NpcMemoryEntry entry)
        {
            if (_shortTerm.Count >= MaxShortTermMemories)
                _shortTerm.RemoveAt(0);
            _shortTerm.Add(entry);

            if (entry.Importance01 >= 0.75f)
            {
                if (_longTerm.Count >= MaxLongTermMemories)
                    _longTerm.RemoveAt(0);
                _longTerm.Add(entry);
            }
        }
    }
}
