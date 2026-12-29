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

/// <summary>
/// Editor-only batchmode screenshot &amp; NavMesh diagnostics tool for the Abandoned Mega-Mall.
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

        public ShotSpec(
            string fileStem,
            Vector3 position,
            Vector3 lookAt,
            bool isOrthographic = false,
            float fovOrOrthoSize = GameFovDegrees,
            float nearClip = 0.25f,
            float farClip = 460f,
            bool disableFog = false)
        {
            FileStem = fileStem;
            Position = position;
            LookAt = lookAt;
            IsOrthographic = isOrthographic;
            FovOrOrthoSize = fovOrOrthoSize;
            NearClip = nearClip;
            FarClip = farClip;
            DisableFog = disableFog;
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

            // 2. Open the saved scene cleanly from disk
            EditorSceneManager.OpenScene(EvadeMallLayout.SceneAssetPath, OpenSceneMode.Single);
            originalFog = RenderSettings.fog;

            // 3. Configure temporary URP-compatible capture camera + reusable render target
            camGo = new GameObject("EvadeMallCapture_TempCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.09f, 1f);
            cam.cullingMask = ~0;
            cam.allowHDR = true;
            cam.allowMSAA = false;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 460f;

            rt = new RenderTexture(ShotWidth, ShotHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            readback = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            // Warmup render so URP shader variants, RT state, and directional shadows initialize cleanly in batchmode
            Physics.SyncTransforms();
            cam.orthographic = false;
            cam.fieldOfView = GameFovDegrees;
            cam.transform.position = new Vector3(0f, EyeHeightMeters, 15f);
            cam.transform.LookAt(new Vector3(0f, 3.0f, -8f), Vector3.up);
            cam.Render();

            // 4. Render all eye-level, elevated court overview, and per-floor orthographic cutaway JPGs
            ShotSpec[] shots = BuildShotList();
            List<string> shotWarnings = new List<string>();
            List<string> writtenFiles = new List<string>(shots.Length);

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
                    cam.transform.LookAt(spec.LookAt, Vector3.up);
                }

                cam.Render();

                RenderTexture prevActive = RenderTexture.active;
                RenderTexture.active = rt;
                readback.ReadPixels(new Rect(0, 0, ShotWidth, ShotHeight), 0, 0);
                readback.Apply(false, false);
                RenderTexture.active = prevActive;

                string fileName = spec.FileStem + ".jpg";
                string filePath = Path.Combine(outDir, fileName);
                File.WriteAllBytes(filePath, readback.EncodeToJPG(JpgQuality));
                writtenFiles.Add(fileName);
            }

            RenderSettings.fog = originalFog;

            // 5. Collect scene stats & audit every player and chaser spawn on the baked NavMesh
            string reportPath = Path.Combine(outDir, "report.txt");
            string reportText = BuildDiagnosticsReport(navMeshBakeSeconds, writtenFiles, shotWarnings);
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

    private static ShotSpec[] BuildShotList()
    {
        float gEye = EvadeMallLayout.GroundFloorY + EyeHeightMeters;
        float uEye = EvadeMallLayout.UpperFloorY + EyeHeightMeters;

        return new[]
        {
            // ---- 10 Core Zones (eye-level, player height, game FOV) ----
            new ShotSpec("01_Core_CentralAtrium", new Vector3(0f, gEye, 15f), new Vector3(0f, 3.0f, -8f)),
            new ShotSpec("02_Core_FoodCourt", new Vector3(0f, gEye, -34f), new Vector3(0f, 2.8f, -62f)),
            new ShotSpec("03_Core_NorthConcourse", new Vector3(0f, gEye, 34f), new Vector3(0f, 2.4f, 68f)),
            new ShotSpec("04_Core_WestConcourse", new Vector3(-38f, gEye, 0f), new Vector3(-82f, 2.4f, 0f)),
            new ShotSpec("05_Core_EastConcourse", new Vector3(38f, gEye, 0f), new Vector3(82f, 2.4f, 0f)),
            new ShotSpec("06_Core_DepartmentStore", new Vector3(-44f, gEye, 46f), new Vector3(-82f, 2.4f, 46f)),
            new ShotSpec("07_Core_Cinema", new Vector3(43f, gEye, 34f), new Vector3(43f, 2.4f, 62f)),
            new ShotSpec("08_Core_ArcadePlayZone", new Vector3(-45f, gEye, -26f), new Vector3(-65f, 3.5f, -46f)),
            new ShotSpec("09_Core_ParkingGarage", new Vector3(46f, gEye, -30f), new Vector3(46f, 2.2f, -64f)),
            new ShotSpec("10_Core_BackOfHouse", new Vector3(-102f, gEye, -18f), new Vector3(-102f, 2.2f, 34f)),

            // ---- 14 Expansion Zones (eye-level, player height, game FOV) ----
            new ShotSpec("11_Exp_NorthRingConcourse", new Vector3(-64f, gEye, 96f), new Vector3(10f, 2.2f, 96f)),
            new ShotSpec("12_Exp_SouthRingConcourse", new Vector3(64f, gEye, -96f), new Vector3(-10f, 2.2f, -96f)),
            new ShotSpec("13_Exp_WestRingConcourse", new Vector3(-118f, uEye, -30f), new Vector3(-118f, uEye + 0.5f, 35f)),
            new ShotSpec("14_Exp_EastRingConcourse", new Vector3(118f, gEye, 30f), new Vector3(118f, 2.2f, -35f)),
            new ShotSpec("15_Exp_EastAnchorStore", new Vector3(164f, gEye, 34f), new Vector3(164f, 2.4f, -20f)),
            new ShotSpec("16_Exp_WestCourt", new Vector3(-164f, gEye, 15f), new Vector3(-164f, 5.5f, -10f)),
            new ShotSpec("17_Exp_EastCourt", new Vector3(138f, uEye, 105f), new Vector3(164f, uEye + 1.0f, 105f)),
            new ShotSpec("18_Exp_KidsPlayZone", new Vector3(-138f, uEye, -90f), new Vector3(-164f, uEye + 0.5f, -90f)),
            new ShotSpec("19_Exp_Supermarket", new Vector3(-64f, gEye, 114f), new Vector3(-64f, 2.4f, 142f)),
            new ShotSpec("20_Exp_NordicWarehouse", new Vector3(-164f, gEye, 105f), new Vector3(-164f, 2.6f, 140f)),
            new ShotSpec("21_Exp_BotanicalPlaza", new Vector3(64f, gEye, 112f), new Vector3(64f, 5.5f, 134f)),
            new ShotSpec("22_Exp_BowlingAlley", new Vector3(-64f, gEye, -114f), new Vector3(-64f, 2.2f, -142f)),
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
            // Floor 0 ceiling/slab bottom is Y=6.4 -> camera at Y=12.0 with nearClip=5.8 cuts at Y=6.2
            new ShotSpec("31_TopDown_Floor0_Ground", new Vector3(0f, 12.0f, 0f), Vector3.zero, true, 158f, 5.8f, 15.0f, disableFog: true),
            // Floor 1 ceiling/slab bottom is Y=13.4 -> camera at Y=19.0 with nearClip=5.8 cuts at Y=13.2
            new ShotSpec("32_TopDown_Floor1_Upper", new Vector3(0f, 19.0f, 0f), Vector3.zero, true, 158f, 5.8f, 15.0f, disableFog: true),
            // Floor 2 ceiling is Y=21.0 -> camera at Y=26.0 with nearClip=5.8 cuts at Y=20.2
            new ShotSpec("33_TopDown_Floor2_Third", new Vector3(0f, 26.0f, 0f), Vector3.zero, true, 158f, 5.8f, 15.0f, disableFog: true),
        };
    }

    private static string BuildDiagnosticsReport(
        double navMeshBakeSeconds,
        List<string> writtenFiles,
        List<string> shotWarnings)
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

        StringBuilder sb = new StringBuilder(4096);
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
        sb.AppendLine();

        // Central hub reference point on NavMesh (Central Atrium ground floor clear of fountain)
        Vector3 hubQuery = new Vector3(0f, EvadeMallLayout.GroundFloorY + 0.5f, 11.0f);
        bool hubOnNavMesh = NavMesh.SamplePosition(hubQuery, out NavMeshHit hubHit, 4.0f, NavMesh.AllAreas);
        sb.AppendLine("--- Central Hub NavMesh Anchor ---");
        sb.AppendLine(hubOnNavMesh
            ? $"HubSampled: ({hubHit.position.x:F2}, {hubHit.position.y:F2}, {hubHit.position.z:F2})"
            : $"HubSampled: FAILED (no NavMesh near {hubQuery})");
        sb.AppendLine();

        MapBound mapBound = UnityEngine.Object.FindObjectOfType<MapBound>(true);
        EvadeChaserSpawnPoints chaserSpawns = UnityEngine.Object.FindObjectOfType<EvadeChaserSpawnPoints>(true);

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
        sb.AppendLine("--- Captured JPGs ---");
        for (int i = 0; i < writtenFiles.Count; i++)
        {
            sb.AppendLine(writtenFiles[i]);
        }

        return sb.ToString();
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
        List<string> failures = new List<string>();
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
                bool ok = NavMesh.CalculatePath(hubPos, hit.position, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete;
                if (!ok)
                {
                    incompletePathCount++;
                    failures.Add(
                        $"  [NO_COMPLETE_PATH:{path.status}] {t.name} at ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}) -> nav ({hit.position.x:F1}, {hit.position.y:F1}, {hit.position.z:F1})");
                }
            }
        }

        int validCount = spawns.Count - offNavMeshCount - incompletePathCount;
        sb.AppendLine($"Total: {spawns.Count} | Valid: {validCount} | OffNavMesh: {offNavMeshCount} | NoCompletePathFromHub: {incompletePathCount}");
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

        sb.AppendLine();
    }
}
#endif
