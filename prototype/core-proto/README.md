# WuGesture 核心原型（Milestone 0.1 / 阶段 0 技术验证）

Rust + `windows` crate 的最小原型，用来验证低占用重构路线上的三个高风险点：

1. 独立线程的全局低级鼠标钩子 `SetWindowsHookExW(WH_MOUSE_LL, ...)` 的回调耗时与端到端延迟；
2. 8 方向手势识别（起止阈值 + 换向阈值 + 同向合并）；
3. Per-Monitor V2 下的分层窗口轨迹覆盖层（`WS_POPUP | WS_VISIBLE` + 全套扩展样式）与“按需帧调度”（空闲 0 帧、隐藏 0 绘制）。

> 仅原型验证，不是产品代码：没有配置、规则匹配、动作执行、托盘、持久化；不读取也不写注册表。
> 依赖刻意固定在 `windows = "0.58.0"`（crates.io 当前已有 0.101.0），以匹配已验证的 API 写法。

## 构建

```powershell
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
Set-Location D:\Workspace\WuGesture-refactor\prototype\core-proto
cargo build --release
```

Release 配置（`Cargo.toml`）：`opt-level = "s"`、`lto = true`、`codegen-units = 1`、`panic = "abort"`、`strip = "symbols"`。
产物：`target/release/wu-gesture-core-proto.exe`（原型）与 `target/release/console-shell.exe`（最小控制台空壳基线）。
`target/` 为构建产物，不应提交；`evidence/` 为最终实测日志。

## 运行

```powershell
# 完整自测（默认 STATE_A / STATE_B 各停留 8 秒，最终空闲 2 秒；约 22–26 秒）
.\target\release\wu-gesture-core-proto.exe --self-test

# 快速冒烟（缩短停留/空闲窗口）
.\target\release\wu-gesture-core-proto.exe --self-test --hold-ms 200 --idle-ms 200

# 手工交互：默认右键拖动，55 秒后自动退出（紧急看门狗 75 秒）
.\target\release\wu-gesture-core-proto.exe --button right --seconds 55
```

主要参数：`--button right|left|middle`、`--start-px`（默认 12）、`--turn-px`（默认 28）、`--hold-ms`（默认 8000，上限 20000）、`--idle-ms`（默认 2000）、`--seconds`（交互模式，5..=70）。完整帮助见 `--help`。

方向命名（屏幕坐标，+x 向右、+y 向下）：

| 代码 | 方向 | 扇区（度，从 +x 顺时针） |
|---|---|---|
| `R` | 右 | -22.5 .. 22.5 |
| `DR` | 右下 | 22.5 .. 67.5 |
| `D` | 下 | 67.5 .. 112.5 |
| `DL` | 左下 | 112.5 .. 157.5 |
| `L` | 左 | 157.5 .. 180 / -180 .. -157.5 |
| `UL` | 左上 | -157.5 .. -112.5 |
| `U` | 上 | -112.5 .. -67.5 |
| `UR` | 右上 | -67.5 .. -22.5 |

## 线程与模块

| 线程 / 模块 | 职责 |
|---|---|
| 主线程（`main.rs` / `overlay.rs`） | UI 线程：创建隐藏的分层窗口、消息循环、`WM_TIMER` 按需绘制、`UpdateLayeredWindow`、退出清理 |
| `wu-hook`（`hook.rs`） | 安装 `WH_MOUSE_LL` 并运行自己的 `GetMessageW` 循环；回调只做 QPC、过滤、写入无锁 SPSC 环形缓冲、`PostMessageW(WM_APP_EVENT)`、延迟配对与吞掉合成事件 |
| `wu-selftest`（`selftest.rs`） | 仅 `--self-test`：合成输入、等待回调、统计分位、读取帧计数、等待淡出、打印 `STATE_A` / `STATE_B` 标记 |
| `wu-watchdog`（`main.rs`） | 75 秒硬预算：先投递 `WM_APP_WATCHDOG` 让 UI 线程清理退出，3 秒宽限后仍未退出则 `process::exit(3)` |
| `gesture.rs` | 纯逻辑 8 方向状态机（附带 6 个单元测试：`cargo test --bin wu-gesture-core-proto gesture::tests`） |
| `shared.rs` | 原子量、SPSC 环形缓冲（容量 8192）、QPC 封装 |

