# 第 01 课 · Outline 描边渲染

在 Unity 的 Project 窗口找到 **Assets → _Project → Learning → RenderLessons → Lesson01_Outline → Scenes**。打开场景后按 **Play**，在 **Game** 窗口操作。建议先把 Game 设为 **16:9**。实验物体在 Play 时生成，停在编辑模式时可在 Hierarchy 看到场景入口。

| 场景 | 先做什么 |
| --- | --- |
| [Outline2D](Scenes/Outline2D.unity) | 使用默认黑线和 5 纹素宽度，在同一列从上往下比较。再用细斜线、尖角和镂空图形，把 Width 调到 18–24。 |
| [Outline3D](Scenes/Outline3D.unity) | 对照五个小窗。增大 Hull 和 Edge，再拉远相机。旋转两种立方体，切换 Wall 与 Hidden outline。 |
| [OutlineBenchmark](Scenes/OutlineBenchmark.unity) | 选择 2D 或 3D，输入数量并点 Apply，使用 Measure entire family 导出同条件的全部方案。详见 [Benchmark.md](Benchmark.md)。 |

## 2D 对照

列为圆、矩形、尖角、细斜线、镂空、Alpha 约 0.55 的圆、全透明纹理。每张源纹理都为 128×128，默认四边形保留整块 UV。Width 的单位是**源纹素**，画面中的实际像素宽度随图形显示尺寸变化。

| 行 | 方法 | 名义取样数/片元 | 观察点 |
| --- | --- | ---: | --- |
| [Baseline](Shaders/AlphaBaseline.shader) | 原始 RGBA | 1 | 查看原始透明边缘和孔洞。 |
| [4 directions](Shaders/AlphaFourDirections.shader) | 上下左右 Alpha | 5 | 斜线周围的描边易出现方向性。 |
| [8 directions](Shaders/AlphaEightDirections.shader) | 增加四个等距对角方向 | 9 | 轮廓更均匀，粗线仍可能跨过细结构。 |
| [3 radii × 8](Shaders/AlphaMultiRadius.shader) | 三个环各取八点 | 25 | 与单半径比较断点，24 个邻点仍有空隙。 |
| [SDF](Shaders/AlphaSdf.shader) | 原 RGBA 与一张有符号距离纹理 | 2 | 观察连续距离阈值、孔洞与 Alpha 阈值带来的变化。 |
| [Baked](Shaders/AlphaBaked.shader) | 烘焙好的 RGBA | 1 | 黑色外线固定为 5 纹素。换色或改宽需重烘焙。 |

- 切换 **Black / White / Custom**、**Outer / Inner / Both**。Both 用两种颜色标出内线和外线。**Breathe** 改变宽度，**Gradient** 沿纹理 Y 轴给外线渐变。这些控制应用于四种实时方案。
- 选 **White** 或明亮的 **Custom**，依次比较普通亮线、**HDR ×4**、再打开 **Bloom**。HDR ×4 提高线条 RGB 强度。Bloom 才会把过阈值的亮度扩散到周围。
- 打开 **Trim mesh**，再加大宽度。网格和 UV 同时缩到中央区域，描边被几何覆盖范围裁掉，图形原有比例保留。
- 纹理均独立并使用 Clamp。Atlas 实验未纳入本课。把 UV 偏移搬进 Atlas 时，需要限定到各子纹理范围并检查 padding、mip 和压缩，否则邻居图案可能污染取样。
- Alpha 采样保留软 Alpha，内线只改变源 RGB。SDF 在 Alpha ≥ 0.5 的二值边界上烘焙，55% Alpha 列的抗锯齿轮廓会有差异。若整个图案低于该阈值，它没有 SDF 轮廓。全透明列应始终为空。
- 用 **Learning → Outline → Rebake test textures** 重做七套原图、线性 SDF 和预烘焙 RGBA。实现按两个坐标轴求最小欧氏平方距离，距离编码范围为 ±24 纹素。

## 3D 对照

所有小窗用同样的模型、相机参数、灯光和 **480×270** 渲染尺寸。上排物体为球和硬法线立方体，下排为圆柱和同几何的平滑法线立方体。只动一个控件时，五窗同步更新。

