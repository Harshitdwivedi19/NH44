namespace NH44.Core
{
    public enum CorridorBiome
    {
        Metropolitan = 0,
        CorporateTech = 1,
        AgriculturalPlains = 2,
        Industrial = 3,
        RegionalCommercial = 4,
        AnomalyHeritage = 5,
        PlannedAdministrative = 6,
        FoothillForest = 7
    }

    public struct RegionDescriptor
    {
        public uint CityId;
        public string InternalId;
        public CorridorBiome Biome;
        public float BaselineAnomalyDensity01;
        public bool HasHighwaySpine;
    }

    /// <summary>
    /// Canonical regional descriptor table for all 12 fictional cities along
    /// The Meridian Corridor. References immutable internal_id keys only.
    /// </summary>
    public static class CorridorRegionRegistry
    {
        public static readonly RegionDescriptor[] Regions =
        {
            new RegionDescriptor { CityId = 0,  InternalId = "city.vayantara",         Biome = CorridorBiome.Metropolitan,          BaselineAnomalyDensity01 = 0.20f, HasHighwaySpine = true },
            new RegionDescriptor { CityId = 1,  InternalId = "city.arvex_district",    Biome = CorridorBiome.CorporateTech,         BaselineAnomalyDensity01 = 0.12f, HasHighwaySpine = false },
            new RegionDescriptor { CityId = 2,  InternalId = "city.east_arvex",        Biome = CorridorBiome.CorporateTech,         BaselineAnomalyDensity01 = 0.35f, HasHighwaySpine = false },
            new RegionDescriptor { CityId = 3,  InternalId = "city.meruvan_south",     Biome = CorridorBiome.AgriculturalPlains,    BaselineAnomalyDensity01 = 0.10f, HasHighwaySpine = true },
            new RegionDescriptor { CityId = 4,  InternalId = "city.meruvan_crossing",  Biome = CorridorBiome.AgriculturalPlains,    BaselineAnomalyDensity01 = 0.15f, HasHighwaySpine = true },
            new RegionDescriptor { CityId = 5,  InternalId = "city.dharvanta",         Biome = CorridorBiome.Industrial,            BaselineAnomalyDensity01 = 0.25f, HasHighwaySpine = true },
            new RegionDescriptor { CityId = 6,  InternalId = "city.keshvara",          Biome = CorridorBiome.RegionalCommercial,    BaselineAnomalyDensity01 = 0.55f, HasHighwaySpine = true },
            new RegionDescriptor { CityId = 7,  InternalId = "city.silent_reach_gate", Biome = CorridorBiome.AnomalyHeritage,       BaselineAnomalyDensity01 = 0.88f, HasHighwaySpine = true },
            new RegionDescriptor { CityId = 8,  InternalId = "city.keshvara_north",    Biome = CorridorBiome.Industrial,            BaselineAnomalyDensity01 = 0.28f, HasHighwaySpine = true },
            new RegionDescriptor { CityId = 9,  InternalId = "city.avarnagar",         Biome = CorridorBiome.PlannedAdministrative, BaselineAnomalyDensity01 = 0.30f, HasHighwaySpine = true },
            new RegionDescriptor { CityId = 10, InternalId = "city.avarnagar_tech",    Biome = CorridorBiome.CorporateTech,         BaselineAnomalyDensity01 = 0.22f, HasHighwaySpine = false },
            new RegionDescriptor { CityId = 11, InternalId = "city.velmora",           Biome = CorridorBiome.FoothillForest,        BaselineAnomalyDensity01 = 0.62f, HasHighwaySpine = false }
        };

        public static bool TryGetRegion(uint cityId, out RegionDescriptor descriptor)
        {
            for (int i = 0; i < Regions.Length; i++)
            {
                if (Regions[i].CityId == cityId)
                {
                    descriptor = Regions[i];
                    return true;
                }
            }
            descriptor = default;
            return false;
        }
    }
}
