using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WeaveKit.Core;

namespace WeaveKit.Unity
{
    // Real tube meshes and separate flyaway fibers, rendered into a transparent
    // orthographic layer. The UI grid remains the source of gameplay input.
    public sealed class PlushYarnBoard : MonoBehaviour
    {
        private int renderLayer;
        private int geometrySeed;
        private Color[] palette;
        private const int StitchesAcross = 1;
        private const int StitchRows = 1;
        private const float StitchPitch = 1f / StitchesAcross;
        private const float RowPitch = 1f / StitchRows;
        private const float StitchScale = 2f / StitchesAcross;
        // Keep every mesh below the 16-bit index limit even at isolated cells.
        private const int CellsPerChunk = 16;
        private const int Steps = 16;
        private const int Sides = 10;
        private GridDefinition level;
        private GameObject stage;
        private Camera yarnCamera;
        private RawImage display;
        private Material strandMaterial, fiberMaterial, pileMaterial, bedMaterial, compositeMaterial;
        private Texture2D weaveGrid,bedPalette;
        private Color32[] weavePixels;
        private bool gridDirty;
        private RenderTexture target;
        private Camera heightCamera;
        private Shader heightShader;
        private RenderTexture heightTarget;
        private static int stageSerial;
        private static readonly Stack<int> freeStageSlots=new Stack<int>();
        private int stageSlot=-1;
        public bool HasContactShadows => heightTarget != null && heightShader != null;
        private readonly List<Chunk> chunks = new List<Chunk>();
        private readonly HashSet<int> filled = new HashSet<int>();
        private bool dirty;
        private float animateUntil;
        private int cellCount;
        private readonly Vector3[] corners = new Vector3[4];
        public int CellCount => filled.Count;
        public int VertexCount { get; private set; }
        public bool Ready => yarnCamera != null;
        public bool HasSoftFiberCoat => pileMaterial != null;
        public bool HasRecessedBed => bedMaterial != null && weaveGrid != null;
        public int BoundaryFiberCount { get; private set; }
        public float MaxStitchVariation { get; private set; }
        public int StitchesPerCell => StitchesAcross * StitchRows;
        public int RenderTargetWidth => target != null ? target.width : 0;
        public Color BedDye(int paletteIndex) => bedPalette.GetPixel(paletteIndex+1,0);
        public double GenerationMilliseconds { get; private set; }
        public double UploadMilliseconds { get; private set; }
        private struct StitchShape
        {
            public Vector2 origin,shift;
            public float angle,loft,stretch,tension,bend,asymmetry,phase,crossing;
            public bool tuckedCrown;
        }

