# Water Lab 实施与验证记录

验证日期为 2026 年 12 月 2 日。工程使用 Unity `6000.6.7f1`、URP `17.6.0` 和 Input System `1.20.1`。WaterLab 资源集中在 `Assets/_Project/Learning/WaterLab/`，验证在项目副本中执行，以保留正在打开的 Unity 场景和已有改动。

本次可见对话未附水面参考图。场景采用文字描述作为美术依据，自行生成池岸、卵石、草木和可烘焙的环境反射。

## 里程碑

| 阶段 | 完成效果与主要文件 | 实际验证 |
| --- | --- | --- |
| M1 · 基础水面 | `SpringPool.unity`、水面网格、盆地、材质、`StylizedWater.shader`、`WaterDepth.hlsl`、`WaterWaves.hlsl`。用深度恢复控制浅滩和深槽的颜色，通过主波与近景细纹计算法线 | DX12 Play Mode 截取两帧，观察到浅水卵石、深浅层次和位置变化的高光。基于截图修正了规律交叉条纹及跨阴影级联的锯齿 |
| M2 · 反射与折射 | `WaterOptics.hlsl`、`SpringEnvironment.exr`、摄像机不透明颜色与深度请求。环境图为 HDR Cubemap，屏幕折射根据采样深度退回不安全的偏移 | 成功烘焙 128 像素环境图，共 8 级 mip。Play Mode 实际渲染光学路径和关闭 Optics 的对照路径 |
| M3 · 交互涟漪 | `WaterLabSurface.cs`、`WaterRipples.hlsl` 和盆地/岸石碰撞网格。定长波源记录经 MPB 上传，GPU 解析计算波高及斜率 | 通过 Input System 注入两个鼠标按下，观测到两组同时扩散的波纹。干地测试点被拒绝，超过生命周期后活跃计数归零 |
| M4 · 焦散和岸边 | `WaterCaustics.hlsl`、`WaterShore.hlsl`、`BasinSurface.shader`。焦散由主波移动投影，泡沫由深度带与噪声形成 | 实际渲染完整效果、关闭泡沫、关闭焦散三张同一时刻的 1440×900 帧。以至少一个 RGB 通道变化达到 3/255 为阈值，两组对照分别有 10,333 和 12,335 个像素变化。数量用于确认开关影响画面 |
| M5 · 物体穿越 | `WaterContactEmitter.cs`、`WaterDropDemo.cs`、演示石与刚体。跨越平均水位时以世界位置和相对速度提交同一类波源 | Play Mode 注入 Space 与 R，分别观测到入水正振幅与离水负振幅写入水面属性块，并拍摄了两个状态。水花粒子暂未纳入，涟漪本身可用于核对物体反馈 |
| M6 · 整体呈现 | `SpringGrove.asset`、`SpringFinishing.asset`、重新烘焙环境图、SMAA、Bloom 和 Depth / WorldNormal / Foam 学习视图 | 在 PC Forward+ 上完成最终复测。在副本中锁定 Mobile Forward 后复拍，确认水色和岸线正常渲染。Windows Development Player 构建成功，并通过 DX12 进程启动检查 |

## 构建及日志

- Play Mode 使用 NVIDIA GeForce GTX 1650 和 Direct3D 12，以相机渲染请求抓取 1440×900 图像。PC 质量档和 Mobile 质量档均有实际渲染证据。Mobile 此处指现有 Forward 质量配置，设备仍为桌面显卡。
- 最终 PC Play Mode 的 WaterLab Shader 支持和编译检查通过。Windows x64 Development 构建结果为 `Succeeded`，BuildReport 统计 0 个错误、1 个警告。Player 启动日志确认使用 GTX 1650 的 Direct3D 12。
- 批处理编辑器启动期间出现 Unity Search 索引异常。构建进程退出时还报告了 JobTempAlloc 剩余分配。它们记录在验证日志中，当前证据不足以定位分配来源。
- 独立 Player 检查覆盖启动和图形设备初始化。鼠标、键盘输入及刚体穿越断言在 Editor Play Mode 中完成。

## 资产范围

- `Scenes/` 存放 `SpringPool.unity`。
- `Meshes/`　含水网格、盆地、岸石、草花与林地。
- `Materials/`　含 `SpringWater`、`PoolFloor`、`Basin`、`BanksidePlants`、`GroveFoliage`、`SpringSky` 和 `DropStone`。
- `Lighting/`　含烘焙 Cubemap 以及 `SpringFinishing` Volume Profile。
- `Shaders/`、`Runtime/`、`Editor/`　包含上表列出的源码及网格与场景生成器。
- 工程的 Graphics、Quality、URP Renderer 与 Build Profiles 沿用任务开始前的配置。独立 Player 构建通过脚本显式指定实验场景，测试脚本与构建产物保存在验证副本。

## 待测范围

尚未采集真实的 Profiler 帧时、移动硬件性能、多图形 API 实机效果或水下相机兼容性。需要在目标平台上按 [README](README.md) 的流程分别测量缓冲区成本、单个视觉模块和整体帧时间。静态环境反射、基于均值平面的交互以及单水层屏幕折射的适用范围也记录在 README 中。

