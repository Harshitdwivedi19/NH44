using System;
using UnityEngine;

namespace NH44.Core
{
    public struct VerticalSlicePointOfInterest
    {
        public string InternalId;
        public InteractionKind Kind;
        public Vector3 LocalOffsetM;
        public bool IsInteriorAccessible;
        public bool IsConcealedSupernatural;
    }

    /// <summary>
    /// Canonical data descriptor for the Milestone 3 Keshvara vertical slice district
    /// along The Meridian Corridor. References immutable internal_id keys only.
    /// </summary>
    public static class KeshvaraVerticalSliceDescriptor
    {
        public const string DistrictInternalId = "city.keshvara";
        public const string HighwayInternalId = "road.meridian_corridor";
        public const float DistrictCenterZ = 750f;
        public const float CorridorLengthM = 400f;

        public static readonly VerticalSlicePointOfInterest[] PointsOfInterest =
        {
            new VerticalSlicePointOfInterest
            {
                InternalId = "org.keshvara_tea",
                Kind = InteractionKind.Vendor,
                LocalOffsetM = new Vector3(-17.5f, 0f, -18f),
                IsInteriorAccessible = false,
                IsConcealedSupernatural = false
            },
            new VerticalSlicePointOfInterest
            {
                InternalId = "poi.keshvara_dhaba",
                Kind = InteractionKind.Door,
                LocalOffsetM = new Vector3(-24f, 0f, 12f),
                IsInteriorAccessible = true,
                IsConcealedSupernatural = false
            },
            new VerticalSlicePointOfInterest
            {
                InternalId = "poi.keshvara_market",
                Kind = InteractionKind.Vendor,
                LocalOffsetM = new Vector3(22f, 0f, 20f),
                IsInteriorAccessible = false,
                IsConcealedSupernatural = false
            },
            new VerticalSlicePointOfInterest
            {
                InternalId = "poi.keshvara_toll",
                Kind = InteractionKind.Gate,
                LocalOffsetM = new Vector3(0f, 0f, -95f),
                IsInteriorAccessible = false,
                IsConcealedSupernatural = false
            },
            new VerticalSlicePointOfInterest
            {
                InternalId = "poi.keshvara_anomaly",
                Kind = InteractionKind.SupernaturalEntrance,
                LocalOffsetM = new Vector3(38f, 0f, 72f),
                IsInteriorAccessible = true,
                IsConcealedSupernatural = true
            }
        };
    }
}