### 钩子回调

- `code < 0` 直接 `CallNextHookEx`；否则在入口取 QPC。
- 只处理 `WM_MOUSEMOVE` 与所配置按键的 `down/up`；其余鼠标消息仅 `CallNextHookEx`。
- 事件以 `(kind, x, y)` 拷贝进 SPSC 环，并 `PostMessageW(ui_hwnd, WM_APP_EVENT)` 唤醒 UI 线程。
- 回调自身耗时：入口 QPC → 完成入环 + `PostMessageW` 后的 QPC（不含 `CallNextHookEx`；合成事件直接 `return 1`）。
- `--self-test` 的所有 `SendInput` 事件带 `dwExtraInfo = 0x57470001`（`MAGIC`）。回调对带 `MAGIC` 的按键/移动返回 `1` 吞掉，避免自动拖拽在桌面上弹出右键菜单或拖拽应用内容；真实鼠标事件照常 `CallNextHookEx`。
- 合成移动被吞掉后不会真正移动系统光标，因此自测在按下前用 `SetCursorPos` 把光标放到起点；自测结束由 `CursorGuard` 恢复原光标位置。

### 手势识别（`gesture.rs`）

1. 按下时记录起点；指针离起点不足 `start_px` 不开始。
2. 离起点达到 `turn_px` 时按 8 扇区量化并建立当前方向。
3. 已建立方向后，若最新微步仍落在当前扇区，锚点前移到最新点（使拐角锚点落在真实拐角，避免上一段残余位移把 R→D 误判为 R→DR）。
4. 微步偏离当前扇区时锚点冻结；当偏离弦长达到 `turn_px` 后量化：
   - 仍等于当前方向 → 视为抖动，锚点前移到当前点；
   - 不同方向 → 提交旧方向、以新方向开始新段（连续同向自然合并为一段）。
5. 松开时提交当前方向（与上一段相同则不重复追加）。

语义是“位移阈值 + 迟滞”，不是 $1/★ 模板匹配；仅用于路线验证。

### 覆盖层与按需帧

- 窗口创建为隐藏的 `WS_POPUP`；显示用 `ShowWindow(SW_SHOWNOACTIVATE)`，显示后实际样式为 `WS_POPUP | WS_VISIBLE`（由 `GetWindowLongPtrW` 自检）。
- 扩展样式：`WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE`。
- 进程在创建窗口前调用 `SetProcessDpiAwarenessContext(PER_MONITOR_AWARE_V2)`；窗口覆盖整个虚拟屏幕（本机 `1920x1080@(0,0)`）。
- 首次需要显示时惰性创建 32bpp 顶向下预乘 BGRA DIB（`CreateDIBSection`）+ 内存 DC；每帧用软件光栅器清空并绘制两遍圆头折线（外发光 + 亮芯），再 `UpdateLayeredWindow(..., ULW_ALPHA)`。
- 帧调度：
  - 新移动点只置 `dirty` 并按需启动 16 ms 定时器（`timeBeginPeriod(1)` 让定时器精度为 1 ms）；
  - `WM_TIMER` 仅在 `tracking && dirty` 时合并绘制一帧，否则立即 `KillTimer`（指针静止 0 帧）；
  - 松开后进入 240 ms 平滑淡出，淡出结束立即 `ShowWindow(SW_HIDE)`、停表、清轨迹（隐藏 0 绘制）；
  - 空闲 `STATE_A` 期间从未启动定时器，帧数严格为 0。
- 为测量帧节奏，UI 线程额外累计 `draw_ticks_total`（单帧光栅化 + `UpdateLayeredWindow` 耗时）、帧间 QPC 间隔，并在 `STATE_B_END` 打印平均值（不影响帧数口径）。

## `--self-test` 流程与口径

