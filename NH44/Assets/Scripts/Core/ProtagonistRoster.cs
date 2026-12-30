using System;
using System.Collections.Generic;
using UnityEngine;

namespace NH44.Core
{
    [Serializable]
    public struct ProtagonistSlot
    {
        public string CharacterInternalId;
        public Vector3 LastWorldPosition;
        public bool IsUnlocked;
    }

    /// <summary>
    /// Manages switching between multiple playable protagonists using a single shared
    /// ThirdPersonMotor controller rather than duplicating character controllers.
    /// </summary>
    public sealed class ProtagonistRoster
    {
        private readonly List<ProtagonistSlot> _slots = new List<ProtagonistSlot>();
        public int ActiveIndex { get; private set; }

        public ProtagonistRoster()
        {
            _slots.Add(new ProtagonistSlot
            {
                CharacterInternalId = "char.npc_0",
                LastWorldPosition = new Vector3(0f, 0f, 750f),
                IsUnlocked = true
            });
        }

        public string ActiveCharacterId => _slots.Count > 0 ? _slots[ActiveIndex].CharacterInternalId : null;
        public IReadOnlyList<ProtagonistSlot> Slots => _slots;

        public void Register(ProtagonistSlot slot)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].CharacterInternalId == slot.CharacterInternalId)
                {
                    _slots[i] = slot;
                    return;
                }
            }
            _slots.Add(slot);
        }

        public bool TrySwitchTo(string characterInternalId, Vector3 currentPos, bool inLockedSequence, out string blockedReason)
        {
            if (inLockedSequence) { blockedReason = "switch_locked_in_sequence"; return false; }

            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].CharacterInternalId != characterInternalId) continue;
                if (!_slots[i].IsUnlocked) { blockedReason = "character_locked"; return false; }

                var prev = _slots[ActiveIndex];
                prev.LastWorldPosition = currentPos;
                _slots[ActiveIndex] = prev;
                ActiveIndex = i;
                blockedReason = null;
                return true;
            }
            blockedReason = "character_not_found";
            return false;
        }
    }
}
