using System.Collections.Generic;
using UnityEngine;

namespace NH44.Core
{
    public struct ChunkStreamingRequest
    {
        public ChunkCoord Coord;
        public float PriorityScore; // Lower = higher priority
        public bool LoadVisuals;
        public bool LoadSimulation;
    }

    /// <summary>
    /// Computes prioritized chunk streaming requests using player distance,
    /// forward travel look-ahead, and separate visual/simulation radii.
    /// </summary>
    public sealed class ChunkStreamingScheduler
    {
        public float ChunkSizeM = WorldChunkIndex.DefaultChunkSizeM;
        public int VisualRadiusChunks = 3;
        public int SimulationRadiusChunks = 2;
        public float LookAheadSeconds = 3.0f;

        public void GatherRequests(Vector3 playerPos, Vector3 playerVelocity, List<ChunkStreamingRequest> results)
        {
            results.Clear();
            Vector3 predicted = playerPos + playerVelocity * LookAheadSeconds;
            ChunkCoord center = WorldChunkIndex.WorldToChunk(predicted, ChunkSizeM);
            int maxR = Mathf.Max(VisualRadiusChunks, SimulationRadiusChunks);

            for (int dz = -maxR; dz <= maxR; dz++)
            {
                for (int dx = -maxR; dx <= maxR; dx++)
                {
                    int chebyshev = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
                    bool needVis = chebyshev <= VisualRadiusChunks;
                    bool needSim = chebyshev <= SimulationRadiusChunks;
                    if (!needVis && !needSim) continue;

                    var coord = new ChunkCoord(center.X + dx, center.Z + dz);
                    Vector3 cPos = WorldChunkIndex.ChunkCenter(coord, ChunkSizeM);
                    float dist = Vector3.Distance(predicted, cPos);
                    results.Add(new ChunkStreamingRequest
                    {
                        Coord = coord,
                        PriorityScore = dist,
                        LoadVisuals = needVis,
                        LoadSimulation = needSim
                    });
                }
            }

            results.Sort((a, b) => a.PriorityScore.CompareTo(b.PriorityScore));
        }
    }
}
