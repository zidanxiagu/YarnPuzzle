using UnityEngine;
using UnityEngine.UI;
using YarnScapes.Infrastructure;

namespace YarnScapes.Presentation
{
    // Approved artwork is shared with the playable board without additional dye or lighting.
    // The procedural overview remains available only when no approved PNG exists.
    [RequireComponent(typeof(RawImage))]
    public sealed class KnitGalleryPreview : MonoBehaviour
    {
        private Material ownedMaterial;
        private RawImage approvedImage;
        public RawImage ArtworkImage => UsesApprovedArtwork ? approvedImage : GetComponent<RawImage>();
        public string LevelId { get; private set; }
        public bool UsesPlushOverview { get; private set; }
        public bool UsesApprovedArtwork { get; private set; }
        public bool FillsViewport { get; private set; }
        public Vector2 SourceGrid { get; private set; }
        public void Set(string identity)
        {
            ReleaseResources();
            FillsViewport=transform.parent!=null&&transform.parent.GetComponent<Mask>()!=null;
            LevelId=System.Text.RegularExpressions.Regex.Match(identity,@"level_\d+").Value;
            var approved=LevelArtwork.Acquire(LevelId);
            if(approved!=null)
            {
                var host=GetComponent<RawImage>();host.texture=null;host.enabled=false;host.raycastTarget=false;
                var art=new GameObject("ApprovedArtworkImage",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
                art.transform.SetParent(transform,false);approvedImage=art.GetComponent<RawImage>();
                approvedImage.texture=approved;approvedImage.color=Color.white;approvedImage.raycastTarget=false;
                if(FillsViewport)
                {
                    ownedMaterial=new Material(Resources.Load<Shader>("UIArtV2/ArtworkThumbnail"));
                    approvedImage.material=ownedMaterial;
                }
                SourceGrid=new Vector2(approved.width,approved.height);
                UsesApprovedArtwork=true;UpdateSize();return;
            }
            GetComponent<RawImage>().enabled=true;
            var level=new ResourcesLevelRepository().Load(LevelId);SourceGrid=new Vector2(level.width,level.height);
            var image=GetComponent<RawImage>();image.texture=GalleryYarnDye.Acquire(level);image.raycastTarget=false;UsesPlushOverview=true;
            ownedMaterial=new Material(Resources.Load<Shader>("UIArtV2/GalleryPlush"));
            ownedMaterial.SetVector("_Grid",new Vector4(level.width,level.height,0,0));
            ownedMaterial.SetTexture("_WoolTex",Resources.Load<Texture2D>("UIArtV2/rounded-chenille-v1"));
            ownedMaterial.SetColor("_MatColor",CozyYarnPalette.GalleryBackground(level));image.material=ownedMaterial;UpdateSize();
        }
        private void LateUpdate(){UpdateSize();}
        private void OnEnable(){Canvas.willRenderCanvases+=UpdateSize;}
        private void OnDisable(){Canvas.willRenderCanvases-=UpdateSize;}
        private void OnRectTransformDimensionsChange(){UpdateSize();}
        private void UpdateSize()
        {
            if(UsesApprovedArtwork)
            {
                // Keep the complete artwork inside the card. The thumbnail shader
                // extends only a narrow strip of its edge fabric into the remaining space.
                var target=approvedImage;
                var parent=transform as RectTransform;
                if(target==null||parent==null||parent.rect.width<=0||parent.rect.height<=0)return;
                var artworkAspect=SourceGrid.x/SourceGrid.y;
                var width=Mathf.Min(parent.rect.width,parent.rect.height*artworkAspect);
                Vector2 fitSize;
                if(FillsViewport)
                {
                    fitSize=parent.rect.size;
                    const float contentScale=.94f;
                    var thumbnailFit=new Vector4(width*contentScale/fitSize.x,width/artworkAspect*contentScale/fitSize.y,0,0);
                    if(ownedMaterial.GetVector("_ArtFit")!=thumbnailFit)ownedMaterial.SetVector("_ArtFit",thumbnailFit);
                    var thumbnailMaterial=target.materialForRendering;
                    if(thumbnailMaterial!=ownedMaterial&&thumbnailMaterial.GetVector("_ArtFit")!=thumbnailFit)thumbnailMaterial.SetVector("_ArtFit",thumbnailFit);
                }
                else
                {
                    fitSize=new Vector2(width,width/artworkAspect);
                }
                target.rectTransform.anchorMin=target.rectTransform.anchorMax=new Vector2(.5f,.5f);
                target.rectTransform.pivot=new Vector2(.5f,.5f);target.rectTransform.anchoredPosition=Vector2.zero;
                if(target.rectTransform.sizeDelta!=fitSize)target.rectTransform.sizeDelta=fitSize;
                target.uvRect=new Rect(0,0,1,1);
                return;
            }
            if(ownedMaterial==null)return;
            var image=GetComponent<RawImage>();var size=image.rectTransform.rect.size;
            if(size.x<=0||size.y<=0)return;
            var aspect=SourceGrid.x/SourceGrid.y;
            var fitHeight=Mathf.Min(.96f,.96f*size.x/(size.y*aspect));var fitWidth=fitHeight*size.y*aspect/size.x;
            var fit=new Vector4(fitWidth,fitHeight,0,0);
            // The swatch contains six pairs (12 round lobes), not six single
            // loops. Two tile repeats retain the reference's visible loop size.
            // Preserve the square swatch's physical aspect instead of stretching
            // eight rows to the height of six paired columns.
            var weave=new Vector4(12,16/aspect,GalleryYarnDye.Padding,0);
            if(ownedMaterial.GetVector("_ArtFit")!=fit)ownedMaterial.SetVector("_ArtFit",fit);
            if(ownedMaterial.GetVector("_WeaveGrid")!=weave)ownedMaterial.SetVector("_WeaveGrid",weave);
            var rendered=image.materialForRendering;
            if(rendered!=ownedMaterial)
            {
                if(rendered.GetVector("_ArtFit")!=fit)rendered.SetVector("_ArtFit",fit);
                if(rendered.GetVector("_WeaveGrid")!=weave)rendered.SetVector("_WeaveGrid",weave);
            }
        }
        private void ReleaseResources()
        {
            if(UsesApprovedArtwork)
            {
                if(approvedImage!=null){approvedImage.texture=null;Destroy(approvedImage.gameObject);approvedImage=null;}
                LevelArtwork.Release(LevelId);UsesApprovedArtwork=false;
            }
            if(ownedMaterial!=null)Destroy(ownedMaterial);
            ownedMaterial=null;
            GalleryYarnDye.Release(LevelId);LevelId=null;UsesPlushOverview=false;
        }
        private void OnDestroy(){ReleaseResources();}
    }
}
