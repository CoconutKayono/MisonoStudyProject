#ifndef GRASS_LAB_DATA_INCLUDED
#define GRASS_LAB_DATA_INCLUDED
struct GrassRoot
{
    float4 origin;
    float4 shape;
    float4 site;
};

struct GrassDraw
{
    uint index;
    float tall;
    float fade;
    float flatten;
    float2 flex;
    float2 pad;
};

float2 GrassRotate(float2 p, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2(c * p.x - s * p.y, s * p.x + c * p.y);
}

float GrassHash(uint index)
{
    index ^= index >> 16;
    index *= 0x7feb352du;
    index ^= index >> 15;
    index *= 0x846ca68bu;
    index ^= index >> 16;
    return (index & 0xffffffu) * (1.0 / 16777216.0);
}
#endif
