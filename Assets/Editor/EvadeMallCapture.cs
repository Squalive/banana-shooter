#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Evade;
using MapEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Editor-only batchmode screenshot, luminance, &amp; NavMesh diagnostics tool for the Abandoned Mega-Mall.
/// Callable via:
///   Unity -batchmode -quit -projectPath &lt;repo&gt; -executeMethod EvadeMallCapture.Capture
/// (MUST be invoked WITHOUT -nographics so URP can render frames on the GPU.)
/// </summary>
public static class EvadeMallCapture
{
    private const int ShotWidth = 1280;
    private const int ShotHeight = 720;
    private const int JpgQuality = 88;
    private const float EyeHeightMeters = 1.7f;
    private const float GameFovDegrees = 75f;
    private const float OverviewFovDegrees = 78f;
    private const float LuminanceFloorPercent = 18.0f;
    private const string OutputRelativeDir = "Builds/MallShots";

    private readonly struct ShotSpec
    {
        public readonly string FileStem;
        public readonly Vector3 Position;
        public readonly Vector3 LookAt;
        public readonly bool IsOrthographic;
        public readonly float FovOrOrthoSize;
        public readonly float NearClip;
        public readonly float FarClip;
        public readonly bool DisableFog;
        public readonly int NavMeshOverlayFloor;

        public ShotSpec(
            string fileStem,
            Vector3 position,
            Vector3 lookAt,
            bool isOrthographic = false,
            float fovOrOrthoSize = GameFovDegrees,
            float nearClip = 0.25f,
            float farClip = 460f,
            bool disableFog = false,
            int navMeshOverlayFloor = -1)
        {
            FileStem = fileStem;
            Position = position;
            LookAt = lookAt;
            IsOrthographic = isOrthographic;
            FovOrOrthoSize = fovOrOrthoSize;
            NearClip = nearClip;
            FarClip = farClip;
            DisableFog = disableFog;
            NavMeshOverlayFloor = navMeshOverlayFloor;
        }
    }

    private readonly struct ShotLuminanceResult
    {
        public readonly string FileName;
        public readonly bool IsOrthographic;
        public readonly bool IsNavMeshOverlay;
        public readonly float MeanLuminancePercent;

        public ShotLuminanceResult(string fileName, bool isOrthographic, bool isNavMeshOverlay, float meanLuminancePercent)
        {
            FileName = fileName;
            IsOrthographic = isOrthographic;
            IsNavMeshOverlay = isNavMeshOverlay;
            MeanLuminancePercent = meanLuminancePercent;
        }
    }

