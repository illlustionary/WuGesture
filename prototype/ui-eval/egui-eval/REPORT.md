# egui / eframe 0.38.1 评估报告（WuGesture 低占用重构 · 阶段 0 / Milestone 0.2b）

> 评估对象：最新稳定版 eframe / egui / egui_extras（`=0.38.1`，crates.io 实测最新）。
> 所有文件仅位于 `prototype/ui-eval/egui-eval/` 下；未改 docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore，未提交 git，未触碰 C# 代码。

## 0. 结论摘要

- **适配度**：样例完整实现了「无边框窗口 + 自绘标题栏（含 8 方向边缘缩放）+ 单行/多行输入框 + 2 个下拉 + 2 个自绘开关 + 滑块 + 弹窗 + 1000 行虚拟化表格」，`cargo build --release` 零警告，`--self-test` 自动运行 17–19 s 后退出码 0、无残留进程。
- **硬伤**：未发现。
- **过关项**：复杂表单/列表（含 1000+ 行虚拟化，实测每帧仅构建 23–24 行）、Per-Monitor V2 DPI 启动即生效（实测 `pmv2=true`、`native_pixels_per_point=1.25`）。
- **部分支持 / 需人工验证**：中文 IME（框架链路齐全，但真机组词/候选窗跟随需人工用微软拼音验证）、自绘标题栏的边缘缩放（框架不内建，样例自行用命中区 + `BeginResize` 实现，拖动手感需人工验证）、无障碍（AccessKit 默认启用，NVDA/讲述人实际朗读需人工验证）。
- **占用**（Release，外部探针，稳定窗中位数）：显示 B 档 Working Set 170.24 MB / Private Working Set 124.12 MB / Private Bytes 377.42 MB；最小化 A 档 170.36 / 124.23 / 378.14 MB（几乎不下降）；A/B 静止约 4.7–4.9 s 的进程 CPU 增量均为 0 ms（Windows 计时粒度 15.625 ms，即 < 1 tick）。内存绝对值偏高，是否满足低占用目标需与 Slint 数据对比后由主代理裁决，本报告不做选型裁决。

## 1. 构建与运行环境

| 项目 | 值 |
| --- | --- |
| 工具链 | `cargo 1.100.1 (3acc79c0c 2026-11-05)` / `rustc 1.100.1 (20ddd0171 2026-11-25)`，`x86_64-pc-windows-msvc` |
| Cargo 包设置 | `edition = "2024"`，`rust-version = "1.95"`，`publish = false` |
| 依赖 | `eframe = "=0.38.1"`（默认 features：`accesskit`、`clipboard`、`default_fonts`、`links`、`system_fonts`、`wgpu`、`winit/default`、`x11`、`wayland`、`web_screen_reader`）；`egui_extras = "=0.38.1"`（`default-features = false`，只用 `TableBuilder`） |
| 解析到的关键版本（Cargo.lock） | egui 0.38.1、eframe 0.38.1、egui_extras 0.38.1、egui-winit 0.38.1、egui-wgpu 0.38.1、winit 0.30.13、wgpu / wgpu-hal 30.0.2、accesskit 0.25.2、accesskit_winit 0.34.3；依赖树共 425 个包 |
| Release 构建配置 | `[profile.release]` 未改任何字段，即 Cargo 默认：`opt-level=3`、`lto=false`、`codegen-units=16`、`panic=unwind`；未 strip |
| 产物 | `target/release/egui-eval.exe`，15,253,504 字节（约 14.55 MiB）；首次构建约 4 分 18 秒，之后增量约 5 秒，最终零警告 |
| 构建命令 | `cargo build --release --manifest-path "D:/Workspace/WuGesture-refactor/prototype/ui-eval/egui-eval/Cargo.toml"` |
| 运行机器 | Windows 10 专业工作站版 10.0.19045；AMD Ryzen 5 5500U（12 逻辑核）；13.8 GB 内存；AMD Radeon 核显；1920x1080 @ 120 DPI（125% 缩放） |
| 渲染后端 | eframe 0.38 默认 wgpu（未强制指定 DX12/Vulkan 后端）；窗口逻辑尺寸 1220x790（物理 1525x988），居中显示 |

## 2. 风险点逐项结论与证据

