# Water Lab · Spring Pool

在 Unity 6.6 URP 中学习一片风格化池水如何成像。场景从岸边卵石、浅滩和深槽开始，通过同一套水面坐标把光照、折射、涟漪、焦散和泡沫接起来。

## 打开和操作

1. 在 Unity 选择 **Tools → Water Lab → Open Spring Pool**，或打开 `Scenes/SpringPool.unity`。
2. 进入 Play Mode，点 **Game** 窗口让它接收输入。左键点击水面，连续点两处可看到波前相遇。岸上或被岸石挡住的点会被拒绝。
3. 按 **Space** 重新投下演示石。等石头潜入水下后按 **R**，它会向上离水并激发一圈反相涟漪。
4. 选中 **Spring Water** 查看组件和材质。提交改动前恢复 `Learning View` 为 **Beauty**，以便下次打开看到完整画面。

测试工程为 Unity `6000.6.7f1`、URP `17.6.0`。场景的摄像机显式请求 **Depth Texture** 和 **Opaque Texture**。PC 质量档使用 Forward+，Mobile 质量档使用 Forward 并将渲染比例设为 0.8。实验沿用工程现有的质量档。编辑模式下可用 **Tools → Water Lab → Bake Spring Reflection** 重新烘焙环境立方体，编译时无需为水面生成模拟贴图。

## 文件入口与阅读顺序

| 顺序 | 文件 | 负责的效果 |
| --- | --- | --- |
| 1 | `Shaders/StylizedWater.shader` | 主顶点与片元入口、材质参数、预乘混合 |
| 2 | `Shaders/WaterDepth.hlsl`、`WaterWaves.hlsl` | 恢复不透明表面世界位置，计算水深、位移与解析法线 |
| 3 | `Shaders/WaterOptics.hlsl` | Fresnel、环境反射采样、折射 UV 与前景保护 |
| 4 | `Runtime/WaterLabSurface.cs`、`Shaders/WaterRipples.hlsl` | 鼠标射线、定长波源数据、传播及衰减 |
| 5 | `Shaders/BasinSurface.shader`、`WaterCaustics.hlsl`、`WaterShore.hlsl` | 池底光照、焦散投影、岸边泡沫 |
| 6 | `Runtime/WaterContactEmitter.cs`、`WaterDropDemo.cs` | 刚体越线检测与投放演示 |
| 7 | `Editor/WaterLabGeometry.cs`、`WaterLabSceneBuilder.cs` | 固定种子生成网格与场景配置，环境图烘焙 |

`Scenes/` 存放可直接打开的场景。`Meshes/` 存放水网格、池床、岸石与植被。`Materials/` 存放水、岸石、池底、植被、天空和演示石的材质。`Lighting/` 存放烘焙环境图和场景 Volume Profile。

## 从画面反推代码

- **M1 · 水深与法线。** 相机深度重建出水后方的场景位置，与水面的世界 Y 相减得到垂直水深。三组方向波合成低频位移，风纹噪声补充法线斜率，临岸时抑制几何起伏。把 `Learning View` 切到 **Depth** 或 **WorldNormal**，分别看水深和法线输入。希望验算色值时可关闭摄像机后处理。
- **M2 · 光学近似。** Fresnel 让掠射角反射更明显。环境从水线附近烘焙为 HDR Cubemap。水下颜色来自 URP 不透明图，法线偏移扰动折射取样，偏移后遇到前景会退回原 UV。关闭 `Enable Optics` 可对比基础预乘水面。先把 `Refraction Offset at 1080p` 设为 0，再逐步增加，观察浅处石头轮廓。
- **M3 · 涟漪。** 波源记录世界 XZ、开始秒数和振幅。Shader 用带包络的径向波求和，并用同一表达式的导数改变法线。快速点两个位置，观察波前叠加后自然衰减。最大 8 个活跃波源，满载时替换最早的一个。
- **M4 · 岸边与池底。** 岸边泡沫基于垂直水深和移动噪声。焦散投射到不透明池底和岸石，由主波斜率移动投影坐标。分别把水材质的 `Foam Strength` 和池底与岸石材质的 `Underwater Caustics` 设为 0，观察岸线与水底光纹的变化。
- **M5 · 物体穿越。** 给其他物体添加 `WaterContactEmitter`，指派水面组件，可选连入 Rigidbody。脚本比较前后两个物理步的高度，用平均水位插值得到 XZ，带滞回和最小速度筛选。Space 与 R 分别验证入水和离水。重置或传送物体后调用 `ResetContact()`。
- **M6 · 整体呈现。** 林地与岸石提供静态反射轮廓，Volume 的轻量 Bloom 扩散足够亮的高光，SMAA 处理画面轮廓。关闭摄像机后处理可检查原始泡沫和太阳高光。

## 先调这些参数

