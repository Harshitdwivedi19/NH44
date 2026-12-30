namespace NH44.Core
{
    public struct ScheduledIntent
    {
        public string ActivityTag;
        public string TargetLocationId;
        public bool PrefersIndoorShelter;
    }

    /// <summary>
    /// Deterministic daily routine resolver integrating world clock and weather state.
    /// </summary>
    public static class NpcScheduleResolver
    {
        public static ScheduledIntent Resolve(NpcIdentityRecord npc, float minuteOfDay, uint weatherId)
        {
            string home = npc != null ? npc.ResidenceLocationId : "city.keshvara";
            string work = npc != null ? npc.WorkplaceLocationId : "city.keshvara";
            bool harshWeather = weatherId == 2 || weatherId == 4 || weatherId == 5; // Monsoon / Dust / Anomaly Glow

            int hour = ((int)(minuteOfDay / 60f)) % 24;
            if (harshWeather && (hour < 8 || hour >= 19))
                return new ScheduledIntent { ActivityTag = "shelter", TargetLocationId = home, PrefersIndoorShelter = true };

            if (hour < 6 || hour >= 22)
                return new ScheduledIntent { ActivityTag = "rest", TargetLocationId = home, PrefersIndoorShelter = true };
            if (hour < 8)
                return new ScheduledIntent { ActivityTag = "commute_work", TargetLocationId = work, PrefersIndoorShelter = false };
            if (hour < 13)
                return new ScheduledIntent { ActivityTag = "work", TargetLocationId = work, PrefersIndoorShelter = true };
            if (hour < 14)
                return new ScheduledIntent { ActivityTag = "eat", TargetLocationId = "poi.keshvara_dhaba", PrefersIndoorShelter = true };
            if (hour < 18)
                return new ScheduledIntent { ActivityTag = "work", TargetLocationId = work, PrefersIndoorShelter = true };
            if (hour < 20)
                return new ScheduledIntent { ActivityTag = "social_market", TargetLocationId = "poi.keshvara_market", PrefersIndoorShelter = harshWeather };
            return new ScheduledIntent { ActivityTag = "commute_home", TargetLocationId = home, PrefersIndoorShelter = harshWeather };
        }
    }
}