| # | 风险点 | 结论 | 证据来源 | 说明 |
| --- | --- | --- | --- | --- |
| 1 | 中文 IME | **支持（框架层）；真机观感需人工验证** | egui-winit 0.38.1 源码：`on_ime` 把 `winit::event::Ime::{Preedit, Commit, Enabled, Disabled}` 转 `egui::Event::Ime`；`handle_platform_output` 中 `allow_ime = ime.is_some()` → `set_ime_allowed`、`set_ime_purpose`、按 `pixels_per_point` 缩放 `ime.cursor_rect` 后 `set_ime_cursor_area`；`try_on_ime_processed_keyboard_input` 过滤 `VK_PROCESSKEY`。winit 0.30.13 `platform_impl/windows/ime.rs` 基于 IMM32（`ImmAssociateContextEx` / `ImmSetCompositionWindow` / `ImmSetCandidateWindow` / `ImmGetCompositionStringW`）。winit 0.30.13 changelog：修复 Windows `WM_IME_SETCONTEXT` 的 lParam IME UI 标志屏蔽。实测样例：`IME_ENV imm_enabled=true keyboard_layouts=2` | 样例 `TextEdit::singleline`（规则名称）与 `TextEdit::multiline`（备注）均带中文 hint_text。已知风险（外部 issue，需人工确认）：winit 0.30.x 为旧 IMM32 接口、无 TSF，社区反馈候选窗在滚动时可能不跟随（winit issue #4843），另有「未组词预览/首键不丢字」类历史修复（egui 0.37 起 IME 上下文带 owner + generation）。**结论依据为源码与上游 issue，未做真实输入法按键输入实验** |
| 2 | 复杂表单 / 列表（含 1000+ 行虚拟化） | **支持（已实测）** | egui_extras `TableBody::rows` 源码（`table.rs` 约 1218 行）：由滚动偏移算 `min_row..max_row` 仅对可见行调用 `show_row`，上下以 `add_buffer` 占位；`ScrollArea::show_rows` 同机制。样例实测：首帧 `FIRST_FRAME_OK built_rows=23 total_rows=1000`；B 段 2–7 s `rows_built_min=23 rows_built_max=23`；滚动 bench `built_rows_avg=23.99 built_rows_max=24` | 样例包含单行/多行 `TextEdit`、2 个 `ComboBox::from_id_salt`、2 个自绘开关（直接 `allocate_exact_size` + `interact` + painter，注册 `WidgetInfo::selected(Role::CheckBox, …)`）、`Slider`、`Modal` 弹窗、`TableBuilder` 6 列（固定列 + `Column::remainder`）1000 行。**列表未暴露为表格语义（仅逐行控件），屏幕阅读器体验见第 5 项** |
| 3 | Per-Monitor V2 DPI | **支持（启动即 PMV2，已实测）；跨显示器动态切换需人工验证** | winit 0.30.13 `platform_impl/windows/dpi.rs::become_dpi_aware()`：`EventLoop` 构建时（`EventLoopBuilderExtWindows::with_dpi_aware(true)` 默认）优先调用 `SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)`，失败依次回退 PMV1 → `SetProcessDpiAwareness(PROCESS_PER_MONITOR_DPI_AWARE)` → `SetProcessDPIAware`。实测（无自定义 manifest）：`DPI_AWARENESS pmv2=true pmv1=false system_aware=false unaware=false awareness_level=2 thread_dpi_ctx=0x22`；`DISPLAY native_pixels_per_point=Some(1.25) egui_pixels_per_point=1.250 zoom_factor=1.000 logical_rect=1220.0x790.4`。egui-winit 的 `pixels_per_point = ctx.zoom_factor() * window.scale_factor()`，`ScaleFactorChanged` 时更新 `native_pixels_per_point` 并请求重绘；egui 按 `pixels_per_point` 放大字体与 tessellation；`system_fonts` 默认开启（`NativeOptions::system_font_fallback` 默认 true） | 本机仅单显示器 1920x1080@125%，**跨屏拖动/运行中改缩放比例的动态重排与字体清晰度未实测**。微软文档建议 manifest 声明 DPI 感知作为首选，但 winit 在运行时 API 已使 PMV2 生效（本机实测）；若需严格声明式可另加 application manifest（不冲突） |
| 4 | 自绘标题栏 | **部分支持（组件齐全；边缘缩放需自实现；交互需人工验证）** | egui `ViewportBuilder::with_decorations(false)`、`with_resizable`、`with_min_inner_size`；`ViewportCommand::{StartDrag, BeginResize(ResizeDirection), Maximized(bool), Minimized(bool), Close}`；winit 0.30.13 `Window::drag_window()` → `handle_os_dragging(HTCAPTION)`（`PostMessageW(WM_NCLBUTTONDOWN, HTCAPTION, …)`），`drag_resize_window(dir)` → `HTLEFT/HTRIGHT/…`；未装饰窗口 `WM_NCCALCSIZE` 将客户区扩为整窗。官方 `examples/custom_window_frame` 只演示标题栏拖动（`interact(title_bar_rect, …, Sense::click_and_drag())` + `drag_started_by(Primary)` → `StartDrag`）、双击 `double_clicked()` → `Maximized(!is_maximized)` 和三按钮，**没有边缘缩放**；winit issue #4188 反映历史上未装饰窗口缩放存在问题（Win10/11 边框计算差异） | 样例 `title_bar_ui`（`main.rs:732`）：自绘标题/徽标 + 拖动区（`Id::unique`，避开右侧按钮）、双击最大化/还原、最小/最大化/关闭三个自绘按钮（`caption_button`，`main.rs:834`，注册 `WidgetInfo::labeled(Role::Button, …)`）；`resize_grips`（`main.rs:886`）：4 条 5px 边条 + 4 个 10px 角块，`on_hover_cursor` 提示光标，`drag_started_by(Primary)` → `BeginResize(dir)`，最大化时与过小窗口不注册。**拖动、缩放、双击最大化、按钮点击均为代码级验证，未做人工鼠标操作验证** |
| 5 | 无障碍 | **部分支持（框架默认启用 AccessKit；Windows 屏幕阅读器实际可用性需人工验证）** | eframe 0.38.1 `Cargo.toml` 默认 features 含 `accesskit` → `egui-winit/accesskit`；`cargo tree -e features -i accesskit_winit` 证实 accesskit_winit 0.34.3 在本次 Release 依赖树中；egui `docs/accessibility.md`：eframe 默认启用 AccessKit，Windows/macOS 已有原生可访问性实现，且仅当屏幕阅读器请求（`accesskit_winit` 的 `InitialTreeRequested`）时才按需构建节点树；内置按钮/复选框/下拉/文本编辑/窗口自动注册角色与名称；自定义控件需 `Response::widget_info(…)`、标签用 `labelled_by` | 样例自绘标题栏按钮调用 `WidgetInfo::labeled(Role::Button, enabled, label)`，自绘开关调用 `WidgetInfo::selected(Role::CheckBox, enabled, checked, label)`；标准控件由 egui 自动处理。已知风险（外部实践/issue）：第三方测试 egui + NVDA 存在自定义控件被读成 "unknown"、Tab 顺序含不可交互项、表格/列表未暴露为高层语义控件等反馈；AccessKit 按需更新，需配合屏幕阅读器实测。**未安装/运行 NVDA 或讲述人做实际朗读验证** |
| 6 | 许可证 | **兼容（MIT OR Apache-2.0）** | 各 crate 的 `Cargo.toml` `license` 字段：eframe 0.38.1 / egui 0.38.1 / egui_extras 0.38.1 / egui-winit 0.38.1 / egui-wgpu 0.38.1 / wgpu 30.0.2 / wgpu-hal 30.0.2 / accesskit 0.25.2 / arboard 3.7.0 / webbrowser 1.2.8 均为 `MIT OR Apache-2.0`；winit 0.30.13、accesskit_winit 0.34.3 为 `Apache-2.0` | egui 默认字体（Ubuntu / Noto 等）为 OFL 等许可，随 `default_fonts` / `system_fonts` 引入。**425 个传递依赖仅核对了直接关键依赖，正式引入前需用 `cargo-license` / `cargo-deny` 生成 SBOM 复核**（Apache-2.0 需保留 NOTICE/LICENSE） |

