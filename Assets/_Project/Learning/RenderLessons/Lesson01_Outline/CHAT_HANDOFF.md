# 可带回 Chat · 第 01 课 Outline

我在已有的 U3DStudy6.7 完成了描边实验。Unity 6000.6.7f1，URP 17.6.0，实验文件位于 Assets/_Project/Learning/RenderLessons/Lesson01_Outline。请延续实践优先的方式，先根据我在 Game 里看到的画面和贴出的源码回答问题。

2D 场景有基准、4/8 方向 Alpha、3 半径、SDF、预烘焙六行，七列分别是圆、矩形、尖角、斜线、镂空、55% Alpha 和全透明。实时方案支持纹素宽度、内外双色、呼吸和渐变，还可分别开 HDR 与 Bloom。实现选择带透明边距的 Quad 和独立纹理，增加 Trim mesh 看网格裁切，未接 Atlas。SDF 用 Alpha ≥ 0.5 的二值轮廓生成，预烘焙固定黑色 5 纹素外线。

3D 场景共同使用球、硬面立方体、圆柱、平滑法线立方体。五窗是基准、Inverted Hull、深度、法线、深度+法线。Hull 用世界单位，本课的遮挡线用不透明深度的 Greater 测试并以模板排除原网格投影。屏幕边缘用渲染像素半径，专用 Forward+ Renderer 中按相机请求深度/法线，随后用 Render Graph 混入边缘颜色。

下面是我会贴的源码位置。

- 2D 每行有自己的 Shader。先读 Shaders/AlphaBaseline.shader，再读 AlphaFourDirections.shader 的 Frag。对角取样、多半径、SDF、预烘焙分别在 AlphaEightDirections.shader、AlphaMultiRadius.shader、AlphaSdf.shader、AlphaBaked.shader。SDF 烘焙看 Editor/OutlineTextureBaker.cs 的 SquaredDistance。
- 可见 Hull 看 Shaders/InvertedHull.shader 的 Vert。遮挡 Hull 看 InvertedHullOccluded.shader 的 Greater 与 NotEqual，原投影模板写入看 HullStencil.shader。
- 3D 判边分成 Shaders/ScreenDepthOutline.shader、ScreenNormalOutline.shader 和 ScreenDepthNormalOutline.shader。Render Graph 的资源声明看 Runtime/OutlineScreenFeature.cs 的 AddRenderPasses 和 RecordRenderGraph。
- 计时、预热和导出看 Runtime/OutlineLab.Benchmark.cs 的 Measure。3D 有深度缓冲、法线缓冲、双缓冲三个对照，便于分开看缓冲与全屏边缘通道的成本。

隔离副本在 D3D12 和 D3D11 下跑了三个场景，读回验证 2D、Bloom、3D 描边和遮挡开关。Benchmark.md 附全部 CPU 中位数与 P95，每方案三轮。两种 API 的 GPU 样本均为 N/A，GPU 性能仍待查。待验证事项包括在可见 Player 窗口复测 GPU、逐个用 Frame Debugger 对照缓冲生成、鼠标交互以及其他平台和设备。我会先进入 Unity 玩参数，再贴我没读懂的代码。
