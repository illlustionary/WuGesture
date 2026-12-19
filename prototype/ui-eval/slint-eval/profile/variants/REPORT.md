# 阶段 0 · T0.1 子代理 B 实测报告：Slint 渲染后端 / 生命周期 / 构建配置变体（W5–W7）

> 执行者：子代理 B（W5–W7）。日期：2026-12-19。
> 仅新增/修改 `prototype/ui-eval/slint-eval/profile/variants/` 下文件；未改动 `slint-eval/` 现有文件、`profile/attrib/`、docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore 或 C# 代码；未 git commit。
> 环境：Windows 10 专业工作站版 10.0.19045（x64/MSVC），AMD Ryzen 5 5500U，14.87 GiB RAM，单显示器 1920×1080 @125%（120 DPI），共享交互式桌面（其他子代理并行跑 GUI/构建，桌面曾被任务管理器窗口遮挡）。
> 工具链：Rust / Cargo 1.100.1，`slint = "=1.19.1"`（`default-features = false`，由变体 crate feature 显式组合），`slint-build = "=1.19.1"`，`windows = "0.101.0"`。依赖版本沿用 `slint-eval/Cargo.lock`（winit 0.30.13、accesskit_winit 0.34.3 等）；skia 尝试后 `variants/crate/Cargo.lock` 新增了 skia-safe/skia-bindings/wgpu 等解析项（未成功构建）。
> 单位：内存均为 **MiB（1 MiB = 1,048,576 bytes）**；探针界面中的 "MB" 实为 MiB。

---

## 0. 结论摘要

1. **目标 WS 20–40 / Private WS 8–15 MiB 只在 `renderer-software`（软件渲染器）下达到**：
   - **software 后端**：B 档（窗口显示）**WS 28.3 / PWS 9.8 / Commit 10.7 MiB**；A 档（最小化）**WS 23.0 / PWS 4.4 / Commit 5.3 MiB**；线程 8、句柄 245；静止 5 s CPU 中位数 0.000 ms；exe 14,693,376 bytes。
   - **femtoVG 后端（基线）**：B 档 **WS 82.0 / PWS 54.1 / Commit 143.3 MiB**；A 档 81.5 / 53.5 / 123.7 MiB；线程 7、句柄 ~2,511；静止 CPU 0.000 ms；exe 15,799,296 bytes。**远高于目标**。
   - **Skia 后端：未做（构建失败）**。skia 预编译二进制下载失败（`curl error code: "35"`），回退源码构建又因缺少 LLVM/clang-cl 失败（`Unable to locate LLVM installation`）。依赖树 +49 个 crate（skia-safe/skia-bindings MIT、Skia 本体 BSD-3-Clause、wgpu 30 等，见 §3.4）。
2. **W6 生命周期 / 托盘驻留**：
   - `window.hide()` 在默认 `slint::run_event_loop()`（`app.run()` 走的路径）下确实会让事件循环退出：hide 后 **29–31 ms** 返回，进程随即结束。
   - **规避方案 1（官方 API，无需辅助窗口）**：用 `slint::run_event_loop_until_quit()` 进入事件循环；`hide()` 后循环继续存活，`show()` 可再次显示。
   - **规避方案 2（托盘，推荐产品路径）**：Slint 1.19.1 内置 `SystemTrayIcon`（`export component TrayIcon inherits SystemTrayIcon`）。托盘可见时，默认 `run_event_loop()` 在主窗口 `hide()` 后继续存活；程序化触发托盘 `clicked` 回调可重新 `show()` 主窗口；`Shell_NotifyIcon` 辅助窗口 `SlintSystemTrayWindow` 在进程窗口枚举中可见。
   - **隐藏但保留组件几乎不省内存**（B→H 仅 −0.05~−0.1 MiB）；**销毁主窗口组件（hide+drop）能回落**：WS **65.7–67.3**、PWS **38.2–39.6**、Commit **104.8–114.8 MiB**（相对 B：WS −约 15 MiB、PWS −约 15–16 MiB、Commit −约 28–38 MiB），但仍远高于 20–40 / 8–15。销毁后重建新窗口并 `show()` 可正常渲染（新窗口 B 档约 78.2–78.7 / 50.6–51.2 / 139.4–139.6 MiB）。**残留 ~66 MiB WS 不可再压到目标区间（在 femtoVG 路径下）**。
3. **W7 构建配置**：对运行时内存影响很小（B 档中位数 77.8–81.6 MiB WS / 51.8–55.5 PWS / 140.4–143.8 Commit，单轮波动 ±2 MiB 量级，无结构性下降）；主要收益是 **exe 体积**：thin/opt3 15.80 MB → fat 14.45 MB（−8.5%）→ panic=abort 13.00 MB（−17.7%）→ opt-level="s" 12.75 MB（−19.3%）→ **fat+abort+opt-s（slim）9.76 MB（−38.2%）**。滚动渲染回调均值 1.22–1.38 ms，各档位差异在单轮噪声内（opt-s 单轮 p95 略高）。

---

## 1. 方法与环境