1. 启动后等待 300 ms；打印 `STATE_A`（覆盖层隐藏、钩子已装、无手势），停留 `--hold-ms`（默认 8000 ms），打印 `STATE_A_END` 与自测进程的 `GetProcessMemoryInfo`；要求期间帧数为 0、定时器非活动、覆盖层不可见。
2. 两次合成拖拽（默认右键）：`(起点)` → 向右 200 px → 向下 200 px → 向左上 200 px 回到起点；每次 300 个 2 px 移动事件（900 个 `SendInput` 鼠标移动调用的采样中，每次拖拽 300 个，共 600 个延迟样本）。每次拖拽期望方向序列 `R -> D -> UL`，并在松开前至少绘制 1 帧（`FRAMES_DURING_DRAGS`）。松开后等待淡出隐藏再开始下一次。
3. 打印延迟统计（单位 µs，最近秩分位）：
   - `E2E_US`：发送线程在 `SendInput` 调用前一刻取 QPC → 钩子回调入口 QPC；
   - `CALLBACK_US`：钩子回调入口 QPC → 入环 + `PostMessageW` 完成后的 QPC（返回前，不含 `CallNextHookEx`）；
   - 回调 `max > 10 ms` 判定失败。
4. 打印 `STATE_B`：覆盖层显示且合成拖拽持续（Lissajous 轨迹，约 4 ms 间隔注入），停留 `--hold-ms`，打印 `STATE_B_END`、帧数、单帧耗时与帧间隔均值；松开并等待淡出隐藏。
5. 最终空闲 `--idle-ms`（默认 2000 ms）：要求帧数为 0、定时器非活动、覆盖层隐藏。
6. 检查并汇总：方向序列、延迟样本数 ≥ 300、样式检查、前台窗口未被抢占、环形缓冲零丢弃、`PostMessage` 零失败、绘制零错误。成功打印 `SELF-TEST PASS` 与 `SELF-TEST DONE`，退出码 0；失败打印 `SELF-TEST FAIL: <原因>`，退出码 1；参数/初始化错误退出码 2；看门狗超时退出码 3。

`--self-test` 会移动并恢复系统光标，运行期间请勿操作鼠标；交互模式 `Ctrl+C` 会立即终止进程（系统自动卸载钩子），正常超时退出会显式卸载钩子、销毁窗口并停止线程。

## 实测结果（Release，2026-12-19，1920×1080@(0,0)，本机交互桌面会话）

> 测量条件：桌面会话中同时可能有其他阶段 0 子代理运行 GUI 样例（共享系统负载）；所有数字来自本轮 Release 产物与独立 PowerShell 探针，证据见 `evidence/`。
> 内存在脚本中按 1 MB = 1,048,576 字节换算并显示为 MB。Rust 1.100.1，`cargo build --release`。

### 自测（`evidence/selftest_final.stdout.log`）

- 配置：`button=right start_px=12 turn_px=28 hold_ms=8000 idle_ms=2000 qpc_freq=10000000Hz`，`DPI_AWARENESS_PER_MONITOR_V2=1`，`TIMER_PERIOD_1MS=1`。
- 方向：`GESTURE_1: R -> D -> UL`，`GESTURE_2: R -> D -> UL`（两次均与期望一致）；`RING_DROPPED=0 POST_FAILURES=0 DRAW_ERRORS=0`。
- 延迟（µs，n=600，最近秩）：

| 指标 | p50 | p95 | p99 | max |
|---|---:|---:|---:|---:|
| 端到端（SendInput 前 → 钩子回调入口） | 32.2 | 175.4 | 989.7 | 2803.3 |
| 钩子回调自身（入口 → 入环+PostMessage 后） | 4.8 | 28.8 | 146.4 | 855.8 |

