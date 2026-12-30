using System;
using System.Collections.Generic;

namespace NH44.Core
{
    public enum QuestStatus
    {
        Inactive = 0,
        Active = 1,
        Completed = 2,
        Failed = 3,
        Recovered = 4
    }

    [Serializable]
    public struct QuestObjectiveState
    {
        public string ObjectiveId;
        public bool IsOptional;
        public bool IsComplete;
    }

    /// <summary>
    /// Softlock-safe quest progression record keyed by immutable entity IDs.
    /// Supports recovery transitions when an NPC or world object becomes unavailable.
    /// </summary>
    [Serializable]
    public sealed class QuestGraphState
    {
        public string QuestInternalId;
        public bool IsMainQuest;
        public QuestStatus Status = QuestStatus.Inactive;
        public string ActiveBranchId = "default";
        public List<QuestObjectiveState> Objectives = new List<QuestObjectiveState>();

        public void Activate(string branchId = "default")
        {
            if (Status == QuestStatus.Inactive || Status == QuestStatus.Failed)
            {
                Status = QuestStatus.Active;
                ActiveBranchId = string.IsNullOrEmpty(branchId) ? "default" : branchId;
            }
        }

        public bool CompleteObjective(string objectiveId)
        {
            for (int i = 0; i < Objectives.Count; i++)
            {
                if (Objectives[i].ObjectiveId != objectiveId) continue;
                var obj = Objectives[i];
                obj.IsComplete = true;
                Objectives[i] = obj;
                EvaluateCompletion();
                return true;
            }
            return false;
        }

        public void RecoverToBranch(string fallbackBranchId)
        {
            if (Status == QuestStatus.Failed || Status == QuestStatus.Active)
            {
                ActiveBranchId = string.IsNullOrEmpty(fallbackBranchId) ? "recovery" : fallbackBranchId;
                Status = QuestStatus.Recovered;
            }
        }

        private void EvaluateCompletion()
        {
            for (int i = 0; i < Objectives.Count; i++)
            {
                if (!Objectives[i].IsOptional && !Objectives[i].IsComplete)
                    return;
            }
            if (Objectives.Count > 0)
                Status = QuestStatus.Completed;
        }
    }
}