- **变体 crate**：`profile/variants/crate/`（`slint-variant`），UI 文件从 `slint-eval/ui/app.slint` 原样复制并仅追加 `TrayIcon inherits SystemTrayIcon` 组件；`src/main.rs` 从 `slint-eval/src/main.rs` 复制并新增 `--lifecycle <mode>`（W6）与托盘测试代码；`--self-test`、`--scroll-bench` 协议与原样例一致（含 90 s 看门狗）。
- **外部探针**：`scripts/probe-variant.ps1` 从原 `probe-self-test.ps1` 改写为通用多状态探针：解析 stdout 中 `STATE_<NAME> ... t_ms=<n>`，标记出现后 **+1.0 s–+6.5 s** 稳定窗采样，取中位数；静止 CPU 为 +1.0 s 首个样本与 +6.0 s 首个样本的 `TotalProcessorTime` 差值（归一 5 s）；每状态 3 轮（W5/W6）或 1 轮（W7，注明）后取轮间中位数。采集源：`Process.WorkingSet64`（WS）、性能计数器 `Process/Working Set - Private`（PWS）、`Process.PrivateMemorySize64`（Commit）、线程/句柄/CPU 同原报告；超时 80 s 强杀并检查残留进程（每次测试后均确认 0 残留）。
- **窗口遮挡处理**：共享桌面上样例窗口曾被其他窗口遮挡。`run-bench.ps1` / `probe-variant.ps1` 增加按 PID+标题查找窗口并调用 `SetWindowPos(HWND_TOPMOST)` 的辅助函数（每状态/每次 bench 启动时调用一次；仅在后续重跑中使用；W6 数据采集时尚未加，见 §6 偏差）。截图（`data/w5-femtovg/shot-femtovg-scrollbench.png`、`data/w5-software/shot-software-topmost.png`、`.../shot-software-scrollbench.png`）确认窗口真实绘制。
- **可复现命令（PowerShell）**：
  ```powershell
  $env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
  $base = "D:\Workspace\WuGesture-refactor\prototype\ui-eval\slint-eval\profile\variants"
  Set-Location "$base\crate"
  cargo build --release                                              # 默认 = femtovg
  cargo build --release --no-default-features --features software
  cargo build --release --no-default-features --features skia        # 本机失败，见 §3.5
  cargo build --profile release-fat    --no-default-features --features femtovg
  cargo build --profile release-abort  --no-default-features --features femtovg
  cargo build --profile release-opts   --no-default-features --features femtovg
  cargo build --profile release-slim   --no-default-features --features femtovg

  & "$base\scripts\probe-variant.ps1" -Exe "$base\data\exe-femtovg-default.exe" -Backend winit-femtovg -OutDir "$base\data\w5-femtovg\selftest" -Runs 3 -ExtraArgs "--self-test"
  & "$base\scripts\run-bench.ps1" -Exe "$base\data\exe-femtovg-default.exe" -Backend winit-femtovg -OutDir "$base\data\w5-femtovg\scroll" -Runs 3
  & "$base\scripts\probe-variant.ps1" -Exe "$base\data\exe-software-default.exe" -Backend winit-software -OutDir "$base\data\w5-software\selftest" -Runs 3 -ExtraArgs "--self-test"
  & "$base\scripts\run-bench.ps1" -Exe "$base\data\exe-software-default.exe" -Backend winit-software -OutDir "$base\data\w5-software\scroll" -Runs 3

  foreach ($m in @("default-hide","minimize-restore","until-quit-hide","until-quit-drop","tray-hide","tray-drop")) {
    & "$base\scripts\probe-variant.ps1" -Exe "$base\data\exe-femtovg-default.exe" -Backend winit-femtovg -OutDir "$base\data\w6-femtovg\$m" -Runs 3 -ExtraArgs @("--lifecycle",$m)
  }
  # W7：每个 exe 1 轮 self-test + 1 轮 scroll-bench（见 §5）
  ```

### 1.1 feature 清单（确切组合）

变体 crate `Cargo.toml`（`slint = { version = "=1.19.1", default-features = false }`）：

| 变体 feature | 启用的 slint feature | 说明 |
|---|---|---|
| `default` = `femtovg` | `std, backend-default, renderer-femtovg, renderer-software, accessibility, compat-1-2, system-tray` | 与 `slint-eval` 默认特性完全等价（基线） |
| `femtovg-only` | 同上但去掉 `renderer-software` | 仅依赖树收集（未构建/未测） |
| `software` | `std, backend-default, renderer-software, accessibility, compat-1-2, system-tray` | 仅软件渲染器 |
| `software-min` | `std, backend-default, renderer-software` | 去掉 accessibility/compat/system-tray；仅依赖树收集（未构建/未测） |
| `skia` | `std, backend-default, renderer-skia-opengl, accessibility, compat-1-2, system-tray` | 构建失败（§3.5） |

运行时渲染器固定：`SLINT_BACKEND=winit-femtovg` / `winit-software`。

---

## 2. W5 渲染后端 A/B

### 2.1 构建结果

| 变体（feature） | 构建命令 | 结果 | exe bytes | SHA-256（前 12 位） |
|---|---|---|---:|---|
| femtovg 基线 | `cargo build --release` | 成功 | 15,799,296 | `F59C2EA13DD5` |
| software | `cargo build --release --no-default-features --features software` | 成功（2 分 11 秒） | 14,693,376 | `DB438B861E4E` |
| skia | `cargo build --release --no-default-features --features skia` | **失败**（1 分 14 秒，见 §3.5） | — | — |

### 2.2 A/B 两档内存、静止 CPU 与帧数（`--self-test`，3 轮中位数；稳定窗 1.0–6.5 s）

| 后端 | 档位 | WS | PWS | Commit | 线程 | 句柄 | 静止 5 s CPU（中位；各轮） | 渲染帧数（自测计数） |
|---|---|---:|---:|---:|---:|---:|---|---|
| **femtovg**（winit-femtovg） | B 显示 | **81.96** | **54.06** | **143.27** | 7 | 2,511 | **0.000 ms**（0 / 0 / 0） | `frames_b=4 / 5 / 6`（见说明） |
| femtovg | A 最小化 | 81.48 | 53.48 | 123.72 | 7 | 2,515 | 0.000 ms（0 / 0 / 0） | `frames_a=1`（最小化切换帧）后无 |
| **software**（winit-software） | B 显示 | **28.34** | **9.77** | **10.71** | 8 | 245 | **0.000 ms**（0 / 0 / 15.472） | notifier=unavailable（不支持，无法计数） |
| software | A 最小化 | **22.98** | **4.36** | **5.30** | 8 | 245 | 0.000 ms（0 / 0 / 0） | 不可用 |

