#ifndef GRASS_LAB_INTERACTION_INCLUDED
#define GRASS_LAB_INTERACTION_INCLUDED
Texture2D<float4> _GrassContactRead;
SamplerState sampler_linear_clamp;
float4 _GrassContactArea;
float _GrassContactEnabled;

float3 SampleGrassContact(float2 position)
{
    if (_GrassContactEnabled < 0.5) return 0.0;
    float2 uv = (position - _GrassContactArea.xy) / _GrassContactArea.zw;
    if (any(uv < 0.0) || any(uv > 1.0)) return 0.0;
    // 每草簇读取一次场数据，叶片顶点共享该结果。避免将源列表乘以叶片顶点数量。
    return _GrassContactRead.SampleLevel(sampler_linear_clamp, uv, 0).xyz;
}
#endif
