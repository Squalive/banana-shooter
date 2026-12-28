using System;
using UnityEngine;

namespace Evade
{
    /// <summary>
    /// Loads Evade assets from Assets/Resources/Evade so real textures and audio clips can be
    /// dropped in later with zero code changes, falling back to procedural placeholders if absent.
    /// </summary>
    public static class EvadeAssetLibrary
    {
        public const string VoteIconResourcePath = "Evade/VoteIcon";
        public const string ChasersResourceFolder = "Evade/Chasers";
        public const string AudioResourceFolder = "Evade/Audio";

        private static Texture2D _cachedVoteIcon;
        private static Texture2D[] _cachedChaserTextures;
        private static string[] _cachedChaserNames;
        private static AudioClip[] _cachedAudioClips;
        private static string[] _cachedAudioNames;
        private static bool _audioClipsLoaded;
        private static AudioClip[] _proceduralAudioClips;
        private static Texture2D _cachedRedVignette;

        public static Texture2D GetVoteIcon()
        {
            if (_cachedVoteIcon != null)
            {
                return _cachedVoteIcon;
            }

            Texture2D loaded = Resources.Load<Texture2D>(VoteIconResourcePath);
            if (loaded != null)
            {
                _cachedVoteIcon = loaded;
                return _cachedVoteIcon;
            }

            _cachedVoteIcon = BuildProceduralVoteIcon();
            return _cachedVoteIcon;
        }

        public static Texture2D[] GetChaserTextures()
        {
            if (HasValidCachedEntries(_cachedChaserTextures))
            {
                return _cachedChaserTextures;
            }

            Texture2D[] loaded = Resources.LoadAll<Texture2D>(ChasersResourceFolder);
            if (loaded != null && loaded.Length > 0)
            {
                Array.Sort(loaded, (a, b) => string.CompareOrdinal(a != null ? a.name : string.Empty, b != null ? b.name : string.Empty));
                _cachedChaserTextures = loaded;
                _cachedChaserNames = ExtractNames(loaded);
                return _cachedChaserTextures;
            }

            _cachedChaserTextures = new[]
            {
                BuildProceduralChaserTexture(0),
                BuildProceduralChaserTexture(1),
                BuildProceduralChaserTexture(2),
                BuildProceduralChaserTexture(3),
            };
            _cachedChaserNames = ExtractNames(_cachedChaserTextures);
            return _cachedChaserTextures;
        }

        private static string[] ExtractNames<T>(T[] items) where T : UnityEngine.Object
        {
            if (items == null || items.Length == 0)
            {
                return Array.Empty<string>();
            }

            string[] names = new string[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                names[i] = items[i] != null ? items[i].name : string.Empty;
            }

            return names;
        }

        private static bool HasValidCachedEntries<T>(T[] items) where T : UnityEngine.Object
        {
            if (items == null || items.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null)
                {
                    return false;
                }
            }

            return true;
        }

        public static System.Collections.Generic.List<byte> SelectRoundVariantIndices(int desiredCount)
        {
            GetChaserTextures();
            return EvadeAssetPairing.SelectRoundTextureIndices(
                _cachedChaserNames,
                desiredCount,
                max => UnityEngine.Random.Range(0, max));
        }

        public static Texture2D GetChaserTexture(int variantIndex, out string assetName)
        {
            Texture2D[] textures = GetChaserTextures();
            int safeIndex = ((variantIndex % textures.Length) + textures.Length) % textures.Length;
            Texture2D tex = textures[safeIndex];
            assetName = tex != null ? tex.name : string.Empty;
            return tex;
        }

        public static AudioClip[] GetChaserAudioClips(int variantIndex, string pairedTextureName)
        {
            // Always resolve the paired texture name if omitted so image and sound stay strictly paired by stem.
            if (string.IsNullOrEmpty(pairedTextureName))
            {
                GetChaserTexture(variantIndex, out pairedTextureName);
            }
            else if (!HasValidCachedEntries(_cachedChaserTextures))
            {
                GetChaserTextures();
            }

            if (!_audioClipsLoaded || (_cachedAudioClips != null && _cachedAudioClips.Length > 0 && !HasValidCachedEntries(_cachedAudioClips)))
            {
                _audioClipsLoaded = true;
                AudioClip[] loaded = Resources.LoadAll<AudioClip>(AudioResourceFolder);
                if (loaded != null && loaded.Length > 0)
                {
                    Array.Sort(loaded, (a, b) => string.CompareOrdinal(a != null ? a.name : string.Empty, b != null ? b.name : string.Empty));
                    _cachedAudioClips = loaded;
                    _cachedAudioNames = ExtractNames(loaded);
                }
                else
                {
                    _cachedAudioClips = Array.Empty<AudioClip>();
                    _cachedAudioNames = Array.Empty<string>();
                }
            }

            if (_cachedAudioClips.Length > 0)
            {
                System.Collections.Generic.List<int> clipIndices = EvadeAssetPairing.ResolveClipIndices(
                    pairedTextureName,
                    _cachedAudioNames,
                    _cachedChaserNames,
                    variantIndex);
                if (clipIndices.Count > 0)
                {
                    AudioClip[] result = new AudioClip[clipIndices.Count];
                    int write = 0;
                    for (int i = 0; i < clipIndices.Count; i++)
                    {
                        int idx = clipIndices[i];
                        if (idx >= 0 && idx < _cachedAudioClips.Length && _cachedAudioClips[idx] != null)
                        {
                            result[write++] = _cachedAudioClips[idx];
                        }
                    }

                    if (write == result.Length)
                    {
                        return result;
                    }

                    if (write > 0)
                    {
                        Array.Resize(ref result, write);
                        return result;
                    }
                }
            }

            if (!HasValidCachedEntries(_proceduralAudioClips))
            {
                _proceduralAudioClips = new[]
                {
                    BuildProceduralLoopClip(0),
                    BuildProceduralLoopClip(1),
                    BuildProceduralLoopClip(2),
                    BuildProceduralLoopClip(3),
                };
            }

            int fallbackIndex = ((variantIndex % _proceduralAudioClips.Length) + _proceduralAudioClips.Length) % _proceduralAudioClips.Length;
            return new[] { _proceduralAudioClips[fallbackIndex] };
        }

