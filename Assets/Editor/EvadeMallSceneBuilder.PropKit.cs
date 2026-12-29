#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Evade;
using TMPro;
using UnityEditor;
using UnityEngine;

public static partial class EvadeMallSceneBuilder
{
    private static Mesh _cachedLowPolyFoliageMesh;

    /// <summary>
    /// Low-poly 80-triangle rounded sphere mesh for planter foliage canopies (vs 768 tris on PrimitiveType.Sphere),
    /// keeping merged triangle budgets lean across hundreds of concourse planters.
    /// </summary>
    private static Mesh GetSharedLowPolyFoliageMesh()
    {
        if (_cachedLowPolyFoliageMesh != null)
        {
            return _cachedLowPolyFoliageMesh;
        }

        // Build a 1-subdivision icosphere-style rounded polyhedron (80 triangles) from an octahedron subdivided twice?
        // 1 subdivision of an octahedron = 32 tris; 2 subdivisions = 128 tris; 1x icosahedron = 80 tris.
        float phi = (1f + Mathf.Sqrt(5f)) * 0.5f;
        List<Vector3> verts = new List<Vector3>(42)
        {
            new Vector3(-1f, phi, 0f).normalized,
            new Vector3(1f, phi, 0f).normalized,
            new Vector3(-1f, -phi, 0f).normalized,
            new Vector3(1f, -phi, 0f).normalized,
            new Vector3(0f, -1f, phi).normalized,
            new Vector3(0f, 1f, phi).normalized,
            new Vector3(0f, -1f, -phi).normalized,
            new Vector3(0f, 1f, -phi).normalized,
            new Vector3(phi, 0f, -1f).normalized,
            new Vector3(phi, 0f, 1f).normalized,
            new Vector3(-phi, 0f, -1f).normalized,
            new Vector3(-phi, 0f, 1f).normalized,
        };

        int[] baseTris =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        Dictionary<long, int> midpointCache = new Dictionary<long, int>(60);
        List<int> subTris = new List<int>(240);

        for (int i = 0; i < baseTris.Length; i += 3)
        {
            int v0 = baseTris[i];
            int v1 = baseTris[i + 1];
            int v2 = baseTris[i + 2];

            int a = GetOrAddMidpoint(verts, midpointCache, v0, v1);
            int b = GetOrAddMidpoint(verts, midpointCache, v1, v2);
            int c = GetOrAddMidpoint(verts, midpointCache, v2, v0);

            subTris.Add(v0); subTris.Add(a); subTris.Add(c);
            subTris.Add(v1); subTris.Add(b); subTris.Add(a);
            subTris.Add(v2); subTris.Add(c); subTris.Add(b);
            subTris.Add(a); subTris.Add(b); subTris.Add(c);
        }

        Vector3[] vArr = verts.ToArray();
        Vector2[] uvs = new Vector2[vArr.Length];
        for (int i = 0; i < vArr.Length; i++)
        {
            Vector3 p = vArr[i];
            uvs[i] = new Vector2(0.5f + Mathf.Atan2(p.z, p.x) / (2f * Mathf.PI), 0.5f - Mathf.Asin(Mathf.Clamp(p.y, -1f, 1f)) / Mathf.PI);
        }

        Mesh mesh = new Mesh
        {
            name = "EvadeMall_LowPolyFoliageSphere80",
            vertices = vArr,
            normals = vArr,
            uv = uvs,
            triangles = subTris.ToArray(),
        };
        mesh.RecalculateBounds();
        _cachedLowPolyFoliageMesh = mesh;
        return mesh;
    }

    private static int GetOrAddMidpoint(List<Vector3> verts, Dictionary<long, int> cache, int a, int b)
    {
        long key = a < b ? (((long)a << 32) | (uint)b) : (((long)b << 32) | (uint)a);
        if (cache.TryGetValue(key, out int existing))
        {
            return existing;
        }

        int idx = verts.Count;
        verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
        cache[key] = idx;
        return idx;
    }

