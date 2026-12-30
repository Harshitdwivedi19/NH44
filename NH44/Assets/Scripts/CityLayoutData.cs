using System;
using System.Collections.Generic;
using UnityEngine;

namespace NH44
{
    public enum RoadKind
    {
        Highway,
        Service,
        Avenue,
        CrossStreet
    }

    public readonly struct RoadRect
    {
        public readonly string Name;
        public readonly Rect BoundsXZ;
        public readonly RoadKind Kind;
        public readonly bool IsEastWest;

        public RoadRect(string name, float cx, float cz, float width, float length, RoadKind kind, bool isEastWest = false)
        {
            Name = name;
            BoundsXZ = new Rect(cx - width * 0.5f, cz - length * 0.5f, width, length);
            Kind = kind;
            IsEastWest = isEastWest;
        }
    }

    public readonly struct BuildingFootprint
    {
        public readonly Rect BoundsXZ;
        public readonly float Height;
        public readonly int Floors;
        public readonly int StyleIndex;
        public readonly bool HasAwning;
        public readonly bool FacesEast;
        public readonly bool IsCommercial;

        public BuildingFootprint(Rect boundsXZ, float height, int floors, int styleIndex, bool hasAwning, bool facesEast, bool isCommercial)
        {
            BoundsXZ = boundsXZ;
            Height = height;
            Floors = floors;
            StyleIndex = styleIndex;
            HasAwning = hasAwning;
            FacesEast = facesEast;
            IsCommercial = isCommercial;
        }
    }

    public readonly struct PlazaRect
    {
        public readonly string Name;
        public readonly Rect BoundsXZ;
        public readonly bool IsWater;

        public PlazaRect(string name, float cx, float cz, float width, float length, bool isWater = false)
        {
            Name = name;
            BoundsXZ = new Rect(cx - width * 0.5f, cz - length * 0.5f, width, length);
            IsWater = isWater;
        }
    }

    public struct MinimapPoi
    {
        public string Id;
        public string Label;
        public Vector3 Position;
        public Color Color;
        public bool IsObjective;
    }

    /// <summary>
    /// Shared urban layout definition for the Keshvara district.
    /// Consumed by both 3D city assembly and the GTA-style corner minimap so roads,
    /// blocks, plazas, and POIs match 1:1.
    /// </summary>
    public sealed class CityLayoutData
    {
        public Rect WorldBoundsXZ { get; private set; }
        public readonly List<RoadRect> Roads = new List<RoadRect>();
        public readonly List<BuildingFootprint> Buildings = new List<BuildingFootprint>();
        public readonly List<PlazaRect> Plazas = new List<PlazaRect>();
        public readonly List<MinimapPoi> Pois = new List<MinimapPoi>();
        public readonly List<Vector3> TreeSpots = new List<Vector3>();
        public readonly List<Vector3> LampSpots = new List<Vector3>();
        public readonly List<Pose> ParkedCarSpots = new List<Pose>();

