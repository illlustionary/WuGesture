# Milestone 0.2a：Slint 界面框架评估报告（WuGesture 低占用重构 · 阶段 0）

> 评估对象：Slint 1.19.1（`slint` crate 默认特性），Rust 1.100.1，Windows 10 19045（x64，MSVC）。
> 所有样例代码、探针、原始测量数据均在 `prototype/ui-eval/slint-eval/` 下，可复现。
> 结论日期：2026-12-19。

## 1. 总体结论

**Slint 可以保留为首选 UI 路线，但属于"带条件的通过"**：

- **已实测过关**：无边框窗口 + 自绘标题栏（拖动 / 最小化 / 最大化或还原 / 关闭均通过真实鼠标点击验证）、复杂表单控件、内嵌模态弹层、1000 行虚拟化列表、Per-Monitor V2 DPI（单显示器实测）、空闲零重绘与零 CPU、低内存（Working Set 中位数 85.8 MiB / Private WS 58.1 MiB / Commit 146.7 MiB，最小化后 Commit 降到 126.9 MiB）。
- **查证支持、需人工确认**：中文输入法（IME 组词与候选窗 — 源码/issue 查证通过，未做人工输入实测）；无障碍（AccessKit 默认启用，但 Windows 文本框的屏幕阅读器跟踪、表格语义存在已知缺口）；多显示器不同缩放之间的窗口迁移（本机仅单显示器 1920×1080@125%）。
- **不是硬伤、但需产品决策的点**：许可证（GPLv3 / 免版税 2.0 + 署名 / 商业授权三选一）；`no-frame` 下右键/双击自绘标题栏不会自动触发系统菜单/最大化，需要自己实现；Slint 1.19 中 `Window::hide()` 隐藏最后一个窗口会结束桌面事件循环（托盘后台驻留需规避）。
- **体积/启动代价**：release 单 exe 约 15.0 MiB，首次完整 release 构建约 6 分 05 秒（LTO thin）；适合交付，迭代编译较慢（约 1–1.5 分钟/次增量）。

## 2. 五个风险点 + 许可证逐项结论