## 3. 占用与帧率实测

### 3.1 测量条件与探针

- 由外部 PowerShell 5.1 探针 `probe.ps1` 启动 `target/release/egui-eval.exe --self-test` / `--scroll-bench`，重定向 stdout/stderr 并按到达时间打时间戳；**不向目标进程注入任何采样代码**。
- 采样分两路：
  1. 每 200 ms 调用 `[System.Diagnostics.Process]::GetProcessById` 读 `WorkingSet64`（Working Set）、`PrivateMemorySize64`（Private Bytes / Commit）、`Threads.Count`、`HandleCount`、`TotalProcessorTime`；
  2. 并发 `typeperf.exe "\Process(egui-eval)\Working Set - Private" -si 1`（1 Hz）读 Private Working Set（WMI `Win32_PerfRawData` 单次约 0.5 s，会阻塞 stdout 标记对齐，故未用）。
- 稳定窗：`[标记到达时刻 + 2 s, + 7 s]`（约 5 s），取窗内样本**中位数**；CPU 增量为窗内首末样本 `TotalProcessorTime` 之差（实际跨度见下表，4.69–4.91 s，因 200 ms 采样边界）。Windows 进程 CPU 时间记账粒度为 15.625 ms，故 **0 ms 表示 < 1 个 tick**，并非绝对零指令。
- 自测时间线：首帧打印 `STATE_B`（t=0）→ 0.35 s 自动打开弹窗、1.10 s 关闭 → 2.0–7.0 s 为 B 稳定窗 → 8.0 s 发送 `ViewportCommand::Minimized(true)` → 约 20 ms 后 `App::logic` 观测到 `minimized=Some(true) visible=Some(false)` 并打印 `STATE_A` → 其后 2.0–7.0 s 为 A 稳定窗 → 7.9 s 发送 `Close` 自动退出（另有 75 s 看门狗线程，超时打印 `WATCHDOG_TIMEOUT` 并 `exit(99)`，本次未触发）。
- **输入隔离**：自动化模式启动时 `SetCursorPos(0,0)` 把鼠标停到屏幕左上角，且窗口 `NativeOptions::centered = true` 居中（eframe 0.38 默认 `centered: false`），避免悬停触发的 tooltip/滚动条高亮重绘污染静止测量。`POINTER_STATE has_pointer=false hover_pos=None` 证实采样时指针不在窗口上。该操作会把用户鼠标移到左上角一次（仅 `--self-test` / `--scroll-bench`）。
- **心跳说明**：egui/eframe 是按需重绘；自动化模式由样例自带的 1 Hz 节拍器（`main.rs:651` 附近，`Context::request_repaint_after`，相位偏移 0.75 s）驱动唤醒，所以 B 稳定窗内出现 5 次 UI pass、A 稳定窗内出现 5 次 `App::logic` 调用。应用本身在交互模式下不调用 `request_repaint*`；若没有该节拍器与外部输入，空闲时不会产生任何帧。
- 环境为共享的交互式桌面会话（有其他 GUI 程序在运行，但进程级 Working Set / Private Bytes 不含其他进程；CPU 时间仅统计本进程，其他进程不改变其数值，只可能影响调度时延）。GPU 显存/共享显存未计入上述进程内存指标。
- 数据剔除：8 次 `--self-test` 探针中有 5 次（`results/self-test-probe-noisy2..6.json`）B 段出现额外帧（`b_stable_ui_frames_2s_7s` 为 8/8/37/98 等，`ui_frames_total` 60–151），由发往本窗口的外部键盘/鼠标事件触发 egui 立即重绘（`B_PHASE_REPAINT_CAUSES` 中 `context.rs:591` 即 `InputState::wants_repaint_after` 的 `!events.is_empty()` 分支，偶见 `tooltip.rs:317`），B 窗 CPU 增量在 noisy2/3/4 升至 265.62 / 93.75 / 375 ms（noisy5/6 仍为 0 ms）。这类运行被排除在统计之外，仅保留作证据；下表为 3 次干净运行（B 稳定窗仅 5 次心跳帧：`main.rs:615` 为弹窗期间 20 ms 定时、`main.rs:601` 弹窗首次唤醒、`main.rs:651` 心跳）。

