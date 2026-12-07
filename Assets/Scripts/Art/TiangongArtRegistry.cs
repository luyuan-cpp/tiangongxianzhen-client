using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tiangong.Art
{
    [Serializable]
    public struct ArtSpriteEntry
    {
        public string key;
        public Sprite sprite;
    }

    /// <summary>
    /// Generated ScriptableObject binding synced lossless Tiangong-Xianzhen sprites
    /// (including all 47 HD design-kit UI components and all 19 repaired combat textures).
    /// Always falls back to the delivered error.png badge if a key is absent.
    /// </summary>
    [CreateAssetMenu(fileName = "TiangongArtRegistry", menuName = "天工仙阵/Art Registry")]
    public sealed class TiangongArtRegistry : ScriptableObject
    {
        public Sprite fallbackErrorSprite;
        public List<ArtSpriteEntry> entries = new List<ArtSpriteEntry>();

        private Dictionary<string, Sprite> _lookup;

        public void RebuildIndex()
        {
            _lookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in entries)
            {
                if (!string.IsNullOrEmpty(e.key) && e.sprite != null)
                {
                    _lookup[e.key] = e.sprite;
                }
            }
        }

        public Sprite GetSprite(string key)
        {
            if (_lookup == null) RebuildIndex();
            if (!string.IsNullOrEmpty(key) && _lookup.TryGetValue(key, out var sp) && sp != null)
                return sp;
            if (!string.IsNullOrEmpty(key) && _lookup.TryGetValue("runtime/" + key, out var sp2) && sp2 != null)
                return sp2;
            return fallbackErrorSprite;
        }

        public int Count => entries.Count;
    }
}
