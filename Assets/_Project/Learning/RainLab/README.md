# RainLab · Rain Courtyard

实时降雨实验场景，面向 Unity 6.6、URP 17.6.0、PC Forward+ 与 DirectX 12。前景庭院用于观察四种受击材质和积水，坡下池塘直接引用现有 WaterLab。远处树林用于观察雨幕和空气透视。

## 打开场景

在 Unity 选择 **Tools → Rain Lab → Open Rain Courtyard**，或打开 `Scenes/RainCourtyard.unity` 后进入 Play Mode。聚焦 **Game** 窗口即可操作。

| 操作 | 观察目标 |
| --- | --- |
| **Light / Moderate / Heavy / Storm** | 近、中、远三层环境雨丝的密度、下落速度与偏斜角度 |
| **A / D**、**W / S** | 绕庭院转动、前后推拉。雨滴固定在世界空间 |
| **Tab** | 暂时隐藏面板 |
| **Stop rain** | 等待前景地面回干，观察低洼水坑从边缘缩小。再按 **Resume rain** 恢复原雨量 |
| **Wind Direction / Wind Strength** | 独立调整风向和水平风速。风向角从世界 +Z 朝 +X 取正 |
| **Rain Speed / Drop Size / Splash Intensity** | 修改竖直速度、雨丝宽度和撞击反馈。拖尾长度还受 Inspector 的 Streak Exposure 影响 |
| **Wetness Speed / Drying Speed / Puddle Amount / Fog Density** | 控制湿润速度、回干速度、积水幅度和深度雨雾 |

水坑随湿润程度积累。启动场景后让它运行几秒，前景平坦区会显示反射水膜和雨滴波前。面板之外的池塘接收 Rain-to-Water 的雨滴输入。原 `SpringPool` 的鼠标操作和场景设置仍由 WaterLab 自己管理。

## 从画面找到代码

| 模块 | 文件 | 关注的代码 |
| --- | --- | --- |
| M1 环境雨 | `Scripts/RainController.cs`、`RainEmitter.cs`、`ComputeShaders/RainDistribution.compute`、`Shaders/RainStreak.shader` | 由稳定种子和累计位移得到坐标。Shader 用 `SV_VertexID` 找到当前雨滴的四个角，按真实世界距离缩放羽化 |
| M2 近景撞击 | `Scripts/RainCollisionManager.cs`、`RainSurface.cs`、`RainSplashEmitter.cs`、`Shaders/RainSplash.shader` | 扫掠线段判碰撞、按材质和法向入射速度决定飞溅。GPU 环境雨层没有逐滴射线 |
| M3 WaterLab | `Scripts/RainToWaterAdapter.cs` | 计算线段穿越平均水位的位置，检查不透明遮挡。合并邻近候选并限流，调用 `WaterLabSurface.TryAddImpulse` |
| M4 湿润 | `Scripts/WetSurfaceController.cs`、`Shaders/WetSurface.shader`、`RainNoise.hlsl` | 统一湿润值，各材质控制变暗、粗糙度和反射响应。纹理细节以世界米制坐标求值 |
| M5 水坑 | `Scripts/PuddleController.cs`、`ComputeShaders/PuddleHeight.compute`、`Shaders/PuddleFilm.hlsl` | 共享低洼遮罩，双缓冲高度更新，对高度做中心差分得到反射法线 |
| M6 氛围与操作 | `Scripts/RainAtmosphere.cs`、`RainCameraRig.cs`、`RainLabPanel.cs`、`Shaders/RainFog.shader`、`LanternGlow.shader` | 按场景深度合成雾，随雨势改变光照，接入实时面板 |
| 场景与验证 | `Editor/RainLabSceneBuilder.cs`、`RainLabGeometry.cs`、`RainLabFinishing.cs`、`RainLabBuild.cs`、`Scripts/RainLabBenchmark.cs` | 场景生成、庭院反射烘焙、Windows 构建和四档性能采样 |

## 技术选择

- **CPU Particle System** 适合数量有限、材质差异明显的撞击反馈。RainLab 用它发射水花，通过自写 HLSL 画出雨珠形状。所有环境雨丝都放在该系统中会增加 CPU 追踪负担，也较难独立管理世界空间雨层。
- **VFX Graph** 对 GPU 粒子很合适，也方便美术调整。当前工程没有 VFX Graph 依赖，独立的 Compute Shader 足以完成这里的雨层分布与水坑状态更新。
- **GPU Instancing** 可以高效重复相同拓扑，也能让 Shader 依据实例 ID 读取属性。本实验的雨丝只有四个角。最终用每层合批的索引网格提供顶点编号，保留 SRP 正常绘制和场景相机截帧路径。
- **Compute Shader 与 HLSL** 分别负责批量位置写入与渲染。统一的世界雨区让密度、风和拖尾离开镜头空间。CPU 只追踪最多 128 个近景样本，暴雨生成预算为 210 个/秒。