        public static AudioClip GetChaserAudioClip(int variantIndex, string pairedTextureName)
        {
            AudioClip[] clips = GetChaserAudioClips(variantIndex, pairedTextureName);
            return clips != null && clips.Length > 0 ? clips[0] : null;
        }

        public static Texture2D GetRedVignetteTexture()
        {
            if (_cachedRedVignette != null)
            {
                return _cachedRedVignette;
            }

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "EvadeRedVignette";
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float radial = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                    // Subtle crimson wash even near center, much denser around screen edges.
                    float edgeAlpha = Mathf.Clamp01(0.28f + 0.72f * radial * radial);
                    tex.SetPixel(x, y, new Color(0.78f, 0.03f, 0.04f, edgeAlpha));
                }
            }

            tex.Apply();
            _cachedRedVignette = tex;
            return _cachedRedVignette;
        }

        private static Texture2D BuildProceduralVoteIcon()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "EvadePlaceholderVoteIcon";
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color bg = new Color(0.11f, 0.04f, 0.06f, 1f);
            Color border = new Color(0.92f, 0.22f, 0.18f, 1f);
            Color accent = new Color(1f, 0.85f, 0.25f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x < 6 || x >= size - 6 || y < 6 || y >= size - 6;
                    float dx = (x - size * 0.5f) / (size * 0.5f);
                    float dy = (y - size * 0.5f) / (size * 0.5f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    Color c = isBorder ? border : bg;
                    if (!isBorder && dist < 0.62f && dist > 0.50f)
                    {
                        c = border;
                    }
                    else if (!isBorder && dist <= 0.50f)
                    {
                        bool leftEye = Mathf.Abs(dx + 0.18f) < 0.08f && Mathf.Abs(dy - 0.10f) < 0.08f;
                        bool rightEye = Mathf.Abs(dx - 0.18f) < 0.08f && Mathf.Abs(dy - 0.10f) < 0.08f;
                        bool mouth = Mathf.Abs(dx) < 0.26f && Mathf.Abs(dy + 0.16f) < 0.05f;
                        if (leftEye || rightEye || mouth)
                        {
                            c = accent;
                        }
                    }

                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D BuildProceduralChaserTexture(int variant)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = $"EvadeProceduralChaser_{variant}";
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] palette =
            {
                new Color(0.95f, 0.15f, 0.15f, 1f),
                new Color(1.00f, 0.85f, 0.15f, 1f),
                new Color(0.10f, 0.95f, 0.90f, 1f),
                new Color(0.95f, 0.20f, 0.85f, 1f),
            };
            Color accent = palette[((variant % palette.Length) + palette.Length) % palette.Length];
            Color body = new Color(0.08f, 0.08f, 0.10f, 1f);

            for (int y = 0; y < size; y++)
            {
                float ny = (y - size * 0.5f) / (size * 0.5f);
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - size * 0.5f) / (size * 0.5f);
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    if (d > 0.92f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    bool eye = Mathf.Sqrt((nx + 0.28f) * (nx + 0.28f) + (ny - 0.18f) * (ny - 0.18f)) < 0.14f
                        || Mathf.Sqrt((nx - 0.28f) * (nx - 0.28f) + (ny - 0.18f) * (ny - 0.18f)) < 0.14f;
                    bool grin = Mathf.Abs(nx) < 0.52f && Mathf.Abs(ny + 0.28f) < 0.10f;
                    Color pixel = d > 0.84f || eye || grin ? accent : body;
                    tex.SetPixel(x, y, pixel);
                }
            }

            tex.Apply();
            return tex;
        }

        private static AudioClip BuildProceduralLoopClip(int variant)
        {
            const int sampleRate = 22050;
            const int durationSeconds = 2;
            const int sampleCount = sampleRate * durationSeconds;
            float[] samples = new float[sampleCount];

            // Distinct eerie dissonant synth/pulse frequencies per variant (integer cycles for clickless looping).
            float[] baseFreqs = { 110f, 146f, 92f, 165f };
            float[] modFreqs = { 4f, 6f, 3f, 8f };
            float baseFreq = baseFreqs[((variant % baseFreqs.Length) + baseFreqs.Length) % baseFreqs.Length];
            float modFreq = modFreqs[((variant % modFreqs.Length) + modFreqs.Length) % modFreqs.Length];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float twoPi = Mathf.PI * 2f;
                float carrier = Mathf.Sin(twoPi * baseFreq * t);
                float overtone = Mathf.Sin(twoPi * (baseFreq * 2f + 3f) * t);
                float siren = Mathf.Sin(twoPi * (baseFreq * 3f) * t + 2.5f * Mathf.Sin(twoPi * modFreq * t));
                float pulse = 0.65f + 0.35f * Mathf.Sin(twoPi * modFreq * t);
                float raw = (carrier * 0.45f + overtone * 0.30f + siren * 0.25f) * pulse;
                // Soft clip for loud presence in 3D audio space.
                samples[i] = Mathf.Clamp(raw * 0.85f, -0.92f, 0.92f);
            }

            AudioClip clip = AudioClip.Create($"EvadeProceduralLoop_{variant}", sampleCount, 1, sampleRate, false);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