    [MenuItem("Tools/Evade/Capture Mall Screenshots + Report")]
    public static void Capture()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            throw new InvalidOperationException(
                "[EvadeMallCapture] Graphics device is Null. Run Unity WITHOUT -nographics so URP can render screenshots.");
        }

        string outDir = Path.GetFullPath(OutputRelativeDir);
        Directory.CreateDirectory(outDir);

        bool previousAsyncShaders = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;

        GameObject camGo = null;
        RenderTexture rt = null;
        Texture2D readback = null;
        bool originalFog = RenderSettings.fog;

        try
        {
            // 1. Regenerate the mall scene + NavMesh using the current LayoutVersion (without building a player)
            EvadeMallSceneBuilder.BuildAndBakeScene();
            double navMeshBakeSeconds = EvadeMallSceneBuilder.LastNavMeshBakeSeconds;

            // 2. Clear any runtime fallback NavMesh handle, then open the saved scene cleanly from disk
            EvadeMallSceneBuilder.ReleaseFallbackNavMeshInstance();
            NavMesh.RemoveAllNavMeshData();
            EditorSceneManager.OpenScene(EvadeMallLayout.SceneAssetPath, OpenSceneMode.Single);
            originalFog = RenderSettings.fog;

            // 3. Configure temporary URP-compatible capture camera matching in-game post-processing
            camGo = new GameObject("EvadeMallCapture_TempCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.11f, 0.14f, 1f);
            cam.cullingMask = ~0;
            cam.allowHDR = true;
            cam.allowMSAA = false;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 460f;

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            rt = new RenderTexture(ShotWidth, ShotHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            readback = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            // Warmup render so URP shader variants, post-processing, RT state, and shadows initialize cleanly
            Physics.SyncTransforms();
            cam.orthographic = false;
            cam.fieldOfView = GameFovDegrees;
            cam.transform.position = new Vector3(0f, EyeHeightMeters, 15f);
            cam.transform.LookAt(new Vector3(0f, 3.0f, -8f), Vector3.up);
            cam.Render();

            // 4. Render all eye-level, elevated court overview, top-down cutaway, and NavMesh overlay JPGs
            ShotSpec[] shots = BuildShotList();
            List<string> shotWarnings = new List<string>();
            List<string> sightlineWarnings = new List<string>();
            List<string> writtenFiles = new List<string>(shots.Length);
            List<ShotLuminanceResult> luminanceResults = new List<ShotLuminanceResult>(shots.Length);

            NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();

            for (int i = 0; i < shots.Length; i++)
            {
                ShotSpec spec = shots[i];
                if (!spec.IsOrthographic)
                {
                    Collider[] overlaps = Physics.OverlapSphere(spec.Position, 0.22f);
                    if (overlaps != null && overlaps.Length > 0)
                    {
                        shotWarnings.Add($"Camera overlap on {spec.FileStem} at {spec.Position}: {overlaps[0].name}");
                    }
                }

                RenderSettings.fog = spec.DisableFog ? false : originalFog;
                cam.orthographic = spec.IsOrthographic;
                cam.nearClipPlane = spec.NearClip;
                cam.farClipPlane = spec.FarClip;

                GameObject overlayGo = null;
                Mesh overlayMesh = null;
                Material overlayMat = null;

                try
                {
                    if (spec.NavMeshOverlayFloor >= 0)
                    {
                        overlayGo = CreateNavMeshFloorOverlay(
                            triangulation,
                            spec.NavMeshOverlayFloor,
                            out overlayMesh,
                            out overlayMat);
                    }

                    if (spec.IsOrthographic)
                    {
                        cam.orthographicSize = spec.FovOrOrthoSize;
                        cam.transform.position = spec.Position;
                        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    }
                    else
                    {
                        cam.fieldOfView = spec.FovOrOrthoSize;
                        cam.transform.position = spec.Position;
                        string sightWarn = CheckCameraSightline(spec.FileStem, spec.Position, spec.LookAt);
                        if (!string.IsNullOrEmpty(sightWarn))
                        {
                            sightlineWarnings.Add(sightWarn);
                        }

                        cam.transform.LookAt(spec.LookAt, Vector3.up);
                    }

                    cam.Render();

                    RenderTexture prevActive = RenderTexture.active;
                    RenderTexture.active = rt;
                    readback.ReadPixels(new Rect(0, 0, ShotWidth, ShotHeight), 0, 0);
                    readback.Apply(false, false);
                    RenderTexture.active = prevActive;

                    float meanLumPct = ComputeMeanLuminancePercent(readback);
                    string fileName = spec.FileStem + ".jpg";
                    string filePath = Path.Combine(outDir, fileName);
                    File.WriteAllBytes(filePath, readback.EncodeToJPG(JpgQuality));
                    writtenFiles.Add(fileName);
                    luminanceResults.Add(new ShotLuminanceResult(
                        fileName,
                        spec.IsOrthographic,
                        spec.NavMeshOverlayFloor >= 0,
                        meanLumPct));
                }
                finally
                {
                    if (overlayGo != null)
                    {
                        UnityEngine.Object.DestroyImmediate(overlayGo);
                    }

                    if (overlayMesh != null)
                    {
                        UnityEngine.Object.DestroyImmediate(overlayMesh);
                    }

                    if (overlayMat != null)
                    {
                        UnityEngine.Object.DestroyImmediate(overlayMat);
                    }
                }
            }

            RenderSettings.fog = originalFog;

            // 5. Collect scene stats, luminance summary, NavMesh floor coverage, & spawn audit
            string reportPath = Path.Combine(outDir, "report.txt");
            string reportText = BuildDiagnosticsReport(
                navMeshBakeSeconds,
                writtenFiles,
                shotWarnings,
                sightlineWarnings,
                luminanceResults);
            File.WriteAllText(reportPath, reportText, new UTF8Encoding(false));

            Debug.Log($"[EvadeMallCapture] Captured {writtenFiles.Count} JPGs and wrote {reportPath}");
        }
        finally
        {
            RenderSettings.fog = originalFog;
            RenderTexture.active = null;

            if (camGo != null)
            {
                Camera c = camGo.GetComponent<Camera>();
                if (c != null)
                {
                    c.targetTexture = null;
                }

                UnityEngine.Object.DestroyImmediate(camGo);
            }

            if (rt != null)
            {
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }

            if (readback != null)
            {
                UnityEngine.Object.DestroyImmediate(readback);
            }

            ShaderUtil.allowAsyncCompilation = previousAsyncShaders;
        }
    }

    private static string CheckCameraSightline(string shotName, Vector3 pos, Vector3 authoredLookAt)
    {
        Vector3 delta = authoredLookAt - pos;
        float dist = delta.magnitude;
        if (dist < 0.01f)
        {
            return null;
        }

        Vector3 dir = delta / dist;
        if (Physics.SphereCast(pos, 0.28f, dir, out RaycastHit hit, 4.0f))
        {
            return $"{shotName}: sightline hit at {hit.distance:F1}m ({hit.collider.name})";
        }

        return null;
    }

    private static float ComputeMeanLuminancePercent(Texture2D tex)
    {
        Color32[] pixels = tex.GetPixels32();
        if (pixels == null || pixels.Length == 0)
        {
            return 0f;
        }

        double sum = 0.0;
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            sum += 0.2126 * p.r + 0.7152 * p.g + 0.0722 * p.b;
        }

        return (float)((sum / (pixels.Length * 255.0)) * 100.0);
    }

    private static GameObject CreateNavMeshFloorOverlay(
        NavMeshTriangulation tri,
        int floorIndex,
        out Mesh mesh,
        out Material mat)
    {
        mesh = new Mesh
        {
            name = $"NavMeshOverlay_F{floorIndex}",
            indexFormat = IndexFormat.UInt32,
        };

        List<Vector3> verts = new List<Vector3>(16384);
        List<int> indices = new List<int>(32768);

        if (tri.vertices != null && tri.indices != null)
        {
            for (int i = 0; i < tri.indices.Length; i += 3)
            {
                Vector3 a = tri.vertices[tri.indices[i]];
                Vector3 b = tri.vertices[tri.indices[i + 1]];
                Vector3 c = tri.vertices[tri.indices[i + 2]];
                float avgY = (a.y + b.y + c.y) / 3f;

                int triFloor = avgY < EvadeMallSceneBuilder.NavMeshFloor0MaxY
                    ? 0
                    : (avgY < EvadeMallSceneBuilder.NavMeshFloor1MaxY ? 1 : 2);
                if (triFloor != floorIndex)
                {
                    continue;
                }

                int baseIdx = verts.Count;
                const float yLift = 0.18f;
                verts.Add(new Vector3(a.x, a.y + yLift, a.z));
                verts.Add(new Vector3(b.x, b.y + yLift, b.z));
                verts.Add(new Vector3(c.x, c.y + yLift, c.z));

                // Emit both windings so top-down ortho always sees every NavMesh triangle
                indices.Add(baseIdx);
                indices.Add(baseIdx + 1);
                indices.Add(baseIdx + 2);
                indices.Add(baseIdx);
                indices.Add(baseIdx + 2);
                indices.Add(baseIdx + 1);
            }
        }

        mesh.SetVertices(verts);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
        mat = new Material(shader);
        Color overlayGreen = new Color(0.10f, 0.96f, 0.30f, 1f);
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", overlayGreen);
        }

        if (mat.HasProperty("_Color"))
        {
            mat.SetColor("_Color", overlayGreen);
        }

        GameObject go = new GameObject($"EvadeMallCapture_NavMeshOverlay_F{floorIndex}");
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    private static ShotSpec[] BuildShotList()
    {
        float gEye = EvadeMallLayout.GroundFloorY + EyeHeightMeters;
        float uEye = EvadeMallLayout.UpperFloorY + EyeHeightMeters;

        return new[]
        {
            // ---- 10 Core Zones (eye-level, hand-placed to frame each zone's signature content) ----
            new ShotSpec("01_Core_CentralAtrium", new Vector3(0f, gEye, 15f), new Vector3(0f, 3.0f, -8f)),
            new ShotSpec("02_Core_FoodCourt", new Vector3(0f, gEye, -34f), new Vector3(0f, 2.8f, -62f)),
            new ShotSpec("03_Core_NorthConcourse", new Vector3(0f, gEye, 34f), new Vector3(0f, 2.4f, 68f)),
            new ShotSpec("04_Core_WestConcourse", new Vector3(-38f, gEye, 0f), new Vector3(-82f, 2.4f, 0f)),
            new ShotSpec("05_Core_EastConcourse", new Vector3(38f, gEye, 0f), new Vector3(82f, 2.4f, 0f)),
            // Clear central Sears aisle past DeptRack_F0_08, framing flanking racks, columns, and escalators
            new ShotSpec("06_Core_DepartmentStore", new Vector3(-65f, gEye, 27.5f), new Vector3(-65f, 2.2f, 66f)),
            // Inside Theater 2 rear entry looking down red stadium seating rows toward the glowing screen & EXIT sign
            new ShotSpec("07_Core_Cinema", new Vector3(54.5f, 8.2f, 46.0f), new Vector3(95.0f, 5.2f, 46.0f)),
            // Open NE arcade floor clear of ArcadeBank_03, framing central multi-level play tower & flanking cabinets
            new ShotSpec("08_Core_ArcadePlayZone", new Vector3(-49f, gEye, -33f), new Vector3(-65f, 3.2f, -46f)),
            new ShotSpec("09_Core_ParkingGarage", new Vector3(46f, gEye, -30f), new Vector3(46f, 2.2f, -64f)),
            new ShotSpec("10_Core_BackOfHouse", new Vector3(-102f, gEye, -18f), new Vector3(-102f, 2.2f, 34f)),

            // ---- 14 Expansion Zones (eye-level, hand-placed to frame storefronts, landmarks, and lanes) ----
            // Diagonal across Ring Concourses framing storefronts & awnings on both walls plus center kiosks
            new ShotSpec("11_Exp_NorthRingConcourse", new Vector3(-78f, gEye, 92.0f), new Vector3(-18f, 2.5f, 97.5f)),
            new ShotSpec("12_Exp_SouthRingConcourse", new Vector3(78f, gEye, -92.0f), new Vector3(18f, 2.5f, -97.5f)),
            new ShotSpec("13_Exp_WestRingConcourse", new Vector3(-113.5f, gEye, -52f), new Vector3(-121.5f, 2.6f, 10f)),
            new ShotSpec("14_Exp_EastRingConcourse", new Vector3(113.5f, gEye, 52f), new Vector3(121.5f, 2.6f, -10f)),
            // Diagonal across East Anchor floor clear of central escalator
            new ShotSpec("15_Exp_EastAnchorStore", new Vector3(146f, gEye, 40f), new Vector3(182f, 2.6f, -12f)),
            new ShotSpec("16_Exp_WestCourt", new Vector3(-164f, gEye, 15f), new Vector3(-164f, 5.5f, -10f)),
            // Ground-floor EastCourt view clear of L2 railing, framing rotunda centerpiece + 3-story vaulted atrium
            new ShotSpec("17_Exp_EastCourt", new Vector3(140f, gEye, 84f), new Vector3(166f, 4.5f, 108f)),
            // Ground-floor KidsPlayZone view clear of L2 railing, framing full 3-story climbable play tower & vault
            new ShotSpec("18_Exp_KidsPlayZone", new Vector3(-142f, gEye, -66f), new Vector3(-164f, 4.5f, -92f)),
            // Diagonal across Supermarket checkout & aisles clear of central ramp
            new ShotSpec("19_Exp_Supermarket", new Vector3(-34f, gEye, 113f), new Vector3(-96f, 2.6f, 138f)),
            new ShotSpec("20_Exp_NordicWarehouse", new Vector3(-164f, gEye, 105f), new Vector3(-164f, 2.6f, 140f)),
            // Clear diagonal across Botanical Plaza dry pond, mossy planters, iron columns & 3-story skylight
            new ShotSpec("21_Exp_BotanicalPlaza", new Vector3(36f, gEye, 112f), new Vector3(68f, 4.2f, 129f)),
            // Directly framing the 6-lane West Bowling Bank (maple decks, gutters, pins, ball returns, cyan fascia)
            new ShotSpec("22_Exp_BowlingAlley", new Vector3(-94f, gEye, -120f), new Vector3(-103f, 2.0f, -147f)),
            new ShotSpec("23_Exp_SouthLoadingHub", new Vector3(64f, gEye, -114f), new Vector3(64f, 2.2f, -146f)),
            new ShotSpec("24_Exp_AutoCenter", new Vector3(164f, gEye, -126f), new Vector3(146f, 2.2f, -100f)),

            // ---- 6 Elevated Overview Shots of the 3-Story Courts & Atrium ----
            new ShotSpec("25_Overview_CentralAtrium", new Vector3(-22f, 12.2f, 18f), new Vector3(6f, 1.5f, -10f), false, OverviewFovDegrees),
            new ShotSpec("26_Overview_FoodCourt", new Vector3(-20f, 12.2f, -32f), new Vector3(6f, 1.5f, -56f), false, OverviewFovDegrees),
            new ShotSpec("27_Overview_WestCourt_3Story", new Vector3(-138f, 17.8f, 36f), new Vector3(-164f, 2.0f, 10f), false, OverviewFovDegrees),
            new ShotSpec("28_Overview_EastCourt_3Story", new Vector3(138f, 17.8f, 126f), new Vector3(164f, 2.0f, 102f), false, OverviewFovDegrees),
            new ShotSpec("29_Overview_KidsPlay_3Story", new Vector3(-138f, 17.8f, -68f), new Vector3(-164f, 4.0f, -92f), false, OverviewFovDegrees),
            new ShotSpec("30_Overview_Botanical_3Story", new Vector3(22f, 17.8f, 127f), new Vector3(68f, 2.0f, 127f), false, OverviewFovDegrees),

            // ---- 3 Top-Down Orthographic Cutaways (1 per floor; near plane slices just below each floor's ceiling) ----
            new ShotSpec("31_TopDown_Floor0_Ground", new Vector3(0f, 12.0f, 0f), Vector3.zero, true, 158f, 5.8f, 15.0f, disableFog: true),
            new ShotSpec("32_TopDown_Floor1_Upper", new Vector3(0f, 19.0f, 0f), Vector3.zero, true, 158f, 5.8f, 15.0f, disableFog: true),
            new ShotSpec("33_TopDown_Floor2_Third", new Vector3(0f, 26.0f, 0f), Vector3.zero, true, 158f, 5.8f, 15.0f, disableFog: true),

            // ---- 3 Top-Down NavMesh Coverage Overlays (green NavMesh triangulation per floor) ----
            new ShotSpec("34_NavMesh_Floor0_Ground", new Vector3(0f, 12.0f, 0f), Vector3.zero, true, 158f, 5.8f, 15.0f, disableFog: true, navMeshOverlayFloor: 0),
            new ShotSpec("35_NavMesh_Floor1_Upper", new Vector3(0f, 19.0f, 0f), Vector3.zero, true, 158f, 5.8f, 15.0f, disableFog: true, navMeshOverlayFloor: 1),
            new ShotSpec("36_NavMesh_Floor2_Third", new Vector3(0f, 26.0f, 0f), Vector3.zero, true, 158f, 5.8f, 15.0f, disableFog: true, navMeshOverlayFloor: 2),
        };
    }

    private static string BuildDiagnosticsReport(
        double navMeshBakeSeconds,
        List<string> writtenFiles,
        List<string> shotWarnings,
        List<string> sightlineWarnings,
        List<ShotLuminanceResult> luminanceResults)
    {
        Light[] lights = UnityEngine.Object.FindObjectsOfType<Light>(true);
        int shadowLights = 0;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].shadows != LightShadows.None)
            {
                shadowLights++;
            }
        }

        Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
        MeshRenderer[] meshRenderers = UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true);
        Collider[] colliders = UnityEngine.Object.FindObjectsOfType<Collider>(true);

        MapBound mapBound = UnityEngine.Object.FindObjectOfType<MapBound>(true);
        EvadeChaserSpawnPoints chaserSpawns = UnityEngine.Object.FindObjectOfType<EvadeChaserSpawnPoints>(true);

        EvadeMallSceneBuilder.ComputeNavMeshFloorAreas(out int navTris, out float navF0, out float navF1, out float navF2);
        EvadeMallSceneBuilder.ComputeExpectedWalkableFloorAreas(
            mapBound != null ? mapBound.transform : null,
            out float expF0,
            out float expF1,
            out float expF2);
        float navTotal = navF0 + navF1 + navF2;
        float expTotal = expF0 + expF1 + expF2;

        StringBuilder sb = new StringBuilder(8192);
        sb.AppendLine("=== EvadeMall Capture & Diagnostics Report ===");
        sb.AppendLine($"Scene: {EvadeMallLayout.SceneAssetPath}");
        sb.AppendLine($"LayoutVersion: {EvadeMallLayout.LayoutVersion}");
        sb.AppendLine($"Footprint: {EvadeMallLayout.TotalWidthX:0}m x {EvadeMallLayout.TotalDepthZ:0}m (3 floors)");
        sb.AppendLine($"Resolution: {ShotWidth}x{ShotHeight} JPG (quality {JpgQuality})");
        sb.AppendLine($"ShotsWritten: {writtenFiles.Count}");
        sb.AppendLine();
        sb.AppendLine("--- Scene Counts & NavMesh ---");
        sb.AppendLine($"Lights: {lights.Length} (shadow-casting: {shadowLights})");
        sb.AppendLine($"Renderers: {renderers.Length} (MeshRenderers: {meshRenderers.Length})");
        sb.AppendLine($"Colliders: {colliders.Length}");
        sb.AppendLine($"NavMeshBakeTimeSeconds: {navMeshBakeSeconds:F3}");
        sb.AppendLine($"NavMeshBakeMethod: {EvadeMallSceneBuilder.LastNavMeshBakeMethod}");
        sb.AppendLine($"NavMeshFallbackTriggered: {EvadeMallSceneBuilder.LastNavMeshFallbackTriggered}");
        sb.AppendLine($"NavMeshTriangles: {navTris}");
        sb.AppendLine($"NavMeshCoverage_Floor0: {navF0:F0} / {expF0:F0} m2 ({(expF0 > 1f ? navF0 / expF0 * 100f : 0f):F1}%)");
        sb.AppendLine($"NavMeshCoverage_Floor1: {navF1:F0} / {expF1:F0} m2 ({(expF1 > 1f ? navF1 / expF1 * 100f : 0f):F1}%)");
        sb.AppendLine($"NavMeshCoverage_Floor2: {navF2:F0} / {expF2:F0} m2 ({(expF2 > 1f ? navF2 / expF2 * 100f : 0f):F1}%)");
        sb.AppendLine($"NavMeshCoverage_Total: {navTotal:F0} / {expTotal:F0} m2 ({(expTotal > 1f ? navTotal / expTotal * 100f : 0f):F1}%)");
        sb.AppendLine();

        // Central hub reference point on NavMesh (Central Atrium ground floor clear of fountain)
        Vector3 hubQuery = new Vector3(0f, EvadeMallLayout.GroundFloorY + 0.5f, 11.0f);
        bool hubOnNavMesh = NavMesh.SamplePosition(hubQuery, out NavMeshHit hubHit, 4.0f, NavMesh.AllAreas);
        sb.AppendLine("--- Central Hub NavMesh Anchor ---");
        sb.AppendLine(hubOnNavMesh
            ? $"HubSampled: ({hubHit.position.x:F2}, {hubHit.position.y:F2}, {hubHit.position.z:F2})"
            : $"HubSampled: FAILED (no NavMesh near {hubQuery})");
        sb.AppendLine();

        AuditSpawnList(
            sb,
            "PlayerSpawns",
            mapBound != null ? mapBound.spawnPos : null,
            hubOnNavMesh,
            hubHit.position);

        AuditSpawnList(
            sb,
            "ChaserSpawns",
            chaserSpawns != null ? chaserSpawns.chaserSpawns : null,
            hubOnNavMesh,
            hubHit.position);

        sb.AppendLine("--- Last-Resort Snapped Spawns ---");
        List<string> snapped = EvadeMallSceneBuilder.LastSnappedSpawns;
        if (snapped == null || snapped.Count == 0)
        {
            sb.AppendLine("None (all authored spawn coordinates used verbatim)");
        }
        else
        {
            for (int i = 0; i < snapped.Count; i++)
            {
                sb.AppendLine("  " + snapped[i]);
            }
        }

        sb.AppendLine();
        AppendLuminanceReport(sb, luminanceResults);

        sb.AppendLine("--- Camera Overlap Warnings ---");
        if (shotWarnings.Count == 0)
        {
            sb.AppendLine("None");
        }
        else
        {
            for (int i = 0; i < shotWarnings.Count; i++)
            {
                sb.AppendLine(shotWarnings[i]);
            }
        }

        sb.AppendLine();
        sb.AppendLine("--- Camera Sightline Warnings (< 4m) ---");
        if (sightlineWarnings.Count == 0)
        {
            sb.AppendLine("None");
        }
        else
        {
            for (int i = 0; i < sightlineWarnings.Count; i++)
            {
                sb.AppendLine("  " + sightlineWarnings[i]);
            }
        }

        sb.AppendLine();
        sb.AppendLine("--- Captured JPGs ---");
        for (int i = 0; i < writtenFiles.Count; i++)
        {
            sb.AppendLine(writtenFiles[i]);
        }

        return sb.ToString();
    }

    private static void AppendLuminanceReport(StringBuilder sb, List<ShotLuminanceResult> results)
    {
        sb.AppendLine($"--- Per-Shot Luminance Report (Floor: {LuminanceFloorPercent:F1}%) ---");
        float minPersp = float.MaxValue;
        float maxPersp = float.MinValue;
        double sumPersp = 0.0;
        int countPersp = 0;
        List<string> darkWarnings = new List<string>();

        for (int i = 0; i < results.Count; i++)
        {
            ShotLuminanceResult r = results[i];
            bool belowFloor = !r.IsNavMeshOverlay && r.MeanLuminancePercent < LuminanceFloorPercent;
            string flag = belowFloor ? "  [DARK < 18%]" : string.Empty;
            sb.AppendLine($"  {r.FileName}: {r.MeanLuminancePercent:F1}%{flag}");

            if (!r.IsOrthographic)
            {
                countPersp++;
                sumPersp += r.MeanLuminancePercent;
                if (r.MeanLuminancePercent < minPersp)
                {
                    minPersp = r.MeanLuminancePercent;
                }

                if (r.MeanLuminancePercent > maxPersp)
                {
                    maxPersp = r.MeanLuminancePercent;
                }
            }

            if (belowFloor)
            {
                darkWarnings.Add($"  {r.FileName}: {r.MeanLuminancePercent:F1}%");
            }
        }

        if (countPersp > 0)
        {
            sb.AppendLine($"PerspectiveShotsSummary: Count={countPersp} | Min={minPersp:F1}% | Mean={(sumPersp / countPersp):F1}% | Max={maxPersp:F1}%");
        }

        sb.AppendLine($"ShotsBelowBrightnessFloor (<{LuminanceFloorPercent:F1}%): {darkWarnings.Count}");
        for (int i = 0; i < darkWarnings.Count; i++)
        {
            sb.AppendLine(darkWarnings[i]);
        }

        sb.AppendLine();
    }

    private static void AuditSpawnList(
        StringBuilder sb,
        string label,
        List<Transform> spawns,
        bool hubOnNavMesh,
        Vector3 hubPos)
    {
        sb.AppendLine($"--- {label} NavMesh Audit ---");
        if (spawns == null || spawns.Count == 0)
        {
            sb.AppendLine("Total: 0 (MISSING)");
            sb.AppendLine();
            return;
        }

        int offNavMeshCount = 0;
        int incompletePathCount = 0;
        int multiLegValidCount = 0;
        List<string> failures = new List<string>();
        List<string> multiLegNotes = new List<string>();
        NavMeshPath path = new NavMeshPath();

        for (int i = 0; i < spawns.Count; i++)
        {
            Transform t = spawns[i];
            if (t == null)
            {
                offNavMeshCount++;
                failures.Add($"  [NULL] index {i}");
                continue;
            }

            Vector3 pos = t.position;
            if (!NavMesh.SamplePosition(pos, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                offNavMeshCount++;
                failures.Add($"  [OFF_NAVMESH] {t.name} at ({pos.x:F1}, {pos.y:F1}, {pos.z:F1})");
                continue;
            }

            if (hubOnNavMesh)
            {
                path.ClearCorners();
                bool directComplete = NavMesh.CalculatePath(hubPos, hit.position, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete;
                if (!directComplete)
                {
                    if (EvadeMallSceneBuilder.HasCompleteOrMultiLegPathFromHub(
                        hubPos,
                        hit.position,
                        path,
                        out bool usedMultiLeg,
                        out NavMeshPathStatus directStatus))
                    {
                        if (usedMultiLeg)
                        {
                            multiLegValidCount++;
                            multiLegNotes.Add($"  [MULTI_LEG_COMPLETE (direct={directStatus})] {t.name} at ({pos.x:F1}, {pos.y:F1}, {pos.z:F1})");
                        }
                    }
                    else
                    {
                        incompletePathCount++;
                        failures.Add(
                            $"  [NO_COMPLETE_PATH:{directStatus}] {t.name} at ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}) -> nav ({hit.position.x:F1}, {hit.position.y:F1}, {hit.position.z:F1})");
                    }
                }
            }
        }

        int validCount = spawns.Count - offNavMeshCount - incompletePathCount;
        int directValidCount = validCount - multiLegValidCount;
        sb.AppendLine($"Total: {spawns.Count} | Valid: {validCount} (Direct: {directValidCount}, MultiLeg: {multiLegValidCount}) | OffNavMesh: {offNavMeshCount} | NoCompletePathFromHub: {incompletePathCount}");
        if (failures.Count == 0)
        {
            sb.AppendLine("  All spawns on NavMesh with complete path from central hub.");
        }
        else
        {
            for (int i = 0; i < failures.Count; i++)
            {
                sb.AppendLine(failures[i]);
            }
        }

        for (int i = 0; i < multiLegNotes.Count; i++)
        {
            sb.AppendLine(multiLegNotes[i]);
        }

        sb.AppendLine();
    }
}
#endif