- 帧计数：`FRAMES_IDLE_STATE_A=0`（8000 ms）；`FRAMES_DURING_DRAGS=5`（drag1=2，drag2=3）；`FRAMES_ACTIVE_STATE_B=318`（8000 ms，约 39.8 fps，`avg_frame_cost_us=11217.7`，`avg_frame_gap_us=25118.9`）；`FRAMES_FINAL_IDLE=0`（2000 ms）。
- 覆盖层：`OVERLAY_STYLE_CHECKS=6/6 (PASS)`，`FOREGROUND_CHECKS=3/3 preserved`，`OVERLAY_VISIBLE_AT_STATE_B=1`，`TIMER_ACTIVE_AT_STATE_B=1`。
- 自测进程 `GetProcessMemoryInfo` 交叉核对：A `ws=7.50MB private_usage=1.93MB`；B `ws=23.43→23.46MB private_usage=9.88MB`。

### 外部内存探针（`evidence/*.summary.json` / `*.samples.csv`）

探针脚本 `probe_memory.ps1` 在独立 PowerShell 进程中启动目标，对齐目标自打印的 `STATE_A` / `STATE_B` 行；每个窗口在标记后稳定 0.7 s，再持续采样 6.0 s（约 0.25 s 间隔），全部落在 8 s 停留窗口内。列口径：Working Set = `Get-Process WorkingSet64`；Private Working Set = `Win32_PerfRawData_PerfProc_Process.WorkingSetPrivate`（本机 `Get-Counter` 英文路径因系统语言不可用，故用语言无关的 WMI 原始性能类）；Private Bytes(Commit) = `Get-Process PrivateMemorySize64`。

| 状态 | 样本数 | Working Set 中位数 (MB) | Private Working Set 中位数 (MB) | Private Bytes(Commit) 中位数 (MB) | Handle 中位数 | 线程中位数 |
|---|---:|---:|---:|---:|---:|---:|
| STATE_A 后台空闲（隐藏、钩子已装、无手势） | 25 | 7.50（7.50–7.50） | 1.35（1.35–1.35） | 1.93（1.93–1.93） | 106 | 4 |
| STATE_B 活动（覆盖层显示、持续拖拽绘制） | 24 | 23.45（23.44–23.46） | 9.29（9.29–9.30） | 9.88（9.88–9.88） | 106 | 4 |
| 基线：console-shell.exe（最小 Rust 控制台空壳，sleep 8 s） | 22 | 4.78（4.78–4.78） | 0.78（0.78–0.78） | 1.12（1.12–1.12） | 49 | 1 |

- 探针同时记录 WMI `WorkingSet` / `PrivateBytes`，与 `Get-Process` 列一致（A 7.50 / 1.93，B 23.45 / 9.88）。
- 与目标 5 节量级对照：目标为“后台常驻 Private 约 8–15 MB、WS 约 20–40 MB”。STATE_A 的 Private Working Set 1.35 MB、Private Bytes 1.93 MB、WS 7.50 MB，均远低于上限；STATE_B 的 Private Working Set 9.29 MB、WS 23.45 MB，落在 8–15 / 20–40 MB 内。后台态比基线仅多约 0.57 MB Private Working Set、0.81 MB Private Bytes、2.72 MB WS。
- A→B 增量主要来自全屏 32bpp DIB（1920×1080×4 ≈ 7.91 MB）：Private Bytes +7.95 MB、Private Working Set +7.94 MB；WS 增量 +15.95 MB 还包含分层窗口/内核侧表面与句柄对象占用。
- 探针可复现运行：

```powershell
.\probe_memory.ps1 -Target selftest -Tag selftest_final
.\probe_memory.ps1 -Target baseline -Tag baseline_final
```

## 文件清单

