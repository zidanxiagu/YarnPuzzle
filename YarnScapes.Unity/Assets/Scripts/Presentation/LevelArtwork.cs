using System.Collections.Generic;
using UnityEngine;

namespace YarnScapes.Presentation
{
    // Cards, the completion page and the board share a lease when they use the same texture.
    public static class LevelArtwork
    {
        public const string ResourceRoot = "LevelArtwork/Approved/";
        public const string SubjectRoot = "LevelArtwork/Subjects/";
        public const string UnworkedRoot = "LevelArtwork/Unworked/";
        private sealed class Entry { public Texture2D texture; public int users; }
        private static readonly Dictionary<string, Entry> loaded = new Dictionary<string, Entry>();

        public static Texture2D Acquire(string levelId)
            => string.IsNullOrEmpty(levelId) ? null : AcquireResource(ResourceRoot + levelId);

        public static void Release(string levelId)
        {
            if (!string.IsNullOrEmpty(levelId)) ReleaseResource(ResourceRoot + levelId);
        }

        internal static Texture2D AcquireThumbnail(string source, out string resource)
        {
            string id = System.IO.Path.GetFileName(source);
            resource = "LevelArtwork/Thumbnails/" + id;
            var thumbnail = AcquireResource(resource);
            if (thumbnail) return thumbnail;
            resource = source;
            return AcquireResource(resource);
        }

        internal static Texture2D AcquireResource(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (loaded.TryGetValue(path, out var entry)) { entry.users++; return entry.texture; }
            var texture = Resources.Load<Texture2D>(path);
            if (texture == null) return null;
            loaded.Add(path, new Entry { texture = texture, users = 1 });
            return texture;
        }

        internal static void ReleaseResource(string path)
        {
            if (path == null || !loaded.TryGetValue(path, out var entry)) return;
            if (--entry.users > 0) return;
            loaded.Remove(path);
            Resources.UnloadAsset(entry.texture);
        }
    }
}
