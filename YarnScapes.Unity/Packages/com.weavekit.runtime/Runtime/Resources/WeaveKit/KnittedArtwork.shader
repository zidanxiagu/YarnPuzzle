Shader "WeaveKit/UI/KnittedArtwork"
{
    Properties
    {
        [PerRendererData] _MainTex("Finished artwork", 2D) = "white" {}
        [HideInInspector] _SourceAlphaFactor("Source alpha blend", Float) = 5
        [HideInInspector] _OverviewTex("Current fitted fabric", 2D) = "black" {}
        [HideInInspector] _SampleOverview("Display fitted fabric", Float) = 0
        _ProgressTex("Logical cell progress", 2D) = "white" {}
        [HideInInspector] _SheenMap("Loop light, phase, glint, motion", 2D) = "black" {}
        [HideInInspector] _SheenActive("Showing completed stitches", Vector) = (0,0,0,0)
        _UnworkedTex("Undyed fabric registered to the artwork", 2D) = "white" {}
        _FiberTex("Wool grain and loose filaments", 2D) = "gray" {}
        _KnitSwatch("Four columns and two courses of undyed stockinette", 2D) = "white" {}
        [Toggle] _HasUnworkedTex("Use registered undyed fabric", Float) = 0
        _GridSize("Columns, rows, sparse fringe, active selection", Vector) = (1,1,0,0)
        _ActiveStitch("Column, row, pull progress, active", Vector) = (0,0,0,0)
        [HideInInspector] _ActiveStitch1("Second needle", Vector) = (0,0,0,0)
        [HideInInspector] _ActiveStitch2("Third needle", Vector) = (0,0,0,0)
        [HideInInspector] _ActiveStitch3("Fourth needle", Vector) = (0,0,0,0)
        [HideInInspector] _StitchChart("Cell width, seams, pale ground, selection", Vector) = (0,0,0,0)
        _GuideHalo("Selected stitch edge light", Range(0,.15)) = .11
        _UnselectedFade("Unselected guide transparency", Range(0,1)) = 0
        _StencilComp("Stencil comparison",Float)=8
        _Stencil("Stencil ID",Float)=0
        _StencilOp("Stencil operation",Float)=0
        _StencilWriteMask("Stencil write mask",Float)=255
        _StencilReadMask("Stencil read mask",Float)=255
        _ColorMask("Color mask",Float)=15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Alpha clip",Float)=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
        Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, [_SourceAlphaFactor] OneMinusSrcAlpha ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex, _UnworkedTex, _ProgressTex, _FiberTex, _KnitSwatch;
            float4 _GridSize, _ActiveStitch, _ClipRect;
            float4 _ActiveStitch1, _ActiveStitch2, _ActiveStitch3;
            float4 _MainTex_TexelSize, _KnitSwatch_TexelSize;
            float _HasUnworkedTex, _GuideHalo, _UnselectedFade, _SampleOverview;
            sampler2D _OverviewTex, _SheenMap;
            float4 _SheenActive;
            float4 _StitchChart;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 local : TEXCOORD1; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.local = v.vertex.xy;
                o.color = v.color;
                return o;
            }

            bool PullOwnsCell(float4 pull, float2 cell)
            {
                return pull.w > .5 && all(abs(cell - pull.xy) < .5);
            }

            float PullPhase(float2 cell)
            {
                if (PullOwnsCell(_ActiveStitch, cell)) return _ActiveStitch.z;
                if (PullOwnsCell(_ActiveStitch1, cell)) return _ActiveStitch1.z;
                if (PullOwnsCell(_ActiveStitch2, cell)) return _ActiveStitch2.z;
                if (PullOwnsCell(_ActiveStitch3, cell)) return _ActiveStitch3.z;
                return -1.0;
            }

            bool NearMovingPull(float4 pull, float2 board)
            {
                return pull.w > .5 && pull.z > 0.0 && pull.z < 1.0 && all(abs(board - pull.xy - .5) < 1.3);
            }

            // Coverage, selected guide, loose yarn and the palette's neutral guide tone.
            // The point-sampled state is logical; filtering happens along the yarn below.
            float4 StitchMask(float2 board, float2 cell, float2 grid, float feather, float dyedFiber)
            {
                cell = clamp(cell, 0.0, grid - 1.0);
                float2 uv = (cell + .5) / grid;
                uv.y = 1.0 - uv.y;
                float4 state = tex2Dlod(_ProgressTex, float4(uv, 0, 0));
                const float4 background = float4(1, 0, 0, .765);
                float ownership = 1.0;
                if (state.b < .5)
                {
                    if (dyedFiber <= 0.0 || state.a <= 0.0) return background;
                    // Empty cells store the nearest yarn's signed chart offset in alpha.
                    float code = floor(state.a * 255.0 + .5) - 1.0;
                    float dy = floor(code / 5.0);
                    cell += float2(code - 5.0 * dy, dy) - 2.0;
                    uv = (cell + .5) / grid;
                    uv.y = 1.0 - uv.y;
                    state = tex2Dlod(_ProgressTex, float4(uv, 0, 0));
                    ownership = dyedFiber;
                }
                float4 mask = float4(state.r, state.g, 0, state.a);
                float phase = PullPhase(cell);
                if (phase < 0.0)
                    return lerp(background, mask, ownership);

                float2 p = board - cell - float2(.5, 0);
                float rise = saturate((.89 - p.y) / .76);
                float legTime = lerp(.38 * rise, .56 + .34 * (1.0 - rise),
                    smoothstep(-feather, feather, p.x));
                float archTime = .38 + .18 * saturate(p.x / .58 + .5);
                float pathTime = lerp(archTime, legTime, smoothstep(.02, .17, p.y));
                // The last tenth of the stroke lets the working yarn settle into the cloth.
                float passed = phase - (.035 + .94 * pathTime);
                float cover = smoothstep(-.03, .03, passed);
                float loose = cover * (1.0 - smoothstep(.02, .16, passed))
                    * smoothstep(0.0, .09, phase) * (1.0 - smoothstep(.85, .99, phase));
                return lerp(background, float4(cover, state.g * (1.0 - cover), loose, state.a), ownership);
            }

            float4 BlendStitches(float4 mask, float4 neighbor, float distance, float feather)
            {
                // Look broadly for loose fibers but keep a neighboring guide tone at the edge of the V.
                float2 widths = float2(feather, min(feather, .18));
                float2 blend = 1.0 - smoothstep(-widths, widths, distance.xx);
                return lerp(mask, neighbor, blend.xxxy);
            }

            float CoursePosition(float2 board, float column)
            {
                // The course boundary follows the two legs down to the toe of the V.
                float across = saturate(2.0 * abs(board.x - column - .5));
                // Center each chart loop on its digit so the row below cannot tint it.
                float bottom = (_StitchChart.x > 0 ? .975 : .71) + .32 * (.5 - smoothstep(0.0, 1.0, across));
                return board.y + 1.0 - bottom;
            }

            float4 CourseMask(float2 board, float column, float2 grid, float feather, float dyedFiber)
            {
                float course = CoursePosition(board, column);
                float row = floor(course);
                float4 mask = StitchMask(board, float2(column, row), grid, feather, dyedFiber);
                float side = frac(course) - .5;
                float distance = .5 - abs(side);
                if (distance < feather)
                {
                    float4 neighbor = StitchMask(board, float2(column, row + sign(side)), grid, feather, dyedFiber);
                    mask = BlendStitches(mask, neighbor, distance, feather);
                }
                return mask;
            }

            float4 FabricMask(float2 board, float2 grid, float feather, float dyedFiber)
            {
                float column = floor(board.x);
                float4 mask = CourseMask(board, column, grid, feather, dyedFiber);
                float side = frac(board.x) - .5;
                float distance = .5 - abs(side);
                if (distance < feather)
                {
                    float4 neighbor = CourseMask(board, column + sign(side), grid, feather, dyedFiber);
                    mask = BlendStitches(mask, neighbor, distance, feather);
                }
                return mask;
            }

            float WoolLight(float2 uv, float2 uvDx, float2 uvDy)
            {
                return dot(tex2Dgrad(_MainTex, uv, uvDx, uvDy).rgb, float3(.299,.587,.114));
            }

            // At a mixed boundary a raised fiber can extend along the existing yarn to
            // either side of its logical stitch. Sample states only inside this short reach.
            float3 FiberEdge(float2 board, float2 grid, float2 uv, float2 uvDx, float2 uvDy,
                float light, float pixel, float dyedFiber)
            {
                float2 texel = float2(_MainTex_TexelSize.x, -abs(_MainTex_TexelSize.y));
                float2 d = texel * 3.2;
                float nw = WoolLight(uv - d, uvDx, uvDy);
                float ne = WoolLight(uv + float2(d.x, -d.y), uvDx, uvDy);
                float sw = WoolLight(uv + float2(-d.x, d.y), uvDx, uvDy);
                float se = WoolLight(uv + d, uvDx, uvDy);
                float2 gradient = .5 * float2(ne + se - nw - sw, sw + se - nw - ne);
                float strength = length(gradient);
                float2 tangent = float2(gradient.y, -gradient.x) / max(strength, .00001);
                if (tangent.y < 0.0) tangent = -tangent;
                tangent = normalize(lerp(float2(0, 1), tangent, smoothstep(.015,.085,strength)));
                float2 normal = float2(-tangent.y, tangent.x);
                float2 alongUV = tangent * texel * 2.25, acrossUV = normal * texel * 3.4;
                // Averaging along the filament keeps its raised ridge continuous. Comparing
                // across it resolves the shadow between two strands without blurring either.
                float ridge = .4 * light + .3 * (WoolLight(uv + alongUV, uvDx, uvDy)
                    + WoolLight(uv - alongUV, uvDx, uvDy)) - .5 * (WoolLight(uv + acrossUV, uvDx, uvDy)
                    + WoolLight(uv - acrossUV, uvDx, uvDy));
                float fiber = tex2Dgrad(_FiberTex, board * .05,
                    uvDx * grid * float2(.05,-.05), uvDy * grid * float2(.05,-.05)).r;
                // Keep the short loose ends local on numbered charts, especially for single stitches.
                float reachScale = _StitchChart.x > 0 ? .48 : 1.0;
                float2 reach = normalize(tangent * grid * abs(texel)) * ((.22 + .035 * fiber) * reachScale);
                float feather = clamp(.055 + .55 * pixel, .055, .15);
                float3 center = FabricMask(board, grid, feather, dyedFiber).xyz;
                float3 ahead = FabricMask(board + reach, grid, feather, dyedFiber).xyz;
                float3 behind = FabricMask(board - reach, grid, feather, dyedFiber).xyz;
                float3 high = ahead.x > center.x ? ahead : center;
                float3 low = ahead.x < center.x ? ahead : center;
                if (behind.x > high.x) high = behind;
                if (behind.x < low.x) low = behind;
                float raised = smoothstep(0.0, 1.0, .47 + ridge * 5.0);
                return lerp(center, lerp(low, high, raised), _StitchChart.x > 0 ? .62 : .86);
            }

            fixed4 ToCanvas(fixed4 pixel, v2f i)
            {
                fixed4 color = pixel * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - .001);
                #endif
                return color;
            }

            float BedLight(v2f i, float2 board, float2 grid, float2 uvDx, float2 uvDy, float light, float3 registeredBed)
            {
                float3 bed;
                if (_HasUnworkedTex > .5)
                    bed = _GridSize.z > .5 ? registeredBed : tex2Dgrad(_UnworkedTex, i.uv, uvDx, uvDy).rgb;
                else
                {
                    // A generic neutral bed for levels without a registered underlay.
                    // Preserve the original's fine relief without copying its dye pattern.
                    float3 ivory = float3(.96, .90, .79);
                    float2 swatchUV = float2(board.x * .25, (.24 - board.y) * .5);
                    float2 swatchScale = grid * float2(.25, .5);
                    float3 wool = _KnitSwatch_TexelSize.z >= 32.0
                        ? tex2Dgrad(_KnitSwatch, swatchUV, uvDx * swatchScale, uvDy * swatchScale).rgb : ivory;
                    float2 tap = 2.5 * _MainTex_TexelSize.xy;
                    float relief = clamp(light - .5 * (WoolLight(i.uv + tap, uvDx, uvDy)
                        + WoolLight(i.uv - tap, uvDx, uvDy)), -.11, .11);
                    bed = wool * (1.0 + .75 * relief);
                }
                // Preserve the photographed twist and shadows around each guide's neutral tone.
                // Guide tones are stored as display-space bytes in the linear progress texture.
                #ifndef UNITY_COLORSPACE_GAMMA
                bed = LinearToGammaSpace(bed);
                #endif
                return dot(bed, float3(.2126, .7152, .0722));
            }

            // Preserve the actual twist of each strand. A low-frequency sample
            // removes most of the dye value, leaving the relief in registration
            // with the finished yarn even on motifs without an undyed photograph.
            float YarnRelief(float2 uv, float2 grid, float light)
            {
                float mip = max(0.0, log2(_MainTex_TexelSize.z / grid.x));
                float3 localDye = tex2Dlod(_MainTex, float4(uv, 0, mip)).rgb;
                float mean = dot(localDye, float3(.299,.587,.114));
                #ifndef UNITY_COLORSPACE_GAMMA
                mean = LinearToGammaSpaceExact(mean);
                light = LinearToGammaSpaceExact(light);
                #endif
                return clamp((light-mean)/(.20+.72*mean), -.45, .38);
            }

            float ChartGray(float2 board, float4 mask, float relief)
            {
                float focus = smoothstep(.15,.85,mask.y) * _StitchChart.w;
                float detail = _StitchChart.z;
                // Reserve the charcoal range for the selected spool at every scale.
                float tone = lerp(.54+.33*mask.w, .68+.19*mask.w, detail);
                float gray = saturate(tone + relief*lerp(.60,.39,detail));
                float charcoal = clamp(.305 + .43*relief, .115, .425);
                gray = lerp(gray, charcoal, focus);

                // A hairline only on unfinished stitches. No solid square backing,
                // perimeter stroke or changes to the original artwork silhouette.
                float2 d = abs(frac(board)-.5);
                float edge = (.5-max(d.x,d.y))*_StitchChart.x;
                float seam = (1.0-smoothstep(.02,.74,edge))*_StitchChart.y;
                return lerp(gray, focus, .085*seam);
            }

            // Light the same V-shaped loops used by the reveal mask. Their
            // surface lifts, catches a warm reflection and settles back in place.
            float3 FinishLoops(float3 cloth, float2 uv, float2 board, float2 grid,
                float2 uvDx, float2 uvDy, float coverage)
            {
                float2 course = float2(board.x, CoursePosition(board, floor(board.x)));
                float2 cell = floor(course);
                if (any(cell < 0) || any(cell >= grid)) return cloth;
                float2 lookup = (cell+.5) / grid;
                float4 pulse = tex2Dlod(_SheenMap, float4(lookup.x, 1.0-lookup.y, 0, 0));
                if (pulse.r <= 0) return cloth;
                float2 p = frac(course) - .5;
                float feather = 1.0-smoothstep(.27,.505,max(abs(p.x),abs(p.y)));
                float weight = coverage * pulse.r * feather;
                float t = pulse.g;
                float bounce = 1.0 - 1.32*smoothstep(.30,.75,t);
                float2 offset = float2(-p.x*.12, p.y*.12-.085*bounce) * weight * pulse.a;
                float3 raised = tex2Dgrad(_MainTex, uv+offset/grid, uvDx, uvDy).rgb;
                cloth = lerp(cloth, raised, coverage * pulse.a * feather);
                float sweep = dot(p,float2(.74,-.43)) - (t-.37)*2.35;
                float band = (1.0-smoothstep(.015,.23,abs(sweep))) * pulse.a;
                float3 cream = float3(1.0,.965,.81);
                float3 shine = (max(cream,cloth)-cloth)*(.32+.34*band) + cloth*.17;
                // A few fibres glint at the crest. The whole region gets the
                // reflection, even a single stitch or a dark spool.
                float2 q = abs(board - cell - float2(.555,.485));
                float rays = min(q.x,q.y)*7.5 + max(q.x,q.y);
                float star = 1.0 - smoothstep(.04,.45,rays);
                float gleam = pulse.b * (1.0-smoothstep(.04,.33,abs(t-.36)));
                shine += cream * gleam * (star*1.5 + .43*saturate(1-length(q)*4));
                return saturate(cloth + shine*weight);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_BRANCH if (_SampleOverview > .5)
                {
                    float4 fitted = tex2D(_OverviewTex, i.uv);
                    // The transparent render target stores associated color for filtering.
                    return ToCanvas(float4(fitted.rgb / max(fitted.a, 1.0 / 255.0), fitted.a), i);
                }
                float2 grid = max(_GridSize.xy, 1.0);
                float2 board = float2(i.uv.x, 1.0 - i.uv.y) * grid;
                float pixel = max(fwidth(board.x), fwidth(board.y));
                float2 uvDx = ddx(i.uv), uvDy = ddy(i.uv);
                float4 art = tex2D(_MainTex, i.uv);

                bool layered = _StitchChart.x > 0;
                if (layered && art.a <= 0) return ToCanvas(art, i);

                float3 registeredBed = 0;
                float dyedFiber = 0;
                // Only sparse charts have unpaintable cells that can contain a neighbor's loose fibers.
                if (layered && _HasUnworkedTex < .5)
                {
                    // The alpha of the cutout already describes its loose fibers.
                    dyedFiber = 1.0;
                }
                else if (_GridSize.z > .5)
                {
                    registeredBed = tex2D(_UnworkedTex, i.uv).rgb;
                    float3 dyed = art.rgb, bare = registeredBed;
                    #ifndef UNITY_COLORSPACE_GAMMA
                    dyed = LinearToGammaSpace(dyed);
                    bare = LinearToGammaSpace(bare);
                    #endif
                    // Normalized chroma separates the dye from small changes in fiber lighting.
                    float3 chromaDye = dyed / (.12 + max(dyed.r, max(dyed.g, dyed.b)));
                    float3 chromaBare = bare / (.12 + max(bare.r, max(bare.g, bare.b)));
                    float3 delta = abs(chromaDye - chromaBare);
                    float contrast = abs(dot(dyed - bare, float3(.2126,.7152,.0722)));
                    dyedFiber = smoothstep(.075, .19, max(delta.r, max(delta.g, delta.b)) + .3 * contrast);
                }

                // The broad test only locates mixed stitch boundaries. Large regions of
                // untouched or settled fabric skip all directional fiber sampling.
                float4 mask = FabricMask(board, grid, .39, dyedFiber);
                bool nearPull = NearMovingPull(_ActiveStitch, board) || NearMovingPull(_ActiveStitch1, board)
                    || NearMovingPull(_ActiveStitch2, board) || NearMovingPull(_ActiveStitch3, board);
                float light = dot(art.rgb, float3(.299,.587,.114));
                if (pixel < .16 && ((mask.x > 0.0 && mask.x < 1.0) || nearPull))
                {
                    float3 edge = FiberEdge(board, grid, i.uv, uvDx, uvDy, light, pixel, dyedFiber);
                    mask.xz = edge.xz;
                }

                float3 cloth = art.rgb;
                if (mask.x < 1.0 || mask.z > 0.0)
                {
                    float3 bed;
                    if (layered)
                    {
                        // Some boards have a registered neutral weave rather than a mip chain.
                        float grain = _HasUnworkedTex > .5
                            ? (BedLight(i, board, grid, uvDx, uvDy, light, registeredBed) - .80) * 1.45
                            : YarnRelief(i.uv, grid, light);
                        float gray = ChartGray(board, mask, grain);
                        bed = gray.xxx;
                    }
                    else
                    {
                        float woolLight = BedLight(i, board, grid, uvDx, uvDy, light, registeredBed);
                        // Fade the guide dye toward bare wool while retaining the relief of the underlay.
                        float tone = lerp(lerp(mask.w, 1.0, .32 * _GridSize.w), .96, _UnselectedFade);
                        float halo = 0.0;
                        if (_GridSize.w > .5)
                        {
                            float selected = mask.y;
                            tone = lerp(tone, .31, smoothstep(.15, .85, selected));
                            // Most of the light sits just outside the group. Inside a group,
                            // a softer glint follows each loop where it meets the next row.
                            float outline = smoothstep(.01, .18, selected) * (1.0 - smoothstep(.20, .65, selected));
                            float courseEdge = abs(frac(CoursePosition(board, floor(board.x)) + .5) - .5);
                            float loopRim = selected * .30 * (1.0 - smoothstep(.02, .16, courseEdge));
                            halo = _GuideHalo * max(outline, loopRim);
                        }
                        // Taper the deepest shadows on charcoal and the brightest fibers on chalk
                        // so both ends of the wider guide range retain their photographic detail.
                        float relief = woolLight - .80;
                        float headroom = relief < 0.0 ? tone / .80 : (1.0 - tone) / .20;
                        const float unworkedBrightness = .88;
                        float gray = unworkedBrightness * saturate(tone + relief * min(.70, headroom) + halo);
                        bed = gray.xxx;
                    }
                    #ifndef UNITY_COLORSPACE_GAMMA
                    bed = GammaToLinearSpace(bed);
                    #endif

                    float3 yarn = art.rgb;
                    if (mask.z > 0.0)
                    {
                        // Only the loose few fibers behind the tip lift. When they tighten
                        // the displacement and its shading vanish before the state commits.
                        float2 lift = float2(-.025, .035) * mask.z / grid;
                        yarn = tex2Dgrad(_MainTex, i.uv + lift, uvDx, uvDy).rgb * (1.0 + .035 * mask.z);
                    }
                    cloth = lerp(bed, yarn, mask.x);
                }
                UNITY_BRANCH if (_SheenActive.x > .5 && mask.x > 0.0)
                    cloth = FinishLoops(cloth, i.uv, board, grid, uvDx, uvDy, mask.x);
                return ToCanvas(fixed4(cloth, art.a), i);
            }
            ENDCG
        }
    }
}
