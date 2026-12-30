using System;
using UnityEngine;

namespace NH44.Core
{
    public struct ChunkCoord : IEquatable<ChunkCoord>
    {
        public int X;
        public int Z;

        public ChunkCoord(int x, int z) { X = x; Z = z; }

        public bool Equals(ChunkCoord other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is ChunkCoord c && Equals(c);
        public override int GetHashCode() => (X * 73856093) ^ (Z * 19349663);
        public override string ToString() => $"({X},{Z})";
    }

    /// <summary>
    /// World partition indexing separating visual load distance from simulation distance,
    /// plus floating-origin shift calculation for large open-world precision.
    /// </summary>
    public static class WorldChunkIndex
    {
        public const float DefaultChunkSizeM = 128f;
        public const float FloatingOriginThresholdM = 2048f;

        public static ChunkCoord WorldToChunk(Vector3 worldPos, float chunkSizeM = DefaultChunkSizeM)
        {
            return new ChunkCoord(
                Mathf.FloorToInt(worldPos.x / chunkSizeM),
                Mathf.FloorToInt(worldPos.z / chunkSizeM));
        }

        public static Vector3 ChunkCenter(ChunkCoord coord, float chunkSizeM = DefaultChunkSizeM)
        {
            return new Vector3((coord.X + 0.5f) * chunkSizeM, 0f, (coord.Z + 0.5f) * chunkSizeM);
        }

        public static bool TryComputeFloatingOriginShift(Vector3 focusPos, out Vector3 shiftDelta, float thresholdM = FloatingOriginThresholdM)
        {
            Vector3 planar = new Vector3(focusPos.x, 0f, focusPos.z);
            if (planar.sqrMagnitude >= thresholdM * thresholdM)
            {
                shiftDelta = -planar;
                return true;
            }
            shiftDelta = Vector3.zero;
            return false;
        }
    }
}