- 各轮明细：femtovg B WS 81.96/80.99/83.18、PWS 54.06/53.09/55.26、Commit 143.27/141.06/143.73；A WS 81.48/80.38/82.93、PWS 53.48/52.37/54.93、Commit 123.72/121.38/124.06。software B WS 28.93/28.32/28.34、PWS 9.90/9.77/9.77、Commit 10.84/10.70/10.71；A WS 23.57/22.97/22.98、PWS 4.46/4.36/4.34、Commit 5.41/5.30/5.28。
- 说明：
  - femtovg `frames_b=4–6` 是本变体在 STATE_B 标记（show 后 400 ms）到最小化的 8 s 窗口内 `RenderingNotifier::AfterRendering` 累计，来自启动/焦点/字体就绪阶段的少量重绘；同窗口静止 5 s CPU 增量为 0（3 轮），无周期性重绘。原 `slint-eval` 报告该值为 0，差异属测量窗口/变体 UI 多托盘组件后的正常波动，如实记录。
  - software 后端 `set_rendering_notifier` 返回 `The rendering backend does not support rendering notifiers.`，因此无法用回调统计帧数；静止 5 s CPU run1/run2 为 0、run3 B 为 15.472 ms（单个 15.6 ms 调度粒度，中位数 0.000），A 三轮均 0。
  - software 的 PWS/Commit 大幅低于 femtoVG（PWS 9.8 vs 54.1、Commit 10.7 vs 143.3），且句柄 245 vs 2,511、线程 8 vs 7：软件渲染器不加载 OpenGL/AMD 驱动（`opengl32/atio6axx/atig6pxx/atig6txx/d3d11/dxgi` 等）及大量 GDI/USER 句柄；这解释了 femtoVG 的高 Commit/PWS 与 2,500+ 句柄。
  - 与 `slint-eval` 原报告（B 85.8/58.1/146.7）相比，本变体 femtovg 基线略低约 3–6 MiB，属机器负载/驱动态差异；协议相同。

### 2.3 1000 行滚动摸底（`--scroll-bench --bench-ms 6000`，每后端 3 轮）

| 后端 | 轮 | 帧数 / 6 s | 有效 Hz | render_mean | p50 | p95 | p99 | max | 进程 CPU / 6 s（占单核） |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| femtovg | 1 | 359 | 59.9 | 1.550 ms | 1.379 | 2.594 | 3.411 | 4.315 | 1,125.0 ms（18.7%） |
| femtovg | 2 | 358 | 59.8 | 1.621 ms | 1.392 | 2.815 | 3.631 | 6.591 | 953.1 ms（15.8%） |
| femtovg | 3 | 360 | 59.8 | 1.724 ms | 1.431 | 3.475 | 4.894 | 5.954 | 1,031.3 ms（17.2%） |
| **software** | 1 | **0（notifier 不支持）** | 60.7（timer tick） | 不可用 | — | — | — | — | 78.1 ms（1.3%） |
| software | 2 | 0 | 60.8 | 不可用 | — | — | — | — | 15.6 ms（0.3%） |
| software | 3 | 0 | 60.9 | 不可用 | — | — | — | — | 31.3 ms（0.5%） |

- software 的 `SCROLL_BENCH start` 明确打印：`notifier=err:The rendering backend does not support rendering notifiers.`，Slint 软件渲染器未实现 `RenderingNotifier`，因此 `frames=0`、`render_ms_*=0` 是"无数据"，不是 0 ms 渲染。
- 进程 CPU 由外部脚本 `run-bench.ps1` 采样 `Process.TotalProcessorTime`（`active` 标记出现后 6 s 窗口），随日志保存在 `SCROLL_BENCH result` 末尾的 `EXTERNAL_CPU ...` 行（`data/w5-*/scroll/scroll-bench-run*.log.external_cpu.txt`）。
- **software 附加实测（`repaint-bench.ps1`，强制 WM_PAINT，3 轮）**：对列表卡片区域（物理约 744×570）每 ~16 ms 调 `InvalidateRect/RedrawWindow`，共 357/351/350 次；进程 CPU 281.3/93.8/62.5 ms → **0.79 / 0.27 / 0.18 ms 每次失效（中位 0.27 ms）**，占单核 4.7%/1.6%/1.0%。全窗强制重绘（`repaint-test.ps1`，15 次全窗 `InvalidateRect`）：software **10.42 ms/次**、femtovg **5.21 ms/次**（空闲 1.5 s CPU 均 0）。
- **重要观测（偏差）**：`--scroll-bench` 驱动的 `scroll-pos → content-y` 在**两个后端**下都没有让列表视觉滚动（中部截图均仍显示第 0001–0012 行，见 §6）；因此 femtoVG 的 1.2–1.7 ms 是"60 Hz 重绘全场景"的渲染回调耗时，不等于真实的 ListView 行位移滚动；software 因局部渲染判定无脏区而几乎零 CPU。**真实鼠标滚轮/拖动滚动下的帧率与 CPU 未测**。

### 2.4 依赖数量与许可证差异（`cargo tree -e normal,build --prefix none --format "{p}|{l}"`，原始文件 `data/trees/tree-*.txt`）

| feature 组合 | 唯一 crate 数（名+版本） | 相对 `femtovg` 变化 | 关键新增/移除 crate |
|---|---:|---|---|
| `femtovg`（基线） | 273 | — | — |
| `femtovg-only` | 271 | −2 | 移除 `i-slint-renderer-software 1.19.1`、`softbuffer 0.4.8` |
| `software` | 261 | −12 | 移除 `femtovg 0.28.0`、`glow 0.18.0`、`glutin 0.32.3`、`glutin-winit 0.5.0`、`glutin_egl_sys`、`glutin_wgl_sys`、`i-slint-renderer-femtovg 1.19.1`、`gl_generator`、`khronos_api`、`libloading`、`xml-rs`、`fnv` |
| `software-min`（仅树） | 255 | −18 | 在 software 基础上再移除 `accesskit`、`accesskit_consumer`、`accesskit_windows`、`accesskit_winit`、`static_assertions`、`uuid` |
| `skia`（仅树；构建失败） | 316 | +49 / −6 | 新增 `skia-safe 0.157.0`、`skia-bindings 0.157.0`（MIT）、`wgpu 30.0.2` 系、`bindgen`（BSD-3-Clause）、`clang-sys`、`naga`、`gpu-allocator`、`presser`、`regex` 等；移除 femtoVG 渲染器相关 |

