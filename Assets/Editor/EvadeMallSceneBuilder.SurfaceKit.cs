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
    private const string TexConcreteFloorPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_ConcreteFloor.png";
    private const string TexCeilingGridPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_CeilingGrid.png";
    private const string TexWallPlasterPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_WallPlaster.png";
    private const string TexConcreteBlockPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_ConcreteBlock.png";
    private const string TexStoreGratePath = EvadeMallLayout.MaterialsFolderPath + "/Tex_StoreGrate.png";
    private const string TexStoreGlassPath = EvadeMallLayout.MaterialsFolderPath + "/Tex_StoreGlass.png";

    private static void ApplyProceduralSurfaceTextures(MallPalette palette)
    {
        EnsureFolderExists(EvadeMallLayout.MaterialsFolderPath);

        Texture2D terrazzo = GenerateOrLoadProceduralTexture(TexTerrazzoPath, 256, BuildTerrazzoPixels);
        Texture2D concreteFloor = GenerateOrLoadProceduralTexture(TexConcreteFloorPath, 256, BuildConcreteFloorPixels);
        Texture2D ceilingGrid = GenerateOrLoadProceduralTexture(TexCeilingGridPath, 256, BuildCeilingGridPixels);
        Texture2D wallPlaster = GenerateOrLoadProceduralTexture(TexWallPlasterPath, 256, BuildWallPlasterPixels);
        Texture2D concreteBlock = GenerateOrLoadProceduralTexture(TexConcreteBlockPath, 256, BuildConcreteBlockPixels);
        Texture2D storeGrate = GenerateOrLoadProceduralTexture(TexStoreGratePath, 256, BuildStoreGratePixels);
        Texture2D storeGlass = GenerateOrLoadProceduralTexture(TexStoreGlassPath, 256, BuildStoreGlassPixels);

        // Varied floor textures: terrazzo for retail/concourses, troweled concrete for service/garage
        AssignTextureToMaterial(palette.TileFloorGround, terrazzo);
        AssignTextureToMaterial(palette.TileFloorUpper, terrazzo);
        AssignTextureToMaterial(palette.FoodCourtFloor, terrazzo);
        AssignTextureToMaterial(palette.DeptStoreFloor, terrazzo);
        AssignTextureToMaterial(palette.ServiceFloor, concreteFloor);
        AssignTextureToMaterial(palette.GarageConcrete, concreteFloor);

        AssignTextureToMaterial(palette.CeilingAcoustic, ceilingGrid);

        // Varied wall textures: subtle matte plaster for retail/themed walls, cast concrete for service & pillars
        AssignTextureToMaterial(palette.WallPlaster, wallPlaster);
        AssignTextureToMaterial(palette.DeptWall, wallPlaster);
        AssignTextureToMaterial(palette.CinemaWall, wallPlaster);
        AssignTextureToMaterial(palette.ArcadeWall, wallPlaster);
        AssignTextureToMaterial(palette.ServiceWall, concreteBlock);
        AssignTextureToMaterial(palette.PillarConcrete, concreteBlock);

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

    // Subtle polished terrazzo tiles with fine stone micro-flecks and delicate low-contrast hairline seams
    private static Color32[] BuildTerrazzoPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        int tileStep = size / 2;

        for (int y = 0; y < size; y++)
        {
            int localY = y % tileStep;
            int cellY = y / tileStep;
            for (int x = 0; x < size; x++)
            {
                int localX = x % tileStep;
                int cellX = x / tileStep;

                float cellShift = (Hash2D(cellX, cellY, 17) - 0.5f) * 0.022f;
                float grain = (Hash2D(x, y, 41) - 0.5f) * 0.020f;
                float fleckSample = Hash2D(x / 2, y / 2, 93);
                float fleck = fleckSample > 0.94f ? -0.055f : (fleckSample < 0.05f ? 0.030f : 0f);

                float u = x / (float)size * Mathf.PI * 2f;
                float v = y / (float)size * Mathf.PI * 2f;
                float wear = (Mathf.Sin(u) * Mathf.Cos(v) + Mathf.Sin(u * 2f + 1.3f) * Mathf.Sin(v * 2f)) * 0.015f;

                bool isGrout = localX == 0 || localY == 0;
                float baseVal = isGrout ? 0.875f : 0.955f + cellShift + grain + fleck + wear;
                float r = Mathf.Clamp01(baseVal + 0.006f);
                float g = Mathf.Clamp01(baseVal);
                float b = Mathf.Clamp01(baseVal - 0.008f);
                pixels[y * size + x] = new Color(r, g, b, 1f);
            }
        }

        return pixels;
    }

    // Subtle troweled concrete floor with broad expansion joints (no small tile grid)
    private static Color32[] BuildConcreteFloorPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size * Mathf.PI * 2f;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size * Mathf.PI * 2f;
                float mottle = (Mathf.Sin(u) * Mathf.Sin(v) + 0.5f * Mathf.Cos(u * 2f - v * 2f)) * 0.028f;
                float grit = (Hash2D(x, y, 71) - 0.5f) * 0.025f;
                bool isJoint = x == 0 || y == 0;
                float val = isJoint ? 0.86f : Mathf.Clamp01(0.94f + mottle + grit);
                pixels[y * size + x] = new Color(val, val, Mathf.Clamp01(val + 0.005f), 1f);
            }
        }

        return pixels;
    }

    // Soft acoustic ceiling tiles with gentle low-contrast T-bar seams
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

                bool isTBar = lx < 2 || ly < 2;
                float tileTone = (Hash2D(cx, cy, 131) - 0.5f) * 0.025f;
                float fiber = (Hash2D(x, y, 211) - 0.5f) * 0.018f;

                float val = isTBar ? 0.865f : Mathf.Clamp01(0.96f + tileTone + fiber);
                pixels[y * size + x] = new Color(val, val, Mathf.Clamp01(val + 0.004f), 1f);
            }
        }

        return pixels;
    }

    // Subtle matte architectural plaster / stucco with faint vertical expansion lines (no repeating horizontal stripes)
    private static Color32[] BuildWallPlasterPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        int panelW = size / 2;

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size * Mathf.PI * 2f;
            for (int x = 0; x < size; x++)
            {
                int lx = x % panelW;
                int px = x / panelW;
                float u = x / (float)size * Mathf.PI * 2f;

                bool isSeam = lx == 0;
                float panelTone = (Hash2D(px, 0, 419) - 0.5f) * 0.014f;
                float stucco = (Hash2D(x, y, 509) - 0.5f) * 0.018f;
                float broadWave = (Mathf.Sin(u) * Mathf.Cos(v) + 0.4f * Mathf.Sin(u * 2f + v)) * 0.016f;

                float val = isSeam ? 0.905f : Mathf.Clamp01(0.96f + panelTone + stucco + broadWave);
                pixels[y * size + x] = new Color(val, val, Mathf.Clamp01(val - 0.004f), 1f);
            }
        }

        return pixels;
    }

    // Architectural cast-concrete / service blockwork for utility walls & structural pillars
    private static Color32[] BuildConcreteBlockPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        int courseH = size / 4;
        int blockW = size / 2;

        for (int y = 0; y < size; y++)
        {
            int cy = y / courseH;
            int ly = y % courseH;
            int xShift = (cy % 2) * (blockW / 2);

            for (int x = 0; x < size; x++)
            {
                int sx = (x + xShift) % size;
                int bx = sx / blockW;
                int lx = sx % blockW;

                bool isMortar = ly == 0 || lx == 0;
                float blockTone = (Hash2D(bx, cy, 557) - 0.5f) * 0.025f;
                float grain = (Hash2D(x, y, 577) - 0.5f) * 0.022f;
                float val = isMortar ? 0.88f : Mathf.Clamp01(0.95f + blockTone + grain);
                pixels[y * size + x] = new Color(val, val, val, 1f);
            }
        }

        return pixels;
    }

    // Refined corrugated metal security shutter slats with vertical guide tracks
    private static Color32[] BuildStoreGratePixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        const int slatHeight = 16;

        for (int y = 0; y < size; y++)
        {
            int sy = y % slatHeight;
            float slatCurve = Mathf.Sin((sy / (float)slatHeight) * Mathf.PI) * 0.10f;
            bool isGroove = sy == 0;

            for (int x = 0; x < size; x++)
            {
                bool isTrack = x < 3 || x >= size - 3;
                float brush = (Hash2D(x / 4, y, 613) - 0.5f) * 0.025f;
                float val = isTrack ? 0.74f : (isGroove ? 0.73f : 0.87f + slatCurve + brush);
                val = Mathf.Clamp01(val);
                pixels[y * size + x] = new Color(val, val, Mathf.Clamp01(val + 0.01f), 1f);
            }
        }

        return pixels;
    }

    // Clean storefront display glass with subtle mullions and soft sheen
    private static Color32[] BuildStoreGlassPixels(int size)
    {
        Color32[] pixels = new Color32[size * size];
        int mullionStep = size / 2;

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)size;
            bool isTransom = y < 4 || y >= size - 4;
            float dustBand = v < 0.12f ? -0.05f * (1f - v / 0.12f) : 0f;

            for (int x = 0; x < size; x++)
            {
                int lx = x % mullionStep;
                bool isMullion = lx < 3;
                float u = x / (float)size;
                float sheen = Mathf.Pow(Mathf.Max(0f, Mathf.Sin((u + v) * Mathf.PI * 2f)), 4f) * 0.12f;

                float val = (isMullion || isTransom) ? 0.76f : Mathf.Clamp01(0.87f + sheen + dustBand);
                pixels[y * size + x] = new Color(Mathf.Clamp01(val - 0.02f), val, Mathf.Clamp01(val + 0.04f), 1f);
            }
        }

        return pixels;
    }

    /// <summary>
    /// Applies consistent world-meter box-projected UVs to every textured architectural mesh and
    /// combined visual batch under root so floors, walls, ceilings, and storefronts tile cleanly
    /// without stretching. Preserves NavigationStatic, MeshRenderer, and Colliders.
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
            if (mainTex == null
                || string.IsNullOrEmpty(mainTex.name)
                || !mainTex.name.StartsWith("Tex_", StringComparison.Ordinal)
                || mainTex.name.IndexOf("FoodMenu", StringComparison.OrdinalIgnoreCase) >= 0
                || mainTex.name.IndexOf("MoviePoster", StringComparison.OrdinalIgnoreCase) >= 0
                || mainTex.name.IndexOf("ArcadeScreen", StringComparison.OrdinalIgnoreCase) >= 0
                || mainTex.name.IndexOf("BowlingScore", StringComparison.OrdinalIgnoreCase) >= 0
                || mainTex.name.IndexOf("CinemaProjected", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                continue;
            }

            float tileMeters = GetWorldTileMetersForTexture(mainTex.name);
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

    private static float GetWorldTileMetersForTexture(string texName)
    {
        if (string.IsNullOrEmpty(texName))
        {
            return 4.0f;
        }

        if (texName.IndexOf("Ceiling", StringComparison.OrdinalIgnoreCase) >= 0
            || texName.IndexOf("GroceryStock", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return 2.4f;
        }

        if (texName.IndexOf("Terrazzo", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return 3.0f;
        }

        if (texName.IndexOf("ConcreteFloor", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return 6.0f;
        }

        if (texName.IndexOf("WallPlaster", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return 5.0f;
        }

        if (texName.IndexOf("ConcreteBlock", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return 4.5f;
        }

        return 3.0f;
    }
}
#endif
