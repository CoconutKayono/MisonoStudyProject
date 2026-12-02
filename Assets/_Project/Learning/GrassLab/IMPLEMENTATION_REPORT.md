# GrassLab 实施与实测报告

验证日期为 2026 年 12 月 2 日。工程使用 Unity `6000.6.7f1`、URP `17.6.0`、PC Forward+。独立 Windows x64 Development Player 在 NVIDIA GeForce GTX 1650 上以 DX12 实际运行。实验源码、网格、Shader 和场景集中在 `Assets/_Project/Learning/GrassLab/`，独立 Player 与证据位于工程根目录的 `Builds/GrassLab/`。

## 里程碑和证据

| 阶段 | 新增或完善的内容 | 实际验证 |
| --- | --- | --- |
| M1 · 几何与生成 | `GrassGeometry`、`GrassGenerator`、`GrassController`、`GrassIndirectRenderer`、`GrassBlade.hlsl`、`GrassSelection.compute` 和 `WindwardMeadow.unity` | DX12 实拍折脊、渐窄的弯曲叶片、不同覆盖率和水岸留白。GPU 读回 63,395 个根点候选，密度从 0.79 调到 0.26 时，M1 全场提交数由 25,513 降至 8,368。见 `M1-Meadow.png`、`M1-Sparse.png` |
| M2 · 材质与光照 | `GrassLighting.hlsl`、`GrassSurface.shader` 的基部、中段、叶尖、折脊法线、细叶脉和双面透光 | Play Mode 通过 Shader 检查，查看逆光和交叉光下的叶面层次。两张阶段证据的照明和密度均有变化，适合看视觉效果。见 `M2-Backlight.png`、`M2-CrossLight.png` |
| M3 · 多层风场 | `GrassWindController`、`GrassWind.hlsl` 及每叶相位。以根点为锚的二次形变 | 512 个提交草簇的最大风位移为 0.442 m，取样幅度跨度为 0.394 m。关闭三层风后风位移归零，草簇提交数仍是 25,513。见 `M3-WindBands.png`、`M3-Calm.png` |
| M4 · 交互与恢复 | `GrassContact.compute`、`GrassInteraction`、`GrassInteractor`、`GrassTestActors`、`GrassInteraction.hlsl` | 同时读到角色与真实滚动刚体两个来源。刚体移动 8.66 m，压痕峰值 0.467。停止输入约 2.6 秒后峰值 0.008。见 `M4-Pressed.png`、`M4-Recovered.png` |
| M5 · 环境融合 | `GrassDecorations`、野花、地被、石板和景观石网格、天空及 Volume | 草种值提高后，高草 GPU 提交数从 9,760 增至 19,136。近景和宽景有实际截图。见 `M5-MixedMeadow.png`、`M5-TallMeadow.png`、`M5-Wide.png` |
| M6 · GPU 视距和阴影 | `GrassLODController`、三档拓扑、GPU 视锥与距离选择、`GrassDepth.hlsl` 和独立阴影列表 | 阶段近景列表为 2,213 / 3,728 / 8,428 个颜色实例、3,165 个阴影实例。宽景主要使用中远档。冻结动画的同镜头切换中，阴影关闭后列表为 0。打开阴影后，相比关闭图有 84,991 个像素的 RGB 通道和下降至少 9/255。见 `M6-WideLOD.png`、`M6-FrozenShadowsOn.png`、`M6-FrozenShadowsOff.png` |
| M7 · 天气与水岸 | `GrassEnvironmentAdapter`、`GrassEnvironmentSetup`、`GrassCameraRig`、`GrassLabPanel`、远景与水岸资源引用 | 最终 Play Mode 读取 RainLab 的 −27° 风向、3.70 m/s 风速和 0.65 雨量。草叶湿润值 0.519，停雨后回到 0。19 个滑杆初始化完成，密度回调通过。见 `M7-WetGrass.png`、`M7-DriedGrass.png`、`M7-WaterShore.png` 与 Player 的 `GrassLab-Controls.png` |

WaterLab 的 67 个文件和 RainLab 的 97 个文件与开工时的验证副本逐项 SHA-256 一致。GrassLab 只生成自己的地表、草叶和场景配置，引用现有水面资产与接口。RainLab 天气桥可关闭。实验单独启动时可以直接调风和湿度。

