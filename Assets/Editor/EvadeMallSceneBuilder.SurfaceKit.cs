#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Evade;
using TMPro;
using UnityEditor;
using UnityEngine;

public static partial class EvadeMallSceneBuilder
{
    private const string TexTerrazzoPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_TerrazzoFloor.png";
    private const string TexCeilingGridPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_CeilingGrid.png";
    private const string TexWallPanelsPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_WallPanels.png";
    private const string TexStoreGratePath = EvadeMallLayout.MaterialsFolderPath + "/Tex_StoreGrate.png";
    private const string TexStoreGlassPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_StoreGlass.png";

    private static void ApplyProceduralSurfaceTextures(MallPalette palette)
    {
        EnsureFolderExists(EvadeMallLayout.MaterialsFolderPath);

        Texture2D terrazzo = GenerateOrLoadProceduralTexture(TexTerrazzoPath, 256, BuildTerrazzoPixels);
        Texture2D ceilingGrid = GenerateOrLoadProceduralTexture(TexCeilingGridPath, 256, BuildCeilingGridPixels);
        Texture2D wallPanels = GenerateOrLoadProceduralTexture(TexWallPanelsPath, 256, BuildWallPanelPixels);
        Texture2D storeGrate = GenerateOrLoadProceduralTexture(TexStoreGratePath, 256, BuildStoreGratePixels);
        Texture2D storeGlass = GenerateOrLoadProceduralTexture(TexStoreGlassPath, 256, BuildStoreGlassPixels);

        AssignTextureToMaterial(palette.TileFloorGround, terrazzo);
        AssignTextureToMaterial(palette.TileFloorUpper, terrazzo);
        AssignTextureToMaterial(palette.FoodCourtFloor, terrazzo);
        AssignTextureToMaterial(palette.DeptStoreFloor, terrazzo);
        AssignTextureToMaterial(palette.ServiceFloor, terrazzo);
        AssignTextureToMaterial(palette.GarageConcrete, terrazzo);

        AssignTextureToMaterial(palette.CeilingAcoustic, ceilingGrid);

        AssignTextureToMaterial(palette.WallPlaster, wallPanels);
        AssignTextureToMaterial(palette.DeptWall, wallPanels);
        AssignTextureToMaterial(palette.ServiceWall, wallPanels);
        AssignTextureToMaterial(palette.PillarConcrete, wallPanels);
        AssignTextureToMaterial(palette.CinemaWall, wallPanels);
        AssignTextureToMaterial(palette.ArcadeWall, wallPanels);

        AssignTextureToMaterial(palette.StoreGrateMetal, storeGrate);
        AssignTextureToMaterial(palette.RailingGlass, storeGlass);

        Material ringGlass = AssetDatabase.LoadAssetAtPath<Material>(EvadeMallLayout.MaterialsFolderPath + "/B2_RingStoreGlass.mat");
        if (ringGlass != null)
        {
            AssignTextureToMaterial(ringGlass, storeGlass);
        }
    }

    private static void AssignTextureToMaterial(Material mat, Texture2D tex)
    {
        if (mat == null || tex == null)
        {
            return;
        }

        if (mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", Vector2.one);
        }

        if (mat.HasProperty("_MainTex"))
        {
            mat.SetTexture("_MainTex", tex);
            mat.SetTextureScale("_MainTex", Vector2.one);
        }

        EditorUtility.SetDirty(mat);
    }

    private static Texture2D GenerateOrLoadProceduralTexture(
        string assetPath,
        int size,
        Func<int, Color32[]> pixelGenerator)
    {
        string fullPath = Path.GetFullPath(assetPath);
        string dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        Texture2D temp = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: false);
        temp.SetPixels32(pixelGenerator(size));
        temp.Apply(false, false);
        byte[] pngBytes = temp.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(temp);

