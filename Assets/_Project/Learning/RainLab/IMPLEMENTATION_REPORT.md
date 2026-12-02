# RainLab 实施与验证报告

验证日期为 2026 年 12 月 2 日。测试工程使用 Unity `6000.6.7f1`、URP `17.6.0`、`PC_RPAsset` Forward+、DirectX 12、NVIDIA GeForce GTX 1650。资源集中在 `Assets/_Project/Learning/RainLab/`。Windows x64 Development Player 与证据在工程根目录的 `Builds/RainLab/`。编译、截图和性能采样使用独立验证副本。

## 里程碑

| 阶段 | 新增或后续完善的模块 | 实际验证与证据 |
| --- | --- | --- |
| M1 · Rainfall | `RainController`、`RainEmitter`、`RainDistribution.compute`、`RainStreak.shader` 和 `RainCourtyard` 初始场景 | DX12 Play Mode 截到小雨、大雨和暴雨。大雨为 26,975 条环境雨丝，暴雨为 41,500 条，风速向量从 (-1.68, -18.00, 3.30) m/s 变为 (-8.79, -25.00, 5.93) m/s。早期程序化直接提交在验证路径中未出现，改为 GPU 缓冲驱动的批量网格后出图。见 `M1-*.png` |
| M2 · Rain Splash | `RainCollisionManager`、`RainSurface`、`RainSplashEmitter` 与绘制雨珠的 `RainSplash.shader` | 一轮阶段测试记录地面 208、石头 59、木板 78、叶片 24 次物理撞击。该次小雨抓帧有 19 次扫掠射线。见 `M2-Heavy.png` |
| M3 · Rain-to-Water | `RainToWaterAdapter`、场景中的 WaterLab 组件实例和共用资产引用 | 一轮测试有 105 次水面物理命中，WaterLab 接收 13 次，活跃波源峰值 8。用属性块中的 Shader 波源数组核对提交点实际世界 XZ。见 `M3-Heavy.png` |
| M4 · Wet Surface | `WetSurfaceController`、`WetSurface.shader`、`RainNoise.hlsl`、庭院四种材质 | 加速湿润和干燥验证中，雨中湿润值达到 0.79，停雨后回到 0。见 `M4-Wet.png`、`M4-Dry.png` |
| M5 · Puddles | `PuddleController`、`PuddleHeight.compute`、`PuddleFilm.hlsl` 与可读低洼图 | 一轮测试水坑 Fill 为 0.690，接受 18 次撞击，GPU 回读有 6,384 个非零高度纹素。复拍确认湿地水膜出现，停雨后 Fill 归零。见 `M5-Puddle.png`、`M5-Drained.png` |
| M6 · Atmosphere | `RainAtmosphere`、`RainFog.shader`、`RainCameraRig`、`RainLabPanel`、灯笼、庭院 HDR Cubemap 和后处理 Volume | DX12 Play Mode 用实时滑杆修改风向，确认 10 个控件绑定。Windows Player 抓图验证独立面板和四档画面。见 `M6-*.png` 和 `RainLab-Controls.png` |

WaterLab 的 67 个既有文件与任务开始时的独立副本逐一比较 SHA-256，内容一致。RainCourtyard 引用现有水网格、原材质、必要盆地几何及原 `WaterLabSurface`，雨滴通过 `TryAddImpulse` 提交。样本限流和合并均在 RainLab 中进行。原 `SpringPool` 场景、管线和业务代码继续使用既有配置。

## 交付构建的窗口实测

测试为 1440×900、Windows x64 Development Player、PC Forward+、渲染比例 1.00、MSAA 1、VSync 关闭、UI 隐藏、固定初始镜头。四档均预热 3.5 秒，抓图后额外等待 0.65 秒，每档采集 240 个窗口渲染帧。CPU 和 GPU 分别来自 Unity FrameTiming 的实测字段。暴雨有 239 条有效 GPU 记录，其余档位的 CPU 和 GPU 均为 240 条。

| 预设 | 环境雨丝数 | 观察 FPS | CPU P50 / P95 ms | GPU P50 / P95 ms | 平均 Draw Calls | 平均射线/帧 | 碰撞 CPU 平均 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Light | 7,470 | 299.85 | 2.904 / 4.971 | 2.822 / 4.891 | 344.979 | 19.638 | 0.029 |
| Moderate | 16,600 | 295.65 | 2.944 / 4.981 | 2.856 / 4.893 | 345.000 | 29.704 | 0.036 |
| Heavy | 26,975 | 293.97 | 2.957 / 4.969 | 2.871 / 4.911 | 345.000 | 42.946 | 0.043 |
| Storm | 41,500 | 287.89 | 3.004 / 5.011 | 2.900 / 4.925 | 345.000 | 50.163 | 0.056 |

平均活跃水花粒子数约为 8、34、66、185。Unity 的 `Gfx Used Memory` 计数约为 287.4 MiB。RainLab 的主要 GPU 数据、网格与水坑状态缓冲按创建格式合计 4,591,456 字节，随预设保持固定。两种内存指标口径不同。透明 Overdraw 与 `Distribute`、`Advance` 的单核 GPU 时长尚未单独采集，整帧时间包含庭院、池塘、雨和后处理。

`rainlab-performance.csv` 是交付构建的原始结果。另有 `rainlab-performance-first-run.csv`，记录面板手柄微调前的独立窗口首轮结果，用于核对重复性。后台无窗口预检没有有效绘制和 GPU 帧时，已排除在实测之外。

## 编译与日志

- Windows x64 Development 构建的最终 BuildReport 为 `Succeeded`，0 个错误、0 个警告。Player 实际使用 GTX 1650 的 DX12，完成四档采样后正常退出。
- 验证副本的编辑器启动期间出现 Unity Search 索引异常。Player 日志记录了现有 URP 未用的景深和 Panini Projection Shader 被裁剪提示。场景窗口、控制面板、雨丝、水花和水坑均有实际画面证据。
- 由于 Development Player 的 PlayerConnection，首次启动时系统可能弹出网络访问提示。本次窗口采样在未授权网络访问的情况下完成。
- 当前实测覆盖固定初始镜头及一套硬件，不外推到其他分辨率、场景、设备或最大镜头覆盖。

源码阅读顺序、实时参数和复测步骤见 [README](README.md)。
