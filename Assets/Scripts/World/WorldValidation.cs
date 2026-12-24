using System.Collections.Generic;
using System.Text;

namespace InkRoads
{
    /// <summary>世界生成校验与性能预算报告（只读快照）。</summary>
    public sealed class WorldValidationReport
    {
        public int TerrainTriangles;
        public int RoadTriangles;
        public int PropTriangles;
        public int MountainTriangles;
        public int MaterialCount;
        public int DiscoveryCount;
        public int TrafficWaypointCount;
        public List<string> UnsafePoints = new List<string>();

        public int TotalTriangles
        {
            get { return TerrainTriangles + RoadTriangles + PropTriangles + MountainTriangles; }
        }

        public bool IsValid
        {
            get { return UnsafePoints.Count == 0; }
        }

        public string Summary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("World validation: " + (IsValid ? "PASS" : "WARN"));
            sb.AppendLine("  triangles: terrain=" + TerrainTriangles + " road=" + RoadTriangles
                + " props=" + PropTriangles + " mountains=" + MountainTriangles
                + " total=" + TotalTriangles);
            sb.AppendLine("  shared materials=" + MaterialCount
                + " discovery=" + DiscoveryCount
                + " traffic waypoints=" + TrafficWaypointCount);
            if (UnsafePoints.Count > 0)
            {
                sb.AppendLine("  unsafe points:");
                foreach (string p in UnsafePoints) sb.AppendLine("    - " + p);
            }
            return sb.ToString();
        }
    }
}
