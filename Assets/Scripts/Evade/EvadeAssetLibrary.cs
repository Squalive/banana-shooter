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

        private static Texture2D BuildProceduralVoteIcon()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "EvadePlaceholderVoteIcon";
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
                        // Stylized warning chevron / eyes silhouette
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
    }
}
