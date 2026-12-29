#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public static partial class EvadeMallSceneBuilder
{
    public readonly struct NavMeshComponentInfo
    {
        public readonly int ComponentId;
        public readonly bool IsHubComponent;
        public readonly int TriangleCount;
        public readonly float AreaSqMeters;
        public readonly Vector3 Centroid;
        public readonly float MinY;
        public readonly float MaxY;

        public NavMeshComponentInfo(
            int componentId,
            bool isHubComponent,
            int triangleCount,
            float areaSqMeters,
            Vector3 centroid,
            float minY,
            float maxY)
        {
            ComponentId = componentId;
            IsHubComponent = isHubComponent;
            TriangleCount = triangleCount;
            AreaSqMeters = areaSqMeters;
            Centroid = centroid;
            MinY = minY;
            MaxY = maxY;
        }
    }

    public sealed class NavMeshConnectivityReport
    {
        public NavMeshTriangulation Triangulation;
        public int TriangleCount;
        public int HubTriangleIndex = -1;
        public int HubComponentId = -1;
        public int[] TriangleComponentIds = Array.Empty<int>();
        public Vector3[] TriangleCentroids = Array.Empty<Vector3>();
        public List<NavMeshComponentInfo> Components = new List<NavMeshComponentInfo>();

        public bool IsTriangleReachableFromHub(int triIndex)
        {
            return HubComponentId >= 0
                && triIndex >= 0
                && triIndex < TriangleComponentIds.Length
                && TriangleComponentIds[triIndex] == HubComponentId;
        }

        public int FindTriangleForPoint(Vector3 point, float maxHorizontalDist = 6.0f, float maxVerticalDist = 2.6f)
        {
            if (TriangleCount == 0 || Triangulation.vertices == null || Triangulation.indices == null)
            {
                return -1;
            }

            Vector3[] verts = Triangulation.vertices;
            int[] indices = Triangulation.indices;

            int containingTri = -1;
            float bestContainY = float.MaxValue;
            int nearestTri = -1;
            float bestNearestScore = float.MaxValue;
            float maxHorizSq = maxHorizontalDist * maxHorizontalDist;

            for (int t = 0; t < TriangleCount; t++)
            {
                int i0 = indices[t * 3];
                int i1 = indices[t * 3 + 1];
                int i2 = indices[t * 3 + 2];
                Vector3 a = verts[i0];
                Vector3 b = verts[i1];
                Vector3 c = verts[i2];

                float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                float maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                if (point.y < minY - maxVerticalDist || point.y > maxY + maxVerticalDist)
                {
                    continue;
                }

                float avgY = (a.y + b.y + c.y) / 3f;
                float dy = Mathf.Abs(point.y - avgY);
                if (dy > maxVerticalDist)
                {
                    continue;
                }

                if (PointInTriangleXZ(point.x, point.z, a, b, c, 0.08f))
                {
                    if (dy < bestContainY)
                    {
                        bestContainY = dy;
                        containingTri = t;
                    }

                    continue;
                }

                Vector3 cent = TriangleCentroids[t];
                float dx = point.x - cent.x;
                float dz = point.z - cent.z;
                float distSq = dx * dx + dz * dz;
                if (distSq <= maxHorizSq)
                {
                    float score = distSq + dy * dy * 4f;
                    if (score < bestNearestScore)
                    {
                        bestNearestScore = score;
                        nearestTri = t;
                    }
                }
            }

            return containingTri >= 0 ? containingTri : nearestTri;
        }

        public int GetComponentIdForPoint(Vector3 point)
        {
            int tri = FindTriangleForPoint(point);
            return tri >= 0 ? TriangleComponentIds[tri] : -1;
        }

        public bool IsPointConnectedToHub(Vector3 point)
        {
            int comp = GetComponentIdForPoint(point);
            return HubComponentId >= 0 && comp == HubComponentId;
        }
    }

    private readonly struct BoundaryEdge
    {
        public readonly int TriIndex;
        public readonly Vector3 A;
        public readonly Vector3 B;
        public readonly float MinY;
        public readonly float MaxY;

        public BoundaryEdge(int triIndex, Vector3 a, Vector3 b)
        {
            TriIndex = triIndex;
            A = a;
            B = b;
            MinY = Mathf.Min(a.y, b.y);
            MaxY = Mathf.Max(a.y, b.y);
        }
    }

    /// <summary>
    /// Computes exact connected components over NavMesh.CalculateTriangulation():
    /// 1) Welds coincident vertices across tile seams within strict XZ/Y tolerance.
    /// 2) Unions triangles sharing a welded edge.
    /// 3) Unions boundary edges that touch collinearly across Detour tile seams / T-junctions
    ///    (never bridging real walls, separate floors, or off-mesh gaps).
    /// Labels the hub component as C0 and sorts unreachable components C1..Ck by area.
    /// </summary>
    public static NavMeshConnectivityReport AnalyzeNavMeshConnectivity(Vector3 hubPos)
    {
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        NavMeshConnectivityReport report = new NavMeshConnectivityReport
        {
            Triangulation = tri,
        };

        if (tri.vertices == null || tri.indices == null || tri.indices.Length < 3)
        {
            return report;
        }

        Vector3[] verts = tri.vertices;
        int[] indices = tri.indices;
        int triCount = indices.Length / 3;
        report.TriangleCount = triCount;
        report.TriangleCentroids = new Vector3[triCount];

        // 1. Spatial vertex welding (0.12m XZ, 0.20m Y, checking 3x3x3 neighbor cells)
        const float weldCellXZ = 0.14f;
        const float weldCellY = 0.22f;
        const float weldTolXZSq = 0.14f * 0.14f;
        const float weldTolY = 0.22f;

        int[] weldedIds = new int[verts.Length];
        List<Vector3> weldedPositions = new List<Vector3>(verts.Length);
        Dictionary<long, List<int>> weldGrid = new Dictionary<long, List<int>>(verts.Length);

        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 p = verts[i];
            int gx = Mathf.FloorToInt(p.x / weldCellXZ);
            int gy = Mathf.FloorToInt(p.y / weldCellY);
            int gz = Mathf.FloorToInt(p.z / weldCellXZ);

            int matchedId = -1;
            for (int dx = -1; dx <= 1 && matchedId < 0; dx++)
            {
                for (int dy = -1; dy <= 1 && matchedId < 0; dy++)
                {
                    for (int dz = -1; dz <= 1 && matchedId < 0; dz++)
                    {
                        long key = PackGridKey(gx + dx, gy + dy, gz + dz);
                        if (!weldGrid.TryGetValue(key, out List<int> bucket))
                        {
                            continue;
                        }

                        for (int b = 0; b < bucket.Count; b++)
                        {
                            int cand = bucket[b];
                            Vector3 wp = weldedPositions[cand];
                            float ex = p.x - wp.x;
                            float ez = p.z - wp.z;
                            if (ex * ex + ez * ez <= weldTolXZSq && Mathf.Abs(p.y - wp.y) <= weldTolY)
                            {
                                matchedId = cand;
                                break;
                            }
                        }
                    }
                }
            }

            if (matchedId < 0)
            {
                matchedId = weldedPositions.Count;
                weldedPositions.Add(p);
                long homeKey = PackGridKey(gx, gy, gz);
                if (!weldGrid.TryGetValue(homeKey, out List<int> homeBucket))
                {
                    homeBucket = new List<int>(4);
                    weldGrid[homeKey] = homeBucket;
                }

                homeBucket.Add(matchedId);
            }

            weldedIds[i] = matchedId;
        }

        // 2. Union-Find over triangles via shared welded edges
        int[] parent = new int[triCount];
        for (int t = 0; t < triCount; t++)
        {
            parent[t] = t;
        }

        Dictionary<long, List<int>> edgeToTris = new Dictionary<long, List<int>>(triCount * 2);
        float[] triAreas = new float[triCount];
        float[] triMinY = new float[triCount];
        float[] triMaxY = new float[triCount];

        for (int t = 0; t < triCount; t++)
        {
            int i0 = indices[t * 3];
            int i1 = indices[t * 3 + 1];
            int i2 = indices[t * 3 + 2];
            Vector3 a = verts[i0];
            Vector3 b = verts[i1];
            Vector3 c = verts[i2];

            report.TriangleCentroids[t] = (a + b + c) / 3f;
            triAreas[t] = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            triMinY[t] = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
            triMaxY[t] = Mathf.Max(a.y, Mathf.Max(b.y, c.y));

            int w0 = weldedIds[i0];
            int w1 = weldedIds[i1];
            int w2 = weldedIds[i2];

            AddWeldedEdge(edgeToTris, w0, w1, t, parent);
            AddWeldedEdge(edgeToTris, w1, w2, t, parent);
            AddWeldedEdge(edgeToTris, w2, w0, t, parent);
        }

        // 3. Tile-seam touching / T-junction boundary edge stitching (strict geometric touch only)
        List<BoundaryEdge> boundaryEdges = new List<BoundaryEdge>(triCount);
        for (int t = 0; t < triCount; t++)
        {
            int i0 = indices[t * 3];
            int i1 = indices[t * 3 + 1];
            int i2 = indices[t * 3 + 2];
            int w0 = weldedIds[i0];
            int w1 = weldedIds[i1];
            int w2 = weldedIds[i2];

            if (IsBoundaryEdge(edgeToTris, w0, w1))
            {
                boundaryEdges.Add(new BoundaryEdge(t, verts[i0], verts[i1]));
            }

            if (IsBoundaryEdge(edgeToTris, w1, w2))
            {
                boundaryEdges.Add(new BoundaryEdge(t, verts[i1], verts[i2]));
            }

            if (IsBoundaryEdge(edgeToTris, w2, w0))
            {
                boundaryEdges.Add(new BoundaryEdge(t, verts[i2], verts[i0]));
            }
        }

        const float edgeGridCell = 2.0f;
        const float edgePad = 0.20f;
        Dictionary<long, List<int>> edgeGrid = new Dictionary<long, List<int>>(boundaryEdges.Count);
        for (int e = 0; e < boundaryEdges.Count; e++)
        {
            BoundaryEdge be = boundaryEdges[e];
            int minCx = Mathf.FloorToInt((Mathf.Min(be.A.x, be.B.x) - edgePad) / edgeGridCell);
            int maxCx = Mathf.FloorToInt((Mathf.Max(be.A.x, be.B.x) + edgePad) / edgeGridCell);
            int minCz = Mathf.FloorToInt((Mathf.Min(be.A.z, be.B.z) - edgePad) / edgeGridCell);
            int maxCz = Mathf.FloorToInt((Mathf.Max(be.A.z, be.B.z) + edgePad) / edgeGridCell);

            for (int cx = minCx; cx <= maxCx; cx++)
            {
                for (int cz = minCz; cz <= maxCz; cz++)
                {
                    long cellKey = PackGridKey(cx, 0, cz);
                    if (!edgeGrid.TryGetValue(cellKey, out List<int> list))
                    {
                        list = new List<int>(6);
                        edgeGrid[cellKey] = list;
                    }

                    for (int k = 0; k < list.Count; k++)
                    {
                        BoundaryEdge other = boundaryEdges[list[k]];
                        if (FindRoot(parent, be.TriIndex) == FindRoot(parent, other.TriIndex))
                        {
                            continue;
                        }

                        if (AreBoundaryEdgesTouching(be, other))
                        {
                            UnionRoots(parent, be.TriIndex, other.TriIndex);
                        }
                    }

                    list.Add(e);
                }
            }
        }

        // 4. Label connected components (Hub component = C0, unreachable C1..Ck sorted by area desc)
        Dictionary<int, List<int>> rootToTris = new Dictionary<int, List<int>>();
        for (int t = 0; t < triCount; t++)
        {
            int r = FindRoot(parent, t);
            if (!rootToTris.TryGetValue(r, out List<int> list))
            {
                list = new List<int>();
                rootToTris[r] = list;
            }

            list.Add(t);
        }

        report.HubTriangleIndex = report.FindTriangleForPoint(hubPos);
        int hubRoot = report.HubTriangleIndex >= 0 ? FindRoot(parent, report.HubTriangleIndex) : -1;

        List<(int Root, float Area, Vector3 Centroid, float MinY, float MaxY, int Count)> rawComps =
            new List<(int, float, Vector3, float, float, int)>(rootToTris.Count);

        foreach (KeyValuePair<int, List<int>> kvp in rootToTris)
        {
            List<int> tris = kvp.Value;
            float areaSum = 0f;
            Vector3 weightedCent = Vector3.zero;
            float cMinY = float.MaxValue;
            float cMaxY = float.MinValue;

            for (int i = 0; i < tris.Count; i++)
            {
                int t = tris[i];
                float a = Mathf.Max(0.0001f, triAreas[t]);
                areaSum += a;
                weightedCent += report.TriangleCentroids[t] * a;
                if (triMinY[t] < cMinY)
                {
                    cMinY = triMinY[t];
                }

                if (triMaxY[t] > cMaxY)
                {
                    cMaxY = triMaxY[t];
                }
            }

            Vector3 cent = areaSum > 0f ? weightedCent / areaSum : Vector3.zero;
            rawComps.Add((kvp.Key, areaSum, cent, cMinY, cMaxY, tris.Count));
        }

        rawComps.Sort((a, b) =>
        {
            bool aHub = a.Root == hubRoot;
            bool bHub = b.Root == hubRoot;
            if (aHub != bHub)
            {
                return aHub ? -1 : 1;
            }

            return b.Area.CompareTo(a.Area);
        });

        int[] triCompIds = new int[triCount];
        for (int cid = 0; cid < rawComps.Count; cid++)
        {
            var c = rawComps[cid];
            bool isHub = c.Root == hubRoot;
            if (isHub)
            {
                report.HubComponentId = cid;
            }

            report.Components.Add(new NavMeshComponentInfo(
                cid,
                isHub,
                c.Count,
                c.Area,
                c.Centroid,
                c.MinY,
                c.MaxY));

            List<int> tris = rootToTris[c.Root];
            for (int i = 0; i < tris.Count; i++)
            {
                triCompIds[tris[i]] = cid;
            }
        }

        report.TriangleComponentIds = triCompIds;
        return report;
    }

    public static bool TryComputeDirectPath(
        Vector3 startPos,
        Vector3 targetPos,
        NavMeshPath scratch,
        out NavMeshPathStatus status,
        out Vector3 endPoint)
    {
        scratch.ClearCorners();
        bool ok = NavMesh.CalculatePath(startPos, targetPos, NavMesh.AllAreas, scratch);
        status = ok ? scratch.status : NavMeshPathStatus.PathInvalid;
        if (scratch.corners != null && scratch.corners.Length > 0)
        {
            endPoint = scratch.corners[scratch.corners.Length - 1];
        }
        else
        {
            endPoint = startPos;
        }

        return ok && status == NavMeshPathStatus.PathComplete;
    }

    private static long PackGridKey(int x, int y, int z)
    {
        unchecked
        {
            long lx = (long)(x + 524288) & 0xFFFFFL;
            long ly = (long)(y + 524288) & 0xFFFFFL;
            long lz = (long)(z + 524288) & 0xFFFFFL;
            return (lx << 40) | (ly << 20) | lz;
        }
    }

    private static void AddWeldedEdge(
        Dictionary<long, List<int>> edgeToTris,
        int a,
        int b,
        int triIndex,
        int[] parent)
    {
        if (a == b)
        {
            return;
        }

        long key = a < b ? (((long)a << 32) | (uint)b) : (((long)b << 32) | (uint)a);
        if (!edgeToTris.TryGetValue(key, out List<int> list))
        {
            list = new List<int>(2);
            edgeToTris[key] = list;
        }
        else
        {
            for (int i = 0; i < list.Count; i++)
            {
                UnionRoots(parent, triIndex, list[i]);
            }
        }

        list.Add(triIndex);
    }

    private static bool IsBoundaryEdge(Dictionary<long, List<int>> edgeToTris, int a, int b)
    {
        if (a == b)
        {
            return false;
        }

        long key = a < b ? (((long)a << 32) | (uint)b) : (((long)b << 32) | (uint)a);
        return edgeToTris.TryGetValue(key, out List<int> list) && list.Count == 1;
    }

    private static bool AreBoundaryEdgesTouching(in BoundaryEdge e1, in BoundaryEdge e2)
    {
        // Never stitch across floors or ledges
        if (Mathf.Max(e1.MinY, e2.MinY) > Mathf.Min(e1.MaxY, e2.MaxY) + 0.30f)
        {
            return false;
        }

        Vector2 a1 = new Vector2(e1.A.x, e1.A.z);
        Vector2 b1 = new Vector2(e1.B.x, e1.B.z);
        Vector2 a2 = new Vector2(e2.A.x, e2.A.z);
        Vector2 b2 = new Vector2(e2.B.x, e2.B.z);

        Vector2 d1 = b1 - a1;
        Vector2 d2 = b2 - a2;
        float len1 = d1.magnitude;
        float len2 = d2.magnitude;
        if (len1 < 0.05f || len2 < 0.05f)
        {
            return false;
        }

        Vector2 u1 = d1 / len1;
        Vector2 u2 = d2 / len2;

        // Must be parallel/collinear within ~10 degrees
        if (Mathf.Abs(Vector2.Dot(u1, u2)) < 0.985f)
        {
            return false;
        }

        // Perpendicular XZ distance from both endpoints of e2 to line of e1 must be <= 0.18m
        Vector2 n1 = new Vector2(-u1.y, u1.x);
        float perpA = Mathf.Abs(Vector2.Dot(a2 - a1, n1));
        float perpB = Mathf.Abs(Vector2.Dot(b2 - a1, n1));
        if (perpA > 0.18f || perpB > 0.18f)
        {
            return false;
        }

        // 1D overlap along u1 must be >= 0.25m (no corner-only kissing across gaps)
        float tA = Vector2.Dot(a2 - a1, u1);
        float tB = Vector2.Dot(b2 - a1, u1);
        float seg2Min = Mathf.Min(tA, tB);
        float seg2Max = Mathf.Max(tA, tB);
        float overlapMin = Mathf.Max(0f, seg2Min);
        float overlapMax = Mathf.Min(len1, seg2Max);
        float overlapLen = overlapMax - overlapMin;
        if (overlapLen < 0.25f)
        {
            return false;
        }

        // Check actual vertical distance at overlap midpoint
        float midT = (overlapMin + overlapMax) * 0.5f;
        float frac1 = Mathf.Clamp01(midT / len1);
        float y1 = Mathf.Lerp(e1.A.y, e1.B.y, frac1);

        float denom2 = tB - tA;
        float frac2 = Mathf.Abs(denom2) > 0.0001f ? Mathf.Clamp01((midT - tA) / denom2) : 0.5f;
        float y2 = Mathf.Lerp(e2.A.y, e2.B.y, frac2);

        return Mathf.Abs(y1 - y2) <= 0.26f;
    }

    private static bool PointInTriangleXZ(float px, float pz, Vector3 a, Vector3 b, Vector3 c, float eps)
    {
        float d1 = CrossXZ(px, pz, a.x, a.z, b.x, b.z);
        float d2 = CrossXZ(px, pz, b.x, b.z, c.x, c.z);
        float d3 = CrossXZ(px, pz, c.x, c.z, a.x, a.z);

        bool hasNeg = (d1 < -eps) || (d2 < -eps) || (d3 < -eps);
        bool hasPos = (d1 > eps) || (d2 > eps) || (d3 > eps);
        return !(hasNeg && hasPos);
    }

    private static float CrossXZ(float p1x, float p1z, float p2x, float p2z, float p3x, float p3z)
    {
        return (p1x - p3x) * (p2z - p3z) - (p2x - p3x) * (p1z - p3z);
    }

    private static int FindRoot(int[] parent, int x)
    {
        while (parent[x] != x)
        {
            parent[x] = parent[parent[x]];
            x = parent[x];
        }

        return x;
    }

    private static void UnionRoots(int[] parent, int a, int b)
    {
        int ra = FindRoot(parent, a);
        int rb = FindRoot(parent, b);
        if (ra != rb)
        {
            parent[rb] = ra;
        }
    }
}
#endif