### 水面接口与限流

RainCourtyard 挂接现有 `WaterLabSurface`，使用原水材质、水网格和抬高岸石的碰撞数据。适配器保留真实命中点的 XZ，接收端仍自行检查有效水域。近邻撞击合并能量后选用一个真实落点。默认最大候选数 12，候选有效期约 0.26 秒，最大提交速率为 7 次/秒并随雨量缩放。WaterLab 自身的上限为 8 个活跃波源，雨密时最旧波源可能在自然衰减前被淘汰。

水坑是贴在庭院表面的独立水膜。CPU 和 GPU 读取同一张可读的低洼图。两个 128×128 ARGBHalf RT 在 R/G 保存当前与前一步高度。每 1/90 秒读取邻域、加入有界冲击、写入另一张 RT 并交换。边缘衰减和波速的 CFL 限制防止发散。水坑回干后清空状态。

### 雨雾与反射

`RainFog.shader` 利用已有相机深度，在池塘之后、环境雨之前叠加雾，不拷贝颜色缓冲。雾随距离、世界高度和缓慢漂移的低频噪声变化。庭院石、木、泥土和水坑使用 RainLab 自己的 HDR 环境图。可在该场景编辑模式下执行 **Tools → Rain Lab → Bake Courtyard Reflection**。局部灯笼发光和 URP Bloom 为阴天环境提供少量暖色对比。

## 验证实验

1. 依次选小雨、暴雨，移一下镜头，再改变风向，检查近景雨丝透视、密度与倾角。
2. 查看前景四个受击区。木板飞溅较低并带暖色，石头有较高喷溅，叶片雨珠更圆，地面整体反馈更小。
3. 大雨时同时观察前景水坑细小波前和后方池塘环形涟漪。将 `Puddle Amount` 调至 0 可对照没有积水的同一表面。
4. 设置 `Stop rain`，等湿润值恢复后对照地面与水坑。加快 `Drying Speed` 可以缩短观察时间。
5. 分别设 `Fog Density` 为 0 和较高值，比较背景树林与前景木板的对比变化。

## Windows 构建与性能采样

构建入口为 **Tools → Rain Lab → Build Windows Development Player**。它显式构建 `RainCourtyard`，使用 Windows x64、DX12 和帧时采样，完成后恢复工程 Player 设置。

在构建输出目录运行以下 PowerShell 命令：

```powershell
.\RainLab.exe -force-d3d12 -screen-width 1440 -screen-height 900 -screen-fullscreen 0 -rainlab-benchmark -rainlab-results ".\Evidence"
```

也可在独立 Player 窗口中按 **F9** 开始实测。此时 CSV 和截图保存到 Unity 的 RainLab 持久目录下的 RainLabBenchmark 文件夹，具体路径写入 Player.log。测试结束后窗口保留在 Storm 预设。采样使用实际绘制的窗口。

采样器隐藏 UI、关闭 VSync 与目标帧率限制，逐档预热 3.5 秒并在截图后等待 0.65 秒，再采集 240 个渲染帧。CPU 和 GPU 时间分别取 Unity FrameTiming 的对应字段并按帧时间戳去重。FPS 单独用总帧数除以墙钟时间。Draw Calls 及图形内存来自可用的 ProfilerRecorder 计数。缺失计数标为 `N/A`。RainLab 缓冲字节数由实际分配的雨数据、绘制网格与水坑 RT 格式计算，与整进程游戏 VRAM 使用量口径不同。

可以用 Frame Debugger 查看 **Wet Forward**、**Rain Depth Atmosphere**、**Rain Streaks**、**Splash Droplets**。Unity Profiler 的 **Rain Lab / Tracked Rain Collision** 标记用于对照近景射线开销。透明雨丝的开销随屏幕覆盖率增长，GPU 帧时间包含整场景。单独分析 `Distribute` 和 `Advance` 可在 PIX GPU Capture 里查看对应 Dispatch。固定摄像机、分辨率和后台负载才适合比较，想评估快慢差异时多运行几次。

## 适用范围

环境雨层以世界空间采样和深度遮挡表现。精确碰撞集中在庭院和池塘附近。庭院反射来自静态单点 Cubemap，活动物体不会进入实时反射。积水以着色水膜与局部线性高度场呈现，雾以相机不透明深度估计池塘附近的空气光。实验范围为 PC Forward+ / DX12。

相关接口可对照 [Unity 帧时 API](https://docs.unity3d.com/cn/6000.0/ScriptReference/FrameTiming.html) 与 [Unity GPU 程序化绘制接口](https://docs.unity3d.com/cn/6000.0/ScriptReference/Graphics.RenderPrimitives.html)。