### 3.2 A/B 两档内存与静止 CPU（`--self-test`，3 次干净运行）

| 运行 | 档位 | Working Set (MB) | Private Working Set (MB) | Private Bytes / Commit (MB) | 线程 | 句柄 | 窗内 CPU 增量 / 实际跨度 | 窗内样本数（快采 / typeperf） |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| clean1 | B（显示） | 170.24 | 124.12 | 377.42 | 11 | 2783 | 0 ms / 4.906 s | 25 / 5 |
| clean1 | A（最小化） | 170.36 | 124.23 | 378.14 | 10 | 2777 | 0 ms / 4.773 s | 24 / 5 |
| clean2 | B（显示） | 174.38 | 128.27 | 381.73 | 11 | 2783 | 0 ms / 4.811 s | 24 / 5 |
| clean2 | A（最小化） | 174.39 | 128.27 | 382.46 | 10 | 2777 | 0 ms / 4.692 s | 23 / 5 |
| clean3 | B（显示） | 169.27 | 123.14 | 376.47 | 11 | 2783 | 15.62 ms / 4.816 s | 24 / 5 |
| clean3 | A（最小化） | 169.27 | 123.13 | 377.20 | 10 | 2777 | 0 ms / 4.867 s | 24 / 4 |
| **中位数** | **B（显示）** | **170.24** | **124.12** | **377.42** | **11** | **2783** | **0 ms（0 / 0 / 15.62）** | — |
| **中位数** | **A（最小化）** | **170.36** | **124.23** | **378.14** | **10** | **2777** | **0 ms（0 / 0 / 0）** | — |

要点：

- **最小化后占用几乎不降**：WS +0.12 MB、Private WS +0.11 MB、Private Bytes +0.72 MB；线程 11 → 10，句柄 2783 → 2777。DWM/wgpu 交换链与 GPU 驱动资源不会因最小化释放，若产品依赖「最小化/托盘后释放内存」，egui+wgpu 不能自动满足（需自行销毁渲染目标/重启渲染器，未验证）。
- **静止 CPU 可忽略**：B、A 窗内约 4.7–4.9 s 的 CPU 增量最多 1 个记账 tick（15.62 ms，来自 5 次心跳帧），多数为 0 ms。空闲且无输入时的 CPU 占用可视为≈0；A 段 5 次 `App::logic` 调用也没有带来可测 CPU 增量。
- 运行间内存波动 ±5 MB（169–180 MB，WS 与 Private WS 同向变化），来自系统工作集修剪/后台活动；干净运行 Private Bytes 稳定在 376–387 MB。
- 一次性参考：稳定窗首个采样点（进程启动后约 3–4.8 s）的累计进程 CPU 时间为 clean1 1421.9 ms、clean2 843.8 ms、clean3 921.9 ms（含启动阶段 wgpu 初始化/着色器等成本与约 2 s 的空闲心跳，并非精确首帧值）；首帧打印 `logical_rect=1220.0x790.4`、`native_pixels_per_point=Some(1.25)`。