- **许可证**：所有组合中 Slint 系 crate 均为 `GPL-3.0-only OR LicenseRef-Slint-Royalty-free-2.0 OR LicenseRef-Slint-Software-3.0`（与 `slint-eval` 报告一致，三选一）；其余依赖保持宽松许可（MIT / Apache-2.0 / Unicode-3.0 / Zlib / BSD-2/3 / BSL-1.0 / ISC / CC0 等），未发现新增 GPL/LGPL/MPL 传递依赖。software 后端只是移除 femtoVG/glutin/glow 系，不引入新许可证。skia 额外引入 `skia-safe`/`skia-bindings`（MIT）及其封装的 **Skia C++ 本体（BSD-3-Clause）**，且需从 GitHub 下载预编译二进制（`skia-binaries-<hash>-x86_64-pc-windows-msvc-d3d-ganesh-gl-jpegd-jpege-pdf.tar.gz`）或本机 LLVM/clang-cl + ninja 从源码构建；另有 `bindgen` 等构建期依赖。以上非法律意见。

---

## 3. W5 后端结论与 skia 失败原文

- **femtovg**：默认特性下稳定、功能完整（notifier 可用），但内存/句柄/Commit 远高于目标；仅靠切换构建配置无法压到 20–40 MiB。
- **software（软件渲染）**：
  - 优点：满足目标内存（B 28.3 / 9.8 / 10.7 MiB；A 23.0 / 4.4 / 5.3 MiB）；exe 更小（14.69 MB，比 femtovg 默认 −1.1 MB）；不依赖 GPU/OpenGL 驱动；静止零 CPU。
  - 代价/限制：不支持 `RenderingNotifier`（`render_ms` 帧回调耗时不可测）；局部渲染依赖脏区，`--scroll-bench` 的 host 驱动 `content-y` 场景几乎不产生 CPU（0.3–1.3% 单核）但看不到视觉滚动；全窗强制重绘约 10.4 ms CPU/帧（列表卡片区域强制失效 0.18–0.79 ms/次，中位 0.27 ms）；**真实用户滚动/拖动下的帧率、掉帧与 CPU 占比未测**，是采用前必须人工实测的风险点。
- **skia**：未测（构建失败）。保留原始错误：
  ```
  TRYING TO DOWNLOAD AND INSTALL SKIA BINARIES: 0.157.0/30669978c3f39a73e8a7-x86_64-pc-windows-msvc-d3d-ganesh-gl-jpegd-jpege-pdf
  DOWNLOAD AND INSTALL FAILED: curl error code: "35"
  STARTING A FULL BUILD
  HOST: x86_64-pc-windows-msvc
  Checking for "C:\\Program Files\\LLVM\\bin\\clang-cl.exe"
  Checking for "C:\\LLVM\\bin\\clang-cl.exe"
  ...
  thread 'main' panicked at skia-bindings-0.157.0\build_support\platform\windows.rs:32:13:
  Unable to locate LLVM installation
  error: could not compile `skia-bindings` (build script) ... exit code: 101
  ```
  完整日志：`data/build-skia.log`。若后续需要评估 Skia，需先解决 GitHub release 二进制下载（代理/镜像 `SKIA_BINARIES_URL`）或安装 LLVM/clang-cl + ninja + Skia 源码。

---

## 4. W6 生命周期与释放（femtoVG 基线，`exe-femtovg-default.exe`）

### 4.1 各模式序列与结果（3 轮中位数，MiB；`data/w6-femtovg/<mode>/probe-summary.json`）

状态含义：B=窗口显示；A=最小化；R=还原/重新显示；H=隐藏（组件保留）；D=隐藏并销毁组件（主窗口 HWND 已不存在，进程/事件循环存活）。
测量协议：每状态停留 7.6 s，探针取标记后 1.0–6.5 s 稳定窗中位数；看门狗 90 s；每轮自动退出、无残留进程。

| 模式（`--lifecycle`） | 事件循环入口 | B（显示） | A（最小化） | H（隐藏·保留组件） | D（隐藏+销毁主窗口） | R（还原/重建后） | 关键行为验证 |
|---|---|---|---|---|---|---|---|
| `default-hide` | `slint::run_event_loop()`（同 `app.run()`） | 80.88 / 53.70 / 142.29 | — | — | — | — | **事件循环退出**：`hide_called` 后 **28 / 31 / 31 ms** 打印 `event_loop_returned`；进程结束（仅采到 B 状态） |
| `minimize-restore` | `slint::run_event_loop()` | 81.63 / 54.45 / 142.80 | 80.99 / 53.70 / 122.95 | — | — | 81.00 / 53.70 / 142.61 | 最小化→还原正常；句柄 2475→2479(A)→2487(R)；`frames_A=0`、`frames_R=0`（保持段）；静止 CPU 全 0 |
| `until-quit-hide` | `slint::run_event_loop_until_quit()` | 81.97 / 54.05 / 142.57 | — | 81.87 / 53.92 / 142.39 | — | 81.89 / 53.92 / 142.39 | `hide()` 后 `is_visible=false`，循环存活；`show()` 返回 true 并重新可见；`frames_H=0`、`frames_R=0`；静止 CPU 全 0；**隐藏不省内存**（−0.05~−0.2 MiB） |
| `until-quit-drop` | `slint::run_event_loop_until_quit()` | 80.78 / 53.58 / 142.35 | — | — | **65.75 / 38.23 / 104.82** | 78.69 / 51.22 / 139.56 | 销毁组件后 `PROC_WINDOWS main_present=0`（HWND 已销毁），事件循环存活；新建 `AppWindow`+`show()` 正常渲染（`frames_R=10`）；句柄 2475→1398(D)→2507(R)；静止 CPU 全 0 |
| `tray-hide` | `slint::run_event_loop()`（托盘可见保活） | 81.11 / 53.07 / 141.38 | — | 81.07 / 53.02 / 141.32 | — | 81.12 / 53.05 / 141.35 | `SlintSystemTrayWindow` 辅助窗存在（`tray_helper_windows=1`）；主窗口 hide 后默认循环不退出；调用托盘 `clicked` 回调（`invoke_show_window`，即真实左键点击路径）后 `show()` 成功、重新可见；`frames_H=0`、`frames_R=0`；静止 CPU 全 0；**隐藏不省内存** |
| `tray-drop` | `slint::run_event_loop()`（托盘可见保活） | 80.32 / 52.96 / 142.18 | — | — | **67.25 / 39.65 / 114.79** | 78.23 / 50.60 / 139.42 | 托盘存活时 hide+drop 主窗口，循环存活、主 HWND 消失；重建窗口并 show 正常渲染（`frames_R=10`）；句柄 2479→1402(D)→2515(R)；静止 CPU 全 0（run1 R=15.5 ms 单次离群） |

