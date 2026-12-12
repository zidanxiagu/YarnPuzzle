using System;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation.Blueprint
{
    /// <summary>Opt-in foreground ink for calibrated English Rubik labels on approved paper.
    /// The atlas contains independently typeset words and one stretchable capsule.</summary>
    internal sealed class ApprovedWarmCategoryInk : IDisposable
    {
        [Serializable] private sealed class Manifest { public int density; public Tile[] tiles; public Entry[] entries; }
        [Serializable] private sealed class Tile { public int x, y, w, h; }
        [Serializable] private sealed class Entry
        {
            public int width, tile, offsetX, offsetY;
            public string caption;
            public bool active;
            public float buttonX, buttonY, buttonWidth;
        }

        private readonly Manifest manifest;
        private readonly Texture2D atlas;
        public Sprite Underline { get; private set; }

        public static ApprovedWarmCategoryInk Load(int density)
        {
            if (density != 2) return null;
            var manifestAsset = Resources.Load<TextAsset>("ApprovedWarm/CategoryInkLayout");
            var textureAsset = Resources.Load<TextAsset>("ApprovedWarm/CategoryInk.png");
            if (!manifestAsset || !textureAsset) return null;
            return new ApprovedWarmCategoryInk(manifestAsset, textureAsset);
        }

        private ApprovedWarmCategoryInk(TextAsset manifestAsset, TextAsset textureAsset)
        {
            manifest = JsonUtility.FromJson<Manifest>(manifestAsset.text);
            atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            if (!atlas.LoadImage(textureAsset.bytes, true)) throw new InvalidOperationException("Invalid category ink atlas");
            atlas.filterMode = FilterMode.Point;
            atlas.wrapMode = TextureWrapMode.Clamp;
            foreach (var entry in manifest.entries)
            {
                if (entry.width != 0) continue;
                var tile = manifest.tiles[entry.tile];
                var rect = new Rect(tile.x, atlas.height - tile.y - tile.h, tile.w, tile.h);
                float cap = tile.h / 2f;
                Underline = Sprite.Create(atlas, rect, new Vector2(.5f,.5f), 100, 0,
                    SpriteMeshType.FullRect, new Vector4(cap, 0, cap, 0));
                break;
            }
        }

        public bool Place(RawImage image, string caption, bool active, int viewportWidth, Vector2 buttonOrigin, float buttonWidth)
        {
            foreach (var e in manifest.entries)
            {
                if (e.width != viewportWidth || e.caption != caption || e.active != active) continue;
                // An unchanged tab can move vertically with the page heading. Keep the
                // original ink aligned to the physical pixel grid at its new position.
                if (Mathf.Abs(e.buttonX - buttonOrigin.x) > .001f ||
                    Mathf.Abs(e.buttonWidth - buttonWidth) > .001f) continue;
                var t = manifest.tiles[e.tile];
                image.texture = atlas;
                image.uvRect = new Rect((float)t.x / atlas.width, 1f - (float)(t.y+t.h) / atlas.height,
                    (float)t.w / atlas.width, (float)t.h / atlas.height);
                var rect = image.rectTransform;
                float x = Mathf.Floor(e.buttonX) + (float)e.offsetX / manifest.density - buttonOrigin.x;
                float shift = Mathf.Round((buttonOrigin.y-e.buttonY)*manifest.density)/manifest.density;
                float y = Mathf.Floor(e.buttonY) + (float)e.offsetY / manifest.density + shift - buttonOrigin.y;
                rect.anchoredPosition = new Vector2(x, -y);
                rect.sizeDelta = new Vector2(t.w, t.h) / manifest.density;
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (Application.isPlaying) { UnityEngine.Object.Destroy(Underline); UnityEngine.Object.Destroy(atlas); }
            else { UnityEngine.Object.DestroyImmediate(Underline); UnityEngine.Object.DestroyImmediate(atlas); }
        }
    }
}