### 3.3 按需重绘与隐藏/最小化是否停止绘制（`--self-test` 实测）

| 观测项 | 实测值 | 结论 |
| --- | --- | --- |
| 最小化请求 → 进入 A 档 | `MINIMIZE_REQUEST t_ms=8001` → `STATE_A t_ms_since_minimize_request=18.7~24.0 ms`，`minimized=Some(true) visible=Some(false)` | winit 最小化事件被 egui/eframe 及时感知 |
| A 段 UI pass / 绘制 | `A_END a_duration_ms≈7900`，`ui_frames_in_A=0`，`total_ui_frames` 在 A 段不增长；`rows_built_min/max=23/23` 不变 | eframe 0.38 在最小化时走 `App::logic` 路径（`update_logic_only` + `sleep_if_invisible_or_minimized`，内部 10 ms 休眠，源码注释引用 egui issue #7776「Windows invisible window uses up all CPU」），**不跑 egui pass、不生成表格行、不绘制** |
| A 段 logic 调用 | 稳定窗 2–7 s `a_stable_logic_calls_2s_7s=5`（1 Hz 心跳，每次 1 次 `App::logic`） | 最小化期间仅保留轻量逻辑回调，唤醒频率完全由定时器/事件决定 |
| B 段稳定窗 UI pass | `b_stable_ui_frames_2s_7s=5`（全部来自 1 Hz 心跳；`B_PHASE_REPAINT_CAUSES` 仅心跳 `main.rs:651` + 启动/弹窗瞬态） | 无动画、无输入时 egui 不会自转；弹窗开关（`egui::Modal`）与标题栏均为按需绘制 |
| 外部输入到达 | 有键鼠事件发往窗口的运行（noisy2..6）：立即重绘 `context.rs:591`，B 窗帧数 8–98，CPU 增量 93.75–375 ms | 输入驱动重绘正常；空闲成本仅在交互时出现，且随事件停止而消失 |

补充：本次 A 档用的是**最小化**（`ViewportCommand::Minimized(true)`）；若产品采用「隐藏到托盘」（`ViewportCommand::Visible(false)`），源码上 `egui_winit::update_viewport_info` 不设置 `occluded`，`ViewportInfo::visible()` 此时为 `None`，eframe 的 `is_visible = visible().unwrap_or(true)` 仍为 true，隐藏窗口不保证进入 logic-only 省电路径（Windows 不再发 `RedrawRequested`，但若有定时重绘仍可能离屏渲染）。**该场景未实测，列为遗留验证项。**

### 3.4 1000 行虚拟化滚动帧耗时（`--scroll-bench`，3 次运行）

测量方式：窗口显示、无鼠标悬停；预热 30 帧后连续 300 帧，每帧 `ctx.request_repaint()` 并 `TableBuilder::scroll_to_row(target)` 以每次 23 行的步长跳动，统计 `App::ui` 入口到出口的耗时（egui 布局 + 提交；不含 present）以及相邻 UI pass 间隔；进程级 CPU 由探针在同一 `BENCH_START..BENCH_END` 窗内估算。

| 运行 | Working Set (MB) | Private Working Set (MB) | Private Bytes (MB) | 线程 / 句柄 | 300 帧总历时 | 平均周期 | `App::ui` 中位数 | `App::ui` p95 | `App::ui` 最大 | UI 间隔中位 / p95 | 每帧构建行数 平均 / 最大 | 进程 CPU 估算 / 帧 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| clean1 | 170.39 | 124.45 | 378.35 | 9 / 2780 | 4984.6 ms | 16.62 ms | 1.668 ms | 2.247 ms | 3.403 ms | 16.67 / 18.16 ms | 23.99 / 24 | 4.41 ms（总 1322 ms） |
| clean2 | 171.14 | 125.35 | 379.17 | 9 / 2780 | 4983.5 ms | 16.61 ms | 2.014 ms | 2.631 ms | 3.959 ms | 16.67 / 18.24 ms | 23.99 / 24 | 4.96 ms（总 1487 ms） |
| clean3 | 171.18 | 125.43 | 378.67 | 9 / 2780 | 4981.7 ms | 16.61 ms | 1.966 ms | 2.456 ms | 3.360 ms | 16.66 / 18.12 ms | 23.99 / 24 | 4.36 ms（总 1308 ms） |
| **中位数** | **171.14** | **125.35** | **378.67** | **9 / 2780** | **4983.5 ms** | **16.61 ms** | **1.966 ms** | **2.456 ms** | **3.403 ms** | **16.66 / 18.16 ms** | **23.99 / 24** | **4.41 ms** |

