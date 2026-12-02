#ifndef GRASS_LAB_BLADE_INCLUDED
#define GRASS_LAB_BLADE_INCLUDED

#include "GrassData.hlsl"
#define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
#include "UnityIndirect.cginc"

StructuredBuffer<GrassRoot> _GrassRoots;
StructuredBuffer<GrassDraw> _GrassVisible;
float4 _GrassGeometry, _GrassSpecies;
float4 _GrassTint, _GrassWeather;
float _GrassColorVariation, _GrassLODWidth;

struct BladeVertex
{
    float4 positionOS : POSITION; // x 为半宽处顶点原始值，y 为高度，z 为未加变形的前向坐标。
    float4 blade : TEXCOORD0;     // t、折脊横轴 [-1,1]、叶片高度、叶片前倾量。
    float4 anchor : TEXCOORD1;    // 草簇内世界米制根偏移 XZ、局部生长方向 XZ。
    uint instance : SV_InstanceID;
};

struct DeformedBlade
{
    float3 position;
    float3 normal;
    float4 look; // t、横轴、草种、颜色随机数。
};

DeformedBlade DeformBlade(BladeVertex input)
{
    InitIndirectDrawArgs(0);
    GrassDraw draw = _GrassVisible[GetIndirectInstanceID(input.instance)];
    GrassRoot root = _GrassRoots[draw.index];
    float t = input.blade.x;
    float crossSection = input.blade.y;
    float2 leafForward = GrassRotate(input.anchor.zw, root.shape.x);
    float2 side = float2(-leafForward.y, leafForward.x);
    float speciesHeight = lerp(_GrassSpecies.x, _GrassSpecies.y, draw.tall);
    float speciesWidth = lerp(1.06, 0.71, draw.tall);
    float yScale = root.origin.w * _GrassGeometry.x * speciesHeight *
        lerp(1.0, 0.32, draw.flatten) * draw.fade;
    float span = input.positionOS.x * root.shape.y * _GrassGeometry.y * speciesWidth * max(1.0, _GrassLODWidth);
    float lean = input.blade.w * root.shape.z * _GrassGeometry.z * lerp(0.88, 1.57, draw.tall);
    // 同簇的叶片共享大风带，再叠自己的相位和高度响应。所有运动从 t² 开始。
    float leafWave = sin(draw.pad.x * 3.7 + dot(input.anchor.zw, float2(4.3, 5.9))) * draw.pad.y;
    float2 bend = leafForward * lean + draw.flex * lerp(0.63, 1.36, input.blade.z) + side * leafWave;
    float ridge = input.positionOS.z * root.shape.y;
    float2 world = root.origin.xz + GrassRotate(input.anchor.xy, root.shape.x) +
        side * span + leafForward * ridge + bend * (t * t);

    // 根据中心线弯曲求切向，折脊的两侧略微改变法线，使近景叶片可读。
    float2 tangent = 2.0 * t * bend;
    float3 along = float3(tangent.x, max(input.blade.z * yScale, 0.055), tangent.y);
    float3 across = float3(side.x - crossSection * leafForward.x * 0.38, 0,
        side.y - crossSection * leafForward.y * 0.38);
    DeformedBlade result;
    result.position = float3(world.x, root.origin.y + input.positionOS.y * yScale, world.y);
    result.normal = normalize(cross(across, along));
    result.look = float4(t, crossSection, draw.tall, root.shape.w);
    return result;
}
#endif
