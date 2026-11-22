// Frozen lighting for the historical round2-locked-art preview. Keep it
// independent from later production material iterations.
float3 YarnSoftenColor(float3 c)
{
    float value=dot(c,float3(.2126,.7152,.0722));
    return .055+.93*pow(max(.001,lerp(value.xxx,c,.86)),.88);
}
float3 YarnGallerySurface(float3 art,float3 ground,float artMask,float2 grid,float fiber,float softColor,float fuzz)
{
    float3 rgb=lerp(ground,art,artMask);
    float3 softGround=lerp(YarnSoftenColor(ground),float3(.93,.98,1),.25);
    rgb=lerp(rgb,lerp(softGround,YarnSoftenColor(rgb),artMask),softColor);
    float2 cell=frac(grid)-.5;
    float dx=(abs(cell.x)-.19)+cell.y*.23;
    float height=sqrt(saturate(1-pow(dx/.19,2)-pow((cell.y+.02)/.55,2)));
    float original=.9+.13*height+sin(dx*150+cell.y*48)*.014;
    float wool=.64+.50*fiber;
    return saturate(rgb*lerp(original,wool,fuzz));
}