各轮范围（WS/PWS/Commit，MiB）：
- `default-hide` B：80.88–81.95 / 53.70–54.77 / 141.23–143.19。
- `minimize-restore`：A 80.99–81.73 / 53.70–54.46 / 122.60–124.67；R 81.00–81.71 / 53.70–54.42 / 142.04–144.14。
- `until-quit-hide` B：80.50–84.25 / 52.62–56.32 / 141.27–144.77；H 80.47–84.17 / 52.57–56.23 / 141.21–144.62。
- `until-quit-drop` D：65.75–67.32 / 38.23–39.87 / 104.81–116.17；R 78.04–79.27 / 50.50–51.79 / 139.55–139.75。
- `tray-hide` B：82.67–81.11–69.74（WS，第 3 轮异常低）/ 54.67–53.07–39.86 / 143.95–141.38–141.04；H 82.51–81.07–69.56 / 54.50–53.02–38.93 / 143.71–141.32–140.94。
- `tray-drop` D：65.79–67.68 / 38.19–40.05 / 114.02–117.11；R 77.59–78.50 / 49.94–50.88 / 139.40–140.03。

### 4.2 托盘后台驻留可行路径与明确结论

1. **默认路径（`app.run()` / `slint::run_event_loop()`）直接 `hide()` 不可行**：最后一个可见窗口/托盘消失后事件循环在约 30 ms 内结束，后台常驻失败（与 `slint-eval` 原报告一致，已在 `default-hide` 3 轮复现）。
2. **可行路径 A（不依赖托盘）**：用 `slint::run_event_loop_until_quit()` 替代 `run_event_loop()`。其内部调用 `set_event_loop_quit_on_last_window_closed(false)` → `keep_alive_forever()`（源码：`slint-1.19.1/lib.rs:272`、`i-slint-core-1.19.1/platform.rs:80`、`context.rs:471-478`）。实测 `hide()` 后循环存活、可再 `show()`，**无需辅助窗口**；销毁组件后循环仍存活、可重新创建窗口。退出需显式 `slint::quit_event_loop()`。
3. **可行路径 B（推荐的产品托盘路径）**：使用 Slint 1.19.1 内置 `SystemTrayIcon`（`export component TrayIcon inherits SystemTrayIcon`，`icon` 经自定义 `in property <image>` 传入；源码：`i-slint-compiler-1.19.1/builtin_elements.rs:4237`，Windows 实现 `i-slint-core-1.19.1/items/system_tray/windows.rs` 走 `Shell_NotifyIconW`）。托盘 `visible=true` 时，**默认 `run_event_loop()` 在主窗口 hide（甚至销毁）后仍保持存活**；托盘 `clicked` 回调可重新 `show()` 主窗口（或重建新窗口），与官方文档示例一致。实测托盘辅助窗口 `SlintSystemTrayWindow` 存在、默认循环不退出、点击回调→`show()` 成功。
4. **内存回落水平**：常驻时窗口隐藏/销毁后，femtoVG 路径最低回落到 **WS 65.7–67.3 / PWS 38.2–39.6 / Commit 104.8–114.8 MiB**（相对 B 档 WS −约 15 MiB、PWS −约 15–16 MiB、Commit −约 28–38 MiB；句柄 2,475→1,398–1,402）。**仍远高于 WS 20–40 / PWS 8–15 MiB**；且若仅 `hide()` 保留组件则几乎不回落（−0.1 MiB 内）。残留内存主要由 Slint 运行时、字体集合、进程已加载的 OpenGL/GPU 驱动映射与堆保留构成（销毁窗口不卸载已加载 DLL，WS 包含共享页/驱动映射）。**如需后台常驻达到目标区间，必须配合 software 渲染器或进一步拆分/进程化，femtoVG 路径下做不到**。
5. **副作用**：销毁主窗口后原有 `AppWindow` 强引用失效，必须重新 `AppWindow::new()` 并重建模型（1000 行模型重建后新窗口内存略低于首个窗口约 2–4 MiB）；重建/重新显示后的 `R` 状态不保证静止 CPU 严格为 0（见 §6 偏差：曾观察到 0–140 ms/5 s 的单次离群及光标闪烁帧，最终 W6 正式数据中位均为 0）；托盘路径下 `SystemTrayIcon` 与 `Window` 各自持有独立 Globals，如需共享状态要自行同步（Slint 文档注明）。

---

## 5. W7 构建配置敏感度（固定 femtovg 后端，每项 1 轮，单轮数据注明）

Profiles（`crate/Cargo.toml`，均继承 `[profile.release]`：`debug=false, opt-level=3, lto="thin", codegen-units=1, strip="symbols"`）：