        public static CityLayoutData BuildKeshvara(float centerZ)
        {
            var data = new CityLayoutData();
            float minZ = centerZ - 210f;
            float maxZ = centerZ + 210f;
            float lengthZ = maxZ - minZ;
            data.WorldBoundsXZ = new Rect(-130f, minZ, 260f, lengthZ);

            // 1. Primary Meridian Corridor divided highway + flanking service roads
            data.Roads.Add(new RoadRect("The Meridian Corridor", 0f, centerZ, 18f, lengthZ, RoadKind.Highway));
            data.Roads.Add(new RoadRect("West Service Road", -15.5f, centerZ, 6.2f, lengthZ, RoadKind.Service));
            data.Roads.Add(new RoadRect("East Service Road", 15.5f, centerZ, 6.2f, lengthZ, RoadKind.Service));

            // 2. Parallel city avenues forming real urban blocks
            float[] avenueXs = { -66f, 66f };
            data.Roads.Add(new RoadRect("West Market Avenue", avenueXs[0], centerZ, 9.5f, lengthZ - 24f, RoadKind.Avenue));
            data.Roads.Add(new RoadRect("East Bazaar Avenue", avenueXs[1], centerZ, 9.5f, lengthZ - 24f, RoadKind.Avenue));

            // 3. Cross streets creating multi-block urban intersections
            float[] crossZs = { centerZ - 140f, centerZ - 55f, centerZ + 30f, centerZ + 115f };
            string[] crossNames = { "South Toll Link", "Copper Hearth Road", "Central Bazaar Street", "Reservoir Road" };
            for (int i = 0; i < crossZs.Length; i++)
            {
                data.Roads.Add(new RoadRect(crossNames[i], 0f, crossZs[i], 190f, 9.5f, RoadKind.CrossStreet, true));
            }

            // 4. Open civic spaces & landmark footprints
            // West block (between service road and West Avenue): Copper Hearth compound
            float hearthZ = centerZ - 12f;
            data.Plazas.Add(new PlazaRect("Copper Hearth Forecourt", -35f, hearthZ, 26f, 28f, false));
            // East middle block: Keshvara Central Bazaar plaza
            data.Plazas.Add(new PlazaRect("Keshvara Central Bazaar", 41f, centerZ - 12f, 36f, 52f, false));
            // Northeast outskirts: Keshvara Reservoir basin
            data.Plazas.Add(new PlazaRect("Keshvara Reservoir", 44f, centerZ + 72f, 34f, 44f, true));

            // 5. Populate city blocks with dense, varied multi-story buildings
            var rng = new System.Random(4406);

            // Inner West blocks (x from -59 to -22, leaving alleys and sidewalks)
            PopulateBlock(data, rng, -58.5f, -22.5f, crossZs[0] + 8f, crossZs[1] - 8f, true, true, 0);
            PopulateBlock(data, rng, -58.5f, -49.5f, crossZs[1] + 8f, crossZs[2] - 8f, true, true, 0); // behind Copper Hearth
            PopulateBlock(data, rng, -58.5f, -22.5f, crossZs[2] + 8f, crossZs[3] - 8f, true, false, 1);

            // Outer West blocks (x from -108 to -73.5)
            PopulateBlock(data, rng, -106f, -74.5f, crossZs[0] + 8f, crossZs[1] - 8f, true, false, 2);
            PopulateBlock(data, rng, -106f, -74.5f, crossZs[1] + 8f, crossZs[2] - 8f, true, true, 1);
            PopulateBlock(data, rng, -106f, -74.5f, crossZs[2] + 8f, crossZs[3] - 8f, true, false, 2);

            // Inner East blocks (x from 22.5 to 58.5)
            PopulateBlock(data, rng, 22.5f, 58.5f, crossZs[0] + 8f, crossZs[1] - 8f, false, true, 0);
            // (crossZs[1]..crossZs[2] East is Central Bazaar Plaza)
            // (crossZs[2]..crossZs[3] East holds Reservoir Anomaly)

            // Outer East blocks (x from 73.5 to 108)
            PopulateBlock(data, rng, 74.5f, 106f, crossZs[0] + 8f, crossZs[1] - 8f, false, true, 1);
            PopulateBlock(data, rng, 74.5f, 106f, crossZs[1] + 8f, crossZs[2] - 8f, false, true, 0);
            PopulateBlock(data, rng, 74.5f, 106f, crossZs[2] + 8f, crossZs[3] - 8f, false, false, 2);

            // 6. Streetlights along highway median & cross streets
            for (float z = minZ + 22f; z <= maxZ - 22f; z += 26f)
            {
                data.LampSpots.Add(new Vector3(0f, 0f, z));
                data.LampSpots.Add(new Vector3(-20.2f, 0f, z + 10f));
                data.LampSpots.Add(new Vector3(20.2f, 0f, z + 10f));
            }
            for (int i = 0; i < crossZs.Length; i++)
            {
                for (float x = -88f; x <= 88f; x += 28f)
                {
                    if (Mathf.Abs(x) < 24f) continue;
                    data.LampSpots.Add(new Vector3(x, 0f, crossZs[i] + 5.6f));
                }
            }

            // 7. Street trees along avenues & bazaar perimeter
            for (float z = minZ + 28f; z <= maxZ - 28f; z += 22f)
            {
                bool nearCross = false;
                for (int i = 0; i < crossZs.Length; i++)
                    if (Mathf.Abs(z - crossZs[i]) < 9.5f) nearCross = true;
                if (nearCross) continue;

                data.TreeSpots.Add(new Vector3(-60.2f, 0f, z));
                data.TreeSpots.Add(new Vector3(60.2f, 0f, z));
                data.TreeSpots.Add(new Vector3(-20.6f, 0f, z));
                data.TreeSpots.Add(new Vector3(20.6f, 0f, z));
            }
            // Trees framing Central Bazaar & Reservoir
            data.TreeSpots.Add(new Vector3(26f, 0f, centerZ - 34f));
            data.TreeSpots.Add(new Vector3(56f, 0f, centerZ - 34f));
            data.TreeSpots.Add(new Vector3(26f, 0f, centerZ + 10f));
            data.TreeSpots.Add(new Vector3(56f, 0f, centerZ + 10f));
            data.TreeSpots.Add(new Vector3(25f, 0f, centerZ + 56f));
            data.TreeSpots.Add(new Vector3(25f, 0f, centerZ + 88f));

            // 8. Parked cars tucked along service road curbs
            float[] parkedWestZ = { centerZ - 90f, centerZ - 76f, centerZ - 28f, centerZ + 52f, centerZ + 68f };
            foreach (float pz in parkedWestZ)
                data.ParkedCarSpots.Add(new Pose(new Vector3(-17.8f, 0.08f, pz), Quaternion.Euler(0f, 180f, 0f)));
            float[] parkedEastZ = { centerZ - 102f, centerZ - 88f, centerZ - 32f, centerZ - 18f, centerZ + 58f };
            foreach (float pz in parkedEastZ)
                data.ParkedCarSpots.Add(new Pose(new Vector3(17.8f, 0.08f, pz), Quaternion.identity));

            // 9. Canonical POIs matching fictional registry
            data.Pois.Add(new MinimapPoi
            {
                Id = "org.keshvara_tea",
                Label = "Ember Chai Cart",
                Position = new Vector3(-20.5f, 0f, centerZ - 34f),
                Color = new Color(0.98f, 0.65f, 0.14f),
                IsObjective = true
            });
            data.Pois.Add(new MinimapPoi
            {
                Id = "poi.keshvara_dhaba",
                Label = "Copper Hearth",
                Position = new Vector3(-35f, 0f, hearthZ),
                Color = new Color(0.94f, 0.44f, 0.24f),
                IsObjective = false
            });
            data.Pois.Add(new MinimapPoi
            {
                Id = "poi.keshvara_market",
                Label = "Central Bazaar",
                Position = new Vector3(41f, 0f, centerZ - 12f),
                Color = new Color(0.28f, 0.80f, 0.56f),
                IsObjective = false
            });
            data.Pois.Add(new MinimapPoi
            {
                Id = "poi.keshvara_toll",
                Label = "South Toll Gate",
                Position = new Vector3(0f, 0f, centerZ - 110f),
                Color = new Color(0.65f, 0.78f, 0.96f),
                IsObjective = false
            });
            data.Pois.Add(new MinimapPoi
            {
                Id = "poi.keshvara_anomaly",
                Label = "Reservoir Anomaly",
                Position = new Vector3(44f, 0f, centerZ + 72f),
                Color = new Color(0.72f, 0.42f, 1.0f),
                IsObjective = false
            });

            return data;
        }