- 300 帧 / 4.98 s ≈ 60.2 fps，周期贴合 60 Hz 刷新（16.61 ms），且 `App::ui` 单帧仅约 2 ms、进程 CPU 约 4.4 ms/帧，说明滚动期间受垂直同步/事件循环节奏限制，并非 CPU 打满；`TableBuilder::scroll_to_row` 的跳转动画被 `animate_scrolling(false)` 关闭，实测每帧仅重建可见的 23–24 行（1000 行中）。
- 进程 CPU 估算含 `App::ui` 之外的 tessellation、wgpu 提交与呈现，高于 `App::ui` 耗时（4.4 vs 2.0 ms）。

## 4. 文件清单与运行方式

```
prototype/ui-eval/egui-eval/
├─ Cargo.toml                      # 依赖 =0.38.1、默认 release 配置说明
├─ Cargo.lock                      # 锁定依赖（winit 0.30.13、wgpu 30.0.2 等，425 包）
├─ src/main.rs                     # 样例全部代码（约 1400 行）
├─ probe.ps1                       # 外部探针（PowerShell 5.1 兼容，无 Add-Type）
├─ REPORT.md                       # 本报告
├─ results/
│  ├─ self-test-probe-clean1..3.json        # 3 次干净运行完整数据
│  ├─ self-test-probe-noisy2..6.json        # 含外部输入噪声的运行（保留作证据）
│  ├─ scroll-bench-probe-clean1..3.json     # 3 次滚动 bench 数据
│  └─ self-test-probe.json / scroll-bench-probe.json   # 最近一次运行（同名覆盖）
├─ logs/
│  ├─ build-release.log            # 首次构建日志（4m18s）
│  ├─ self-test-clean1..3.stdout.log、scroll-bench-clean1..3.stdout.log   # 带探针时间戳的 stdout
│  └─ self-test-privatews.csv、scroll-bench-privatews.csv                # typeperf 原始采样
└─ target/release/egui-eval.exe    # Release 产物（cargo 生成，未入库）
```

运行命令（在 `D:/Workspace/WuGesture-refactor/prototype/ui-eval/egui-eval` 下；若默认 PATH 无 cargo，先在 PowerShell 里 `$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"`）：

```powershell
# 构建
cargo build --release --manifest-path "D:/Workspace/WuGesture-refactor/prototype/ui-eval/egui-eval/Cargo.toml"

# 交互样例（手动体验：标题栏拖动/双击最大化/边缘缩放、输入法、弹窗、滚动列表、Tab 顺序）
.\target\release\egui-eval.exe

# 自动自测：STATE_B（显示 8 s，0.35–1.10 s 自动弹窗）→ 最小化 → STATE_A（8 s）→ 自动退出，看门狗 75 s
.\target\release\egui-eval.exe --self-test

# 滚动 bench：预热 30 帧 + 300 帧 / 300 次 scroll_to_row，自动退出，看门狗 50 s
.\target\release\egui-eval.exe --scroll-bench

# 外部探针（释放鼠标到 (0,0)、窗口居中、并发 typeperf 采样；约 17 s + 7 s）
powershell -NoProfile -ExecutionPolicy Bypass -File .\probe.ps1 -Mode all
# 仅重跑自测： -Mode self-test ；仅重跑 bench： -Mode scroll-bench
```

补充说明：`probe.ps1` 会覆盖 `results\self-test-probe.json` / `results\scroll-bench-probe.json`，若需保留请复制为 `*-clean$n.json`。探针在目标进程退出后用 `HasExited` 及 `Kill` 兜底，实测每次运行后 `Get-Process -Name egui-eval` 为 0。

样例要点（`src/main.rs`）：`win_diag` 模块（第 90 行）在首帧输出 `DPI_AWARENESS` 与 `IME_ENV`；`EguiEvalApp::logic`（第 453 行）只在最小化/隐藏阶段运行；`EguiEvalApp::ui`（第 534 行）承载自测时间线与 bench；`title_bar_ui`（732）/ `caption_button`（834）/ `resize_grips`（886）/ `form_panel`（974）/ `toggle_switch`（1104）/ `list_panel`（1150）/ `show_modal_if_open`（1269）。

## 5. 偏差、遗留与人工验证步骤

### 5.1 偏差与说明