        public bool Initialize(GridDefinition definition, Color[] colors, WoolRenderAssets assets)
        {
            if (Ready) throw new InvalidOperationException("Wool renderer is already initialized.");
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (colors == null || colors.Length != definition.ColorCount || colors.Length > 255)
                throw new ArgumentException("Wool requires 1..255 display colors matching the grid.", nameof(colors));
            if (assets == null || assets.Filaments == null) { Debug.LogError("Wool assets are unavailable."); return false; }
            if (assets.RenderLayer < 0 || assets.RenderLayer > 31) throw new ArgumentOutOfRangeException(nameof(assets.RenderLayer));
            level = definition; palette = (Color[])colors.Clone(); renderLayer = assets.RenderLayer; geometrySeed = assets.GeometrySeed;
            var bodyShader = assets.Strand;
            var hairShader = assets.Fiber;
            var pileShader = assets.Pile;
            var bedShader = assets.Bed;
            heightShader=assets.Height;
            var uiShader = assets.Composite;
            if (bodyShader == null || hairShader == null || pileShader == null || bedShader == null || uiShader == null || heightShader==null || !heightShader.isSupported || !bodyShader.isSupported || !hairShader.isSupported || !pileShader.isSupported || !bedShader.isSupported || !uiShader.isSupported)
            { Debug.LogError("Plush yarn shaders are unavailable."); return false; }
            strandMaterial = new Material(bodyShader);
            var fiberTexture = assets.Filaments;
            if(fiberTexture == null) { Debug.LogError("Soft wool filament data are unavailable."); return false; }
            strandMaterial.SetTexture("_FiberTex", fiberTexture);
            fiberMaterial = new Material(hairShader);
            pileMaterial = new Material(pileShader);
            pileMaterial.SetTexture("_FiberTex", fiberTexture);
            bedMaterial = new Material(bedShader);
            bedMaterial.SetTexture("_FiberTex",fiberTexture);
            weavePixels=new Color32[level.Width*level.Height];
            weaveGrid=new Texture2D(level.Width,level.Height,TextureFormat.RGBA32,false,true);
            weaveGrid.name="CompletedWeaveNeighbors";weaveGrid.filterMode=FilterMode.Point;weaveGrid.wrapMode=TextureWrapMode.Clamp;
            weaveGrid.SetPixels32(weavePixels);weaveGrid.Apply(false,false);
            bedMaterial.SetTexture("_WeaveGrid",weaveGrid);
            bedMaterial.SetVector("_BoardSize",new Vector4(level.Width,level.Height,0,0));
            bedPalette=new Texture2D(256,1,TextureFormat.RGBA32,false,true);
            bedPalette.name="WoolBedPalette";bedPalette.filterMode=FilterMode.Point;bedPalette.wrapMode=TextureWrapMode.Clamp;
            var palettePixels=new Color[256];
            for(var k=0;k<level.ColorCount && k<255;k++)
            {palettePixels[k+1]=palette[k];}
            bedPalette.SetPixels(palettePixels);bedPalette.Apply(false,false);
            bedMaterial.SetTexture("_BedPalette",bedPalette);
            fiberMaterial.SetTexture("_WeaveGrid",weaveGrid);
            fiberMaterial.SetVector("_BoardSize",new Vector4(level.Width,level.Height,0,0));
            compositeMaterial = new Material(uiShader);
            stage = new GameObject("PlushYarn3DStage");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stage,gameObject.scene);
            stageSlot=freeStageSlots.Count>0?freeStageSlots.Pop():stageSerial++;
            stage.transform.position = new Vector3(2000+1000*stageSlot, 0, 0);
            var cameraObject = new GameObject("YarnCamera", typeof(Camera));
            cameraObject.transform.SetParent(stage.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -6);
            yarnCamera = cameraObject.GetComponent<Camera>();
            yarnCamera.enabled = false;
            yarnCamera.scene=gameObject.scene;
            yarnCamera.orthographic = true;
            yarnCamera.orthographicSize = level.Height * .5f;
            yarnCamera.nearClipPlane = .1f; yarnCamera.farClipPlane = 20;
            yarnCamera.clearFlags = CameraClearFlags.SolidColor;
            yarnCamera.backgroundColor = Color.clear;
            yarnCamera.cullingMask = 1 << renderLayer;
            yarnCamera.allowHDR = false;
            yarnCamera.allowMSAA = true;
            var heightObject=new GameObject("WoolHeightCamera",typeof(Camera));
            heightObject.transform.SetParent(stage.transform,false);
            heightCamera=heightObject.GetComponent<Camera>();
            heightCamera.CopyFrom(yarnCamera);heightCamera.enabled=false;heightCamera.scene=gameObject.scene;
            heightCamera.transform.localPosition=new Vector3(0,0,-6);
            heightCamera.allowMSAA=false;
            foreach(var material in new[]{strandMaterial,pileMaterial,bedMaterial,fiberMaterial})
                material.SetVector("_WoolBoardSize",new Vector4(level.Width,level.Height,0,0));
            SetAppearanceStage(3);
            var surface = new GameObject("RaisedWoolSurface", typeof(RectTransform), typeof(RawImage));
            surface.transform.SetParent(transform, false);
            display = surface.GetComponent<RawImage>();
            display.raycastTarget = false;
            display.material = compositeMaterial;
            var rect = display.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            AllocateTarget(1024);
            return true;
        }

        // Diagnostic stages share geometry: disabled effects, contact shadows,
        // contact + visible pile, then the final balanced wool lighting.
        public void SetAppearanceStage(int value)
        {
            foreach(var material in new[]{strandMaterial,pileMaterial,bedMaterial,fiberMaterial})
            {
                material.SetFloat("_ContactStrength",value>=1?1:0);
                material.SetFloat("_FuzzStrength",value>=2?1:0);
                material.SetFloat("_VolumeLighting",value>=3?1:0);
            }
            dirty=true;
        }
        public void SetNeutralDiagnostic(bool enabled)
        {
            foreach(var material in new[]{strandMaterial,pileMaterial,bedMaterial,fiberMaterial})
                material.SetFloat("_NeutralGray",enabled?1:0);
            dirty=true;
        }

