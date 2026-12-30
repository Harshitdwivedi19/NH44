using System;
using System.Collections.Generic;
using UnityEngine;

namespace NH44.Core
{
    public enum VehicleClass
    {
        Car = 0,
        Motorcycle = 1,
        Bus = 2,
        Truck = 3,
        ThreeWheeler = 4
    }

    public struct TrafficLane
    {
        public string LaneId;
        public Vector3 Start;
        public Vector3 End;
        public float SpeedLimitMps;
        public int DirectionSign; // +1 northbound, -1 southbound (left-hand traffic offset)
        public bool IsServiceRoad;
    }

    /// <summary>
    /// Left-hand-drive lane graph model for The Meridian Corridor and Keshvara service roads.
    /// </summary>
    public sealed class LeftHandTrafficGraph
    {
        public const float StandardLaneWidthM = 3.5f;
        private readonly List<TrafficLane> _lanes = new List<TrafficLane>();

        public IReadOnlyList<TrafficLane> Lanes => _lanes;

        public void AddLane(TrafficLane lane) => _lanes.Add(lane);

        /// <summary>
        /// Builds the divided Keshvara highway spine + flanking service roads using left-hand
        /// traffic convention (northbound vehicles stay on -X side, southbound on +X side).
        /// </summary>
        public static LeftHandTrafficGraph BuildKeshvaraVerticalSliceCorridor(float centerZ = 750f, float lengthM = 400f)
        {
            var g = new LeftHandTrafficGraph();
            float half = lengthM * 0.5f;
            float z0 = centerZ - half;
            float z1 = centerZ + half;

            // Northbound (+Z) carriageways on the LEFT (-X) side (2 lanes)
            g.AddLane(new TrafficLane { LaneId = "lane.mc.nb.inner", Start = new Vector3(-2.5f, 0f, z0), End = new Vector3(-2.5f, 0f, z1), SpeedLimitMps = 22.2f, DirectionSign = 1 });
            g.AddLane(new TrafficLane { LaneId = "lane.mc.nb.outer", Start = new Vector3(-6.0f, 0f, z0), End = new Vector3(-6.0f, 0f, z1), SpeedLimitMps = 16.7f, DirectionSign = 1 });
            // Southbound (-Z) carriageways on the RIGHT (+X) side (2 lanes)
            g.AddLane(new TrafficLane { LaneId = "lane.mc.sb.inner", Start = new Vector3(2.5f, 0f, z1), End = new Vector3(2.5f, 0f, z0), SpeedLimitMps = 22.2f, DirectionSign = -1 });
            g.AddLane(new TrafficLane { LaneId = "lane.mc.sb.outer", Start = new Vector3(6.0f, 0f, z1), End = new Vector3(6.0f, 0f, z0), SpeedLimitMps = 16.7f, DirectionSign = -1 });

            // Flanking service roads (lower speed for 3-wheelers, carts, pedestrians, roadside stops)
            g.AddLane(new TrafficLane { LaneId = "lane.keshvara.svc.west", Start = new Vector3(-13.5f, 0f, z0), End = new Vector3(-13.5f, 0f, z1), SpeedLimitMps = 8.3f, DirectionSign = 1, IsServiceRoad = true });
            g.AddLane(new TrafficLane { LaneId = "lane.keshvara.svc.east", Start = new Vector3(13.5f, 0f, z1), End = new Vector3(13.5f, 0f, z0), SpeedLimitMps = 8.3f, DirectionSign = -1, IsServiceRoad = true });
            return g;
        }
    }
}
