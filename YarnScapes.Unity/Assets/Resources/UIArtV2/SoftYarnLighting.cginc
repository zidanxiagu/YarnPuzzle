#ifndef YARNSCAPES_SOFT_YARN_LIGHTING
#define YARNSCAPES_SOFT_YARN_LIGHTING

// Shared with the approved locked-art study. Only display color/light changes;
// level cell lookup, alpha mask and placement are supplied unchanged by callers.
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
    float original=1;
    // The tile is rendered from the live board's 3D loops, with eight exact
    // source-cell pitches. Hardware mip filtering prevents thumbnail moiré.
    float wool=.17+.92*fiber;
    return saturate(rgb*lerp(original,wool,fuzz));
}
#endif