        public void Fill(int index, bool animate = true)
        {
            if (!Ready || !level.IsPaintable(index) || !filled.Add(index)) return;
            var generationStart=System.Diagnostics.Stopwatch.GetTimestamp();
            if (cellCount % CellsPerChunk == 0) chunks.Add(new Chunk(stage.transform, strandMaterial, fiberMaterial, pileMaterial, bedMaterial, renderLayer));
            var chunk = chunks[chunks.Count-1];
            var previousVertices = chunk.body.positions.Count + chunk.hair.positions.Count + chunk.bed.positions.Count;
            var baseColor = palette[level.Cells[index]];
            var center = new Vector2(index % level.Width - level.Width*.5f + .5f, level.Height*.5f - index / level.Width - .5f);
            var birth = animate ? Time.time : Time.time-1;
            var meta = new Vector4(center.x, center.y, birth, 0);
            var rng = new System.Random(unchecked(index*7919+geometrySeed));
            var edges=BoundaryMask(index);
            Backing(chunk.bed, center, baseColor, meta);
            weavePixels[(level.Height-1-index/level.Width)*level.Width+index%level.Width]=new Color32((byte)(level.Cells[index]+1),255,0,255);
            gridDirty=true;
            for (var row=0; row<StitchRows; row++)
            for (var col=0; col<StitchesAcross; col++)
            {
                var origin = center + new Vector2(-.5f+col*StitchPitch, -.5f+row*RowPitch);
                var a=Mathf.PerlinNoise(origin.x*.68f+73.13f,origin.y*.68f+91.71f);
                var b=Mathf.PerlinNoise(origin.x*2.7f+17.6f,origin.y*2.7f+41.1f);
                var c=Mathf.PerlinNoise(origin.x*4.1f+32.6f,origin.y*4.1f+11.4f);
                var shapeRng=new System.Random(unchecked(index*73856093+(row*StitchesAcross+col)*19349663+geometrySeed));
                var course=(level.Height-1-index/level.Width)*StitchRows+row;
                // Neighboring courses relax sideways by different amounts.
                // This is a small nonperiodic drift, not alternating brick rows.
                var courseRng=new System.Random(unchecked(course*83492791+72931));
                var courseDrift=(Next(courseRng)-.5f)*StitchPitch*.12f;
                var shiftX=(a-.5f)*.042f+courseDrift+(Next(shapeRng)-.5f)*.027f;
                if((col==0&&(edges&1)!=0&&shiftX<0)||(col==StitchesAcross-1&&(edges&2)!=0&&shiftX>0))shiftX*=.3f;
                var above=index-level.Width;
                var shape=new StitchShape{origin=origin,
                    shift=new Vector2(shiftX,(b-.5f)*.024f+(Next(shapeRng)-.5f)*.023f),
                    angle=(b-.5f)*.20f+(Next(shapeRng)-.5f)*.14f,
                    loft=.86f+a*.12f+Next(shapeRng)*.15f,
                    stretch=.99f+b*.08f+Next(shapeRng)*.07f,
                    tension=1.01f+c*.06f+Next(shapeRng)*.08f,
                    bend=(Next(shapeRng)-.5f)*.028f,
                    asymmetry=(Next(shapeRng)-.5f)*.18f,phase=Next(shapeRng)*Mathf.PI*2,
                    crossing=.012f+Next(shapeRng)*.010f,
                    tuckedCrown=row<StitchRows-1||(above>=0&&level.Cells[above]==level.Cells[index])};
                MaxStitchVariation=Mathf.Max(MaxStitchVariation,shape.shift.magnitude);
                var radius = .128f * StitchScale * (.94f+c*.09f+Next(shapeRng)*.08f);
                Strand(chunk, shape, false, radius, baseColor, meta, rng);
                Strand(chunk, shape, true, radius, baseColor, meta, rng);
                if(col==0 && (edges&1)!=0) BoundaryFringe(chunk,shape,false,radius,baseColor,meta,1,rng);
                if(col==StitchesAcross-1 && (edges&2)!=0) BoundaryFringe(chunk,shape,true,radius,baseColor,meta,2,rng);
                if(row==0 && (edges&4)!=0)
                {BoundaryFringe(chunk,shape,false,radius,baseColor,meta,3,rng);BoundaryFringe(chunk,shape,true,radius,baseColor,meta,3,rng);}
                if(row==StitchRows-1 && (edges&8)!=0)
                {BoundaryFringe(chunk,shape,false,radius,baseColor,meta,4,rng);BoundaryFringe(chunk,shape,true,radius,baseColor,meta,4,rng);}
            }
            chunk.needsUpload=true;
            chunk.cellCount++;
            cellCount++;
            VertexCount += chunk.body.positions.Count + chunk.hair.positions.Count + chunk.bed.positions.Count - previousVertices;
            dirty = true;
            if (animate) animateUntil = Time.unscaledTime + .23f;
            GenerationMilliseconds+=(System.Diagnostics.Stopwatch.GetTimestamp()-generationStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        }

        // Editor thumbnail baking uses exactly the live board geometry and lighting.
        public Texture2D CaptureTexture(int width)
        {
            if(!Ready) throw new InvalidOperationException("Wool is not initialized.");
            if(gridDirty){weaveGrid.SetPixels32(weavePixels);weaveGrid.Apply(false,false);gridDirty=false;}
            foreach(var chunk in chunks) if(chunk.needsUpload){chunk.Upload();chunk.needsUpload=false;}
            AllocateTarget(width);RenderHeightField();yarnCamera.Render();
            var previous=RenderTexture.active;RenderTexture.active=target;
            var texture=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
            texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0);texture.Apply();
            RenderTexture.active=previous;return texture;
        }

