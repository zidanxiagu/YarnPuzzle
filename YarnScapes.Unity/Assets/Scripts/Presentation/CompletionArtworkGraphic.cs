using System;
using UnityEngine;
using UnityEngine.UI;

namespace YarnScapes.Presentation
{
    /// <summary>Seekable, GPU-drawn completion artwork. Local boxes and input UVs start at the top left.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CompletionArtworkGraphic : MaskableGraphic
    {
        [Serializable] private sealed class Profiles { public int size; public Profile[] profiles; }
        [Serializable] private sealed class Profile { public string source, field; public float[] crop, phase; }
        private static Profiles profiles;
        private Texture2D artwork, shape;
        private Material surface;
        private CompletionStitchGraphic stitch;
        private Rect fitBox, crop = new Rect(0,0,1,1);
        private Vector2 phase = new Vector2(0,1), focus = new Vector2(.64f,.414f);
        private float seconds;
        private string path;
        private byte[] contour;
        private Texture backdrop;
        private Rect backdropUv = new Rect(0,0,1,1);
        private bool refraction = true, slowFrames, limitedHardware, settingsDirty=true;
        private Material activeVariant;
        private Rect renderBounds;
        private static readonly int PanelId=Shader.PropertyToID("_Panel"), ArtId=Shader.PropertyToID("_Art"),
            CropId=Shader.PropertyToID("_Crop"), MotionId=Shader.PropertyToID("_Motion"), FocusId=Shader.PropertyToID("_Focus");

        public override Texture mainTexture => artwork ? (Texture)artwork : Texture2D.whiteTexture;
        public Texture2D Artwork => artwork;
        public bool RefractionEnabled { get => refraction; set { if(refraction==value)return;refraction=value;settingsDirty=true;UpdatePose(); } }
        public bool LowCostRefraction => slowFrames || limitedHardware;
        public void SetLowCostRefraction(bool value){if(slowFrames==value)return;slowFrames=value;settingsDirty=true;UpdatePose();}

        protected override void Awake()
        {
            base.Awake();
            raycastTarget=false;
            limitedHardware=SystemInfo.graphicsShaderLevel<35 ||
                (Application.isMobilePlatform && SystemInfo.graphicsMemorySize>0 && SystemInfo.graphicsMemorySize<1024);
            var shader=Resources.Load<Shader>("CompletionArt/Cloth");
            if(shader && shader.isSupported)
            {
                surface=new Material(shader){name="Completion cloth",hideFlags=HideFlags.DontSave};
                material=surface;
            }
            if(!GetComponent<RectMask2D>())gameObject.AddComponent<RectMask2D>();
        }

        public void Configure(string sourceResource,Vector2? lastStitchUv=null)
        {
            if(path!=sourceResource || !artwork)
            {
                Release();
                path=sourceResource;
                artwork=LevelArtwork.AcquireResource(path);
                crop=new Rect(0,0,1,1);phase=new Vector2(0,1);
            }
            if(!artwork){if(stitch)stitch.enabled=false;SetAllDirty();return;}
            if(profiles==null)
            {
                var data=Resources.Load<TextAsset>("CompletionArt/Contours");
                profiles=data?JsonUtility.FromJson<Profiles>(data.text):new Profiles();
            }
            var profile=Array.Find(profiles.profiles??Array.Empty<Profile>(),p=>p.source==path);
            byte[] samples=null;
            if(profile!=null)
            {
                crop=new Rect(profile.crop[0],profile.crop[1],profile.crop[2],profile.crop[3]);
                phase=new Vector2(profile.phase[0],profile.phase[1]);
                samples=Convert.FromBase64String(profile.field);
                if(!shape)
                {
                    int n=profiles.size;
                    var pixels=new Color32[n*n];
                    for(int j=0;j<n;j++)for(int i=0;i<n;i++)
                    {
                        byte v=samples[j*n+i];
                        pixels[(n-1-j)*n+i]=new Color32(v,v,v,255);
                    }
                    shape=new Texture2D(n,n,TextureFormat.RGBA32,false,true){name="Cloth edge distance",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontSave};
                    shape.SetPixels32(pixels);shape.Apply(false,true);
                }
            }
            contour=samples;
            focus=lastStitchUv.HasValue ? new Vector2((lastStitchUv.Value.x-crop.x)/crop.width,(lastStitchUv.Value.y-crop.y)/crop.height) : new Vector2(.64f,.414f);
            focus=ChooseFocus(focus,samples);
            if(!stitch)
            {
                var go=new GameObject("LastStitch",typeof(RectTransform),typeof(CanvasRenderer),typeof(CompletionStitchGraphic));
                var tr=(RectTransform)go.transform;tr.SetParent(rectTransform,false);
                tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=tr.offsetMax=Vector2.zero;
                stitch=go.GetComponent<CompletionStitchGraphic>();
            }
            var sourceFocus=new Vector2(crop.x+crop.width*focus.x,1-crop.y-crop.height*focus.y);
            stitch.enabled=true;stitch.Configure(artwork,sourceFocus);settingsDirty=true;
            UpdatePose();SetAllDirty();
        }

        private static Vector2 ChooseFocus(Vector2 point,byte[] samples)
        {
            point.x=Mathf.Clamp01(point.x);point.y=Mathf.Clamp01(point.y);
            if(samples==null)return point;
            int n=profiles.size;
            int ix=Mathf.Clamp((int)(point.x*n),0,n-1),iy=Mathf.Clamp((int)(point.y*n),0,n-1);
            // Leave enough cloth either side of the last V. Keep the exact real cell
            // centre whenever it is on the subject; only project marginal cells inward.
            if(samples[iy*n+ix]>=24)return point;
            float best=float.PositiveInfinity;Vector2 safe=point;
            for(int i=0;i<samples.Length;i++)
            {
                if(samples[i]<24)continue;
                var p=new Vector2((i%n+.5f)/n,(i/n+.5f)/n);
                float d=(point-p).sqrMagnitude;if(d<best){best=d;safe=p;}
            }
            return safe;
        }

        public void SetTime(float value){seconds=Mathf.Clamp(value,0,4.6f);UpdatePose();}
        public void SetArtBox(Rect box){fitBox=box;UpdatePose();}
        /// <summary>Optional existing mat texture. UV rectangle is Unity bottom-left; a flat mat needs no copy.</summary>
        public void SetBackdrop(Texture texture,Rect uvRect){backdrop=texture;backdropUv=uvRect;settingsDirty=true;UpdatePose();}

        internal static float Ease(float t,float from,float to)
        {
            float p=Mathf.InverseLerp(from,to,t);return p*p*(3-2*p);
        }

        protected override void OnRectTransformDimensionsChange(){base.OnRectTransformDimensionsChange();UpdatePose();}

        private Rect SourceFit()
        {
            var panel=rectTransform.rect.size;
            var box=fitBox;
            if(box.width<=0||box.height<=0)box=new Rect(panel.x*.14f,panel.y*.16f,panel.x*.72f,panel.y*.68f);
            float w=artwork.width*crop.width,h=artwork.height*crop.height,f=Mathf.Min(box.width/w,box.height/h);
            var size=new Vector2(w*f,h*f);
            return new Rect(box.center-size*.5f,size);
        }

        private void UpdatePose()
        {
            if(!artwork || !rectTransform)return;
            var panel=rectTransform.rect.size;var art=SourceFit();
            float close=Ease(seconds,.045f,.64f)*(1-Ease(seconds,1.60f,2.34f));
            float z=1+2.62f*close;
            Vector2 resting=art.position+Vector2.Scale(focus,art.size);
            Vector2 anchor=Vector2.Lerp(resting,fitBox.width>0?fitBox.center:new Vector2(panel.x*.5f,panel.y*.5f),close);
            anchor.y-=.0164f*art.width*close;
            var zoomed=new Rect(anchor-Vector2.Scale(focus,art.size)*z,art.size*z);
            float p=seconds<=2.46f?0:seconds>=3.55f?1:(seconds-2.46f)/1.09f;
            if(surface)
            {
                var shaderArt=new Vector4(zoomed.x,zoomed.y,zoomed.width,zoomed.height);
                var motion=new Vector4(p,phase.x,phase.y,seconds);
                var margin=p>0 && p<1 ? 2*MaximumLift(art.size)+2 : 1;
                var bounds=Rect.MinMaxRect(Mathf.Max(0,zoomed.xMin-margin),Mathf.Max(0,zoomed.yMin-margin),
                    Mathf.Min(panel.x,zoomed.xMax+margin),Mathf.Min(panel.y,zoomed.yMax+margin));
                if(renderBounds!=bounds){renderBounds=bounds;SetVerticesDirty();}
                SetUniforms(surface,panel,shaderArt,motion,settingsDirty);
                var active=canvasRenderer.materialCount>0 ? canvasRenderer.GetMaterial(0) : null;
                if(active && active!=surface)SetUniforms(active,panel,shaderArt,motion,settingsDirty||active!=activeVariant);
                activeVariant=active;settingsDirty=false;
            }
            else SetVerticesDirty(); // Shader-unavailable devices retain the actual texture and camera.
            if(stitch)stitch.SetPose(seconds,anchor,z*Mathf.Clamp(art.width/244f,.55f,1.5f));
        }

        private static float MaximumLift(Vector2 size) => Mathf.Min(18,.0435f*(.77f*Mathf.Min(size.x,size.y)+.23f*Mathf.Sqrt(size.x*size.y)));

        private void SetUniforms(Material m,Vector2 panel,Vector4 art,Vector4 motion,bool applySettings)
        {
            m.SetVector(PanelId,panel);m.SetVector(ArtId,art);m.SetVector(MotionId,motion);
            if(!applySettings)return;
            m.SetVector(CropId,new Vector4(crop.x,crop.y,crop.width,crop.height));
            m.SetVector(FocusId,focus);m.SetTexture("_Shape",shape?shape:Texture2D.whiteTexture);
            m.SetFloat("_HasShape",shape?1:0);m.SetFloat("_Refract",!refraction?0:LowCostRefraction?1:2);
            m.SetFloat("_HasBacking",backdrop&&refraction&&!LowCostRefraction?1:0);
            if(backdrop){m.SetTexture("_Backing",backdrop);m.SetVector("_BackingUV",new Vector4(backdropUv.x,backdropUv.y,backdropUv.width,backdropUv.height));}
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if(!artwork)return;
            Rect local=rectTransform.rect;
            Vector2 size=local.size;
            var area=new Rect(Vector2.zero,size);
            Rect uv=new Rect(0,0,1,1);
            if(surface)
            {
                area=renderBounds;
                if(area.width<=0||area.height<=0||size.x<=0||size.y<=0)return;
                uv=new Rect(area.x/size.x,1-area.yMax/size.y,area.width/size.x,area.height/size.y);
            }
            else
            {
                area=SourceFit();uv=new Rect(crop.x,1-crop.y-crop.height,crop.width,crop.height);
                if(seconds>2.46f && seconds<3.55f){FallbackWave(vh,area,uv);return;}
                float close=Ease(seconds,.045f,.64f)*(1-Ease(seconds,1.60f,2.34f));
                float z=1+2.62f*close;
                Vector2 focusPoint=Vector2.Lerp(area.position+Vector2.Scale(focus,area.size),fitBox.width>0?fitBox.center:size*.5f,close);
                Rect zoom=new Rect(focusPoint-Vector2.Scale(focus,area.size)*z,area.size*z);
                area=Rect.MinMaxRect(Mathf.Max(0,zoom.xMin),Mathf.Max(0,zoom.yMin),Mathf.Min(size.x,zoom.xMax),Mathf.Min(size.y,zoom.yMax));
                uv=new Rect(uv.x+(area.xMin-zoom.xMin)/zoom.width*uv.width,uv.y+(zoom.yMax-area.yMax)/zoom.height*uv.height,uv.width*area.width/zoom.width,uv.height*area.height/zoom.height);
            }
            float l=local.xMin+area.x,r=l+area.width,t=local.yMax-area.y,b=t-area.height;
            vh.AddVert(new Vector3(l,b),color,new Vector2(uv.xMin,uv.yMin));vh.AddVert(new Vector3(l,t),color,new Vector2(uv.xMin,uv.yMax));
            vh.AddVert(new Vector3(r,t),color,new Vector2(uv.xMax,uv.yMax));vh.AddVert(new Vector3(r,b),color,new Vector2(uv.xMax,uv.yMin));
            vh.AddTriangle(0,1,2);vh.AddTriangle(2,3,0);
        }

        // An unsupported UI shader must still settle the actual fabric. Only this
        // last-resort path rebuilds a small grid; supported devices stay on one quad.
        private void FallbackWave(VertexHelper vh,Rect art,Rect uv)
        {
            const int divisions=20,stride=divisions+1;
            float progress=(seconds-2.46f)/1.09f,lift=MaximumLift(art.size);
            var panel=rectTransform.rect;
            for(int j=0;j<=divisions;j++)for(int i=0;i<=divisions;i++)
            {
                float u=(float)i/divisions,v=(float)j/divisions;
                float d=Mathf.Min(Mathf.Min(u,1-u)*art.width,Mathf.Min(v,1-v)*art.height)/(.23f*Mathf.Min(art.width,art.height));
                if(contour!=null)
                {
                    int n=profiles.size;
                    d=contour[Mathf.Min(n-1,(int)(v*n))*n+Mathf.Min(n-1,(int)(u*n))]/255f;
                }
                float s=(u*art.width+.92f*v*art.height)/(art.width+.92f*art.height);
                float age=progress-.25f-.5f*Mathf.InverseLerp(phase.x,phase.y,s),p=FallbackPulse(age);
                float amp=lift*(1+.47f*(1-Smooth5(d))),z=amp*p,lag=(FallbackPulse(age-.024f)-p)*amp*.17f;
                var local=new Vector2(u*art.width,v*art.height);
                local+=new Vector2(-.205f*z+.69f*lag,-.595f*z+.73f*lag)+(local-art.size*.5f)*(z/(4.1f*Mathf.Max(art.width,art.height)));
                vh.AddVert(new Vector2(panel.xMin+art.x+local.x,panel.yMax-art.y-local.y),color,
                    new Vector2(uv.x+u*uv.width,uv.y+(1-v)*uv.height));
                if(j==0||i==0)continue;
                int k=j*stride+i;vh.AddTriangle(k-stride-1,k-1,k-stride);vh.AddTriangle(k-stride,k-1,k);
            }
        }
        private static float Smooth5(float v){v=Mathf.Clamp01(v);return v*v*v*(v*(v*6-15)+10);}
        private static float FallbackPulse(float age)=>age<=0?Smooth5(1+age/.245f):1-Smooth5(age/.221f);

        private void Release()
        {
            LevelArtwork.ReleaseResource(path);path=null;artwork=null;contour=null;
            if(shape){DestroyOwned(shape);shape=null;}
        }
        internal static void DestroyOwned(UnityEngine.Object owned)
        {
            if(Application.isPlaying)Destroy(owned);else DestroyImmediate(owned);
        }
        protected override void OnDestroy(){Release();if(surface)DestroyOwned(surface);base.OnDestroy();}
    }
}