| 路径 | 说明 |
|---|---|
| `Cargo.toml` / `Cargo.lock` | 包定义与锁定依赖（`windows 0.58.0`） |
| `src/main.rs` | 入口、DPI 感知、窗口/钩子/看门狗/自测线程生命周期、消息循环、退出清理 |
| `src/config.rs` | CLI 参数与常量（帧间隔 16 ms、淡出 240 ms、看门狗 75 s） |
| `src/shared.rs` | 跨线程共享状态、SPSC 环、QPC 封装 |
| `src/hook.rs` | 钩子线程与 `WH_MOUSE_LL` 回调 |
| `src/gesture.rs` | 8 方向识别状态机与 6 个单元测试 |
| `src/overlay.rs` | 分层覆盖层窗口、DIB/预乘 alpha 光栅化、`UpdateLayeredWindow`、按需帧调度 |
| `src/selftest.rs` | 自测骨架：`SendInput` 合成、延迟统计、方向校验、帧计数、状态停留 |
| `src/bin/console-shell.rs` | 最小 Rust 控制台基线（仅打印并 sleep） |
| `probe_memory.ps1` | 外部 PowerShell 内存探针（`Get-Process` + WMI 原始性能类） |
| `evidence/selftest_final.*` | 最终自测 stdout/stderr、探针原始采样 CSV、汇总 JSON |
| `evidence/baseline_final.*` | 基线探针 stdout/stderr、原始采样 CSV、汇总 JSON |
| `README.md` | 本说明 |

## 偏差、限制与尚未验证项

1. **可见样式**：为支持“空闲隐藏”，窗口先以隐藏的 `WS_POPUP` 创建，再经 `ShowWindow(SW_SHOWNOACTIVATE)` 置位 `WS_VISIBLE`；显示时自检确认样式为 `WS_POPUP | WS_VISIBLE` 且 5 个扩展样式齐全（6/6）。
2. **合成事件被吞掉**：`--self-test` 的合成事件由本钩子 `return 1`，不传给下层应用，也不真正移动光标；因此用 `SetCursorPos` 设定按下点。真实用户输入不被吞（原型未实现真实右键松开后的吞键/重放语义）。
3. **手动关闭 / Ctrl+C**：交互模式依赖 `--seconds` 自动退出；`Ctrl+C` 是硬终止，不执行显式 `UnhookWindowsHookEx`/`DestroyWindow`（进程退出由系统回收）。自测路径与正常超时路径均有显式清理。
4. **后台态内存口径**：STATE_A 是“进程启动后、尚未发生任何手势”的后台态，此时 DIB 尚未分配。原型的 DIB 在首次显示时惰性分配，淡出后保留复用，**尚未实现** 60 秒空闲释放；手势发生后的隐藏空闲态未单独采样，其内存会接近 STATE_B 的 DIB/表面占用。正式产品需按方案恢复空闲释放策略。
5. **帧率**：当前 `SetTimer(16 ms)` + 每帧整条轨迹两遍软件光栅化 + 全屏 `UpdateLayeredWindow`，`STATE_B` 实测约 40 fps（平均帧间隔 25.1 ms，单帧成本本轮 11.2 ms；负载较轻的一次短测为 5.9 ms、约 40–50 fps）。这只证明“按需重绘、空闲 0 帧”调度成立，不构成 60 Hz 达标结论；阶段 2 应改用高精度可等待定时器、局部脏矩形/路径缓存或 Direct2D。
6. **延迟口径**：测的是本钩子回调自身耗时与 `SendInput` 到本回调入口的端到端延迟，不含真实硬件中断/输入队列延迟，也不代表多钩子链中其他钩子的耗时；数据在共享桌面负载下采集，E2E 的 p99/max 长尾明显高于回调自身。
7. **DPI / 多屏**：只在本机单屏 1920×1080 实测 PMv2；混合 DPI、多显示器负坐标、显示设置变更/WM_DPICHANGED 重建均未验证（`--self-test` 使用虚拟屏幕矩形，按物理像素合成）。
8. **手势识别**：为简化状态机，未实现真实轨迹重采样、角度变化率和多手势模板；纯合成 2 px 直线下 `R -> D -> UL` 稳定通过，真实鼠标抖动/曲线路径的表现未系统评估。
9. **依赖版本**：使用 `windows 0.58.0` 而非 crates.io 当前最新的 0.101.0；升级需重新适配 API 并重测。
10. **看门狗**：75 秒超时路径只在代码层实现；未做实际 75 秒卡死注入测试。各次采样数受 WMI 查询耗时影响（最终轮 A=25、B=24、基线=22）。