        private static float Next(System.Random rng) => (float)rng.NextDouble();
        private int BoundaryMask(int index)
        {
            var x=index%level.Width;var y=index/level.Width;var id=level.Cells[index];var mask=0;
            if(x==0||level.Cells[index-1]!=id)mask|=1;
            if(x==level.Width-1||level.Cells[index+1]!=id)mask|=2;
            if(y==level.Height-1||level.Cells[index+level.Width]!=id)mask|=4;
            if(y==0||level.Cells[index-level.Width]!=id)mask|=8;
            return mask;
        }
        private static Vector3 VisibleCurve(Vector2 origin, bool mirror, float t)
        {
            var u = 1-t;
            // Close the long triangular opening without painting over it: the
            // compact paired legs approach each other earlier in the course.
            var x = u*u*u*.23f + 3*u*u*t*.25f + 3*u*t*t*.37f + t*t*t*.50f;
            var y = u*u*u*.98f + 3*u*u*t*.72f + 3*u*t*t*.28f + t*t*t*.020f;
            if (mirror) x=1-x;
            // Bury the strand ends in the knit bed; a cut-off tube end reads
            // as molded plastic, especially in the oblique acceptance view.
            // Keep the yarn's section nearly constant. The old bell-shaped
            // loft plus thick paired legs made each V read as a separate scale.
            var height=.043f + Mathf.Sin(t*Mathf.PI)*.016f;
            // One leg rises over the other near the foot of the stitch.
            height += (mirror ? -.014f : .016f)*Mathf.Exp(-Mathf.Pow((t-.86f)*5,2));
            return new Vector3(origin.x+x*.5f, origin.y+y*.5f, -height);
        }
        private static Vector3 Curve(StitchShape shape, bool mirror, float t)
        {
            var p=FoldedCurve(Vector2.zero,mirror,t,shape.tuckedCrown);
            var center=shape.origin+new Vector2(StitchPitch*.5f,RowPitch*.5f);
            var x=(p.x-.25f)*StitchScale*shape.stretch;
            var y=(p.y-.25f)*(2f/StitchRows)*shape.tension;
            var visible=Mathf.Clamp01(t*1.4f-.20f);
            x+=Mathf.Sin(visible*Mathf.PI)*shape.bend;
            y+=(mirror?-1:1)*shape.asymmetry*RowPitch*Mathf.Sin(visible*Mathf.PI)*.25f;
            // Unequal, gently crossing legs make a local over/under junction;
            // the crown of the following stitch sits behind this junction.
            p.z+=(mirror?.6f:-1)*shape.crossing*Mathf.Exp(-Mathf.Pow((visible-.84f)*5,2));
            var c=Mathf.Cos(shape.angle);var s=Mathf.Sin(shape.angle);
            return new Vector3(center.x+x*c-y*s+shape.shift.x,center.y+x*s+y*c+shape.shift.y,p.z*StitchScale*shape.loft);
        }
        private static Vector3 FoldedCurve(Vector2 origin, bool mirror, float t,bool tuckedCrown)
        {
            var u=t*1.4f-.20f;
            if(u>=0 && u<=1) return VisibleCurve(origin,mirror,u);
            var direction=mirror?-1:1;
            if(u<0)
            {
                var p=VisibleCurve(origin,mirror,0);
                // Two halves meet at a rounded crown. The crown extends into
                // the next course, where that stitch's foot passes in front.
                // This creates a linked knit instead of two isolated capsules.
                var depth=tuckedCrown?.085f:-.015f;
                return Cubic((Vector3)origin+new Vector3(.25f,.545f,depth),
                    (Vector3)origin+new Vector3(.25f-direction*.085f,.545f,depth),
                    p+new Vector3(-direction*.015f,.045f,.018f),p,(u+.20f)/.20f);
            }
            else
            {
                var p=VisibleCurve(origin,mirror,1);
                return Cubic(p,p+new Vector3(direction*.018f,-.025f,.005f),
                    p+new Vector3(direction*.025f,-.045f,.065f),
                    p+new Vector3(direction*.015f,-.025f,.11f),(u-1)/.20f);
            }
        }
        private static Vector3 Cubic(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t)
        {var u=1-t;return u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;}
        private static float TubeRadius(float t,float radius)
        {
            var u=Mathf.Clamp01(t*1.4f-.20f);
            // The two legs share a continuous crown, so only the buried foot
            // tapers away. Tapering the shared crown made exposed top edges
            // end in sharp little points instead of a rounded yarn loop.
            var cap=Mathf.SmoothStep(0,1,(1-t)/.065f);
            return radius*(.96f+.04f*Mathf.Sin(u*Mathf.PI))*cap;
        }
        private static float StrandRadius(StitchShape shape,bool mirror,float t,float radius)
        {
            return TubeRadius(t,radius)*(1+(mirror?-shape.asymmetry:shape.asymmetry))
                *(1+.045f*Mathf.Sin(t*6+shape.phase));
        }
        private static void Strand(Chunk chunk, StitchShape shape, bool mirror, float radius, Color color, Vector4 meta, System.Random rng)
        {
            var start=chunk.body.positions.Count;
            var phase=Next(rng)*Mathf.PI*2;
            for (var s=0; s<=Steps; s++)
            {
                var t=s/(float)Steps;
                var c=Curve(shape,mirror,t);
                var tangent=(Curve(shape,mirror,Mathf.Min(1,t+.005f))-Curve(shape,mirror,Mathf.Max(0,t-.005f))).normalized;
                var axis=new Vector3(tangent.y,-tangent.x,0).normalized;
                var binormal=Vector3.Cross(tangent,axis).normalized;
                var thickness=StrandRadius(shape,mirror,t,radius);
                for (var j=0; j<=Sides; j++)
                {
                    // A 240-degree tube retains its side silhouette and depth
                    // at the proof camera angle. The buried back is omitted.
                    var angle=-Mathf.PI/6+j/(float)Sides*Mathf.PI*4/3;
                    var normal=axis*Mathf.Cos(angle)+binormal*Mathf.Sin(angle);
                    var ply=1+.012f*Mathf.Cos(t*22+angle*3+phase)+.008f*Mathf.Sin(t*39+angle*2+phase);
                    var point=c+normal*thickness*ply;
                    var tint=color;
                    tint.a=.73f+.27f*Mathf.Sin(t*Mathf.PI);
                    chunk.body.Add(point,normal,tint,new Vector2(t*.8f+phase*.37f,angle/(Mathf.PI*2)+phase*.19f),meta);
                    if (s==Steps || j==Sides) continue;
                    var a=start+s*(Sides+1)+j;
                    chunk.body.Triangle(a,a+1,a+Sides+1);
                    chunk.body.Triangle(a+1,a+Sides+2,a+Sides+1);
                }
            }
            // Attach flyaways to the actual tube frame. A screen-space radial
            // offset can bury hairs inside the curve, making them invisible.
            for (var h=0; h<32; h++)
            {
                var t=.115f+Next(rng)*.77f;
                var c=Curve(shape,mirror,t);
                var tangent=(Curve(shape,mirror,Mathf.Min(1,t+.005f))-Curve(shape,mirror,Mathf.Max(0,t-.005f))).normalized;
                var axis=new Vector3(tangent.y,-tangent.x,0).normalized;
                var binormal=Vector3.Cross(tangent,axis).normalized;
                var angle=Next(rng)*Mathf.PI*2;
                var n=axis*Mathf.Cos(angle)+binormal*Mathf.Sin(angle);
                if(n.z>0) n.z=-n.z;
                var thickness=StrandRadius(shape,mirror,t,radius);
                var root=c+n*thickness*1.025f;
                var direction=(tangent*(Next(rng)>.5f?1:-1)*.74f+n*.36f+axis*(Next(rng)-.5f)*.3f).normalized;
                var length=(h<5 ? .026f+Mathf.Pow(Next(rng),1.6f)*.046f : .065f+Next(rng)*.070f)*StitchScale;
                var end=root+direction*length;
                var middle=root+direction*length*.5f+new Vector3(-direction.y,direction.x,0)*length*.28f;
                var tint=Color.Lerp(color,new Color(.93f,.9f,.84f),.035f)*( .88f+Next(rng)*.10f);
                tint.a=.44f+Next(rng)*.25f;
                Hair(chunk.hair,root,middle,end,(.0035f+Next(rng)*.0045f)*StitchScale,tint,meta);
            }
        }
        private static void Hair(Geometry mesh, Vector3 a, Vector3 control, Vector3 b, float width, Color color, Vector4 meta)
        {
            var start=mesh.positions.Count;
            for (var s=0;s<=3;s++)
            {
                var t=s/3f;
                var p=Bezier(a,control,b,t);
                var d=2*(1-t)*(control-a)+2*t*(b-control);
                var n=new Vector3(-d.y,d.x,0).normalized*width*Mathf.Lerp(1,.18f,t*t);
                // Store the half-width vector for pixel-aware ribbon coverage.
                mesh.Add(p-n,n,color,new Vector2(t,0),meta);
                mesh.Add(p+n,n,color,new Vector2(t,1),meta);
                if(s==3) continue;
                var v=start+s*2;
                mesh.Triangle(v,v+1,v+3); mesh.Triangle(v,v+3,v+2);
            }
        }
        private void BoundaryFringe(Chunk chunk,StitchShape shape,bool mirror,float radius,Color color,Vector4 meta,int side,System.Random rng)
        {
            var outward=side==1?Vector3.left:side==2?Vector3.right:side==3?Vector3.down:Vector3.up;
            meta.w=side;
            for(var h=0;h<4;h++)
            {
                var t=side<=2?.22f+Next(rng)*.40f:side==3?.72f+Next(rng)*.16f:.11f+Next(rng)*.16f;
                var c=Curve(shape,mirror,t);
                var tangent=(Curve(shape,mirror,t+.004f)-Curve(shape,mirror,t-.004f)).normalized;
                var aim=outward+Vector3.back*.28f;
                var n=(aim-tangent*Vector3.Dot(aim,tangent)).normalized;
                var root=c+n*StrandRadius(shape,mirror,t,radius)*1.02f;
                var length=(.018f+Mathf.Pow(Next(rng),1.4f)*.062f)*StitchScale;
                var direction=(outward*.35f+tangent*(Next(rng)>.5f?.8f:-.8f)+Vector3.back*.12f).normalized;
                var end=root+direction*length;
                var curl=Vector3.Cross(outward,Vector3.forward)*(Next(rng)-.5f)*length*.9f;
                var control=(root+end)*.5f+curl;
                var tint=Color.Lerp(color,new Color(.90f,.88f,.82f),.045f);
                tint.a=.25f+Next(rng)*.20f;
                Hair(chunk.hair,root,control,end,(.0045f+Next(rng)*.0035f)*StitchScale,tint,meta);
                BoundaryFiberCount++;
            }
        }
        private static Vector3 Bezier(Vector3 a,Vector3 control,Vector3 b,float t)
        { var u=1-t;return u*u*a+2*u*t*control+t*t*b; }
        private static void Backing(Geometry mesh,Vector2 center,Color color,Vector4 meta)
        {
            var v=mesh.positions.Count;
            color.a=1;
            mesh.Add(new Vector3(center.x-.57f,center.y-.57f,.035f),Vector3.back,color,new Vector2(-.07f,-.07f),meta);
            mesh.Add(new Vector3(center.x-.57f,center.y+.57f,.035f),Vector3.back,color,new Vector2(-.07f,1.07f),meta);
            mesh.Add(new Vector3(center.x+.57f,center.y+.57f,.035f),Vector3.back,color,new Vector2(1.07f,1.07f),meta);
            mesh.Add(new Vector3(center.x+.57f,center.y-.57f,.035f),Vector3.back,color,new Vector2(1.07f,-.07f),meta);
            mesh.Triangle(v,v+1,v+2);mesh.Triangle(v,v+2,v+3);
        }
        private void LateUpdate()
        {
            if (!Ready) return;
            if(gridDirty){weaveGrid.SetPixels32(weavePixels);weaveGrid.Apply(false,false);gridDirty=false;}
            foreach (var chunk in chunks) if (chunk.needsUpload)
            {
                var uploadStart=System.Diagnostics.Stopwatch.GetTimestamp();
                chunk.Upload();chunk.needsUpload=false;
                UploadMilliseconds+=(System.Diagnostics.Stopwatch.GetTimestamp()-uploadStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            }
            display.rectTransform.GetWorldCorners(corners);
            fiberMaterial.SetFloat("_MinFiberHalfWidth",Mathf.Min(.010f,.22f*level.Width/Mathf.Max(1,Vector3.Distance(corners[0],corners[3]))));
            var desired=Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(Vector3.Distance(corners[0],corners[3])*1.15f)),1024,4096);
            if (target==null || target.width!=desired) AllocateTarget(desired);
            if (dirty || Time.unscaledTime<animateUntil)
            { RenderHeightField();yarnCamera.Render(); dirty=false; }
        }
        private void AllocateTarget(int width)
        {
            if(target!=null) { target.Release();ReleaseOwned(target); }
            target=new RenderTexture(width,Mathf.RoundToInt(width*level.Height/(float)level.Width),24,RenderTextureFormat.ARGB32);
            target.name="PlushYarnRender";target.antiAliasing=2;
            target.filterMode=FilterMode.Bilinear;target.wrapMode=TextureWrapMode.Clamp;
            target.Create();yarnCamera.targetTexture=target;display.texture=target;
            yarnCamera.aspect=level.Width/(float)level.Height;dirty=true;
            if(heightTarget!=null){heightTarget.Release();ReleaseOwned(heightTarget);}
            heightTarget=new RenderTexture(width,target.height,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            heightTarget.name="ActualYarnHeight";heightTarget.filterMode=FilterMode.Bilinear;
            heightTarget.wrapMode=TextureWrapMode.Clamp;heightTarget.Create();
            heightCamera.targetTexture=heightTarget;heightCamera.aspect=yarnCamera.aspect;
            foreach(var material in new[]{strandMaterial,pileMaterial,bedMaterial,fiberMaterial})material.SetTexture("_WoolHeight",heightTarget);
        }
        private void RenderHeightField()
        {
            // Replacement subshader matches only opaque loop meshes; hair and
            // pile never become oversized shadow casters. Height is measured
            // from actual overlapping geometry, not from the palette or cell ID.
            heightCamera.RenderWithShader(heightShader,"RenderType");
        }
        public void SaveFrontProof(string path,float halfHeight=3.2f,int width=1024)
        {
            var oldTarget=yarnCamera.targetTexture;
            var oldSize=yarnCamera.orthographicSize;var oldAspect=yarnCamera.aspect;
            var proof=new RenderTexture(width,width,24,RenderTextureFormat.ARGB32);
            proof.antiAliasing=2;proof.Create();
            yarnCamera.targetTexture=proof;yarnCamera.orthographicSize=halfHeight;yarnCamera.aspect=1;
            RenderHeightField();yarnCamera.Render();
            SaveRenderTexture(proof,path);
            yarnCamera.targetTexture=oldTarget;yarnCamera.orthographicSize=oldSize;yarnCamera.aspect=oldAspect;
            proof.Release();ReleaseOwned(proof);dirty=true;
        }
        public void SaveHeightDiagnostic(string path)
        {
            RenderHeightField();SaveRenderTexture(heightTarget,path);
        }
        public void Clear()
        {
            foreach(var chunk in chunks) chunk.Dispose();
            chunks.Clear();filled.Clear();cellCount=VertexCount=BoundaryFiberCount=0;dirty=true;
            MaxStitchVariation=0;
            GenerationMilliseconds=UploadMilliseconds=0;
            if(weavePixels!=null){Array.Clear(weavePixels,0,weavePixels.Length);gridDirty=true;}
        }
        public void SaveGeometryProof(string path, Vector2 focus = default(Vector2), float magnification = 3.3f)
        {
            var rotation=yarnCamera.transform.localRotation;
            var position=yarnCamera.transform.localPosition;
            var size=yarnCamera.orthographicSize;
            yarnCamera.orthographicSize=magnification;
            yarnCamera.transform.localPosition=new Vector3(focus.x,focus.y+3.4f,-6);
            yarnCamera.transform.LookAt(stage.transform.position+new Vector3(focus.x,focus.y,0));
            yarnCamera.farClipPlane=level.Height*2;
            RenderHeightField();yarnCamera.Render();
            SaveTarget(path);
            yarnCamera.transform.localPosition=position;yarnCamera.transform.localRotation=rotation;
            yarnCamera.orthographicSize=size;
            yarnCamera.farClipPlane=20;yarnCamera.Render();
        }
        private void SaveTarget(string path)
        {SaveRenderTexture(target,path);}
        private void SaveRenderTexture(RenderTexture texture,string path)
        {
            var old=RenderTexture.active;RenderTexture.active=texture;
            var copy=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);
            copy.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);copy.Apply();
            System.IO.File.WriteAllBytes(path,copy.EncodeToPNG());ReleaseOwned(copy);RenderTexture.active=old;
        }
        private static void ReleaseOwned(UnityEngine.Object value)
        {
            if(value==null)return;
            if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);
        }
        private void OnDestroy()
        {
            Clear();if(stage!=null)ReleaseOwned(stage);
            if(stageSlot>=0){freeStageSlots.Push(stageSlot);stageSlot=-1;}
            if(display!=null)ReleaseOwned(display.gameObject);
            if(target!=null){target.Release();ReleaseOwned(target);}
            if(heightTarget!=null){heightTarget.Release();ReleaseOwned(heightTarget);}
            if(strandMaterial!=null)ReleaseOwned(strandMaterial);if(fiberMaterial!=null)ReleaseOwned(fiberMaterial);
            if(pileMaterial!=null)ReleaseOwned(pileMaterial);
            if(bedMaterial!=null)ReleaseOwned(bedMaterial);if(weaveGrid!=null)ReleaseOwned(weaveGrid);
            if(bedPalette!=null)ReleaseOwned(bedPalette);
            if(compositeMaterial!=null)ReleaseOwned(compositeMaterial);
        }
        private sealed class Chunk
        {
            public readonly Geometry body,hair,bed;
            private readonly GameObject root;
            public bool needsUpload;
            public int cellCount;
            public Chunk(Transform parent,Material bodyMaterial,Material hairMaterial,Material coatMaterial,Material supportMaterial,int layer)
            {
                root=new GameObject("YarnMeshChunk");root.transform.SetParent(parent,false);
                body=new Geometry(root.transform,"PlumpLoops",bodyMaterial,layer);
                hair=new Geometry(root.transform,"FlyawayFibers",hairMaterial,layer);
                bed=new Geometry(root.transform,"RecessedFiberBed",supportMaterial,layer);
                body.AddCoat(root.transform,coatMaterial,layer);
            }
            public void Upload()
            {
                body.Upload();hair.Upload();bed.Upload();
                // Complete chunks will never be appended to again. Keep only
                // their GPU buffers instead of retaining two CPU copies too.
                if(cellCount==CellsPerChunk) {body.Seal();hair.Seal();bed.Seal();}
            }
            public void Dispose(){if(root!=null)root.SetActive(false);body.Dispose();hair.Dispose();bed.Dispose();ReleaseOwned(root);}
        }
        private sealed class Geometry
        {
            public readonly List<Vector3> positions=new List<Vector3>();
            private readonly List<Vector3> normals=new List<Vector3>();
            private readonly List<Color> colors=new List<Color>();
            private readonly List<Vector2> uv=new List<Vector2>();
            private readonly List<Vector4> cells=new List<Vector4>();
            private readonly List<int> triangles=new List<int>();
            private readonly Mesh mesh;
            public Geometry(Transform parent,string name,Material material,int layer)
            {
                var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(parent,false);go.layer=layer;
                mesh=new Mesh{name=name};mesh.MarkDynamic();
                go.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
            }
            public void Add(Vector3 p,Vector3 n,Color c,Vector2 tex,Vector4 cell)
            {positions.Add(p);normals.Add(n);colors.Add(c);uv.Add(tex);cells.Add(cell);}
            public void AddCoat(Transform parent, Material material, int layer)
            {
                var go=new GameObject("FineSurfacePile",typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(parent,false);go.layer=layer;
                go.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            }
            public void Triangle(int a,int b,int c){triangles.Add(a);triangles.Add(b);triangles.Add(c);}
            public void Upload()
            {mesh.SetVertices(positions);mesh.SetNormals(normals);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetUVs(1,cells);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();}
            public void Seal()
            {
                mesh.UploadMeshData(true);
                positions.Clear();positions.TrimExcess();normals.Clear();normals.TrimExcess();
                colors.Clear();colors.TrimExcess();uv.Clear();uv.TrimExcess();
                cells.Clear();cells.TrimExcess();triangles.Clear();triangles.TrimExcess();
            }
            public void Dispose(){ReleaseOwned(mesh);}
        }
    }
}
