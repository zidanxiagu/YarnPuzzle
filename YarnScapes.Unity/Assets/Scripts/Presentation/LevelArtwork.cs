using System.Collections.Generic;
using UnityEngine;

namespace YarnScapes.Presentation
{
    // Shared leases keep repeated cards and the live board on the same unmodified PNG.
    public static class LevelArtwork
    {
        public const string ResourceRoot = "LevelArtwork/Approved/";
        private sealed class Entry { public Texture2D texture; public int users; }
        private static readonly Dictionary<string, Entry> loaded = new Dictionary<string, Entry>();

        public static Texture2D Acquire(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return null;
            if (loaded.TryGetValue(levelId, out var entry)) { entry.users++; return entry.texture; }
            var texture = Resources.Load<Texture2D>(ResourceRoot + levelId);
            if (texture == null) return null;
            loaded.Add(levelId, new Entry { texture = texture, users = 1 });
            return texture;
        }

        public static void Release(string levelId)
        {
            if (levelId == null || !loaded.TryGetValue(levelId, out var entry)) return;
            if (--entry.users > 0) return;
            loaded.Remove(levelId);
            Resources.UnloadAsset(entry.texture);
        }
    }
}