| 项目 | 结论 | 证据与说明 |
|---|---|---|
| 中文输入法 (IME) | **🟡 查证支持，需人工实测** | ① Slint winit 后端源码（`i-slint-backend-winit-1.19.1/winitwindowadapter.rs`）处理 `winit::event::Ime::Preedit`（UpdateComposition）与 `Ime::Commit`（CommitComposition），在文本输入请求时调用 `set_ime_allowed(true/false)`、`set_ime_cursor_area`、`set_ime_purpose`；② 实际依赖 `winit 0.30.13`，已包含 Slint [#5982](https://github.com/slint-ui/slint/issues/5982)「中文输入时 LineEdit/TextEdit 冗余显示」的上游修复（2026-03-02 关闭）；③ 样例包含 `LineEdit`、`TextEdit` 和弹层内 `LineEdit`，中文界面/文本正常渲染。**未做**：中文 IME 候选窗跟随、组词预编辑、候选选择、输入法切换的人工/自动实测。 |
| 复杂表单 / 长列表 | **✅ 支持** | ① `LineEdit`、`TextEdit`、`ComboBox`、`Switch`、`CheckBox` 与内嵌弹层均已编译运行并通过截图确认（`scripts/shot-main.png`、`scripts/shot-dialog.png`）；② 内置 `Dialog` 是类似 `Window` 的顶层窗口，不能直接嵌在窗口内部；样例用条件 `if dialog-open : Rectangle` 做窗口内模态遮罩层，满足无边框应用需求；③ `ListView` 文档明确「Elements are only instantiated if they are visible」，`ScrollView` 文档明确「always instantiate all of its children」；④ `StandardListView` 存在，但只有默认文本代理（`StandardListViewItem { text }`），复杂列/状态药丸需自定义 `ListView` 委托；⑤ 实测 1,000 行与 50,000 行内存同量级（见 §4.3），未出现随行数线性膨胀，支持虚拟化结论；1000 行滚动基准约 59.5 fps、渲染回调均值 1.9 ms（见 §4.4）。 |
| Per-Monitor V2 DPI | **✅ 单屏实测通过；多屏迁移需人工验证** | ① 无需自带 manifest：`winit 0.30.13/src/platform_impl/windows/dpi.rs` 在初始化时调用 `SetProcessDpiAwarenessContext(PER_MONITOR_AWARE_V2)`，失败回退 V1；② 样例运行时探针：`GetWindowDpiAwarenessContext` → awareness=2 (PER_MONITOR_AWARE)，`AreDpiAwarenessContextsEqual(ctx, PER_MONITOR_AWARE_V2)` = **true**，`GetDpiForWindow=120`（125%），Slint `scale_factor()=1.250`，1180×760 逻辑像素 → 1475×950 物理像素；③ `SLINT_SCALE_FACTOR=1.5` 复测得到 `scale_factor()=1.500`、物理 1770×1140（逻辑尺寸不变，由 Slint 重新布局）；④ 本机仅 1 台显示器，**未测**跨不同缩放显示器拖动/最大化；winit 处理 `WM_DPICHANGED` 并向 Slint 派发 `ScaleFactorChanged`，但需实机混合 DPI 双屏确认重排/尺寸约束。 |
| 自绘标题栏 | **✅ 实测通过（Alt+Space 系统菜单可用；右键/双击需自实现）** | ① `Window { no-frame: true; resize-border-width: 6px; }` 生效，截图无原生标题栏；② 拖动区域使用 **`WindowMoveArea`**（1.19 当前元素名，未发现 `WindowDragArea` 对象）；③ 真实鼠标脚本 `scripts/test_titlebar.py`：拖动标题栏 `(75,30)→(183,75)`，最小化 `IsIconic=True`，最大化 `IsZoomed=True` 且客户区 1920×1080（工作区），再次点击还原 `IsZoomed=False`，关闭后进程退出码 0（`RESULT PASS`）；④ `Alt+Space` 可弹出原生系统菜单（检测到可见 `#32768` 菜单窗 214×157，见 `scripts/shot-alt-space.png`）；⑤ 注意：Win32 样式位仍含 `WS_CAPTION/WS_THICKFRAME/WS_SYSMENU`，因为 winit 通过 `WM_NCCALCSIZE` 覆盖非客户区，不代表有原生边框；⑥ `WindowMoveArea` 只负责拖动，标题栏**右键系统菜单、双击最大化**无内建行为，若产品需要须自行加 `TouchArea` 并调用系统菜单/Win32 或 Rust 回调。 |
| 无障碍 | **🟡 基础支持，成熟度不足；需 NVDA/Narrator 人工验证** | ① 默认 `accessibility` 特性启用，依赖树含 `accesskit_winit 0.34.3`、`accesskit_windows 0.35.3`，winit 后端通过 AccessKit 暴露 UI Automation（[后端文档](https://docs.slint.dev/latest/docs/rust/i_slint_backend_winit)）；② 标准控件有内建角色，自绘组件需手动设置 `accessible-role`、`accessible-label`、`accessible-action-default`（样例 `TitleButton` 已设置）；③ 已知问题：Windows 文本框屏幕阅读器跟踪异常、盲文光标缺失、逐字符朗读整段值（[#8732](https://github.com/slint-ui/slint/issues/8732)，2025-06 标记 known issue）；表格/网格语义缺失，`StandardTableView` 对 NVDA/Narrator 呈现为松散 Text 节点、方向键导航不播报（[#14965](https://github.com/slint-ui/slint/issues/14965)，2026-11，未修复）；虚拟化列表焦点问题已由 #13425 修复。**未做**：NVDA/Narrator/Accessibility Insights 实测。 |
| 许可证 | **✅ 可用，取决于发布方式** | crate SPDX：`GPL-3.0-only OR LicenseRef-Slint-Royalty-free-2.0 OR LicenseRef-Slint-Software-3.0`（三选一）。① **GPLv3**：开源发布免费（应用需以 GPLv3 兼容方式分发，含嵌入式）；② **Royalty-free 2.0**：闭源桌面/移动/Web 应用免费，**必须署名**（About 界面放 `AboutSlint`，或无 About 时放 Splash；或在公开下载页展示 Slint attribution badge）；禁止用于嵌入式系统、禁止单独分发 Slint 或暴露其 API；③ **商业许可（Slint Software 3.0）**：闭源且不想署名，或嵌入式，或团队/公司场景由官方定价页购买。官方 [pricing](https://slint.dev/pricing) 目前把免费免版税方案列在 **Individual（个人、自用项目）** 下，公司/团队闭源发布是否适用免版税方案需与官方/法务确认；④ Slint README 明示「自己的代码可继续使用 MIT/Apache-2.0」，不强制传染到应用源码（GPLv3 路线除外）。仓库当前未发现顶层 LICENSE 文件，需在采用前确定开源/闭源路线。以上非法律意见。 |

官方文档链接：`Window` https://docs.slint.dev/latest/docs/slint/reference/window/window/ ；`WindowMoveArea` https://docs.slint.dev/latest/docs/slint/reference/window/windowmovearea/ ；`ListView` https://docs.slint.dev/latest/docs/slint/reference/std-widgets/views/listview ；`ScrollView` https://docs.slint.dev/latest/docs/slint/reference/std-widgets/views/scrollview ；`StandardListView` https://docs.slint.dev/latest/docs/slint/reference/std-widgets/views/standardlistview ；`Dialog` https://docs.slint.dev/latest/docs/slint/reference/window/dialog ；`Winit 后端` https://docs.slint.dev/latest/docs/slint/guide/backends-and-renderers/backend_winit/ ；`Royalty-free 2.0` https://slint.dev/legal/royalty-free 。

## 3. 构建配置与测量条件

- **工具链**：Rust / Cargo 1.100.1（`C:\Users\illusionary\.cargo\bin`），target `x86_64-pc-windows-msvc`。
- **依赖**：`slint = "=1.19.1"`（**默认特性**：`std, backend-default, renderer-femtovg, renderer-software, accessibility, compat-1-2, system-tray`）；`slint-build = "=1.19.1"`；`windows = "0.101.0"` 仅用于运行时窗口/DPI 诊断。`Cargo.lock` 已提交在样例目录。实际解析：`winit 0.30.13`、`accesskit_winit 0.34.3`、`accesskit_windows 0.35.3`。
- **Release 配置**：`cargo build --release`；`[profile.release] opt-level=3, lto="thin", codegen-units=1, strip="symbols", debug=false`。最终二进制 `target/release/slint-eval.exe`，15,682,560 bytes，SHA-256 `B24DAEB6D08AD30F1B4C8A5AA28C308CB1689865E47DF189FD859C71D5D7FE2F`。
- **渲染后端**：默认后端（未设置 `SLINT_BACKEND` 时运行自测通过，输出与显式指定一致）；正式测量时探针设置 `SLINT_BACKEND=winit-femtovg` 以固定渲染器。FemtoVG 走 OpenGL。
- **主机**：Windows 10 专业工作站版 10.0.19045，AMD Ryzen 5 5500U，14.87 GB 内存，**单显示器 1920×1080 @ 125%（120 DPI）**，交互式桌面会话。
- **并发条件**：测量期间其他子代理可能同时在跑 GUI 程序（共享同一桌面会话）；进程级内存数据不受影响，CPU/重绘可能受窗口遮挡或前台切换影响。正式 3 轮自测期间窗口完成 0 次额外重绘、CPU 增量为 0；更早一轮探索性测量（尚未加渲染计数器）曾观察到 B 档偶发 0–125 ms/5 s 的 CPU 增量，未纳入本报告正式数据。
- **测量方式**：由外部 PowerShell 探针 `scripts/probe-self-test.ps1` 启动 `slint-eval.exe --self-test` 并轮询其 stdout 日志；样例在 B 档（窗口显示主页）停留 8 s 后打印 `STATE_B`，随后 `set_minimized(true)` 最小化并停留 8 s，打印 `STATE_A`，再自动退出；看门狗 90 s。探针每 ~150–200 ms 采样一次，并预热点性能计数器，避免首次访问阻塞。
  - 内存：取标记出现后 **1.0 s–6.5 s** 稳定窗口内样本的中位数；每轮 B 档 32–33 个、A 档 31–33 个稳定样本；3 轮独立运行后取轮间中位数。**单位为 MiB（1 MiB = 1,048,576 bytes）**，探针界面标注的 "MB" 实为 MiB。
  - 采集源：Working Set = `Process.WorkingSet64`；Private Working Set = 性能计数器 `Process/Working Set - Private`；Private Bytes (Commit) = `Process.PrivateMemorySize64`；线程 = `Process.Threads.Count`；句柄 = `Process.HandleCount`；CPU = `Process.TotalProcessorTime`。
  - 静止 CPU：同一状态内，第一笔 `state_elapsed ≥ 1.0 s` 与第一笔 `≥ 6.0 s` 样本的 `TotalProcessorTime` 差值；实际跨度 4,954–5,087 ms，报告值按 5 s 归一（差值本身恰为 0）。
  - 重绘计数：自测在 `RenderingNotifier::AfterRendering` 中计数；`STATE_B` 时进入 B 阶段，最小化时切到 A 阶段。
- **原始数据**：`scripts/measurements/`（`probe-summary.json`、`run{1..3}.samples.csv`、`run{1..3}.stdout.log`、`probe-console.log`）。

## 4. 实测结果

### 4.1 两档内存与静止 CPU（3 轮中位数）

| 档位 | Working Set | Private Working Set | Private Bytes (Commit) | 线程数 | 句柄数 | 静止 5 s CPU 增量 | 静止期 Slint 渲染帧数 |
|---|---:|---:|---:|---:|---:|---:|---:|
| **B**：窗口显示主界面（列表 + 表单可见） | **85.8 MiB** | **58.1 MiB** | **146.7 MiB** | 7 | 2,480 | **0.000 ms**（3 轮均 0） | 0（STATE_B 之后 8 s） |
| **A**：窗口最小化，进程存活 | **85.3 MiB** | **57.5 MiB** | **126.9 MiB** | 7 | 2,484 | **0.000 ms**（3 轮均 0） | 1（最小化切换帧）+ 0 后续 |

- 各轮中位数范围：B：WS 85.25–86.20、PWS 57.58–58.52、Commit 134.88–147.31 MiB；A：WS 84.75–85.57、PWS 56.99–57.81、Commit 115.32–127.38 MiB。
- A 相对 B：Working Set 仅降 0.5 MiB，Private WS 仅降 0.6 MiB，但 Private Bytes (Commit) 降约 **19.8 MiB**（最小化后释放了约 20 MiB 提交内存/渲染表面，Windows 未立即修剪工作集）。
- **重绘行为**：B 档 8 s 内 0 帧、A 档最小化后 0 帧、两档 5 s CPU 增量均为 0 ms → **Slint 仅按需重绘，空闲不轮询、不持续动画、不空转 CPU**。最小化瞬间有 1 帧切换渲染，正常且可接受。

### 4.2 运行时窗口/DPI 诊断输出（`scripts/measurements/run1.stdout.log`）

```
STATE_B t_ms=411 visible=true minimized=false maximized=false scale_factor=1.250 physical_size=1475x950
WINDOW_DIAG tag=STATE_B found=true ... style=0x16CF0000 caption=true thickframe=true sysmenu=true ... dpi_awareness=2 pmv2=true dpi=120 window_px=1475x950
STATE_A t_ms=8941 visible=true minimized=true maximized=false frames_b=0 frames_a=1
STATE_END t_ms=16942 frames_b=0 frames_a=1
SELFTEST exit t_ms=16948
```

- 自测总耗时约 16.9 s，正常退出（无残留进程）；默认后端（不设 `SLINT_BACKEND`）同样通过，见 `scripts/measurements/selftest-default.log`。
- 最小化后 `IsWindowVisible` 仍为 true，但 `slint::Window::is_minimized()==true`，Win32 样式增加 `WS_MINIMIZE`（0x36CF0000），窗口矩形变为 199×34（最小化图标尺寸）；内存/CPU 采集仍按进程 PID 进行。
- `SLINT_SCALE_FACTOR=1.5` 补充实测：`scale_factor()=1.500`、物理 1770×1140、DPI 仍为 120（说明逻辑布局按 Slint 比例缩放，非系统 DPI 感知丢失）。

### 4.3 虚拟化佐证：50,000 行对照（1 轮）

| 模型行数 | B 档 Working Set | B 档 Private WS | B 档 Commit | 静止 CPU | 文档 |
|---:|---:|---:|---:|---:|---|
| 1,000 行（正式 3 轮中位数） | 85.8 MiB | 58.1 MiB | 146.7 MiB | 0.000 ms/5 s | 1000 项 `VecModel<RowData>` |
| 50,000 行（单轮，见 `scripts/measurements-rows50k/`） | 84.1 MiB | 56.4 MiB | 144.2 MiB | 0.000 ms/5 s | 行数 ×50，内存无线性增长 |

结论：若 5 万行委托被全部实例化，内存应显著上涨；实测与 1 千行同量级（甚至落在轮间波动范围内），佐证 `ListView` 仅实例化可见行。50,000 行为单轮对照，仅作定性佐证。

### 4.4 1000 行列表滚动帧摸底（`--scroll-bench`，3 轮）

测量方式：`RenderingNotifier` 在 `BeforeRendering` 记录起点、`AfterRendering` 记录耗时（slint 渲染回调内耗时，**不含 buffer swap / vsync 等待**）；`Timer` 每 16 ms 步进 2 行（76 逻辑像素/步，目标 ~4750 px/s），1000 行、行高 38 px，持续 6 s；为保证宿主驱动滚动生效，每步显式 `request_redraw()`（仅设置绑定 `content-y` 时观测到 Slint 未总是调度重绘，见 §6）。

| 轮次 | 完成帧数 / 6 s | 有效帧率 | 渲染耗时均值 | P50 | P95 | 最大 | Timer tick 数 / 实际 Hz |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | 356 | 59.3 fps | 1.900 ms | 1.762 ms | 3.343 ms | 5.959 ms | 357 / 59.5 Hz |
| 2 | 359 | 59.8 fps | 1.754 ms | 1.600 ms | 2.963 ms | 5.107 ms | 359 / 59.9 Hz |
| 3 | 358 | 59.7 fps | 1.970 ms | 1.817 ms | 3.093 ms | 7.723 ms | 358 / 59.7 Hz |

结论：1000 行虚拟化列表在高频连续滚动下稳定输出约 **59.5 fps**（由 16 ms Timer 节拍上限决定），单帧 Slint 渲染回调耗时约 **1.75–1.97 ms（均值）、P95 约 3.0–3.3 ms**，远低于 16.7 ms 帧预算，留有充足余量。原始日志：`scripts/measurements/scroll-bench-run{1..3}.log`。

### 4.5 其他功能验证

- **自绘标题栏**（`scripts/measurements/titlebar-test.log`）：真实鼠标拖动成功（(75,30)→(183,75)）；最小化 `IsIconic=True`；最大化 `IsZoomed=True`、客户区 1920×1080；再次点击最大化按钮还原 `IsZoomed=False`；关闭进程退出码 0 → `RESULT PASS`。
- **Alt+Space 系统菜单**：`#32768` 系统菜单窗可见（214×157），截图 `scripts/shot-alt-space.png` 显示「还原 / 移动 / 大小 / 最小化 / 最大化 / 关闭」。
- **界面截图**：`scripts/shot-main.png`（主界面：自绘标题栏、表单、1000 行列表）、`scripts/shot-dialog.png`（内嵌模态弹层 + 半透明遮罩）。
- 窗口初始位置显式设为逻辑坐标 `(60,24)`；否则 winit 默认出现在 `(256,256)`，在 1080p@125% 下 760 逻辑高度的窗口会被屏幕底部裁掉。

## 5. 文件清单与运行方式

```
prototype/ui-eval/slint-eval/
├─ Cargo.toml / Cargo.lock / build.rs
├─ src/main.rs                 # 自测、滚动基准、Win32 窗口/DPI 诊断
├─ ui/app.slint                # 无边框窗口、自绘标题栏、表单、ListView 1000 行、模态弹层
├─ scripts/
│  ├─ probe-self-test.ps1      # 外部 PowerShell 占用/CPU 探针（3 轮）
│  ├─ test_titlebar.py         # 真实鼠标拖动/最小化/最大化/关闭测试 + Alt+Space 辅助
│  ├─ capture_screenshot.py    # GDI 截图（PNG，标准库）
│  ├─ shot-main.png / shot-dialog.png / shot-alt-space.png
│  ├─ measurements/            # 正式 3 轮数据、滚动基准、标题栏测试日志、默认后端自测日志
│  └─ measurements-rows50k/    # 50,000 行虚拟化对照
└─ REPORT.md                   # 本报告
```

运行命令（PowerShell）：

```powershell
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
Set-Location "D:\Workspace\WuGesture-refactor\prototype\ui-eval\slint-eval"

cargo build --release
.\target\release\slint-eval.exe --self-test
.\target\release\slint-eval.exe --scroll-bench --bench-ms 6000
.\target\release\slint-eval.exe --show-dialog
.\target\release\slint-eval.exe --rows 50000 --self-test

powershell -NoProfile -ExecutionPolicy Bypass -File scripts\probe-self-test.ps1 -Runs 3 -Backend winit-femtovg -OutDir scripts\measurements
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\probe-self-test.ps1 -Runs 1 -Backend winit-femtovg -OutDir scripts\measurements-rows50k -ExtraArgs "--rows","50000"
python scripts\test_titlebar.py target\release\slint-eval.exe
python scripts\capture_screenshot.py target\release\slint-eval.exe scripts\shot-main.png 2500
```

## 6. 偏差、遗留问题与人工验证步骤

### 偏差与注意点

1. **后台态用最小化，不用 `hide()`**：Slint 1.19 桌面端对最后一个窗口调用 `window.hide()` 会结束事件循环（开发首轮实测：`minimize/hide` 后 36 ms 进程即退出，无法停留到 `STATE_A`）。因此自测改为 `set_minimized(true)`；真实托盘/后台驻留若使用隐藏窗口，需要保留一个隐藏守卫窗口或验证 `hide()` 后事件循环是否仍受控。这是低占用托盘类应用必须提前验证的点。
2. **`no-frame` 的 Win32 样式位**：`caption=true/thickframe=true/sysmenu=true` 不代表原生标题栏仍在；winit 通过 `WM_NCCALCSIZE` 自行绘制无边框窗口，截图与鼠标测试均确认无原生边框。判断依据应是截图/DWM 实际效果，而不是样式位。
3. **宿主驱动的列表滚动需显式重绘**：`--scroll-bench` 中仅改绑定 `content-y` 的 `scroll-pos` 时，6 s 只渲染 10 帧；每步 `request_redraw()` 后恢复 ~59 fps。用户滚轮/拖动由 ListView 自身触发，不受此影响，但若将来由后台/代码驱动列表滚动，需显式请求重绘。
4. **标题栏系统菜单/双击**：`Alt+Space` 可用，但标题栏右键菜单、双击最大化没有内建支持；如果设计稿要求，需要自行实现（约几十行 Slint + Win32 桥接或直接调用 `set_maximized`）。
5. **ComboBox 下拉层**：样例仅验证了 ComboBox 的静态渲染与两向绑定，未做展开/选择/键盘导航实测；winit 后端的弹出层绘制在窗口表面内（非原生系统菜单），若下拉列表需要超出无边框窗口边界，需人工验证显示效果。
6. **测量环境**：共享交互式桌面，单显示器；B 档内存 Commit 轮间有约 12 MiB 波动（134.9–147.3 MiB，可能来自 GPU/驱动或堆分配时序），建议以中位数与 Working Set/Private WS 为主；正式 3 轮 CPU 全 0。
7. **首次构建耗时**：release 首编 6 分 05 秒，增量约 1–1.5 分钟；若进入正式重构需把 LTO thin 的迭代成本计入开发节奏。
8. **未验证**：多显示器混合 DPI 迁移、真实中文 IME、NVDA/Narrator、标题栏右键菜单、窗口边缘拖拽 resize（仅声明 `resize-border-width: 6px`，未做鼠标拖边测试）、长期运行内存漂移。

### 建议的人工验证步骤

1. **中文 IME（约 10 分钟）**：在 Win10/11 安装微软拼音或搜狗输入法 → 运行 `target\release\slint-eval.exe` → 点击「手势名称」`LineEdit` 与「备注」`TextEdit`，分别输入拼音并确认：① 候选窗出现在光标附近且跟随；② 组词预编辑（preedit）只显示一次、无残影（重点回归 #5982）；③ 回车/空格提交后文字正确；④ 在 LineEdit/TextEdit/弹层 LineEdit 之间切换焦点后 IME 开/关正常；⑤ 高分屏 125%/150% 下候选窗不偏移。
2. **多显示器混合 DPI（约 10 分钟）**：接第二台不同缩放显示器（如 100% + 150%）→ 将窗口在两屏间拖动、最大/还原、跨屏拖动边缘缩放 → 确认字体不模糊、布局重排、无内容裁切、自绘标题栏按钮位置正确；重复最小化/还原确认无残影。可同时用 `Accessibility Insights for Windows` 查看 UIA 树。
3. **无障碍（约 20 分钟）**：用 NVDA + 讲述人分别跑主界面：Tab 顺序、标题栏按钮名称、LineEdit/TextEdit 文本输入跟踪、列表项朗读与方向键移动、弹层焦点是否被限制/恢复；记录与 #8732、#14965 对应的缺口，决定是否作为发布验收项。
4. **后台驻留行为（约 10 分钟）**：给样例增加隐藏到托盘路径（保留一个隐藏消息窗口或调整事件循环），验证隐藏后 CPU=0、内存不涨、可被全局手势/托盘唤起；确认 `hide()` 事件循环行为在目标版本上的表现。
5. **标题栏细节（约 5 分钟）**：确认产品是否需要标题栏右键系统菜单/双击最大化；若要，加入并测试多屏下的还原位置。
6. **许可与发布路线**：先确定 WuGesture 是 GPLv3 开源还是闭源桌面分发；闭源桌面采用 Royalty-free 2.0 时在「关于」加入 `AboutSlint`（或在下载页放 badge），若为公司/团队发布则向 Slint 官方确认许可方案。

## 7. 可入档摘要

- **完成范围**：Milestone 0.2a Slint 能力与占用评估；在 `prototype/ui-eval/slint-eval/` 用 Slint 1.19.1 默认特性搭建最小样例（无边框自绘标题栏 + 表单 + 1000 行虚拟化 ListView + 内嵌模态弹层），实现 `--self-test` 自动显示/最小化/退出与 `--scroll-bench` 帧摸底，完成五个风险点与许可证逐项调研，并采集 A/B 两档真实占用与静止 CPU 数据。
- **涉及文件或模块**：`Cargo.toml`、`Cargo.lock`、`build.rs`、`src/main.rs`、`ui/app.slint`、`scripts/probe-self-test.ps1`、`scripts/test_titlebar.py`、`scripts/capture_screenshot.py`、`scripts/measurements/*`、`scripts/measurements-rows50k/*`、`REPORT.md`（均在 `prototype/ui-eval/slint-eval/` 下；未改动 docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore 或 C# 代码）。
- **验证证据**：
  - `cargo build --release` 成功；二进制 15,682,560 bytes，SHA-256 `B24DAEB6...D5D7FE2F`；`--self-test` 约 16.9 s 自动退出，默认后端与显式 `SLINT_BACKEND=winit-femtovg` 均通过。
  - 正式 3 轮探针中位数（Windows 10 19045，Ryzen 5 5500U，单屏 1920×1080@125%，共享交互桌面）：**B 档** Working Set 85.8 MiB / Private Working Set 58.1 MiB / Commit 146.7 MiB / 7 线程 / 2,480 句柄 / 静止 CPU **0.000 ms/5 s** / 静止期 0 次渲染；**A 档（最小化）** 85.3 / 57.5 / 126.9 MiB / 7 线程 / 2,484 句柄 / 静止 CPU **0.000 ms/5 s** / 最小化切换 1 帧后 0 次渲染。
  - 50,000 行对照：B 档 84.1 / 56.4 / 144.2 MiB，与 1,000 行同量级，佐证 `ListView` 仅实例化可见行。
  - 滚动基准（3 轮）：356/359/358 帧每 6 s（约 59.3–59.8 fps），渲染回调均值 1.75–1.97 ms，P95 2.96–3.34 ms，最大 5.11–7.72 ms。
  - 标题栏真实鼠标测试 PASS：拖动 (75,30)→(183,75)、最小化、最大化（1920×1080）、还原、关闭退出码 0；Alt+Space 弹出原生系统菜单。
  - DPI：运行时 `dpi_awareness=2`、`pmv2=true`、`dpi=120`、`scale_factor=1.250`、1180×760→1475×950；`SLINT_SCALE_FACTOR=1.5` 时 1770×1140。
  - 风险结论：IME 查证支持（Preedit/Commit/IME 开关/cursor area，winit 0.30.13 含 #5982 修复）但未人工实测；复杂表单/列表、DPI（单屏）、自绘标题栏、许可证可用；无障碍基础支持但存在 #8732、#14965 缺口，需人工验证。
- **偏差与遗留**：Slint 1.19 `window.hide()` 会结束桌面事件循环，自测 A 档改用最小化（后台驻留需额外验证）；`no-frame` 保留 Win32 样式位但无原生边框；标题栏右键/双击无内建行为；滚动基准需显式 `request_redraw`；单显示器未测混合 DPI 迁移；IME、NVDA/Narrator 未人工实测；许可证需按发布模式确认；更早探索轮曾见 B 档偶发 0–125 ms/5 s CPU，正式 3 轮均为 0。
- **下一步**：① 在真实中文 IME 环境人工验证 LineEdit/TextEdit/弹层输入与候选窗；② 双屏混合 DPI 与最小化/还原残影验证；③ NVDA/Narrator + Accessibility Insights 实测并评估缺口；④ 验证托盘隐藏/后台驻留事件循环方案；⑤ 确定 WuGesture 许可与发布路线（GPLv3 / Royalty-free 2.0 + 署名 / 商业）；⑥ 与现有 WPF/WebView2 基线做同口径占用对比，再决定是否进入完整 UI 迁移。