1. **自测节拍器**：为在按需重绘模型下获得可计数的稳定窗样本，自测模式使用 1 Hz 心跳（0.75 s 相位偏移）驱动 5 次唤醒；这是测量脚手架，不是应用行为；交互模式无任何定时重绘。因此 B/A 稳定窗的 CPU 增量代表「每秒 1 次唤醒」下的近似空闲值，真实零唤醒时更低。
2. **输入噪声与剔除**：共享桌面会话中外部键鼠事件会唤醒窗口（`context.rs:591` 立即重绘），8 次自测探针中 5 次出现该噪声并被剔除（保留在 `results/*-noisy*.json`）。统计基于 3 次干净运行（B 稳定窗 = 5 帧）。
3. **鼠标停靠**：自动化模式将系统鼠标移到 (0,0) 且窗口强制居中（`centered: true`）；否则 eframe 默认窗口位置/鼠标悬停会触发 tooltip 与滚动条悬停高亮重绘，导致帧数与 CPU 失真。
4. **CPU 记账粒度**：0 ms 是「< 15.625 ms / 约 5 s」；滚动 bench 的进程 CPU 估算含 tessellation + 呈现，分辨率同为 15.625 ms 的倍数。
5. **A 档用最小化**，未测 `Visible(false)` 隐藏到托盘；A 段实际历时 7.9 s（`PHASE_A_MINIMIZED_SECS - 0.1`），略短于 8.0 s。
6. **未做真实人工交互**：输入法组词、鼠标拖动/缩放/双击最大化、屏幕阅读器朗读、跨显示器 DPI 切换、界面目视瑕疵均未验证；样例为深色 MD3 风格自绘外观，未与现有 WuGesture 皮肤做像素级对齐。
7. **键鼠测试的输入法/无障碍结论基于源码与上游 issue**，未在真机按下候选键，也没有运行 NVDA/讲述人；没有伪造任何实测结论。
8. **未测试 glow 渲染后端**（eframe 默认 wgpu）；若内存目标更严，可另建 `--no-default-features --features glow,...` 对比构建，预计显存/提交量可能不同，但未验证，不臆测数值。
9. **未修改** `docs/` 阶段计划执行记录（按硬约束不允许改）；本报告与 `可入档摘要` 供主代理入档。

### 5.2 人工验证步骤（建议按顺序）

1. **中文 IME**：`.\target\release\egui-eval.exe` → 点击「规则名称」单行框、切到微软拼音 → 输入长句，观察组词下划线/预编辑文本位置、候选窗是否跟随光标、翻页与选词是否丢首键、回车/空格提交后内容是否正确；再在「备注」多行框重复；滚动右侧列表时观察候选窗是否漂移（winit issue #4843）。记录输入法版本（微软拼音 / 搜狗等）。
2. **自绘标题栏**：按住标题空白区拖动窗口（应移动，不选中文本）；双击标题空白区最大化/还原；点击最小化/最大化/关闭三个自绘按钮；拖动四条边与四个角缩放（确认光标形状、最小尺寸 1000x680 生效、最大化时不可缩放）；按 Alt+Space / Win+方向键等系统快捷键对照是否可用。
3. **DPI**：若有第二台不同缩放显示器（如 100% / 150%），把窗口拖过去，确认文字/线条清晰度、布局重排、窗口大小换算与 `DISPLAY` 中 `native_pixels_per_point` 变化（可看控制台）；再在「设置 → 显示 → 缩放」在线切换 125% ↔ 150% 观察是否即时重排。
4. **无障碍**：安装/启动 NVDA 或 Windows 讲述人 → 启动样例 → 用 Tab 遍历，确认单行/多行输入框、下拉、开关、滑块、按钮、表格列可被朗读且名称正确（特别检查自绘开关读作「复选框」、标题栏三按钮读作「最小化/最大化/关闭」）；打开弹窗确认焦点陷阱与 Esc 关闭；记录被读成 "unknown"/无名称的控件。
5. **托盘隐藏（可选）**：若决定使用隐藏而非最小化，另测 `ViewportCommand::Visible(false)` 后 `App::ui`/`App::logic` 调用频率与内存是否变化（当前样例只实现了最小化路径）。
6. **占用复测**：关闭无关程序，重新运行 `probe.ps1 -Mode all`，确认 B 稳定窗 `b_stable_ui_frames_2s_7s=5` 且 `results` 中 CPU 增量为 0–15.62 ms；若 >1 个 tick，检查 `B_PHASE_REPAINT_CAUSES` 是否混入外部事件。

### 5.3 与 Slint 的客观差异（仅列事实，不做裁决）

- 本次未读取/复跑 `prototype/ui-eval/slint-eval/` 的数据，**以下不构成对比结论**；两框架的内存、CPU、二进制体积、许可证与 UI 能力需由主代理将本报告与 Slint 评估并排核对。
- egui 侧可确认的事实：默认渲染后端 wgpu（GPU 驱动/交换链导致即使最小化后 WS 仍约 170 MB、Commit 约 377–387 MB）；Release exe 15.25 MB；依赖树 425 个 crate；MIT OR Apache-2.0（winit/accesskit_winit 为 Apache-2.0）；1000 行列表每帧仅布局 23–24 行、`App::ui` 中位数约 2 ms、60 fps 呈现下进程 CPU 约 4.4 ms/帧；IME 为 winit 的 IMM32 实现（非 TSF）；边缘缩放与无障碍语义需应用自行补齐；AccessKit 默认启用。
- 是否存在「硬伤」需结合 Slint 实测与产品占用预算判断：本报告仅能证明 egui 在功能覆盖上无硬伤、空闲 CPU 近零、但常驻内存绝对值较高且最小化不下降。

## 6. 可入档摘要