| Profile | 变更 | exe bytes | Δ exe | B 档 WS / PWS / Commit（1 轮） | A 档 WS / PWS / Commit（1 轮） | 滚动帧数 / Hz | render_mean / p50 / p95 / max | 进程 CPU / 6 s（占单核） |
|---|---|---:|---:|---|---|---|---|---|
| 默认（=W5 基线） | thin LTO, opt-level 3, strip symbols, panic unwind | 15,799,296 | — | 80.83 / 53.97 / 143.16 | 80.12 / 53.14 / 123.37 | 356 / 59.5 | 1.254 / 1.169 / 1.695 / 3.277 ms | 875.0 ms（14.5%） |
| `release-fat` | `lto="fat"` | 14,452,736 | −8.5% | 81.63 / 55.46 / 143.77 | 81.14 / 54.88 / 124.16 | 357 / 59.6 | 1.220 / 1.135 / 1.662 / 3.369 ms | 734.4 ms（12.2%） |
| `release-abort` | `panic="abort"` | 12,997,632 | −17.7% | 77.85 / 51.79 / 140.38 | 77.32 / 51.20 / 120.70 | 360 / 60.0 | 1.258 / 1.190 / 1.736 / 4.527 ms | 796.9 ms（13.3%） |
| `release-opts` | `opt-level="s"` | 12,745,728 | −19.3% | 79.49 / 53.07 / 141.05 | 78.91 / 52.43 / 121.50 | 359 / 59.9 | 1.383 / 1.243 / 2.523 / 7.250 ms | 968.8 ms（16.0%） |
| `release-slim` | `lto="fat"` + `panic="abort"` + `opt-level="s"` | **9,757,696** | **−38.2%** | 79.09 / 53.75 / 141.88 | 78.55 / 53.17 / 122.14 | 359 / 60.0 | 1.297 / 1.248 / 1.931 / 3.411 ms | 796.9 ms（13.2%） |

- 所有档位 B/A 静止 5 s CPU 均为 0.000 ms；`--scroll-bench` 均为 ~60 Hz、约 356–360 帧。
- 构建耗时：fat 3 分 00 秒（首次尝试因 rustc 崩溃失败，见 §6，重试成功）、abort 3 分 56 秒、opts 3 分 08 秒、slim 4 分 04 秒（每次均为 profile 变更后的全量重编译 + LTO 链接）。
- 结论：**构建配置对运行时内存几乎没有结构性影响**（单轮各档 B 档 WS 77.9–81.6 MiB、PWS 51.8–55.5 MiB、Commit 140.4–143.8 MiB，波动与同一 exe 多轮波动 ±2 MiB 同量级；`abort` 单轮最低只是噪声/页面差异）；**主要收益是 exe 体积**（slim 仅 9.76 MB，为默认的 61.8%），渲染回调耗时各档差异在单轮噪声内（opt-s 该轮 p95 略高，未复测）。如产品关注交付体积，可选 `slim`；若依赖 `catch_unwind` 则不能启用 `panic="abort"`。

---

## 6. 偏差、噪声与遗留

1. **skia 未做**：构建失败原文见 §3；未得到任何 skia 内存/性能数据。依赖树与许可差异仅来自静态 `cargo tree` 分析。
2. **software 的 `--scroll-bench` 无帧耗时数据**：`RenderingNotifier` 不被软件渲染器支持（`notifier=err:The rendering backend does not support rendering notifiers.`），`frames=0`、`render_ms_*=0.000` 为"不可用"占位；已补充进程 CPU 采样（0.3–1.3% 单核/6 s）、强制列表区重绘（0.18–0.79 ms/次，中位 0.27 ms）与全窗强制重绘（10.42 ms/次）。真实滚轮/拖动滚动的帧率与 CPU 仍**未测**。
3. **`scroll-pos → content-y` 未产生可见滚动**：在 femtovg 与 software 两个后端，`--scroll-bench` 运行到 3.5 s 的窗口截图（`data/w5-femtovg/shot-femtovg-scrollbench.png`、`data/w5-software/shot-software-scrollbench.png`）列表仍停在 0001–0012 行（`ui/app.slint` 从 `slint-eval` 原样复制，未改动其绑定）。因此该基准实际测的是"1000 行模型 + 60 Hz `request_redraw()` 的全场景渲染回调耗时"，而非真实列表位移/虚拟化滚动。原始 `slint-eval` 报告也基于同一基准，请结合此现象解读。若需真正验证滚动，需改用 `ListView` 的 `viewport`/滚轮事件或改为 `ScrollView`/滚动条驱动后重测。
4. **W6 数据二进制版本不一致（仅计时修复）**：`w6-femtovg` 的 `default-hide`、`minimize-restore`、`until-quit-drop`、`tray-drop` 用 `exe SHA B9687879…`（15,795,200 bytes）采集；初版 `until-quit-hide` 与 `tray-hide` 的 B 状态停留计时漏加 `hold` 定时器（B 仅停留 ~20 ms，B 无稳定样本），修复该两处计时嵌套后重新构建为最终 exe `F59C2EA1…`（15,799,296 bytes），并用它重跑了这两个模式（`until-quit-hide`、`tray-hide` 现为 3 轮完整数据）以及 W5 femtovg 与全部 W7 测量；修复不涉及其他模式的测量逻辑。
5. **窗口遮挡与 topmost**：共享桌面上样例窗口曾被任务管理器等窗口覆盖（首次 `capture_screenshot.py` 截到的是任务管理器）。后续脚本增加按 PID+标题 `SetWindowPos(HWND_TOPMOST)`（每次状态/bench 仅调用一次，避免干扰静止 CPU）。W6 正式 3 轮在加 topmost 之前采集（内存为进程级、不受遮挡影响；静止 CPU 中位均为 0）。注意 `scripts/probe-variant.ps1` 与 `run-bench.ps1` 现含 `Add-Type` C# P/Invoke 辅助类（`WuWinFront`/`WuWinBench`），若环境安全策略禁止脚本内 `Add-Type` 需移除该段。
6. **离群与噪声**：
   - W7 第一轮批量测量时遇到一次系统级瞬时异常：5 个 profile 的滚动基准 timer 掉到 16.4–16.8 Hz（99–101 帧/6 s），且 fat/abort/opts/slim 的 self-test 出现 10 线程 / WS ~112 MiB 的异常读数；随后同一 exe 复测恢复为 7 线程 / ~80 MiB 与 59.5–60.0 Hz（对照：`tray-hide` run3 WS 69.7/PWS 39.9 的离群偏低同样视为 OS 工作集修剪/环境波动）。**已丢弃异常批次并整批重跑**，§2/§4/§5 表格为最终有效数据。
   - `w7-fat` self-test 第一轮 B 档静止 CPU 为 173.125 ms/5 s（A 为 0），重跑为 0/0；按重跑数据入表并注明单轮噪声。
   - software self-test run3 B 档静止 CPU 15.472 ms/5 s（其余轮 0），中位 0。
   - 最终 W6 数据 `tray-drop` run1 R 档静止 CPU 15.513 ms/5 s（其余轮 0，中位 0）；`tray-hide`/`until-quit-hide` 重跑后再无该离群（与窗口焦点/文本光标闪烁定时有关，见下）。
   - 修复前的探索轮中 `until-quit-hide`/`tray-hide` 的 R 状态曾见 15–140 ms/5 s CPU 与 19 帧重绘（焦点进入 `LineEdit` 后光标闪烁，每 ~0.5 s 重绘一次），正式重跑 3 轮 R 档静止 CPU 全 0、`frames_R=0`；说明焦点/光标闪烁会让"显示后静止"不再严格零重绘，产品实现时需留意。
