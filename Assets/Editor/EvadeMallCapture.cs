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
            // 1. Ensure classic Abandoned Mall (EvadeMall) is up-to-date and registered, then regenerate Mega Mall (EvadeMegaMall)
            EvadeClassicMallSceneBuilder.EnsureSceneBuiltAndRegistered(forceRebuild: false);
            EvadeMallSceneBuilder.BuildAndBakeScene();
            double navMeshBakeSeconds = EvadeMallSceneBuilder.LastNavMeshBakeSeconds;

            // 2. Clear any runtime fallback NavMesh handle, then open Mega Mall cleanly from disk
            EvadeMallSceneBuilder.ReleaseFallbackNavMeshInstance();
            NavMesh.RemoveAllNavMeshData();
            EditorSceneManager.OpenScene(EvadeMallLayout.SceneAssetPath, OpenSceneMode.Single);
            originalFog = RenderSettings.fog;

            // 3. Configure temporary URP-compatible capture camera matching in-game post-processing
            camGo = CreateCaptureCamera(out Camera cam);
            EnsureCaptureTargets(ref rt, ref readback);
            cam.targetTexture = rt;

            // Warmup render so URP shader variants, post-processing, RT state, and shadows initialize cleanly
            Physics.SyncTransforms();
            cam.orthographic = false;
            cam.fieldOfView = GameFovDegrees;
            cam.transform.position = new Vector3(0f, EyeHeightMeters, 15f);
            cam.transform.LookAt(new Vector3(0f, 3.0f, -8f), Vector3.up);
            cam.Render();

            // 4. Render all Mega Mall eye-level, elevated court overview, top-down cutaway, and NavMesh overlay JPGs
            ShotSpec[] shots = BuildShotList();
            List<string> shotWarnings = new List<string>();
            List<string> sightlineWarnings = new List<string>();
            List<string> writtenFiles = new List<string>(shots.Length + 3);
            List<ShotLuminanceResult> luminanceResults = new List<ShotLuminanceResult>(shots.Length);

            Vector3 hubQuery = new Vector3(0f, EvadeMallLayout.GroundFloorY + 0.5f, 11.0f);
            bool hubSampled = NavMesh.SamplePosition(hubQuery, out NavMeshHit hubHit, 4.0f, NavMesh.AllAreas);
            EvadeMallSceneBuilder.NavMeshConnectivityReport connectivity = hubSampled
                ? EvadeMallSceneBuilder.AnalyzeNavMeshConnectivity(hubHit.position)
                : new EvadeMallSceneBuilder.NavMeshConnectivityReport();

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
                List<UnityEngine.Object> overlayCleanup = null;

                try
                {
                    if (spec.NavMeshOverlayFloor >= 0)
                    {
                        overlayGo = CreateNavMeshFloorOverlay(
                            connectivity,
                            spec.NavMeshOverlayFloor,
                            out overlayCleanup);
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

                    if (overlayCleanup != null)
                    {
                        for (int ci = 0; ci < overlayCleanup.Count; ci++)
                        {
                            if (overlayCleanup[ci] != null)
                            {
                                UnityEngine.Object.DestroyImmediate(overlayCleanup[ci]);
                            }
                        }
                    }
                }
            }

            RenderSettings.fog = originalFog;

            int megaNavTris = GetActiveNavMeshTriangleCount();

            // 5. Collect Mega Mall diagnostics before switching to the classic Abandoned Mall scene
            string megaReportBody = BuildDiagnosticsReport(
                navMeshBakeSeconds,
                connectivity,
                writtenFiles,
                shotWarnings,
                sightlineWarnings,
                luminanceResults);

            // Clean up Mega Mall capture camera before loading the classic scene
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            camGo = null;

            // 6. Open classic Abandoned Mall (EvadeMall), verify its NavMesh, and capture 3 verification shots
            NavMesh.RemoveAllNavMeshData();
            EditorSceneManager.OpenScene(EvadeClassicMallLayout.SceneAssetPath, OpenSceneMode.Single);
            originalFog = RenderSettings.fog;
            int classicNavTris = GetActiveNavMeshTriangleCount();

            camGo = CreateCaptureCamera(out cam);
            EnsureCaptureTargets(ref rt, ref readback);
            cam.targetTexture = rt;
            Physics.SyncTransforms();

            ShotSpec[] classicShots = BuildClassicMallShotList();
            List<string> classicWrittenFiles = new List<string>(classicShots.Length);
            List<ShotLuminanceResult> classicLuminance = new List<ShotLuminanceResult>(classicShots.Length);
            for (int i = 0; i < classicShots.Length; i++)
            {
                ShotSpec spec = classicShots[i];
                RenderSettings.fog = spec.DisableFog ? false : originalFog;
                cam.orthographic = false;
                cam.fieldOfView = spec.FovOrOrthoSize;
                cam.nearClipPlane = spec.NearClip;
                cam.farClipPlane = spec.FarClip;
                cam.transform.position = spec.Position;
                cam.transform.LookAt(spec.LookAt, Vector3.up);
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
                classicWrittenFiles.Add(fileName);
                classicLuminance.Add(new ShotLuminanceResult(fileName, false, false, meanLumPct));
            }

            RenderSettings.fog = originalFog;

            // 7. Verify both scenes are enabled in EditorBuildSettings and have valid NavMesh assets
            bool classicInBuild = IsSceneEnabledInBuildSettings(EvadeClassicMallLayout.SceneAssetPath);
            bool megaInBuild = IsSceneEnabledInBuildSettings(EvadeMallLayout.SceneAssetPath);
            bool classicNavAssetExists = File.Exists(Path.GetFullPath(EvadeClassicMallLayout.NavMeshAssetPath));
            bool megaNavAssetExists = File.Exists(Path.GetFullPath(EvadeMallLayout.NavMeshAssetPath));
            bool dualMapCheckPassed = classicInBuild && megaInBuild && classicNavAssetExists && megaNavAssetExists && classicNavTris > 0 && megaNavTris > 0;

            StringBuilder fullReport = new StringBuilder(megaReportBody.Length + 1024);
            fullReport.Append(megaReportBody);
            fullReport.AppendLine();
            fullReport.AppendLine("=== Dual-Map Build Settings & NavMesh Check ===");
            fullReport.AppendLine($"ClassicMall ({EvadeClassicMallLayout.DisplayName} / {EvadeClassicMallLayout.SceneName}): InBuildSettings={classicInBuild}, NavMeshAsset={classicNavAssetExists}, NavMeshTris={classicNavTris}");
            fullReport.AppendLine($"MegaMall ({EvadeMallLayout.DisplayName} / {EvadeMallLayout.SceneName}): InBuildSettings={megaInBuild}, NavMeshAsset={megaNavAssetExists}, NavMeshTris={megaNavTris}");
            fullReport.AppendLine($"DualMapCheckPassed: {dualMapCheckPassed}");
            fullReport.AppendLine("--- Classic Mall Captured JPGs ---");
            for (int i = 0; i < classicLuminance.Count; i++)
            {
                fullReport.AppendLine($"  {classicLuminance[i].FileName}: {classicLuminance[i].MeanLuminancePercent:F1}%");
            }

            string reportPath = Path.Combine(outDir, "report.txt");
            File.WriteAllText(reportPath, fullReport.ToString(), new UTF8Encoding(false));

            if (!dualMapCheckPassed)
            {
                throw new InvalidOperationException(
                    $"[EvadeMallCapture] Dual-map check failed: Classic(inBuild={classicInBuild}, navAsset={classicNavAssetExists}, tris={classicNavTris}), Mega(inBuild={megaInBuild}, navAsset={megaNavAssetExists}, tris={megaNavTris}).");
            }

            Debug.Log($"[EvadeMallCapture] Captured {writtenFiles.Count} JPGs (including {classicWrittenFiles.Count} classic mall shots) and wrote {reportPath}");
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

    private static void EnsureCaptureTargets(ref RenderTexture rt, ref Texture2D readback)
    {
        if (rt == null)
        {
            rt = new RenderTexture(ShotWidth, ShotHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.hideFlags = HideFlags.HideAndDontSave;
            rt.Create();
        }
        else
        {
            rt.hideFlags = HideFlags.HideAndDontSave;
            if (!rt.IsCreated())
            {
                rt.Create();
            }
        }

        if (readback == null)
        {
            readback = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false);
            readback.hideFlags = HideFlags.HideAndDontSave;
        }
        else
        {
            readback.hideFlags = HideFlags.HideAndDontSave;
        }
    }

    private static GameObject CreateCaptureCamera(out Camera cam)
    {
        GameObject go = new GameObject("EvadeMallCapture_TempCamera");
        cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.14f, 1f);
        cam.cullingMask = ~0;
        cam.allowHDR = true;
        cam.allowMSAA = false;
        cam.nearClipPlane = 0.25f;
        cam.farClipPlane = 460f;

        UniversalAdditionalCameraData camData = go.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        return go;
    }

    private static int GetActiveNavMeshTriangleCount()
    {
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        return tri.indices != null ? tri.indices.Length / 3 : 0;
    }

    private static bool IsSceneEnabledInBuildSettings(string sceneAssetPath)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        if (scenes == null)
        {
            return false;
        }

        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].enabled && string.Equals(scenes[i].path, sceneAssetPath, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static ShotSpec[] BuildClassicMallShotList()
    {
        return new[]
        {
            new ShotSpec(
                "classic_01_atrium_overview",
                new Vector3(-21f, 10.5f, 17f),
                new Vector3(4f, 2.5f, -6f),
                fovOrOrthoSize: OverviewFovDegrees),
            new ShotSpec(
                "classic_02_ground_foodcourt",
                new Vector3(0f, EyeHeightMeters, 17f),
                new Vector3(0f, 2.4f, -10f)),
            new ShotSpec(
                "classic_03_mezzanine_balcony",
                new Vector3(-28f, EvadeClassicMallLayout.UpperFloorY + EyeHeightMeters, 12f),
                new Vector3(10f, EvadeClassicMallLayout.UpperFloorY + 0.6f, -8f)),
        };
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
        EvadeMallSceneBuilder.NavMeshConnectivityReport conn,
        int floorIndex,
        out List<UnityEngine.Object> cleanupObjects)
    {
        cleanupObjects = new List<UnityEngine.Object>(4);
        GameObject root = new GameObject($"EvadeMallCapture_NavMeshOverlay_F{floorIndex}");

        NavMeshTriangulation tri = conn.Triangulation;
        List<Vector3> greenVerts = new List<Vector3>(16384);
        List<int> greenIndices = new List<int>(32768);
        List<Vector3> redVerts = new List<Vector3>(2048);
        List<int> redIndices = new List<int>(4096);

        if (tri.vertices != null && tri.indices != null)
        {
            int triCount = tri.indices.Length / 3;
            for (int t = 0; t < triCount; t++)
            {
                Vector3 a = tri.vertices[tri.indices[t * 3]];
                Vector3 b = tri.vertices[tri.indices[t * 3 + 1]];
                Vector3 c = tri.vertices[tri.indices[t * 3 + 2]];
                float avgY = (a.y + b.y + c.y) / 3f;

                int triFloor = avgY < EvadeMallSceneBuilder.NavMeshFloor0MaxY
                    ? 0
                    : (avgY < EvadeMallSceneBuilder.NavMeshFloor1MaxY ? 1 : 2);
                if (triFloor != floorIndex)
                {
                    continue;
                }

                bool reachable = conn.IsTriangleReachableFromHub(t);
                List<Vector3> dstVerts = reachable ? greenVerts : redVerts;
                List<int> dstIndices = reachable ? greenIndices : redIndices;
                float yLift = reachable ? 0.18f : 0.26f;

                int baseIdx = dstVerts.Count;
                dstVerts.Add(new Vector3(a.x, a.y + yLift, a.z));
                dstVerts.Add(new Vector3(b.x, b.y + yLift, b.z));
                dstVerts.Add(new Vector3(c.x, c.y + yLift, c.z));

                // Emit both windings so top-down ortho always sees every NavMesh triangle
                dstIndices.Add(baseIdx);
                dstIndices.Add(baseIdx + 1);
                dstIndices.Add(baseIdx + 2);
                dstIndices.Add(baseIdx);
                dstIndices.Add(baseIdx + 2);
                dstIndices.Add(baseIdx + 1);
            }
        }

        if (greenIndices.Count > 0)
        {
            CreateOverlayChild(root.transform, $"NavMeshOverlay_F{floorIndex}_Reachable", greenVerts, greenIndices, new Color(0.10f, 0.96f, 0.30f, 1f), cleanupObjects);
        }

        if (redIndices.Count > 0)
        {
            CreateOverlayChild(root.transform, $"NavMeshOverlay_F{floorIndex}_Unreachable", redVerts, redIndices, new Color(0.96f, 0.14f, 0.14f, 1f), cleanupObjects);
        }

        return root;
    }

    private static void CreateOverlayChild(
        Transform parent,
        string name,
        List<Vector3> verts,
        List<int> indices,
        Color color,
        List<UnityEngine.Object> cleanupObjects)
    {
        Mesh mesh = new Mesh
        {
            name = name,
            indexFormat = IndexFormat.UInt32,
        };
        mesh.SetVertices(verts);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", color);
        }

        if (mat.HasProperty("_Color"))
        {
            mat.SetColor("_Color", color);
        }

        cleanupObjects.Add(mesh);
        cleanupObjects.Add(mat);

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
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
            // Open central Sears aisle framing replaced open clothing gondolas, side displays, mannequins, and supported signs
            new ShotSpec("06_Core_DepartmentStore", new Vector3(-65f, gEye, 27.5f), new Vector3(-56f, 2.2f, 56f)),
            // Inside Theater 2 rear entry looking down red stadium seating rows toward the glowing screen & EXIT sign
            new ShotSpec("07_Core_Cinema", new Vector3(54.5f, 8.2f, 46.0f), new Vector3(95.0f, 5.2f, 46.0f)),
            // Mid-arcade aisle framing glowing cabinet banks, prize kiosk & central climbable play tower
            new ShotSpec("08_Core_ArcadePlayZone", new Vector3(-44.0f, gEye, -32.5f), new Vector3(-63.0f, 2.4f, -43.5f)),
            // Diagonal drive-aisle sweep framing dense outer & inner parked car rows, columns, low dividers & uncropped signage
            new ShotSpec("09_Core_ParkingGarage", new Vector3(48.8f, gEye, -29.5f), new Vector3(43.0f, 2.0f, -55.0f)),
            new ShotSpec("10_Core_BackOfHouse", new Vector3(-102f, gEye, -18f), new Vector3(-102f, 2.2f, 34f)),

            // ---- 14 Expansion Zones (eye-level, hand-placed to frame storefronts, landmarks, and lanes) ----
            // Diagonal across Ring Concourses framing storefronts & awnings on both walls plus center kiosks
            new ShotSpec("11_Exp_NorthRingConcourse", new Vector3(-78f, gEye, 92.0f), new Vector3(-18f, 2.5f, 97.5f)),
            new ShotSpec("12_Exp_SouthRingConcourse", new Vector3(78f, gEye, -92.0f), new Vector3(18f, 2.5f, -97.5f)),
            new ShotSpec("13_Exp_WestRingConcourse", new Vector3(-113.5f, gEye, -52f), new Vector3(-121.5f, 2.6f, 10f)),
            new ShotSpec("14_Exp_EastRingConcourse", new Vector3(113.5f, gEye, 52f), new Vector3(121.5f, 2.6f, -10f)),
            // Open central promenade of East Anchor Store clear of display islands, framing open gondolas, mannequins & double-sided signs
            new ShotSpec("15_Exp_EastAnchorStore", new Vector3(162f, gEye, 42f), new Vector3(168f, 2.2f, -10f)),
            new ShotSpec("16_Exp_WestCourt", new Vector3(-164f, gEye, 15f), new Vector3(-164f, 5.5f, -10f)),
            // Ground-floor EastCourt view clear of L2 railing, framing rotunda centerpiece + 3-story vaulted atrium
            new ShotSpec("17_Exp_EastCourt", new Vector3(140f, gEye, 84f), new Vector3(166f, 4.5f, 108f)),
            // Ground-floor KidsPlayZone view clear of L2 railing, framing full 3-story climbable play tower & vault
            new ShotSpec("18_Exp_KidsPlayZone", new Vector3(-142f, gEye, -66f), new Vector3(-164f, 4.5f, -92f)),
            // Looking down Supermarket checkouts, stocked grocery aisles, produce bins & freezers
            new ShotSpec("19_Exp_Supermarket", new Vector3(-103f, gEye, 110f), new Vector3(-86f, 2.2f, 140f)),
            // Down NordicWarehouse central safety spine framing open steel pallet racks & showroom entry
            new ShotSpec("20_Exp_NordicWarehouse", new Vector3(-164f, gEye, 84f), new Vector3(-164f, 2.8f, 134f)),
            // Clear diagonal across Botanical Plaza dry pond, mossy planters, iron columns & 3-story skylight
            new ShotSpec("21_Exp_BotanicalPlaza", new Vector3(36f, gEye, 112f), new Vector3(68f, 4.2f, 129f)),
            // Bowler approach promenade framing maple lanes, glowing pins, ball racks, scoring screens & seating without ramp obstruction
            new ShotSpec("22_Exp_BowlingAlley", new Vector3(-111.0f, gEye, -130.5f), new Vector3(-62.0f, 2.2f, -141.5f)),
            new ShotSpec("23_Exp_SouthLoadingHub", new Vector3(64f, gEye, -114f), new Vector3(64f, 2.2f, -146f)),
            // Main service-bay aisle framing twin rows of red hydraulic lifts, cars, tool chests, workbenches, tire rows & parts counter
            new ShotSpec("24_Exp_AutoCenter", new Vector3(154.0f, gEye, -131.0f), new Vector3(159.5f, 2.1f, -92.0f)),

            // ---- 6 Elevated Overview Shots of the 3-Story Courts & Atrium ----
            new ShotSpec("25_Overview_CentralAtrium", new Vector3(-22f, 12.2f, 18f), new Vector3(6f, 1.5f, -10f), false, OverviewFovDegrees),
            new ShotSpec("26_Overview_FoodCourt", new Vector3(-20f, 12.2f, -32f), new Vector3(6f, 1.5f, -56f), false, OverviewFovDegrees),
            new ShotSpec("27_Overview_WestCourt_3Story", new Vector3(-148.6f, 16.6f, 32.8f), new Vector3(-166f, 2.5f, 10f), false, OverviewFovDegrees),
            new ShotSpec("28_Overview_EastCourt_3Story", new Vector3(148.6f, 16.6f, 122.8f), new Vector3(166f, 2.5f, 100f), false, OverviewFovDegrees),
            new ShotSpec("29_Overview_KidsPlay_3Story", new Vector3(-148.6f, 16.6f, -69.2f), new Vector3(-165f, 3.0f, -92f), false, OverviewFovDegrees),
            new ShotSpec("30_Overview_Botanical_3Story", new Vector3(41.5f, 16.6f, 127f), new Vector3(68f, 2.0f, 127f), false, OverviewFovDegrees),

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
        EvadeMallSceneBuilder.NavMeshConnectivityReport connectivity,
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

        sb.AppendLine("--- NavMesh Triangulation Flood-Fill Components ---");
        sb.AppendLine($"TotalComponents: {connectivity.Components.Count} | HubComponent: C{connectivity.HubComponentId}");
        for (int c = 0; c < connectivity.Components.Count && c < 25; c++)
        {
            EvadeMallSceneBuilder.NavMeshComponentInfo ci = connectivity.Components[c];
            string role = ci.IsHubComponent ? "HUB_REACHABLE (green)" : "UNREACHABLE (red)";
            sb.AppendLine(
                $"  C{ci.ComponentId} [{role}]: tris={ci.TriangleCount}, area={ci.AreaSqMeters:F1} m2, y=[{ci.MinY:F1}..{ci.MaxY:F1}], centroid=({ci.Centroid.x:F1}, {ci.Centroid.y:F1}, {ci.Centroid.z:F1})");
        }

        if (connectivity.Components.Count > 25)
        {
            sb.AppendLine($"  ... and {connectivity.Components.Count - 25} more small components");
        }

        sb.AppendLine();

        AuditSpawnList(
            sb,
            "PlayerSpawns",
            mapBound != null ? mapBound.spawnPos : null,
            hubOnNavMesh,
            hubHit.position,
            connectivity);

        AuditSpawnList(
            sb,
            "ChaserSpawns",
            chaserSpawns != null ? chaserSpawns.chaserSpawns : null,
            hubOnNavMesh,
            hubHit.position,
            connectivity);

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
        Vector3 hubPos,
        EvadeMallSceneBuilder.NavMeshConnectivityReport connectivity)
    {
        sb.AppendLine($"--- {label} NavMesh Audit ---");
        if (spawns == null || spawns.Count == 0)
        {
            sb.AppendLine("Total: 0 (MISSING)");
            sb.AppendLine();
            return;
        }

        int offNavMeshCount = 0;
        int disconnectedCompCount = 0;
        int directPathCompleteCount = 0;
        int partialButConnectedCount = 0;
        List<string> failures = new List<string>();
        List<string> partialNotes = new List<string>();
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
                int compId = connectivity.GetComponentIdForPoint(hit.position);
                bool inHubComponent = connectivity.IsPointConnectedToHub(hit.position);
                bool directComplete = EvadeMallSceneBuilder.TryComputeDirectPath(
                    hubPos,
                    hit.position,
                    path,
                    out NavMeshPathStatus directStatus,
                    out Vector3 pathEnd);

                if (inHubComponent)
                {
                    if (directComplete)
                    {
                        directPathCompleteCount++;
                    }
                    else
                    {
                        partialButConnectedCount++;
                        partialNotes.Add(
                            $"  [CONNECTED_FLOODFILL_BUT_DIRECT_{directStatus}] {t.name} comp=C{compId} at ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}) -> nav ({hit.position.x:F1}, {hit.position.y:F1}, {hit.position.z:F1}) | partialEnd=({pathEnd.x:F1}, {pathEnd.y:F1}, {pathEnd.z:F1})");
                    }
                }
                else
                {
                    disconnectedCompCount++;
                    failures.Add(
                        $"  [DISCONNECTED_COMPONENT:C{compId} direct={directStatus}] {t.name} at ({pos.x:F1}, {pos.y:F1}, {pos.z:F1}) -> nav ({hit.position.x:F1}, {hit.position.y:F1}, {hit.position.z:F1}) | partialEnd=({pathEnd.x:F1}, {pathEnd.y:F1}, {pathEnd.z:F1})");
                }
            }
        }

        int connectedCount = spawns.Count - offNavMeshCount - disconnectedCompCount;
        sb.AppendLine($"Total: {spawns.Count} | FloodFillConnected: {connectedCount} (DirectPathComplete: {directPathCompleteCount}, DirectPartialSameComp: {partialButConnectedCount}) | OffNavMesh: {offNavMeshCount} | DisconnectedComponent: {disconnectedCompCount}");
        if (failures.Count == 0)
        {
            sb.AppendLine("  All spawns on NavMesh in hub-connected component C0.");
        }
        else
        {
            for (int i = 0; i < failures.Count; i++)
            {
                sb.AppendLine(failures[i]);
            }
        }

        for (int i = 0; i < partialNotes.Count; i++)
        {
            sb.AppendLine(partialNotes[i]);
        }

        sb.AppendLine();
    }
}
#endif