- **完成范围**：Milestone 0.2b「egui 界面框架评估」全部完成——eframe/egui/egui_extras 0.38.1 最小样例（无边框窗口 + 自绘标题栏与 8 方向缩放 + 表单：单行/多行输入、2 个 ComboBox、2 个自绘开关、Slider、按钮、Modal 弹窗 + 1000 行虚拟化表格）、`--self-test`（STATE_B 8 s → 最小化 → STATE_A 8 s → 自动退出，75 s 看门狗，无残留）、`--scroll-bench`（300 帧滚动基准）、外部探针 `probe.ps1`、五风险点 + 许可证结论、3 次干净自测 + 3 次 bench 实测数据。
- **涉及文件或模块**：新增 `prototype/ui-eval/egui-eval/` 下 `Cargo.toml`、`Cargo.lock`、`src/main.rs`、`probe.ps1`、`REPORT.md`、`results/*.json`、`logs/*`；未修改 `docs/`、`AGENTS.md`、`PROJECT_STRUCTURE.md`、`.gitignore` 或任何 C# 文件；未 git commit。
- **验证证据（命令与结果、实测数值）**：
  - `cargo build --release --manifest-path "D:/Workspace/WuGesture-refactor/prototype/ui-eval/egui-eval/Cargo.toml"` → `Finished release profile [optimized] target(s) in ...`，退出码 0，最终零警告；exe 15,253,504 字节；rustc/cargo 1.100.1，默认 release 配置（opt-level=3、lto=false、codegen-units=16、panic=unwind）。
  - `egui-eval.exe --self-test` 3 次干净运行（经 `probe.ps1`）：`exit_code=0`、`timed_out=false`、无残留进程；`STATE_B`（t=0）→ `MODAL_OPENED t≈351 ms` → `MODAL_CLOSED t≈1103 ms` → `MINIMIZE_REQUEST t_ms≈8001, ui_frames_total=53–58, b_stable_ui_frames_2s_7s=5, rows_built_min/max=23/23` → `STATE_A t_ms_since_minimize_request≈19–24 ms, minimized=Some(true), visible=Some(false)` → `A_END a_duration_ms≈7900, ui_frames_in_A=0, a_stable_logic_calls_2s_7s=5`。B 档（稳定窗 2–7 s 中位数）：Working Set 170.24 MB、Private Working Set 124.12 MB、Private Bytes 377.42 MB、线程 11、句柄 2783、CPU 增量 0 ms / 4.69–4.91 s（三次为 0/0/15.62 ms）；A 档：170.36 / 124.23 / 378.14 MB、线程 10、句柄 2777、CPU 增量 0 ms（三次全 0）。`DPI_AWARENESS pmv2=true … awareness_level=2`；`IME_ENV imm_enabled=true keyboard_layouts=2`；`DISPLAY native_pixels_per_point=Some(1.25) egui_pixels_per_point=1.250 logical_rect=1220.0x790.4`。
  - `egui-eval.exe --scroll-bench` 3 次：300 帧 / 4981.7–4984.6 ms（平均周期 16.61–16.62 ms ≈ 60.2 fps），`App::ui` 中位数 1.668 / 2.014 / 1.966 ms（p95 2.247–2.631 ms，max 3.403–3.959 ms），UI 间隔中位数 16.66–16.67 ms，每帧构建 23.99（最大 24）/ 1000 行，进程 CPU 4.36–4.96 ms/帧（中位 4.41）；内存 WS 170.39–171.18 MB、Private WS 124.45–125.43 MB、Private Bytes 378.35–379.17 MB、线程 9、句柄 2780。
  - 噪声运行 5 次（`*-noisy*.json`）：外部键鼠事件 → `context.rs:591` 立即重绘，B 窗帧数 8–98、CPU 增量最高 375 ms；已剔除并留证。
  - 交互模式冒烟：进程存活、`MainWindowTitle=[WuGesture · egui 评估样例]`、`Responding=True`、WS 168.64 MB（4 s 时），手动关闭后无残留。
- **偏差与遗留**：自测用 1 Hz 测量心跳；自动模式把鼠标停靠 (0,0) 且窗口居中；A 档实测最小化（未测 `Visible(false)` 托盘隐藏是否进入 logic-only 路径）；0 ms 为 <15.625 ms 量化上界；未做人工 IME 组词、鼠标拖动/缩放/双击最大化、NVDA/讲述人、跨显示器 DPI 实测；未测 glow 后端；425 个传递依赖许可证未逐一复核。
- **下一步**：① 人工执行 §5.2 五项验证（IME、标题栏交互、跨屏 DPI、NVDA/讲述人、托盘隐藏）；② 主代理将本报告与 Slint 评估数据并排对比，形成框架选型结论；③ 若选 egui：评估补 application manifest（PMv2 声明）、glow 后端内存对比、托盘隐藏后休眠策略、自绘控件 AccessKit 语义补全与表格高层语义封装、许可证 SBOM 复核；④ 将本摘要写入 `docs/design/低占用重构分阶段计划.md` 执行记录（由主代理执行）。
