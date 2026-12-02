# Grass Lab · Windward Meadow

在 Unity 6.6 和 URP 中研究实时草叶的几何、光照、风动、压痕恢复与三档 LOD。场景包含岸边高低草、野花、石板小径、平地和坡地。水池引用工程中已有的 WaterLab。

## 开始实验

在 Unity 选择 **Tools → Grass Lab → Open Windward Meadow**，或打开 `Scenes/WindwardMeadow.unity` 并进入 Play Mode。

| 操作 | 观察重点 |
| --- | --- |
| **1 / 2** 或 **Close View / Wide View** | 近看折脊与叶尖，远看覆盖率、坡度分布和 LOD |
| **WASD** | 让角色走进草丛，检查周围弯曲及离开后的压痕恢复 |
| **Space** | 重新发射滚动刚体，观察两类交互可以同时作用 |
| **Grass** 页 | 连续改变密度、高度、宽度、弯曲、颜色、颜色变化与草种混合 |
| **Wind / Rain** 页 | 分别控制基础风向、速度、强度、阵风强度和频率、局部湍流及手动湿润 |
| **Contact / LOD** 页 | 调节交互半径、弯曲、恢复、LOD 距离倍率、草叶投影距离以及阴影几何 |
| **Tab** | 隐藏或恢复面板 |

默认使用 GrassLab 的手动天气。用 **Link RainLab** 让风与湿润参数读取本场景内的可选 RainLab 数据组件。**Stop Rain Source** 停止雨量输入，观察草叶在数秒内回干，再用 **Start Rain Source** 恢复。这个实验入口读取风、雨量和湿润值。场景没有实例化 RainCourtyard 的雨丝渲染器。

## 推荐阅读顺序

| 入口 | 内容 |
| --- | --- |
| `GrassGeometry.Cluster`、`GrassGenerator.Generate` | 不同拓扑草簇、地表采样、斜坡与边界规则 |
| `GrassBlade.hlsl`、`GrassSurface.shader`、`GrassLighting.hlsl` | 世界坐标变形、折脊法线、叶脉、根部遮蔽和透光 |
| `GrassWindController`、`GrassWind.hlsl` | 时钟、低频风带、传播阵风、局部湍流及每片叶片的相位差 |
| `GrassInteractor`、`GrassInteraction`、`GrassContact.compute` | 交互源、双缓冲形变和恢复 |
| `GrassIndirectRenderer`、`GrassSelection.compute`、`GrassDepth.hlsl` | 视锥剔除、稳定随机 LOD、Append 计数、间接绘制及深度和阴影通道 |
| `GrassEnvironmentAdapter`、`GrassEnvironmentSetup` | 可选天气桥接、现有水面接入和远景连续性 |
| `GrassLabPanel`、`GrassBenchmark`、`GrassBuild` | 面板、可重复采样、Windows 构建 |

## 几何和分布

近档每簇 6 片草叶，每片用 5 排带折脊顶点和单独尖端塑形。中档使用 4 叶 3 排，远档使用 2 叶 2 排。对应每簇颜色通道提交 108、40、12 个三角形。比起单叶，多叶方案能在同一实例内表现簇内变化。交叉卡片适合低预算远景。本实验的远档仍保留弯曲几何，适度加宽以补偿叶片减少。草叶双面且不透明，轮廓由几何形成。

根点由固定种子的分层抖动生成。高度用实际地表三角重心插值，坡度和岸石参与筛选。泥土路径和景观石的保留范围在生成器里定义。低频覆盖率控制稀疏和密集斑块，独立偏置控制各区草种比例。运行时密度只调整稳定阈值，已有草簇保持原位。要改变种子、采样间距或范围，可在 Inspector 修改 **Grass Generator** 并重新进入 Play Mode。短草和高草分别有高度、覆盖比例及材质色，颜色和形状也会按簇变化。野花与宽叶地被为独立小型静态网格。

## 风、接触和恢复

