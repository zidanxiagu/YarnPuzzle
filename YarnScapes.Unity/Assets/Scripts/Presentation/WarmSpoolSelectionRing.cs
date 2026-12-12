using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    internal static class WarmSpoolSelectionRing
    {
        private static readonly Texture2D[] RingAtlases = new Texture2D[7];
        private static readonly Sprite[,] Rings = new Sprite[7,3];

        internal static void StyleRing(Image ring, Sprite scalableDisc, float canvasScale)
        {
            int density=Mathf.RoundToInt(canvasScale);
            int diameter=Mathf.RoundToInt(ring.rectTransform.rect.width);
            int slot=diameter==46 ? 0 : diameter==52 ? 1 : diameter==54 ? 2 : -1;
            Sprite calibrated=null;
            if (slot>=0 && density>0 && density<RingAtlases.Length && Mathf.Abs(canvasScale-density)<.001f &&
                Mathf.Abs(ring.rectTransform.rect.height-diameter)<.001f)
            {
                var texture=LoadAtlas(density);
                if (texture && !Rings[density,slot])
                {
                    int edge=diameter*density;
                    var cut=new Rect(slot*56*density,texture.height-edge,edge,edge);
                    Rings[density,slot]=Sprite.Create(texture,cut,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                }
                calibrated=Rings[density,slot];
            }
            ring.sprite=calibrated ? calibrated : scalableDisc;
            ring.color=calibrated ? Color.white : (Color)WarmUI.Green;
            ring.transform.GetChild(0).gameObject.SetActive(!calibrated);
        }

        private static Texture2D LoadAtlas(int density)
        {
            if (RingAtlases[density]) return RingAtlases[density];
            var source=Resources.Load<TextAsset>("WarmSpoolType/Rings"+density+".png");
            if (!source) return null;
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false) {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            texture.LoadImage(source.bytes,true);
            Resources.UnloadAsset(source);
            return RingAtlases[density]=texture;
        }

    }
}
