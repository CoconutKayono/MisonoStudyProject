# 第 01 课 · 实施报告

## 工程和范围

在 Windows 本机的 **D:/Work Env/Projects/U3DStudy6.7** 中实施。工程版本文件记录 Unity **6000.6.7f1**（b22767f04f04），包清单记录 **URP 17.6.0**。当前 PC 质量档使用 **PC_RPAsset → PC_Renderer（Forward+，带 SSAO，启用相机深度纹理）**。Mobile 档使用独立 Forward Renderer。工程以线性色彩空间运行。

新资源放在现有 RenderLessons 目录下。实验管线单独创建，使用 Forward+ 并关闭默认相机深度/颜色副本，隔离原有 SSAO。实验场景的控制器在 Play 期间暂时切换当前 Quality 的管线，退出时恢复。请按 README 单独打开一个实验场景，以便只运行该场景里的相机。现有 SampleScene 有本地改动，验证使用同版本的隔离副本。

## 实现与验证

| 模块 | 实现 | 运行验证 |
| --- | --- | --- |
| 2D 方案 | 基准、四方向、八方向、三半径、SDF、预烘焙 | Editor Play 用 D3D12 与 D3D11 分别渲染并读回整张画面。基准行无暗边，五种描边行均出现暗边。每行全透明列与背景匹配。重烘焙 21 张纹理，文件哈希与烘焙前全部一致。 |
| 2D 外观 | 黑、白、自定义颜色，内、外、双色，宽度呼吸，渐变，HDR 和 Bloom，裁切开关 | 读回默认、宽线与裁切组合、开启和关闭 Bloom 的画面。Bloom 开关使亮线周围像素变化。控件组合使用脚本切换。 |
| 3D 方案 | 基准、Inverted Hull、深度、法线、组合 | 对五个相同尺寸小窗分别读回。四种方案相对基准均产生像素差异，深度与法线输出可区分。橙色遮挡轮廓在墙边可见，关闭后对应像素消失。 |
| Benchmark | 固定分辨率和单相机，数量控制，2D 六项、3D 八项，三轮 CSV | 切换两家族后均只有一台活动 Game 相机。3D 基准和组合结果不同。已完成 D3D12、D3D11 各两组全量批测，结果见 [Benchmark.md](Benchmark.md)。 |
| 编译和场景 | Unity 对 C# 和实际运行的 Shader 变体完成导入、编译和渲染 | 三个场景各自进入和退出 Play，确认每次退出后恢复原质量档管线。Windows Development Player 成功构建。后台 Player 没有相机渲染帧，采样器将整轮标为 N/A。批处理首次启动触发过编辑器的 Search 索引异常，后续 Play 验证和导出完成。 |

在 480×270 的 3D RT 中，用 RGB 任一通道相差超过 13/255 的像素作简单检查。Hull、深度、法线和组合相对基准分别变化 2,402、3,743、3,985 和 4,193 像素。关闭遮挡描边时变化 119 像素。计数用于验证渲染路径与开关生效。

Shader 按实现拆分后，在隔离副本用 D3D12 再次运行三个场景。2D 默认、HDR 和 Bloom、五个 3D 小窗、关闭遮挡的 Hull 及 Benchmark 抽查帧与拆分前逐像素一致。含呼吸的画面按实时相位变化，验证时确认了开关生效。Benchmark 两组重跑均成功导出 CSV，Benchmark.md 保留首轮的性能记录。

## 与初始设计的差异与边界

- 2D 用保留透明边距的 MeshRenderer Quad，方便固定 UV、查看采样和裁切实验。没有接入 SpriteRenderer、Sprite Atlas 或 URP 2D Renderer，Atlas 污染仅记录适用条件。
- SDF 由 Alpha 阈值生成，量程为 ±24 源纹素，预烘焙行固定为黑色 5 纹素外线。宽线与细斜线会暴露离散邻点的断裂。自定义外观集中在四种实时 2D 方案。
- 3D 的距离和朝向可以同步改变，Hull 使用世界宽度，三个屏幕判边方案用渲染像素半径。遮挡变体只在 Hull 小窗演示，规则使用不透明深度与模板。透明遮挡物、透明物体的深度法线、XR、动态分辨率及正交相机的 3D 深度判边不在本课。
- Inverted Hull 直接使用模型法线，硬边接缝保留。平滑对照复用现有同位顶点法线平均工具，平滑后的主体也会改变光照。屏幕描边覆盖全相机，可用阈值观察曲面或斜面误检。
- 编辑器验证以 RT 读回、像素差异和日志为依据。Game 窗口的逐项鼠标交互、其他平台和设备的复测以及各独立缓冲的 Frame Debugger 抓帧留作后续验证。

## 新增文件

| 路径 | 内容 |
| --- | --- |
| Scenes/Outline2D.unity、Outline3D.unity、OutlineBenchmark.unity | 三个单独的 Play 入口。 |
| Shaders/AlphaBaseline.shader、AlphaFourDirections.shader、AlphaEightDirections.shader、AlphaMultiRadius.shader、AlphaSdf.shader、AlphaBaked.shader | 六个独立的 2D Shader，分别对应六行实验。 |
| Shaders/InvertedHull.shader、InvertedHullOccluded.shader、HullStencil.shader | 可见外扩壳、遮挡外扩壳、原始投影模板各有单独文件。 |
| Shaders/ScreenDepthOutline.shader、ScreenNormalOutline.shader、ScreenDepthNormalOutline.shader | 独立的深度、法线和组合判边。 |
| Runtime/OutlineScreenFeature.cs、OutlineCamera.cs | Render Graph 通道与相机当前算法的材质。 |
| Runtime/OutlineLab.cs、OutlineLab.Controls.cs、OutlineLab.Benchmark.cs | 场景与材质构建、现场对照控制、采样和导出。 |
| Editor/OutlineLessonBuilder.cs、OutlineTextureBaker.cs | 生成缺失的场景，重烘焙 2D 原图、SDF 和预烘焙纹理。 |
| Settings/OutlinePipeline.asset、OutlineRenderer.asset、Textures/*.asset | 课内 Forward+ 渲染配置与 21 张程序生成纹理。 |
| Results/*.csv | D3D11 和 D3D12 下的 2D、3D 实测原始记录。 |
| README.md、Benchmark.md、IMPLEMENTATION_REPORT.md、CHAT_HANDOFF.md | 学习入口、采样协议与结果、实施报告、Chat 交接。 |

先在 2D 对照里对着细斜线切换四、八方向和多半径。看完现象再打开 AlphaFourDirections.shader，从 Frag 的四次 Tap 读起。定位到哪一段不理解，就带上该段代码、正在看的方案与控件值回 Chat 讨论。
