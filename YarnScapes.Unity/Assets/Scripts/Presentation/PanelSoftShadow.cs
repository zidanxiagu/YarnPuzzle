using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    // Spread the panel's alpha silhouette; the face stays in its measured bounds.
    [RequireComponent(typeof(Graphic))]
    public sealed class PanelSoftShadow : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper helper)
        {
            if(!IsActive())return;
            var source=new List<UIVertex>();helper.GetUIVertexStream(source);
            var output=new List<UIVertex>(source.Count*25);
            for(var ring=1;ring<=3;ring++)for(var direction=0;direction<8;direction++)
            {
                var angle=direction*Mathf.PI/4;
                var offset=new Vector3(Mathf.Cos(angle)*ring*2.5f,Mathf.Sin(angle)*ring*2.5f-3,0);
                foreach(var original in source)
                {
                    var v=original;v.position+=offset;
                    v.color=new Color(.13f,.55f,.83f,original.color.a/255f*.025f);
                    output.Add(v);
                }
            }
            output.AddRange(source);helper.Clear();helper.AddUIVertexTriangleStream(output);
        }
    }
}