| 小窗 | 原理与宽度 | 可直接观察 |
| --- | --- | --- |
| Baseline | URP Lit 实体 | 相同几何与光照下的起点。 |
| [Inverted Hull](Shaders/InvertedHull.shader) | 绘制外扩壳的背面，宽度是世界单位 | 硬边顶点分离、接缝、距离变化。 |
| [Depth](Shaders/ScreenDepthOutline.shader) | 四邻域比较线性眼空间深度，半径是渲染像素 | 对前景/背景、遮挡深度跳变敏感。掠射角和陡斜面可能被识别为边缘。 |
| [Normals](Shaders/ScreenNormalOutline.shader) | 四邻域比较世界法线方向，半径是渲染像素 | 观察硬面交界。阈值过低时，球面曲率也会留下线。 |
| [Depth + Normals](Shaders/ScreenDepthNormalOutline.shader) | 两种结果取并集，半径是渲染像素 | 同时保留外轮廓和部分内部边，误检也会累加。 |

- **Hull (world)** 与 **Edge (px)** 分属两种单位。Edge 是取样半径。边缘两侧都可能入选，最终可见宽度会随轮廓方向和阈值变化。
- **Wall** 提供不透明遮挡。普通外扩壳用 **ZTest LEqual**，深度更靠后的像素会被遮住。橙色遮挡线先让原网格以 **ZTest Always** 写模板，再用外扩壳的 **ZTest Greater** 选择被已有不透明深度挡住的像素，并排除所有目标原投影的并集。物体投影重合时，模板也可能掩掉另一目标的线。
- 屏幕空间方案看到的是相机可见表面。它们也会描到墙和场景里的其他深度或法线变化。三个方案可调统一颜色和各自阈值，渐变、呼吸和 Bloom 演示在 2D 场景。
- 平滑立方体复用工程中的同位顶点法线平均工具，同时改变模型自身的着色。Inverted Hull 的两个立方体用各自的法线外扩，可直接检查接缝。若需要保持主体硬表面，可以把平滑外扩方向存入独立顶点通道。

## 推荐阅读顺序

每种实现都有自己的 Shader 文件，从 Properties、渲染状态到顶点和片元代码都在同一处。打开表里正在体验的那一行即可读到对应实现。

1. 先读 [AlphaBaseline.shader](Shaders/AlphaBaseline.shader) 的 Frag，理解源图如何显示。再打开 [AlphaFourDirections.shader](Shaders/AlphaFourDirections.shader)，跟着 Frag 看四个邻点如何产生内外线。
2. 比较 [AlphaEightDirections.shader](Shaders/AlphaEightDirections.shader) 的对角偏移和 [AlphaMultiRadius.shader](Shaders/AlphaMultiRadius.shader) 的 ReadRing。SDF 和预烘焙读 [AlphaSdf.shader](Shaders/AlphaSdf.shader)、[AlphaBaked.shader](Shaders/AlphaBaked.shader) 与 [OutlineTextureBaker.cs](Editor/OutlineTextureBaker.cs)。
3. 先读 [InvertedHull.shader](Shaders/InvertedHull.shader) 的顶点外扩。打开墙后，读 [HullStencil.shader](Shaders/HullStencil.shader) 的模板写入和 [InvertedHullOccluded.shader](Shaders/InvertedHullOccluded.shader) 的深度与模板测试。
4. 依次读 [ScreenDepthOutline.shader](Shaders/ScreenDepthOutline.shader)、[ScreenNormalOutline.shader](Shaders/ScreenNormalOutline.shader)、[ScreenDepthNormalOutline.shader](Shaders/ScreenDepthNormalOutline.shader)。看完像素判边，再读 [OutlineScreenFeature.cs](Runtime/OutlineScreenFeature.cs) 里的 Render Graph 资源声明与绘制。
5. [OutlineLab.cs](Runtime/OutlineLab.cs) 和 [OutlineLab.Benchmark.cs](Runtime/OutlineLab.Benchmark.cs)。分别看场景如何生成、参数如何在固定条件下切换。运行结果和缺项见 [IMPLEMENTATION_REPORT.md](IMPLEMENTATION_REPORT.md)。

参考 [Unity URP Render Graph 自定义渲染通道](https://docs.unity.com/en-us/engine/6000.0/manual/render-pipelines/universal-render-pipeline/customizing-urp/render-graph/write-render-pass)。