    private static GameObject CreateVisualFoliagePuff(
        string name,
        Transform parent,
        Vector3 position,
        Vector3 scale,
        Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.layer = LayerDefault;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = GetSharedLowPolyFoliageMesh();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        if (material != null)
        {
            mr.sharedMaterial = material;
        }

        GameObjectUtility.SetStaticEditorFlags(
            go,
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return go;
    }

    private static GameObject CreateVisualRotatedBox(
        string name,
        Transform parent,
        Vector3 position,
        Vector3 scale,
        Quaternion rotation,
        Material material)
    {
        GameObject go = CreateVisualBox(name, parent, position, scale, material);
        go.transform.rotation = rotation;
        return go;
    }

    /// <summary>
    /// Builds a detailed mall storefront bay: recessed display glass or corrugated shutter,
    /// lower kickplate bulkhead, brushed-steel outer frame &amp; mullions, projecting colored
    /// awning fascia, and an overhead signboard with a fictional store name.
    /// Purely visual (flush against wall, zero walkway snag).
    /// </summary>
    private static void AddRichStorefrontBay(
        Transform propsParent,
        Transform signageParent,
        string name,
        bool alongX,
        float wallFaceCoord,
        float intoConcourseSign,
        float centerAlongWall,
        float floorY,
        float width,
        bool shuttered,
        string storeName,
        Material awningMat,
        Material glassMat,
        MallPalette palette,
        TMP_FontAsset signFont)
    {
        float paneCoord = wallFaceCoord + intoConcourseSign * 0.14f;
        float frameCoord = wallFaceCoord + intoConcourseSign * 0.24f;
        float awningCoord = wallFaceCoord + intoConcourseSign * 0.42f;
        float signCoord = wallFaceCoord + intoConcourseSign * 0.68f;

        Material paneMat = shuttered ? palette.StoreGrateMetal : glassMat;

        // 1. Display pane / security shutter
        Vector3 panePos = alongX ? new Vector3(centerAlongWall, floorY + 2.35f, paneCoord) : new Vector3(paneCoord, floorY + 2.35f, centerAlongWall);
        Vector3 paneScale = alongX ? new Vector3(width - 0.5f, 3.3f, 0.18f) : new Vector3(0.18f, 3.3f, width - 0.5f);
        CreateVisualBox(name + "_Pane", propsParent, panePos, paneScale, paneMat);

        // 2. Lower stone/terrazzo bulkhead kickplate
        Vector3 kickPos = alongX ? new Vector3(centerAlongWall, floorY + 0.36f, frameCoord) : new Vector3(frameCoord, floorY + 0.36f, centerAlongWall);
        Vector3 kickScale = alongX ? new Vector3(width + 0.2f, 0.72f, 0.34f) : new Vector3(0.34f, 0.72f, width + 0.2f);
        CreateVisualBox(name + "_Kick", propsParent, kickPos, kickScale, palette.PlanterBase);

        // 3. Brushed-steel side pilasters & center mullions
        float[] mullionOffsets = { -width * 0.5f, -width * 0.17f, width * 0.17f, width * 0.5f };
        for (int i = 0; i < mullionOffsets.Length; i++)
        {
            bool isOuter = i == 0 || i == mullionOffsets.Length - 1;
            float mc = centerAlongWall + mullionOffsets[i];
            float mThick = isOuter ? 0.38f : 0.14f;
            float mDepth = isOuter ? 0.42f : 0.26f;
            float mHeight = isOuter ? 4.2f : 3.35f;
            float mY = isOuter ? floorY + 2.1f : floorY + 2.38f;
            Vector3 mp = alongX ? new Vector3(mc, mY, frameCoord) : new Vector3(frameCoord, mY, mc);
            Vector3 ms = alongX ? new Vector3(mThick, mHeight, mDepth) : new Vector3(mDepth, mHeight, mThick);
            CreateVisualBox($"{name}_Mul_{i}", propsParent, mp, ms, palette.BrushedSteel);
        }

        // 4. Slimmer projecting colored fascia / awning canopy (top at +4.67m, well clear of signboard above)
        Vector3 awnPos = alongX ? new Vector3(centerAlongWall, floorY + 4.38f, awningCoord) : new Vector3(awningCoord, floorY + 4.38f, centerAlongWall);
        Vector3 awnScale = alongX ? new Vector3(width + 0.5f, 0.58f, 0.66f) : new Vector3(0.66f, 0.58f, width + 0.5f);
        CreateVisualBox(name + "_Awning", propsParent, awnPos, awnScale, awningMat);

        // 5. Overhead signboard cleanly above AND proud of the awning front face (zero clipping from floor eye height)
        if (!string.IsNullOrEmpty(storeName))
        {
            float signW = Mathf.Min(width - 1.2f, 9.5f);
            float signH = 0.86f;
            float signCenterY = floorY + 5.42f;
            Vector3 sbPos = alongX ? new Vector3(centerAlongWall, signCenterY, signCoord) : new Vector3(signCoord, signCenterY, centerAlongWall);
            Vector3 sbScale = alongX ? new Vector3(signW, signH, 0.16f) : new Vector3(0.16f, signH, signW);
            CreateVisualBox(name + "_SignBacking", propsParent, sbPos, sbScale, palette.SignBackingDark);

            // Text face pointing into the concourse
            float yaw = alongX
                ? (intoConcourseSign > 0f ? 180f : 0f)
                : (intoConcourseSign > 0f ? -90f : 90f);
            Vector3 txtPos = alongX
                ? new Vector3(centerAlongWall, signCenterY, signCoord + intoConcourseSign * 0.10f)
                : new Vector3(signCoord + intoConcourseSign * 0.10f, signCenterY, centerAlongWall);

            GameObject textGo = new GameObject(name + "_SignText");
            textGo.transform.SetParent(signageParent, false);
            textGo.transform.position = txtPos;
            textGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            if (signFont != null)
            {
                tmp.font = signFont;
            }

            tmp.text = storeName;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 3.0f;
            tmp.fontSizeMax = 6.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.enableWordWrapping = false;
            tmp.rectTransform.sizeDelta = new Vector2(signW - 0.5f, signH - 0.14f);
        }
    }

    /// <summary>
    /// Overlays visual escalator steps, brushed-steel skirts, tinted glass balustrades,
    /// dark moving handrail ribbons, and yellow comb-plate landing trims over an existing
    /// navigable ramp WITHOUT modifying or adding any colliders.
    /// </summary>
    private static void AddEscalatorOverlay(
        Transform propsParent,
        in EvadeMallRampDef ramp,
        MallPalette palette)
    {
        Vector3 start = new Vector3(ramp.StartX, ramp.BottomY, ramp.StartZ);
        Vector3 end = new Vector3(ramp.EndX, ramp.TopY, ramp.EndZ);
        Vector3 delta = end - start;
        Vector3 horiz = new Vector3(delta.x, 0f, delta.z);
        float run = horiz.magnitude;
        if (run < 1f)
        {
            return;
        }

        Vector3 forward = horiz / run;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        float slopeLen = delta.magnitude;
        float pitchDeg = -Mathf.Atan2(delta.y, run) * Mathf.Rad2Deg;
        float yawDeg = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        Quaternion slopeRot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
        Quaternion flatRot = Quaternion.Euler(0f, yawDeg, 0f);

        // 1. Visual stepped stair treads along the ramp slope (zero collider, stays flush with ramp top)
        const int stepCount = 16;
        float stepDepth = run / stepCount;
        float treadWidth = Mathf.Max(1.0f, ramp.Width - 0.72f);
        for (int s = 0; s < stepCount; s++)
        {
            float t = (s + 0.5f) / stepCount;
            Vector3 p = Vector3.Lerp(start, end, t);
            // Slightly inset below ramp plane on the front edge so no visual floating above collider
            Vector3 stepPos = new Vector3(p.x, p.y - 0.06f, p.z);
            CreateVisualRotatedBox(
                $"{ramp.Name}_Step_{s:00}",
                propsParent,
                stepPos,
                new Vector3(treadWidth, 0.22f, stepDepth * 0.92f),
                flatRot,
                palette.EscalatorTread);
        }

        // 2. Yellow comb-plate landing trims at bottom & top
        CreateVisualRotatedBox($"{ramp.Name}_CombBot", propsParent, start + forward * 0.35f + Vector3.up * 0.03f, new Vector3(treadWidth, 0.05f, 0.60f), flatRot, palette.EscalatorTrim);
        CreateVisualRotatedBox($"{ramp.Name}_CombTop", propsParent, end - forward * 0.35f + Vector3.up * 0.03f, new Vector3(treadWidth, 0.05f, 0.60f), flatRot, palette.EscalatorTrim);

        // 3. Left & Right balustrade skirts, glass side panels, and moving handrail ribbons
        Vector3 mid = (start + end) * 0.5f;
        float halfW = ramp.Width * 0.5f - 0.14f;
        for (int side = -1; side <= 1; side += 2)
        {
            string tag = side < 0 ? "L" : "R";
            Vector3 sideOffset = right * (side * halfW);

            // Lower brushed-steel mechanical skirt
            CreateVisualRotatedBox(
                $"{ramp.Name}_Skirt_{tag}",
                propsParent,
                mid + sideOffset + Vector3.up * 0.24f,
                new Vector3(0.24f, 0.48f, slopeLen + 0.8f),
                slopeRot,
                palette.BrushedSteel);

            // Tinted glass side panel
            CreateVisualRotatedBox(
                $"{ramp.Name}_Glass_{tag}",
                propsParent,
                mid + sideOffset + Vector3.up * 0.72f,
                new Vector3(0.08f, 0.56f, slopeLen + 0.4f),
                slopeRot,
                palette.RailingGlass);

            // Moving dark rubber handrail track
            CreateVisualRotatedBox(
                $"{ramp.Name}_Handrail_{tag}",
                propsParent,
                mid + sideOffset + Vector3.up * 1.04f,
                new Vector3(0.18f, 0.11f, slopeLen + 1.0f),
                slopeRot,
                palette.DarkTrim);

            // Bottom & top rounded-style newel end caps
            CreateVisualRotatedBox($"{ramp.Name}_NewelBot_{tag}", propsParent, start - forward * 0.35f + sideOffset + Vector3.up * 0.52f, new Vector3(0.22f, 1.04f, 0.65f), flatRot, palette.BrushedSteel);
            CreateVisualRotatedBox($"{ramp.Name}_NewelTop_{tag}", propsParent, end + forward * 0.35f + sideOffset + Vector3.up * 0.52f, new Vector3(0.22f, 1.04f, 0.65f), flatRot, palette.BrushedSteel);
        }
    }

    /// <summary>
    /// Mall seating bench with optional adjacent trash bin. Uses ONE simple BoxCollider on the bench.
    /// </summary>
    private static void AddMallBenchCluster(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        bool alongX,
        float floorY,
        bool addTrashBin,
        MallPalette palette)
    {
        float len = 2.6f;
        float depth = 0.76f;
        Vector3 colScale = alongX ? new Vector3(len, 0.92f, depth) : new Vector3(depth, 0.92f, len);

        // Single invisible NavAreaNotWalkable box collider for the bench cluster
        GameObject colGo = new GameObject(name + "_Col");
        colGo.transform.SetParent(geomParent, false);
        colGo.transform.position = new Vector3(centerXZ.x, floorY + 0.46f, centerXZ.z);
        colGo.layer = LayerDefault;
        BoxCollider bc = colGo.AddComponent<BoxCollider>();
        bc.size = colScale;
        GameObjectUtility.SetStaticEditorFlags(colGo, StaticEditorFlags.NavigationStatic);
        GameObjectUtility.SetNavMeshArea(colGo, NavAreaNotWalkable);

        // Seat plank + backrest + steel legs (purely visual -> batched)
        Vector3 seatScale = alongX ? new Vector3(len, 0.10f, depth * 0.85f) : new Vector3(depth * 0.85f, 0.10f, len);
        CreateVisualBox(name + "_Seat", propsParent, new Vector3(centerXZ.x, floorY + 0.46f, centerXZ.z), seatScale, palette.FoodCourtTable);

        Vector3 backScale = alongX ? new Vector3(len, 0.34f, 0.08f) : new Vector3(0.08f, 0.34f, len);
        CreateVisualBox(name + "_Back", propsParent, new Vector3(centerXZ.x, floorY + 0.74f, centerXZ.z), backScale, palette.PalletWood);

        for (int end = -1; end <= 1; end += 2)
        {
            float off = end * (len * 0.42f);
            Vector3 legPos = alongX
                ? new Vector3(centerXZ.x + off, floorY + 0.22f, centerXZ.z)
                : new Vector3(centerXZ.x, floorY + 0.22f, centerXZ.z + off);
            Vector3 legScale = alongX ? new Vector3(0.10f, 0.44f, depth * 0.80f) : new Vector3(depth * 0.80f, 0.44f, 0.10f);
            CreateVisualBox($"{name}_Leg_{(end < 0 ? "A" : "B")}", propsParent, legPos, legScale, palette.DarkTrim);
        }

        if (addTrashBin)
        {
            float binOffset = len * 0.5f + 0.55f;
            Vector3 binPos = alongX
                ? new Vector3(centerXZ.x + binOffset, floorY, centerXZ.z)
                : new Vector3(centerXZ.x, floorY, centerXZ.z + binOffset);
            AddTrashBin(propsParent, name + "_Bin", binPos, palette);
        }
    }

    private static void AddTrashBin(Transform propsParent, string name, Vector3 basePos, MallPalette palette)
    {
        CreateVisualCylinder(name + "_Body", propsParent, new Vector3(basePos.x, basePos.y + 0.44f, basePos.z), new Vector3(0.52f, 0.44f, 0.52f), palette.BrushedSteel);
        CreateVisualCylinder(name + "_Rim", propsParent, new Vector3(basePos.x, basePos.y + 0.90f, basePos.z), new Vector3(0.56f, 0.05f, 0.56f), palette.DarkTrim);
    }

    /// <summary>
    /// Tiered mall planter with trunk &amp; low-poly rounded foliage puffs (1 simple BoxCollider on base).
    /// </summary>
    private static void AddMallRoundedPlanter(
        Transform geomParent,
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        float floorY,
        float sizeX,
        float sizeZ,
        MallPalette palette,
        Material foliageMat)
    {
        // One simple BoxCollider for the planter base
        CreateBox(
            name + "_Base",
            geomParent,
            new Vector3(centerXZ.x, floorY + 0.40f, centerXZ.z),
            new Vector3(sizeX, 0.80f, sizeZ),
            palette.PlanterBase,
            LayerDefault,
            NavAreaNotWalkable);

        CreateVisualBox(name + "_Lip", propsParent, new Vector3(centerXZ.x, floorY + 0.84f, centerXZ.z), new Vector3(sizeX + 0.16f, 0.10f, sizeZ + 0.16f), palette.FountainStone);
        CreateVisualBox(name + "_Soil", propsParent, new Vector3(centerXZ.x, floorY + 0.78f, centerXZ.z), new Vector3(sizeX - 0.25f, 0.08f, sizeZ - 0.25f), palette.DarkTrim);

        // Central trunk + 3 rounded low-poly foliage canopy puffs
        CreateVisualCylinder(name + "_Trunk", propsParent, new Vector3(centerXZ.x, floorY + 1.35f, centerXZ.z), new Vector3(0.24f, 0.60f, 0.24f), palette.PalletWood);
        float r = Mathf.Min(sizeX, sizeZ) * 0.48f;
        CreateVisualFoliagePuff(name + "_CanopyMain", propsParent, new Vector3(centerXZ.x, floorY + 2.25f, centerXZ.z), new Vector3(r * 1.15f, r * 0.92f, r * 1.15f), foliageMat);
        CreateVisualFoliagePuff(name + "_CanopyA", propsParent, new Vector3(centerXZ.x - r * 0.45f, floorY + 1.85f, centerXZ.z + r * 0.25f), new Vector3(r * 0.75f, r * 0.65f, r * 0.75f), foliageMat);
        CreateVisualFoliagePuff(name + "_CanopyB", propsParent, new Vector3(centerXZ.x + r * 0.45f, floorY + 1.90f, centerXZ.z - r * 0.25f), new Vector3(r * 0.72f, r * 0.62f, r * 0.72f), foliageMat);
    }

    private static void AddCeilingLightStrip(
        Transform propsParent,
        string name,
        Vector3 centerPos,
        float length,
        bool alongX,
        MallPalette palette)
    {
        Vector3 houseScale = alongX ? new Vector3(length + 0.2f, 0.10f, 0.52f) : new Vector3(0.52f, 0.10f, length + 0.2f);
        Vector3 glowScale = alongX ? new Vector3(length, 0.06f, 0.32f) : new Vector3(0.32f, 0.06f, length);
        CreateVisualBox(name + "_Frame", propsParent, centerPos + Vector3.up * 0.05f, houseScale, palette.BrushedSteel);
        CreateVisualBox(name + "_Glow", propsParent, centerPos, glowScale, palette.LightFixtureEmissive);
    }

    private static void AddHangingBanner(
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        bool faceAlongX,
        float floorY,
        float ceilingY,
        Material bannerMat,
        MallPalette palette)
    {
        float bannerBottomY = floorY + 4.35f;
        float bannerHeight = 1.65f;
        float bannerCenterY = bannerBottomY + bannerHeight * 0.5f;
        float bannerTopY = bannerBottomY + bannerHeight;
        float bannerWidth = 1.8f;

        Vector3 fabricScale = faceAlongX ? new Vector3(0.06f, bannerHeight, bannerWidth) : new Vector3(bannerWidth, bannerHeight, 0.06f);
        Vector3 barScale = faceAlongX ? new Vector3(0.10f, 0.08f, bannerWidth + 0.24f) : new Vector3(bannerWidth + 0.24f, 0.08f, 0.10f);

        CreateVisualBox(name + "_Fabric", propsParent, new Vector3(centerXZ.x, bannerCenterY, centerXZ.z), fabricScale, bannerMat);
        CreateVisualBox(name + "_TopBar", propsParent, new Vector3(centerXZ.x, bannerTopY + 0.04f, centerXZ.z), barScale, palette.BrushedSteel);
        CreateVisualBox(name + "_BotBar", propsParent, new Vector3(centerXZ.x, bannerBottomY - 0.04f, centerXZ.z), barScale, palette.BrushedSteel);

        float rodH = Mathf.Max(0.4f, ceilingY - bannerTopY);
        float rodY = bannerTopY + rodH * 0.5f;
        for (int s = -1; s <= 1; s += 2)
        {
            float off = s * (bannerWidth * 0.42f);
            Vector3 rodPos = faceAlongX
                ? new Vector3(centerXZ.x, rodY, centerXZ.z + off)
                : new Vector3(centerXZ.x + off, rodY, centerXZ.z);
            CreateVisualBox($"{name}_Rod_{(s < 0 ? "A" : "B")}", propsParent, rodPos, new Vector3(0.04f, rodH, 0.04f), palette.BrushedSteel);
        }
    }

    private static void AddScatteredDebrisCluster(
        Transform propsParent,
        string name,
        Vector3 centerXZ,
        float floorY,
        System.Random rng,
        MallPalette palette)
    {
        // Tilted cardboard/shipping crate near wall edge (visual only, zero snag)
        float yaw1 = (float)(rng.NextDouble() * 360.0);
        float boxW = 0.55f + (float)rng.NextDouble() * 0.30f;
        float boxH = 0.32f + (float)rng.NextDouble() * 0.22f;
        float boxD = 0.48f + (float)rng.NextDouble() * 0.28f;
        CreateVisualRotatedBox(
            name + "_Crate",
            propsParent,
            new Vector3(centerXZ.x, floorY + boxH * 0.5f, centerXZ.z),
            new Vector3(boxW, boxH, boxD),
            Quaternion.Euler(0f, yaw1, 0f),
            palette.PalletWood);

        // Two flat fallen posters / acoustic ceiling tiles scattered beside it
        for (int p = 0; p < 2; p++)
        {
            float ox = (float)(rng.NextDouble() * 1.4 - 0.7);
            float oz = (float)(rng.NextDouble() * 1.4 - 0.7);
            float yaw = (float)(rng.NextDouble() * 360.0);
            Material mat = p == 0 ? palette.WallPlaster : palette.CeilingAcoustic;
            CreateVisualRotatedBox(
                $"{name}_Tile_{p}",
                propsParent,
                new Vector3(centerXZ.x + ox, floorY + 0.025f, centerXZ.z + oz),
                new Vector3(0.55f, 0.025f, 0.42f),
                Quaternion.Euler(0f, yaw, 0f),
                mat);
        }
    }

    private static void AddKioskDisplayUpgrade(
        Transform propsParent,
        string name,
        EvadeMallRect k,
        float floorY,
        Material accentMat,
        MallPalette palette)
    {
        // Low glass display vitrine around kiosk counter top + slim corner posts (visual only)
        CreateVisualBox(name + "_Vitrine", propsParent, new Vector3(k.CenterX, floorY + 1.38f, k.CenterZ), new Vector3(Mathf.Max(0.4f, k.SizeX - 0.25f), 0.44f, Mathf.Max(0.4f, k.SizeZ - 0.25f)), palette.RailingGlass);
        CreateVisualBox(name + "_MenuBand", propsParent, new Vector3(k.CenterX, floorY + 4.55f, k.CenterZ), new Vector3(k.SizeX + 0.4f, 0.16f, k.SizeZ + 0.4f), palette.LightFixtureEmissive);

        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float px = k.CenterX + sx * (k.SizeX * 0.5f - 0.12f);
                float pz = k.CenterZ + sz * (k.SizeZ * 0.5f - 0.12f);
                CreateVisualBox($"{name}_Post_{sx}_{sz}", propsParent, new Vector3(px, floorY + 2.95f, pz), new Vector3(0.14f, 3.6f, 0.14f), palette.BrushedSteel);
            }
        }
    }
}
#endif