## 阶段统计与 1920×1080 窗口采样

上表的提交数及读回数据来自各阶段实际运行，因阶段相机和渲染实现不同，最终帧时比较统一采用以下独立 Player 数据。固定 `PC_RPAsset` Forward+、渲染比例 1.00、MSAA 1，关闭 VSync 和面板。每组预热 3 秒，截图后再等 0.60 秒，采集 240 个窗口帧。GPU 数据除 Low 组 239 条外，其余各 240 条。FPS 为墙钟计数，CPU 和 GPU 时间均来自 Unity FrameTiming。

| 组别 | 可见草簇 | 阴影草簇 | FPS | CPU P50 / P95 ms | GPU P50 / P95 ms | Draw Calls 均值 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Low | 5,622 | 1,206 | 180.56 | 4.940 / 7.052 | 4.782 / 6.957 | 95.000 |
| Medium | 12,726 | 2,733 | 157.04 | 5.875 / 7.820 | 5.772 / 7.748 | 95.000 |
| High | 19,617 | 4,194 | 144.15 | 6.637 / 8.254 | 6.411 / 8.134 | 95.000 |
| Wide | 25,798 | 312 | 146.05 | 6.568 / 8.077 | 6.489 / 8.048 | 92.000 |
| ShadowHQ | 12,726 | 10,026 | 122.62 | 8.053 / 9.389 | 7.741 / 9.310 | 95.000 |
| Wind | 12,726 | 2,733 | 154.18 | 6.066 / 7.830 | 5.942 / 7.696 | 95.000 |
| Interaction | 12,726 | 2,733 | 153.72 | 6.277 / 7.858 | 5.941 / 7.542 | 96.842 |
| ShadowsOff | 12,726 | 0 | 163.67 | 5.700 / 7.472 | 5.554 / 7.270 | 91.000 |
| FrozenSelection | 12,726 | 2,733 | 157.82 | 5.895 / 7.650 | 5.783 / 7.628 | 95.000 |

- **阴影影响** · 中密度的 GPU 中位数为 5.772 ms，关闭草叶阴影为 5.554 ms。启用 32 m 高质量阴影后为 7.741 ms。相对于中密度，分别变化 −0.218 ms 与 +1.969 ms。高质量组同时扩大投影距离并提高投影拓扑精度。这是整帧差值。
- **Compute 与提交** · 中密度的选择、压缩与计数复制 CPU 提交平均为 0.034 ms。交互组的变形场 CPU 提交平均为 0.019 ms。冻结可见列表后颜色和阴影实例数完全相同，GPU P50 差值为 +0.011 ms。这次测试的整帧差异不足以分辨选择 Compute 的独立 GPU 时长。单个 Dispatch 和 ShadowCaster 通道的 GPU 时间戳尚未独立采集。
- **图形内存** · Unity `Gfx Used Memory` 采样范围为 332.564–334.128 MiB。主要草地 GPU 数据按实际缓冲格式计为 11,157,600 字节。交互开启后计为 11,747,424 字节。Unity 图形统计包括其他渲染资源，驱动的进程 VRAM 驻留量尚未独立测量。
- **拓扑负载** · 中密度颜色列表合计为 432,420 个三角形，宽景为 961,000 个。该数量来自实例数乘拓扑大小，未计入深度和阴影重复绘制。

原始证据为 `Builds/GrassLab/Evidence/grasslab-performance.csv`，同目录有九组 Player 截图和每个阶段的截帧。

## 编译及边界

- 最终 Windows x64 Development BuildReport 为 `Succeeded`，0 个错误、1 个警告。相关日志另有内置 URP Terrain 与未使用的后处理 Shader 变体被裁剪的提示。独立 Player 实际运行了九组测试并正常退出。
- 批处理编辑器启动出现 Unity Search 索引异常。最终 GrassLab Play Mode 验证退出码为 0，GrassLab Shader 检查通过。
- 当前实施边界包括单地块交互 RT、视锥与距离剔除、单 GPU 实测。未测 Hi-Z 遮挡、逐通道 GPU 时间戳和其他设备。交错 LOD 分散视觉跳变，个别草簇会在过渡带内换拓扑。
- 源码阅读顺序、操作及复测入口见 [README](README.md)。