        File.WriteAllBytes(fullPath, pngBytes);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                changed = true;
            }

            if (importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                changed = true;
            }

            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                changed = true;
            }

            if (importer.anisoLevel != 4)
            {
                importer.anisoLevel = 4;
                changed = true;
            }

            if (!importer.sRGBTexture)
            {
                importer.sRGBTexture = true;
                changed = true;
            }

            if (!importer.mipmapEnabled)
            {
                importer.mipmapEnabled = true;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static float Hash2D(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0x7FFFFFFF) / (float)0x7FFFFFFF;
        }
    }

    // Tileable 4x4 terrazzo stone floor tiles with subtle aggregate flecks and dusty grout joints
    private static Color32[] BuildTerrazzoPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        int tileStep = size / 4;

        for (int y = 0; y < size; y++)
        {
            int localY = y % tileStep;
            int cellY = y / tileStep;
            for (int x = 0; x < size; x++)
            {
                int localX = x % tileStep;
                int cellX = x / tileStep;

                float cellShift = (Hash2D(cellX, cellY, 17) - 0.5f) * 0.045f;
                float grain = (Hash2D(x, y, 41) - 0.5f) * 0.035f;
                float fleckSample = Hash2D(x / 2, y / 2, 93);
                float fleck = fleckSample > 0.91f ? -0.10f : (fleckSample < 0.07f ? 0.055f : 0f);

                // Subtle dusty scuff cloud using smooth periodic sin/cos waves (100% seamless)
                float u = x / (float)size * Mathf.PI * 2f;
                float v = y / (float)size * Mathf.PI * 2f;
                float wear = (Mathf.Sin(u) * Mathf.Cos(v) + Mathf.Sin(u * 2f + 1.3f) * Mathf.Sin(v * 2f)) * 0.022f;

                bool isGrout = localX < 2 || localY < 2;
                float baseVal = isGrout ? 0.74f : 0.94f + cellShift + grain + fleck + wear;
                float r = Mathf.Clamp01(baseVal + 0.01f);
                float g = Mathf.Clamp01(baseVal);
                float b = Mathf.Clamp01(baseVal - 0.015f);
                pixels[y * size + x] = new Color(r, g, b, 1f);
            }
        }

        return pixels;
    }

    // Tileable 2x4 acoustic suspended ceiling grid with T-bar seams and faint aging
    private static Color32[] BuildCeilingGridPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        int stepX = size / 2;
        int stepY = size / 4;

        for (int y = 0; y < size; y++)
        {
            int ly = y % stepY;
            int cy = y / stepY;
            for (int x = 0; x < size; x++)
            {
                int lx = x % stepX;
                int cx = x / stepX;

                bool isTBar = lx < 3 || lx >= stepX - 2 || ly < 3 || ly >= stepY - 2;
                float tileTone = (Hash2D(cx, cy, 131) - 0.5f) * 0.06f;
                float pinHole = Hash2D(x, y, 211) > 0.92f ? -0.07f : 0f;
                float stain = (Hash2D(cx, cy, 307) > 0.78f) ? -0.05f : 0f;

                float val = isTBar ? 0.70f : Mathf.Clamp01(0.95f + tileTone + pinHole + stain);
                pixels[y * size + x] = new Color(val, val, Mathf.Clamp01(val + 0.01f), 1f);
            }
        }

        return pixels;
    }

    // Tileable architectural wall panels with vertical seams, wainscot rail, and lower wear/grime
    private static Color32[] BuildWallPanelPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        int panelW = size / 4;

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            // Subtle lower-wall grime gradient (tiles cleanly across vertical heights)
            float lowerWear = v < 0.22f ? -0.09f * (1f - v / 0.22f) : 0f;
            bool isRail = y >= (int)(size * 0.22f) && y <= (int)(size * 0.25f);
            bool isBaseboard = y < 8;

            for (int x = 0; x < size; x++)
            {
                int lx = x % panelW;
                int px = x / panelW;

                bool isSeam = lx < 2;
                float panelTone = (Hash2D(px, 0, 419) - 0.5f) * 0.035f;
                float plasterGrain = (Hash2D(x, y, 509) - 0.5f) * 0.03f;
                float smudge = Mathf.Sin(x / (float)size * Mathf.PI * 4f) * Mathf.Cos(v * Mathf.PI * 2f) * 0.018f;

                float val;
                if (isBaseboard)
                {
                    val = 0.74f;
                }
                else if (isRail)
                {
                    val = 0.80f;
                }
                else if (isSeam)
                {
                    val = 0.78f;
                }
                else
                {
                    val = 0.95f + panelTone + plasterGrain + lowerWear + smudge;
                }

                val = Mathf.Clamp01(val);
                pixels[y * size + x] = new Color(val, val, Mathf.Clamp01(val - 0.01f), 1f);
            }
        }

        return pixels;
    }

    // Tileable corrugated metal security shutter slats with vertical guide tracks
    private static Color32[] BuildStoreGratePixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        const int slatHeight = 16;

        for (int y = 0; y < size; y++)
        {
            int sy = y % slatHeight;
            float slatCurve = Mathf.Sin((sy / (float)slatHeight) * Mathf.PI) * 0.14f;
            bool isGroove = sy <= 1;

            for (int x = 0; x < size; x++)
            {
                bool isTrack = x < 4 || x >= size - 4;
                float brush = (Hash2D(x / 4, y, 613) - 0.5f) * 0.04f;
                float val = isTrack ? 0.68f : (isGroove ? 0.66f : 0.84f + slatCurve + brush);
                val = Mathf.Clamp01(val);
                pixels[y * size + x] = new Color(val, val, Mathf.Clamp01(val + 0.015f), 1f);
            }
        }

        return pixels;
    }

    // Tileable storefront display glass with vertical mullions and subtle diagonal reflection streaks
    private static Color32[] BuildStoreGlassPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        int mullionStep = size / 2;

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            bool isTransom = y < 5 || y >= size - 5 || (y >= size / 2 - 2 && y <= size / 2 + 2);
            float dustBand = v < 0.16f ? -0.08f * (1f - v / 0.16f) : 0f;

            for (int x = 0; x < size; x++)
            {
                int lx = x % mullionStep;
                bool isMullion = lx < 4;
                float u = x / (float)size;
                float sheen = Mathf.Pow(Mathf.Max(0f, Mathf.Sin((u + v) * Mathf.PI * 2f)), 4f) * 0.16f;

                float val = (isMullion || isTransom) ? 0.72f : Mathf.Clamp01(0.84f + sheen + dustBand);
                pixels[y * size + x] = new Color(Mathf.Clamp01(val - 0.03f), val, Mathf.Clamp01(val + 0.05f), 1f);
            }
        }

        return pixels;
    }

    /// <summary>
    /// Applies consistent world-meter box-projected UVs to every textured architectural mesh and
    /// combined visual batch under root so floors, walls, ceilings, and storefronts tile cleanly
    /// without stretching across 40m slabs. Preserves NavigationStatic, MeshRenderer, and Colliders.
    /// </summary>
    private static void ApplyWorldSpaceBoxUVs(Transform root)
    {
        if (root == null)
        {
            return;
        }

        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(includeInactive: false);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.GetComponent<TMP_Text>() != null)
            {
                continue;
            }

            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || mr.sharedMaterial == null)
            {
                continue;
            }

            Material mat = mr.sharedMaterial;
            Texture mainTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : mat.mainTexture;
            if (mainTex == null || string.IsNullOrEmpty(mainTex.name) || !mainTex.name.StartsWith("Tex_", StringComparison.Ordinal))
            {
                continue;
            }

            float tileMeters = GetWorldTileMetersForMaterial(mat.name);
            bool isAlreadyUniqueBatch = mf.sharedMesh.name != null && mf.sharedMesh.name.StartsWith("VisualBatch_", StringComparison.Ordinal);

            Mesh targetMesh;
            if (isAlreadyUniqueBatch)
            {
                targetMesh = mf.sharedMesh;
            }
            else
            {
                targetMesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
                targetMesh.name = mf.gameObject.name + "_WorldUV";
                mf.sharedMesh = targetMesh;
            }

            Vector3[] verts = targetMesh.vertices;
            Vector3[] normals = targetMesh.normals;
            if (verts == null || normals == null || normals.Length != verts.Length)
            {
                continue;
            }

            Vector2[] uvs = new Vector2[verts.Length];
            Matrix4x4 l2w = mf.transform.localToWorldMatrix;
            float invTile = 1f / tileMeters;

            for (int v = 0; v < verts.Length; v++)
            {
                Vector3 wp = l2w.MultiplyPoint3x4(verts[v]);
                Vector3 wn = l2w.MultiplyVector(normals[v]).normalized;
                float ax = Mathf.Abs(wn.x);
                float ay = Mathf.Abs(wn.y);
                float az = Mathf.Abs(wn.z);

                if (ay >= ax && ay >= az)
                {
                    uvs[v] = new Vector2(wp.x * invTile, wp.z * invTile);
                }
                else if (ax >= az)
                {
                    uvs[v] = new Vector2(wp.z * invTile, wp.y * invTile);
                }
                else
                {
                    uvs[v] = new Vector2(wp.x * invTile, wp.y * invTile);
                }
            }

            targetMesh.uv = uvs;
        }
    }

    private static float GetWorldTileMetersForMaterial(string matName)
    {
        if (string.IsNullOrEmpty(matName))
        {
            return 4.0f;
        }

        if (matName.IndexOf("Ceiling", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return 2.4f;
        }

        if (matName.IndexOf("Grate", StringComparison.OrdinalIgnoreCase) >= 0
            || matName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return 3.0f;
        }

        return 4.0f;
    }
}
#endif