低频风场沿世界位置变化，阵风由传播相位和柔和包络控制。相位由 CPU 积分，速度调整可以保留当前运动相位。Compute 对每个可见草簇求一次风向偏移，顶点再按叶片相位轻微摆动。变形从草叶长度的平方项开始，根部保持。

少量对象可以直接把位置传入顶点着色器。这个做法在大量实例与多源同时存在时会增加每顶点成本，也缺少离开后的记忆。本实现把最多 8 个来源写进局部交互场。两个 192×192 ARGBHalf RT 交替读写，XY 保存有方向的位移，Z 保存较慢恢复的压痕。接触速度与方向来自角色位移或刚体，源离开后场随时间指数回落。可见草簇在选择计算中采样一次场，再共享给所有叶片。加源时给场景物体挂 `GrassInteractor` 并指定交互和地形引用。

## 可见列表和阴影

Compute 执行视锥平面测试和距离剔除，再压缩为近/中/远列表。稳定随机数分散过渡区内的 LOD 切换，距离上限前逐渐降低体量和密度。Unity 6 的 `Graphics.RenderMeshIndirect` 读取 GPU 写好的实例计数。正常渲染不读回列表。阴影用另一个视距和抽样列表，颜色、深度、法线及阴影保持相同草叶形变。远档颜色渲染无需提交等量的阴影。完全关闭草叶投影仍可接收场景的岸石和树影。

草间透光是面向美术的背光近似。当前实现使用距离与视锥剔除，未接入 Hi-Z 遮挡。LOD 过渡通过稳定交错分布完成，单簇切换时会换拓扑。交互场与生成范围为固定世界矩形，跨多个动态加载地块时需要扩展分区与数据生命周期。

## WaterLab 和 RainLab 接口

草实验中的水面继续引用原水网格和材质，水下与岸线高度保持原轮廓，草簇在水线前减少，并检验岸石阻挡。天气桥在初始化时绑定 RainLab 已有的 `windDirection`、`windStrength`、`rainIntensity` 字段和 `Wetness` 属性。局部组件在当前场景中独立运行，GrassLab 的主体直接读自己的风与湿度参数。天气源缺失时仍可手动使用。PC 当前发布配置为 Mono，桥接委托在初始化绑定；切换为 AOT 后需要验证或换成显式编译的适配器。

## 构建与复测

**Tools → Grass Lab → Build Windows Development Player** 构建 Window x64 DX12，并在结束后恢复 Player 设置。Player 中按 **F9** 会依次采集各个场景，输出在 Unity 持久目录下的 `GrassLabBenchmark`。也可在构建目录启动独立窗口并输出到指定目录：

```powershell
.\GrassLab.exe -force-d3d12 -window-mode borderless -screen-fullscreen 1 -screen-width 1920 -screen-height 1080 -grasslab-benchmark -grasslab-results ".\Evidence"
```

采样固定镜头与质量档，关闭 VSync 及面板，每组预热后采集真实呈现帧。CPU/GPU 取 FrameTiming 数据并按时间戳去重，FPS 使用独立的墙钟计数。Draw Calls 与 Unity 图形内存来自可用的 ProfilerRecorder。实例计数在采样窗结束后从间接参数读回。冻结选择列表组与中密度组比较同一批几何。该差值包含选择、压缩、计数复制对整帧的影响，可结合 CPU 提交标记或用 PIX 查看具体 Dispatch。阴影开关组与中密度组比较草叶阴影的整帧影响。

URP Frame Debugger 可以定位 **Grass Forward**、**Grass Depth**、**Grass Normals**、**Grass Shadow Caster**。Profiler 中可查 **Grass Lab / Selection Submit** 与 **Grass Lab / Interaction Submit**。可重复的测试条件、实机结果及未测项见 [实施报告](IMPLEMENTATION_REPORT.md)。[Unity 间接绘制 API](https://docs.unity3d.com/ScriptReference/Graphics.RenderMeshIndirect.html)
