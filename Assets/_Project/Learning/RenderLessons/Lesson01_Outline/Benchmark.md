# 第 01 课 · Benchmark

打开 **Scenes/OutlineBenchmark** 并进入 Play。分别测试 2D、3D。预览、单方案和整组测量都使用同一台实验相机，每次只切换一个方案。设定数量后点 **Apply**，测量结束时看面板和 Console 中的 CSV 路径。

## 测量协议

- 每组同为 1280×720、URP Forward+、渲染比例 1、MSAA 1、HDR RT、关闭 Bloom 和后处理。2D 用同一组四边形及纹理内容。3D 用同一批立体图元、相机和局部灯光，Hull 关闭墙和遮挡描边。
- 固定数量和渲染条件，建议先用默认 64 个。2D 和 3D 只在各自组内比较。数量改变时自动重构网格与取景，CSV 提供投影包围矩形并集估值。这个估值包含透明部分与网格包围盒内空白。
- **Measure entire family** 对所有同组方案按正向、反向、正向各测一轮。每轮每方案预热 120 帧，尝试收集后续 180 帧。采样期间隐藏预览，暂停 VSync 和目标帧率上限。CSV 用 render_n 记录实验相机实际渲染的采样帧数。相机未持续渲染时会跳过不可靠的计时。建议测量时保持 Game 窗口可见。
- CPU 使用 FrameTimingManager 的 cpuFrameTime（总 CPU 帧时，含等待），GPU 使用 gpuFrameTime。按同一帧的开始时间戳去重，时间以毫秒写入 CSV。每次独立计算中位数和最近秩 P95。n=0 显示 N/A。设备/API、操作系统、数量、分辨率和估算覆盖率在 CSV 表头。
- CSV 在 Unity 的 Application.persistentDataPath 下的 OutlineBenchmark 目录。项目目前的 Player Settings 中 Frame Timing Stats 关闭。若做独立 Player 基准，在用于测量的构建配置中启用此项，CSV 的 timingEnabled 与有效样本数可检查实际可用情况。Editor Play 的帧时包含 Editor 负担。[Unity FrameTiming](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/frametiming)

## 怎样比较 3D

| 要分离的成本 | 实验行 | 对应基准 |
| --- | --- | --- |
| Hull 外扩壳 | 3D Hull | 3D Baseline |
| 深度输入 | Depth buffer | 3D Baseline |
| 法线输入 | Normal buffer | 3D Baseline |
| 组合输入 | Both buffers | 3D Baseline |
| 深度边缘绘制 | Depth edges | Depth buffer |
| 法线边缘绘制 | Normal edges | Normal buffer |
| 组合边缘绘制 | Depth + Normal | Both buffers |

三个“缓冲”行只请求输入。相机依然有常规实体深度附件。Forward+ 下法线请求可能合并进深度法线预通道，生成、复制和复用的关系以 Frame Debugger 为准。整帧时间差用于同条件比较。单通道时间可用 GPU Profiler 或 GPU 捕获工具查验。2D 各方案与 2D Baseline 比较。

## Profiler 与 Frame Debugger

1. 用 Benchmark 的预览模式选一行。打开 **Window → Analysis → Frame Debugger**，在 Play 中按 **Enable**。逐行切换后分别抓帧，检查目标相机的 Depth Copy、DepthNormals 预通道和 Outline 全屏绘制。三个缓冲基准应看到对应输入需求，且没有 Outline 全屏 Draw。关闭帧调试器后再测时间。
2. 打开 **Window → Analysis → Profiler**，查看 CPU Usage 的 Timeline 和 Rendering；可用时启用 GPU Usage。固定相机和数量，记录成对方案的 CPU/GPU 数据和每帧绘制差异。若 GPU 模块因 API 或设备不可用，标记 N/A，并保存对应 CPU 记录。
3. 比较可复现结果时，关闭同期性能采集和其他高负载程序，记录测试是在 Editor 还是 Player、是否有 GPU Timing、分辨率、渲染 API、数量、覆盖率估值、预热和采样窗。

## 本机实测

下列 CSV 保留 Shader 拆分前的首轮实测记录，供对照相同算法和测试条件。

2026-11-30 在隔离工程的 Editor Play 里用 Windows 11、Intel Core i5-12400F、NVIDIA GTX 1650 分别完成 D3D12 和 D3D11 复测。每种方案每轮都有 180 个相机渲染帧和 180 个有效 CPU 帧。GPU 后端四份数据均为 n=0，GPU P50/P95 记为 N/A。2D、3D 的投影包围矩形覆盖率分别为 64.9% 和 76.4%。原始 CSV 含所有方案及三轮 P50/P95。

- D3D12。 [2D 测量 CSV](Results/Editor_2D_D3D12.csv) · [3D 测量 CSV](Results/Editor_3D_D3D12.csv)
- D3D11。 [2D 测量 CSV](Results/Editor_2D_D3D11.csv) · [3D 测量 CSV](Results/Editor_3D_D3D11.csv)

D3D12 下，2D 基准的三轮 CPU P50 为 1.2193–1.8682 ms，P95 为 1.6066–3.3243 ms。3D 基准的 P50 为 1.7320–1.9228 ms，P95 为 2.2042–2.4158 ms。这是三轮统计值的范围。各轮 CPU 区间有重叠，GPU 成本仍需单独测量。

## 独立 Player 复测表

Windows Development Player 已成功构建。隔离副本启用了 Frame Timing Stats，后台无窗口启动完成导出，但 render_n、CPU n 和 GPU n 均为 0。下表留给可见窗口下的 Player 复测。

| 设备 / API | Unity / URP | 数量 / 分辨率 / 覆盖率 | 家族 / 方案 / 对应基准 | 重复 | CPU n / P50 / P95 | GPU n / P50 / P95 |
| --- | --- | --- | --- | ---: | --- | --- |
| 待测 | 6000.6.7f1 / 17.6.0 | 64 / 1280×720 / 运行时写入 | 2D 或 3D 中的单行 | 1–3 | 待测 | 待测 |