7. **fat LTO 首次编译 rustc 崩溃**：`error: could not compile static_assertions (lib)`，`rustc.exe ... -C linker-plugin-lto ...（exit code: 0xc0000005, STATUS_ACCESS_VIOLATION）`；原样重试后成功（日志 `data/build-w7-fat.log` 为成功日志；首次崩溃记录见本节与 `data/w7-fat/selftest/probe-summary.json` 不包含该信息）。属于工具链瞬时崩溃，重试可恢复。
8. **未构建/未测项**：`femtovg-only`、`software-min`（仅收集依赖树）；skia（构建失败）；托盘菜单项、真实鼠标点击托盘图标（仅程序化调用 `clicked` 回调）；多显示器；长时运行内存漂移；真实 IME/无障碍（沿用 `slint-eval` 报告未做项）。
9. **目录体积**：`profile/variants/crate/target/` 曾达约 8.6 GiB（release/fat/abort/opts/slim 多 profile 缓存）。交付前已执行 `cargo clean`（含 `--profile release-slim/release-opts`）清理 `crate/target/`，仅余 `.rustc_info.json`；所有最终 exe 副本保留在 `data/exe-*.exe`（约 90 MB），无需重新编译即可复跑探针/基准。

---

## 7. 文件清单（均在 `prototype/ui-eval/slint-eval/profile/variants/`）

```
profile/variants/
├─ REPORT.md                       # 本报告
├─ crate/                          # 变体 crate（slint-variant）
│  ├─ Cargo.toml                   # features: femtovg / femtovg-only / software / software-min / skia；5 个 release profile
│  ├─ Cargo.lock / build.rs
│  ├─ src/main.rs                  # --self-test / --scroll-bench / --lifecycle 6 模式 / 托盘 / Win32 诊断 / 90 s 看门狗
│  └─ ui/app.slint                 # 复制自 slint-eval，追加 TrayIcon inherits SystemTrayIcon
├─ scripts/
│  ├─ probe-variant.ps1            # 通用多状态内存/CPU 探针（3 轮中位、稳定窗 1.0–6.5 s、80 s 超时、topmost）
│  ├─ run-bench.ps1                # --scroll-bench 运行器 + 外部进程 CPU 采样 + 残留检查
│  ├─ repaint-test.ps1             # 全窗 InvalidateRect 强制重绘 CPU 对比（software vs femtovg）
│  ├─ repaint-bench.ps1            # 滚动 bench 期间 60 Hz 强制失效列表区（software 补充）
│  └─ grab-window.ps1              # 顶部窗口截图辅助（确认实际绘制）
└─ data/
   ├─ exe-femtovg-default.exe / exe-software-default.exe / exe-femtovg-{fat,abort,opts,slim}.exe
   ├─ build-femtovg.log / build-software.log / build-skia.log / build-w7-{fat,abort,opts,slim}.log
   ├─ trees/tree-{femtovg,femtovg-only,software,software-min,skia}.txt
   ├─ w5-femtovg/{selftest,scroll}/*  + shot-femtovg-scrollbench.png
   ├─ w5-software/{selftest,scroll,scroll-forced}/* + shot-software-topmost.png / shot-software-scrollbench.png
   ├─ w6-femtovg/{default-hide,minimize-restore,until-quit-hide,until-quit-drop,tray-hide,tray-drop}/*
   ├─ w7-{default,fat,abort,opts,slim}/{selftest,scroll}/*
   ├─ smoke/*                       # 生命周期各模式短停留冒烟输出
   └─ diag-fat / diag-default/*      # 复测/对照诊断
```

原始数据说明：每目录含 `environment.json`、`probe-summary.json`（含每轮与聚合 JSON、事件行）、`run{1..3}.stdout.log`、`run{1..3}.samples.csv`、`probe-samples-all.csv`；滚动基准含 `scroll-bench-run{1..3}.log` 与 `.external_cpu.txt`。

---

## 8. 可入档摘要