        private static void PopulateBlock(
            CityLayoutData data,
            System.Random rng,
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            bool facesEast,
            bool commercialFront,
            int tier)
        {
            float blockWidth = maxX - minX;
            if (blockWidth < 8f || maxZ - minZ < 10f) return;

            float alley = 2.6f;
            float z = minZ;
            while (z < maxZ - 7f)
            {
                float depth = Mathf.Min((float)(9.0 + rng.NextDouble() * 7.5), maxZ - z);
                if (depth < 6.5f) break;

                if (blockWidth > 22f)
                {
                    // Two rows back-to-back with a service alley in the middle
                    float split = minX + blockWidth * (float)(0.45 + rng.NextDouble() * 0.12);
                    AddBuilding(data, rng, minX, split - alley * 0.5f, z, depth, false, commercialFront && !facesEast, tier);
                    AddBuilding(data, rng, split + alley * 0.5f, maxX, z, depth, true, commercialFront && facesEast, tier);
                }
                else
                {
                    AddBuilding(data, rng, minX, maxX, z, depth, facesEast, commercialFront, tier);
                }

                z += depth + (float)(1.8 + rng.NextDouble() * 2.4);
            }
        }

        private static void AddBuilding(
            CityLayoutData data,
            System.Random rng,
            float minX,
            float maxX,
            float zStart,
            float depth,
            bool facesEast,
            bool commercial,
            int tier)
        {
            float w = maxX - minX;
            if (w < 5.5f) return;
            int floors = tier == 0
                ? rng.Next(2, 5)
                : (tier == 1 ? rng.Next(2, 4) : rng.Next(1, 4));
            float height = floors * 3.4f + (float)(0.5 + rng.NextDouble() * 0.6);
            int style = rng.Next(0, 5);
            bool awning = commercial && rng.NextDouble() > 0.25;
            data.Buildings.Add(new BuildingFootprint(
                new Rect(minX, zStart, w, depth),
                height,
                floors,
                style,
                awning,
                facesEast,
                commercial));
        }

        public string GetDistrictSubtitle(Vector3 worldPos)
        {
            for (int i = 0; i < Roads.Count; i++)
            {
                if (Roads[i].BoundsXZ.Contains(new Vector2(worldPos.x, worldPos.z)))
                    return Roads[i].Name;
            }
            for (int i = 0; i < Plazas.Count; i++)
            {
                if (Plazas[i].BoundsXZ.Contains(new Vector2(worldPos.x, worldPos.z)))
                    return Plazas[i].Name;
            }
            return worldPos.x < 0f ? "Keshvara West Quarter" : "Keshvara East Quarter";
        }
    }
}
