using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Spread the panel's alpha silhouette; the face stays in its measured bounds.
    // Tint, weight and falloff are per-surface: the design-reference scene wants the old
    // uniform blue halo, the warm UI wants a warm ink edge that fades outward.
    [RequireComponent(typeof(Graphic))]
    public sealed class PanelSoftShadow : BaseMeshEffect
    {
        // Warm neutral ink (35,41,37). A blue shadow under a cream card reads as a rendering
        // artefact rather than depth, which is why the warm UI gets its own tint.
        private static readonly Color WarmInk = new Color(.137f,.161f,.145f,1f);
        private static readonly Color LegacyBlue = new Color(.13f,.55f,.83f,1f);

        private Color tint = LegacyBlue;
        private float strength = .025f;
        private float drop = 3f;
        private bool fade = false;

        /// <summary>Approved warm elevation: ink at 6% under a 2px drop, fading outward.
        /// Matches the audit's "0 2 4 rgba(35,41,37,.06)".</summary>
        public static PanelSoftShadow Elevate(Graphic face, float alpha = .06f, float drop = 3f)
        {
            if (!face) return null;
            var shadow = face.GetComponent<PanelSoftShadow>();
            if (!shadow) shadow = face.gameObject.AddComponent<PanelSoftShadow>();
            shadow.tint = WarmInk;
            shadow.strength = Mathf.Clamp(alpha, .01f, .25f);
            shadow.drop = drop;
            shadow.fade = true;
            face.SetVerticesDirty();
            return shadow;
        }

        public override void ModifyMesh(VertexHelper helper)
        {
            if(!IsActive())return;
            var source=new List<UIVertex>();helper.GetUIVertexStream(source);
            var output=new List<UIVertex>(source.Count*25);
            for(var ring=1;ring<=3;ring++)for(var direction=0;direction<8;direction++)
            {
                var angle=direction*Mathf.PI/4;
                var push=new Vector3(Mathf.Cos(angle)*ring*2.5f,Mathf.Sin(angle)*ring*2.5f-drop,0);
                // 1 / .55 / .3 keeps the outer edge soft instead of a hard halo.
                float falloff = fade ? (ring==1 ? 1f : ring==2 ? .55f : .3f) : 1f;
                foreach(var original in source)
                {
                    var v=original;v.position+=push;
                    v.color=new Color(tint.r,tint.g,tint.b,original.color.a/255f*strength*falloff);
                    output.Add(v);
                }
            }
            output.AddRange(source);helper.Clear();helper.AddUIVertexTriangleStream(output);
        }
    }
}