- **完成范围**：T0.1 子代理 B（W5–W7）全部实测。W5：在 Slint 1.19.1 上构建并对比 femtovg（默认特性）与 software（`--no-default-features --features software`）两个渲染后端（Skia 尝试构建失败并保留原文），各做 Release 构建、3 轮 A/B 内存与静止 CPU、3 轮 `--scroll-bench`，记录依赖数/许可证差异与 exe 体积；W6：实现并 3 轮实测 6 种生命周期模式（default-hide、minimize-restore、until-quit-hide、until-quit-drop、tray-hide、tray-drop），验证 `run_event_loop_until_quit()` 与内置 `SystemTrayIcon` 两种托盘后台驻留路径、隐藏/销毁/重建内存回落；W7：对比默认（thin/opt3）、fat LTO、panic=abort、opt-level="s"、fat+abort+opt-s（slim）对 B 档内存、exe 体积与滚动渲染耗时的影响（每项 1 轮）。
- **涉及文件或模块**：全部新增于 `prototype/ui-eval/slint-eval/profile/variants/`：`REPORT.md`、`crate/{Cargo.toml,Cargo.lock,build.rs,src/main.rs,ui/app.slint}`、`scripts/{probe-variant.ps1,run-bench.ps1,repaint-test.ps1,repaint-bench.ps1,grab-window.ps1}`、`data/*`（exe 副本、构建日志、依赖树、各模式原始 JSON/CSV/日志/截图）。未改动 `slint-eval/` 现有文件、`profile/attrib/`、docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore 或 C# 代码；未 git commit。
- **验证证据（命令与结果、实测数值）**：
  - 构建：`cargo build --release`（femtovg，15,799,296 bytes，`F59C2EA13DD5…`）、`cargo build --release --no-default-features --features software`（14,693,376 bytes，`DB438B861E4E…`）、`--features skia` 失败（`curl error code: "35"` → `Unable to locate LLVM installation`）；W7 profiles 全部构建成功：fat 14,452,736 / abort 12,997,632 / opts 12,745,728 / slim 9,757,696 bytes。
  - W5（3 轮中位，Windows 10 19045，Ryzen 5 5500U，单屏 1920×1080@125%，共享交互桌面）：**femtovg** B `WS 81.96 / PWS 54.06 / Commit 143.27`、A `81.48 / 53.48 / 123.72` MiB，静止 CPU 0.000 ms/5 s，滚动 358–360 帧/6 s（59.8–59.9 Hz）、render mean 1.550/1.621/1.724 ms、p95 2.594/2.815/3.475 ms、进程 CPU 15.8–18.7% 单核；**software** B `WS 28.34 / PWS 9.77 / Commit 10.71`、A `22.98 / 4.36 / 5.30` MiB，静止 CPU 0.000 ms/5 s（单轮 15.5 ms 离群），`--scroll-bench` notifier 不支持（frames=0），进程 CPU 0.3–1.3% 单核，强制列表区重绘 0.18–0.79 ms/次（中位 0.27 ms）。依赖唯一 crate 数：femtovg 273、software 261（−12）、software-min 255（−18）、skia 316（+49/−6）。
  - W6（femtoVG，3 轮中位）：`default-hide` hide 后 29–31 ms 事件循环返回并退出；`minimize-restore` B `81.63/54.45/142.80` → A `80.99/53.70/122.95` → R `81.00/53.70/142.61`；`until-quit-hide` B `81.97/54.05/142.57` → H `81.87/53.92/142.39` → R `81.89/53.92/142.39`（可再 show，隐藏不省内存）；`until-quit-drop` B `80.78/53.58/142.35` → D `65.75/38.23/104.82` → R `78.69/51.22/139.56`（主 HWND 销毁、循环存活、可重建）；`tray-hide` B `81.11/53.07/141.38` → H `81.07/53.02/141.32` → R `81.12/53.05/141.35`（默认循环由托盘保活、托盘 clicked 回调可唤起）；`tray-drop` B `80.32/52.96/142.18` → D `67.25/39.65/114.79` → R `78.23/50.60/139.42`。全部最终轮静态 CPU 中位 0，无残留进程。
  - W7（femtoVG，每项 1 轮）：默认 `80.83/53.97/143.16` MiB / 15.80 MB / 1.254 ms；fat `81.63/55.46/143.77` / 14.45 MB / 1.220 ms；abort `77.85/51.79/140.38` / 13.00 MB / 1.258 ms；opts `79.49/53.07/141.05` / 12.75 MB / 1.383 ms；slim `79.09/53.75/141.88` / 9.76 MB / 1.297 ms；内存无结构性差异，体积最大降 38.2%。
  - 结论：目标 WS 20–40 / PWS 8–15 MiB 仅在 software 后端达到（B 28.3/9.8、A 23.0/4.4），femtovg 各种生命周期/构建配置均无法达到（托盘销毁窗口后台最低约 66/38/105–115 MiB）。
- **偏差与遗留**：skia 构建失败未测；software 不支持 RenderingNotifier 且真实滚动性能未测；`--scroll-bench` 的 `content-y` 绑定在两个后端截图中均未产生可见滚动，基准语义为 60 Hz 重绘代价；W6 多数模式用 `B968…` exe、修复两处计时后 `until-quit-hide`/`tray-hide` 及 W5/W7 用最终 `F59C…` exe；共享桌面噪声导致一次 W7 批量异常数据已重跑替换，fat 首次 rustc 崩溃重试成功；`femtovg-only`、`software-min`、托盘真实鼠标点击、托盘菜单、多屏/长时漂移未测；`crate/target/` 构建缓存约 8.6 GiB 已在交付前 `cargo clean` 回收（exe 副本保留在 `data/`）。
- **下一步**：① 在 software 后端用真实鼠标滚轮/拖动实测 1000 行列表的帧率、掉帧与 CPU，并修复/替换 `--scroll-bench` 的滚动驱动方式后重测；② 评估 software 后端与托盘/`run_event_loop_until_quit()` 组合下的后台常驻内存与重建流程；③ 若必须评估 Skia，先解决预编译二进制下载或安装 LLVM/clang-cl + ninja 后重跑 `--features skia`；④ 确定产品发布配置（内存优先→software；体积优先→femtoVG + `slim` profile；需托盘常驻→`SystemTrayIcon` 或 `run_event_loop_until_quit()`），并与现有 WPF/WebView2 基线同口径对比。