| Inspector 参数 | 单位与效果 |
| --- | --- |
| `Shallow Water`、`Deep Water`、`Color Transition Depth (m)` | 垂直水深决定水色过渡。米数减少时，水色更快进入深水色 |
| `Color Absorption` | 等效视线距离的染色强度。调低更容易看到深处石头 |
| `Vertical Wave Strength`、`Spatial Wave Frequency`、`Wave Speed Multiplier` | 分别控制主波位移、世界空间疏密与流速 |
| `Micro Normal Strength`、`Sun Glint`、`Glint Exponent` | 控制远近水纹高光的颗粒度、亮度和尖锐程度 |
| `Reflection Strength`、`Reflection Roughness` | 调节反射权重和环境图 mip。提高粗糙度会软化树岸轮廓 |
| `Refraction Offset at 1080p` | 参考 1080p 像素强度，实际偏移也取决于法线、深度、画幅和 UV 校验 |
| `Foam Depth Band (m)`、`Foam Strength` | 垂直水深带与泡沫覆盖率。缓坡上相同深度带会在世界空间铺得更宽 |
| 组件 `Speed`、`Wavelength`、`Damping`、`Lifetime` | 波前速度为米/秒，波长为米，增大衰减使波纹消退更快 |

水面网格在水平 XZ 平面上工作，默认水位为 Y=0。网格 UV2.x 记录了按原始地形烘焙的岸边位移权重。如果大幅移动水位或重做盆地，需要一并更新这份岸边信息。

## 波源方案与技术取舍

程序波适用于这次交互演示。两端共用世界坐标和时间，CPU 用固定数组保存活跃波源，GPU 直接在顶点和片元求值，内存和上传量固定。像素成本随活跃波源数量和可见水面面积增长。没有活跃波源时可以提前返回。

高度场可让扰动在障碍附近传播、反射和相互影响。常用更新方式是用两张读写互换的状态纹理。输入纹理的 RG 分别保存当前和上一步高度。每个固定时间步读取当前高度的邻域，积分后把新高度和当前高度写入输出纹理的 RG，再交换读写。它需要解决时间步和网格间距的稳定性、边界条件、纹理精度及渲染同步。本场景的表现目标是有限个点击和落物，因此选了程序波。

## 性能检查

1. 使用固定的摄像机、分辨率、质量档和图形 API。以独立 Development Player 做比较时，在 Profiler 里选择连接到 Player，关闭 Deep Profile。记录目标设备和分辨率，给 Shader、管线与资源至少数秒预热。
2. 从 **Window → Analysis → Frame Debugger** 检查相机的深度和不透明颜色准备、**Water Surface** 透明绘制及后处理。URP 可能因当前 Renderer Feature 与管线配置调整深度 Pass 的位置。
3. 在相同条件下分别测量完整画面、无波源、多波源、关闭光学、关闭焦散及关闭后处理。测光学完整成本时再区分相机是否请求 Opaque Texture，关闭材质关键字后，相机可能仍在生成颜色副本。PC 档继承现有的 SSAO、颜色副本降采样和 Render Scale。
4. 每组至少重复三次，记录采样帧数、CPU / GPU 帧时间中位数、P95 和渲染统计。Profiler 当前设备无法提供 GPU 时间时标记不可用。

光学路径有额外深度和颜色采样，也依赖已有的相机缓冲。焦散在满足条件的池底片元计算小范围 Voronoi 邻域。岸石、草木分别合并为静态网格，减少单个道具的提交次数。水面波源和接收面参数通过 MaterialPropertyBlock 写入，使用 MPB 的 Renderer 要单独观察 SRP Batcher 行为。高分辨率、多个波源和大屏幕覆盖率值得优先测量。

## 当前边界

- 环境反射是静态烘焙的单点 Cubemap，活动物体不会出现在实时反射中，近处反射也会有视差误差。
- 屏幕折射依赖当前相机的不透明颜色和深度。透明水下物体、屏幕外或被前景盖住的信息，以及多层交叠水体需要专门处理。
- 涟漪在水平水面上径向叠加，岸边权重负责淡化波形。物体交互采用均值平面与穿越中心点，未做浮力、排水、岸壁反射或粒子水花。
- 焦散是同相位的艺术近似。它随主波和照明方向变化，光纹不会为每个交互波源重做光线聚焦。
- 默认场景面向桌面透视摄像机。水下视图、XR、真实移动硬件和不同显卡的性能需按目标平台复测。

相关 API 文档可对照 [URP 世界空间位置重建](https://docs.unity3d.com/cn/6000.0/Manual/urp/writing-shaders-urp-reconstruct-world-position.html) 与 [Unity Reflection Probe 烘焙](https://docs.unity3d.com/cn/current/ScriptReference/Lightmapping.BakeReflectionProbe.html)。

