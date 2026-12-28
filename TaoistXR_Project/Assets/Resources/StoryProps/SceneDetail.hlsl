#ifndef STORY_SCENE_DETAIL_INCLUDED
#define STORY_SCENE_DETAIL_INCLUDED

// All offsets use source texels, independent of eye resolution and head motion.
// Linear-light RGB gain keeps hue stable. Limit both dark outlines and bright ringing.
half3 SceneDetail(float2 uv, float2 stepUV, half3 centre, half amount)
{
    half3 l = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv - float2(stepUV.x, 0)).rgb;
    half3 r = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(stepUV.x, 0)).rgb;
    half3 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(0, stepUV.y)).rgb;
    half3 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv - float2(0, stepUV.y)).rgb;
    const half3 weights = half3(.2126h, .7152h, .0722h);
    half mid = dot(centre, weights);
    half avg = dot((l + r + t + b) * .25h, weights);
    half span = dot(max(max(l,r),max(t,b)) - min(min(l,r),min(t,b)), weights);
    half gain = amount * (mid - avg) / (.018h + mid + 1.45h * span);
    return saturate(centre * (1.0h + clamp(gain, -.18h, .20h)));
}
#endif
