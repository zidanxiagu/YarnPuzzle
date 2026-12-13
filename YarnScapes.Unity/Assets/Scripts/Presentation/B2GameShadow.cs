using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // A single extra UI quad under the artwork, reusing its alpha and mip chain.
    // The reel's render texture updates as it unwinds, so its shadow does too.
    internal static class B2GameShadow
    {
        private static Material softInk;
        internal static void Add(RectTransform artwork, Texture texture, float offset=5, float opacity=.125f)
        {
            if (!texture) return;
            if (!softInk)
            {
                var shader = Resources.Load<Shader>("UIArtV2/B2GameShadow");
                if (!shader || !shader.isSupported) return;
                softInk = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            var rect = WarmUI.Box(artwork,"YarnShadow",0,0,0,0);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.down*offset;
            var shadow = rect.gameObject.AddComponent<RawImage>();
            shadow.texture = texture;
            shadow.material = softInk;
            shadow.color = new Color(.216f,.149f,.082f,opacity);
            shadow.raycastTarget = false;
        }
    }
}
