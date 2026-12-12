using System;
using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Core;

namespace YarnScapes.Presentation.Blueprint
{
    // Adds one white-background glyph to an existing live navigation Button; the Button owns input and routing.
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class ApprovedWarmNavGlyph : MonoBehaviour
    {
        [Serializable] private sealed class Profile { public int width, height; public int[] active, idle; }
        [Serializable] private sealed class Atlas { public int columns, tileWidth, tileHeight; public Profile[] profiles; }
        private static Texture2D texture;
        private static Atlas atlas;
        private static readonly Texture2D[] DensityArt=new Texture2D[7];
        private bool useDensityArt;
        private Profile profile;
        private int role;
        private RawImage glyph;
        public bool IsSelected { get; private set; }

        // Coordinates are logical viewport units, measured from its top-left, after layout has resolved.
        // Call again on layout changes. Other viewport sizes use the nearest calibrated texture sampling.
        public void Bind(HomeTab tab, bool selected, Vector2 logicalViewport, Vector2 buttonTopLeft)
        {
            if (atlas == null)
            {
                atlas = JsonUtility.FromJson<Atlas>(Resources.Load<TextAsset>("ApprovedWarmNav/mapping").text);
                texture = Resources.Load<Texture2D>("ApprovedWarmNav/icons");
            }
            role = (int)tab;
            if (role < 0 || role > 2) throw new ArgumentOutOfRangeException(nameof(tab));
            float closest = float.PositiveInfinity;
            foreach (var candidate in atlas.profiles)
            {
                float distance = (logicalViewport - new Vector2(candidate.width, candidate.height)).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                profile = candidate;
            }

            if (!glyph)
            {
                var child = new GameObject("NavigationGlyph", typeof(RectTransform), typeof(RawImage));
                child.transform.SetParent(transform, false);
                child.layer = gameObject.layer;
                glyph = child.GetComponent<RawImage>();
                glyph.raycastTarget = false;
                glyph.texture = texture;
            }
            var button = (RectTransform)transform;
            var canvas=button.GetComponentInParent<Canvas>();
            float scale=canvas ? canvas.rootCanvas.scaleFactor : 2;
            useDensityArt=scale>2.001f;
            if (useDensityArt)
            {
                int density=Mathf.Clamp(Mathf.CeilToInt(scale-.001f),1,6);
                if (!DensityArt[density])
                {
                    var bytes=Resources.Load<TextAsset>("WarmControlSurfaces/Nav"+density+".png");
                    if (bytes)
                    {
                        var art=new Texture2D(2,2,TextureFormat.RGBA32,false);
                        art.LoadImage(bytes.bytes,true);
                        art.filterMode=FilterMode.Bilinear;
                        art.wrapMode=TextureWrapMode.Clamp;
                        DensityArt[density]=art;
                        Resources.UnloadAsset(bytes);
                    }
                }
                useDensityArt=DensityArt[density];
                glyph.texture=useDensityArt ? DensityArt[density] : texture;
            }
            else glyph.texture=texture;
            var size = new Vector2(atlas.tileWidth, atlas.tileHeight) * .5f;
            // Browser layout centers the 49x31 icon in the 51-unit icon-and-caption stack.
            var ideal = buttonTopLeft + new Vector2((button.rect.width-size.x)*.5f, (button.rect.height-51)*.5f);
            var snapped = new Vector2(Mathf.Floor(ideal.x+.5f), Mathf.Floor(ideal.y+.5f));
            var offset = snapped-buttonTopLeft;
            var rect = glyph.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(offset.x, -offset.y);
            rect.sizeDelta = size;
            SetSelected(selected);
        }

        public void SetSelected(bool selected)
        {
            if (profile == null) throw new InvalidOperationException("Bind the navigation button before selecting it.");
            IsSelected = selected;
            if (useDensityArt)
            {
                glyph.uvRect=new Rect((role*53+2)/159f,1-((selected ? 35 : 0)+2+31)/70f,49/159f,31/70f);
                return;
            }
            int tile = (selected ? profile.active : profile.idle)[role];
            float u = (float)atlas.tileWidth/texture.width, v = (float)atlas.tileHeight/texture.height;
            glyph.uvRect = new Rect(tile%atlas.columns*u, 1-(tile/atlas.columns+1)*v, u, v);
        }
    }
}
