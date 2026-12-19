# 阶段 0 · T0.2-1 实测报告：Slint `software` 后端真实列表滚动行为与性能（对照 femtovg）

> 执行者：T0.2-1 子代理。日期：2026-12-19。
> 仅新增文件于 `prototype/ui-eval/slint-eval/profile/t02-1/`；未修改 `variants/`、`attrib/`、`slint-eval/` 既有文件、docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore，未触碰 C# 代码，未 git commit。`git status` 仅显示新增目录 `profile/t02-1/`（其余 2 个 modified 文档为工作区既有改动，与本任务无关）。
> 环境：Windows 10 专业工作站版 10.0.19045（x64/MSVC），AMD Ryzen 5 5500U（6 核 12 线程），约 14.87 GiB RAM，单显示器 1920×1080 @ 60 Hz @ 125%（120 DPI），共享交互式桌面（其他任务/窗口并行）。Rust/Cargo 1.100.1，`slint = "=1.19.1"`，`windows = "0.101.0"`（依赖版本沿用 T0.1 的 `Cargo.lock`；winit 0.30.13）。
> 单位：内存均为 MiB（1 MiB = 1,048,576 B）；时间 ms；位移为 Slint 逻辑像素（px）。

---

## 0. 结论摘要

1. **`software` 后端在真实滚轮滚动下满足 60 Hz / 16.7 ms 帧预算，未观察到卡顿/掉帧风险信号**（本机本场景，证据强度：中）。
   - 1000 行 `ListView` 自绘标题栏窗口，向真实 HWND 经 `PostMessageW` 投递 `WM_MOUSEMOVE` + `WM_MOUSEWHEEL(-120)`（每 16 ms 一步，6 s 连续 362 步 = 60.3 步/s），`content-y` 精确位移 `-21720 px = 362 × 60 px`（约 571 行，占 1000 行的 57%），截图确认行号真实位移（0001–0015 → 0107–0121 → 0225–0239）。
   - 进程 CPU：**1937.5 ms / 6 s = 32.3% 单核**（3 轮 1875–1968.8 ms），**5.35 ms CPU/步**（3 轮 5.18–5.42 ms，每步对应 60 px 位移与一次 16 ms 动画推进）；每轮 ~667–675 次事件循环唤醒（8 ms 探针实测 **111.5 Hz**，p50 8.54 ms / p95 13.08 / max 15.61 ms，全部 < 16.7 ms）；content-y 变化批次（近似渲染帧，见 §2.4）**~171 次/s**（p50 5.79 ms / p95 9.33 / max 10.60 ms）；按批次折合 **~1.89 ms CPU/批**。每一步的 CPU 代价（5.35 ms）远低于 16.7 ms 预算，且实际事件循环迭代间隔最大值 15.6 ms 未越过 16.7 ms。
   - 内存：WS 27.31→27.71 MiB（+0.40）、Commit 10.43→10.73 MiB（+0.30）、外部 PWS 9.84→9.86 MiB（基本不变，见 §3 限制：end 采样缺失）；无随滚动增长。
2. **femtovg 对照：正常状态下同样维持 60 Hz 帧节奏，但 CPU 略低、内存高 3–14 倍**。
   - 358–359 步 / 6 s（**59.8–59.9 Hz**），`RenderingNotifier` 实测 **359 帧/6 s**（每步 1 帧）；`content-y` 精确位移 `-21540 px = 359 × 60 px`。
   - 渲染回调（`BeforeRendering`→`AfterRendering`）**mean 2.892 ms / p50 2.651 / p95 4.412 / p99 4.725 / max 5.303 ms**（3 轮）；进程 CPU **1687.5 ms/6 s = 28.1% 单核**，**4.70 ms CPU/步(=帧)**。8 ms 探针只按帧节奏触发（59.8 Hz，p50 16.72 ms / p95 19.57 / max 26.21 ms），说明事件循环被 GL 呈现节奏占用，但每帧 CPU 4.7 ms 仍远低于 16.7 ms。
   - 内存：WS 80.22→80.86 MiB、Commit 148.37→143.21 MiB（滚动中工作集回落/修剪，无增长）。
3. **后端对比结论**：
   - **software 可达 60 Hz**：真实滚轮每 16 ms 一步时可持续运行，事件循环内频 111 Hz、content 更新批次 171/s、CPU 5.35 ms/步（比 femtovg 的 4.70 ms/步高约 14%）；单核占用 32.3% vs 28.1%；WS 27.7 vs 80.9 MiB、Commit 10.7 vs 143.2 MiB。
   - 与 T0.1 参考的关系：T0.1 全窗强制失效 software 10.42 ms/次、列表卡片区局部失效 0.18–0.79 ms/次、femtovg 渲染回调 1.2–1.7 ms/次。本轮：femtovg 真实滚动渲染回调升到 2.89 ms（真实列表行重排/虚拟化换页，比 T0.1 不产生位移的 `content-y` 基准更高的负载）；software 真实滚动每步 5.35 ms，远低于全窗强制重绘 10.42 ms，量级介于"全窗强制重绘"和"列表区局部失效"之间——真实滚动只重绘变化的列表区域与 hover 行，而非全窗。
   - **证据强度：中**。限制：仅合成窗口消息（未用物理鼠标/触控板/触摸）、窗口为非激活后台窗口、仅单机单分辨率、software 无 `RenderingNotifier` 无法直接统计真实绘制帧数（用 content 更新批次+事件循环唤醒+截图替代）、共享桌面曾出现环境性降速（见 §5）。

---

## 1. 实验方法

### 1.1 Crate 与 UI 改动（相对 `variants/crate`）

`profile/t02-1/crate/` 复制自 `profile/variants/crate/`（保留 1000 行 `ListView`、自绘标题栏、表单控件与内嵌弹层），仅做以下测试所需改动：

1. `ui/app.slint`
   - 新增只读观察属性 `out property <float> content-y-value: list.content-y / 1px;` 与 `callback content-changed(float);`；在 `list := ListView` 内加 `changed content-y => { root.content-changed(self.content-y / 1px); }`；标题栏加调试文本 `content-y=\{floor(list.content-y / 1px)}px`（截图中直接可见位移值）。均为只读观察，不写入 `content-y`，不改变布局/滚动逻辑。
   - **移除** T0.1 的 host 驱动绑定 `content-y: -root.scroll-pos * 1px;`。原因：`i-slint-core-1.19.1/items/flickable.rs:734` 在首个滚轮事件时会 `content_y.remove_binding()`；T0.1 已发现该绑定不产生可见位移。保留 `scroll-pos` 属性但不再绑定。
   - 状态栏静态文案由"默认后端（winit + FemtoVG）"改为"T0.2-1 真实滚轮测试变体"，避免 software 截图误标后端（仅状态栏文字变化）。
2. `src/main.rs`
   - 新增参数：`--scroll-test`（性能）、`--scroll-demo`（截图）、`--step-ms`（默认 16）、`--steps`（默认 375）、`--scroll-ms`（默认 6000）、`--settle-ms`（默认 600）、`--warmup-ms`（默认 250）、`--shot-dir`；新增 45 s 看门狗（仅这两个模式）。
   - 窗口位置改为逻辑 (356, 72) → 物理 (445, 90)，位于 1920×1080 工作区右下角；尺寸 1475×950 物理（1180×760 逻辑 × 1.25）。
   - 仅 Windows 实现的测量/驱动代码，详见 §1.2–§1.4；原 `--self-test`/`--scroll-bench`/`--lifecycle` 代码保留未用。
3. `Cargo.toml`
   - 新增 windows crate features：`Win32_Graphics_Gdi`、`Win32_Storage_Xps`（`PrintWindow`）、`Win32_System_ProcessStatus`、`Win32_System_StationsAndDesktops`、`Win32_System_Threading`。
   - `[patch.crates-io] i-slint-backend-winit = { path = "vendor/i-slint-backend-winit" }`：**vendored 的 `i-slint-backend-winit 1.19.1` 仅改 1 处**——`winitwindowadapter.rs:957` 的 `WindowAttributes::default()...` 追加 `.with_active(false)`。原因：winit 0.30 的 `WindowAttributes::default()` 里 `active=true`（`winit-0.30.13/src/window.rs:157`），会设置 `MARKER_ACTIVATE` 并让首次 `ShowWindow` 使用 `SW_SHOW`（激活窗口、抢前台）；`.with_active(false)` 让 winit 改用 `ShowWindow(SW_SHOWNOACTIVATE)`（`window_state.rs:327-335`）。除该行外渲染/事件循环/输入代码与上游完全一致；此修改仅用于满足 AGENTS.md 第 11 条"非激活显示"硬约束，报告如实记录此偏差。

### 1.2 非侵入式窗口与真实滚动消息投递

- **不置顶 / 不抢焦点 / 不移动物理鼠标**：代码中不存在 `HWND_TOPMOST` 置顶、`SetForegroundWindow`、`SetCursorPos`、`SendInput`/`mouse_event` 调用；未调用 `SetWindowPos`。
- 非激活保障（三重）：
  1. vendored backend 的 `.with_active(false)` → winit 首次显示用 `SW_SHOWNOACTIVATE`；
  2. 线程局部 `WH_CBT` 钩子在 `HCBT_CREATEWND` 时给新窗口追加 `WS_EX_NOACTIVATE`；
  3. 窗口就绪后再次 `SetWindowLongPtrW(GWL_EXSTYLE, ... | WS_EX_NOACTIVATE)` 并 `ShowWindow(SW_SHOWNOACTIVATE)`。
  实测每轮 `SCROLL_WIN tag=ready` 均记录：`exstyle=0x08040110 noactivate=true topmost=false foreground_is_ours=false`，`input_desktop=Default`，`covered_grid_pct=0.0`，窗口可见时长 `visible_ms=6860–6900 ms`（< 8 s）。
- **真实滚动触发**：在 Slint 16 ms `Timer::Repeated` 回调中调用 `PostMessageW` 向本进程 Slint 窗口投递：
  - `WM_MOUSEMOVE`：客户端物理坐标按逻辑 (700, 400)（ListView 中心；列表卡片 x 392..1162、y 64..712 逻辑）乘当前 `scale_factor`（1.25）得 (875, 500)，每次 x 交替 ±1 px（保证 winit `last_position != Some(position)` 而每次发出 `CursorMoved`）；winit `WM_MOUSEMOVE` 只用 lParam 客户端坐标（`winit-0.30.13/.../event_loop.rs:1643-1707`），不读取/移动物理光标。
  - `WM_MOUSEWHEEL`：`wParam = (-120i16 as u16) << 16`（1 格向下，低字 0），`lParam` 为列表点的屏幕坐标（winit 忽略 lParam，用 Slint 侧 `self.cursor_pos`，即上一条合成 move 设定的位置，`i-slint-backend-winit-1.19.1/winitwindowadapter.rs:1713-1727`）。
  - 后继链路为真实路径：winit WndProc → `WindowEvent::MouseWheel { LineDelta(0, -1) }` → Slint backend `delta_y = -60` → `Flickable::process_wheel_event`（无 phase 的滚轮 → `wheel_simulation`，`WHEEL_SCROLL_DURATION=180 ms`，`i-slint-core-1.19.1/items/flickable.rs:69, 684-837`）→ 动画驱动推进 `content-y` → `ListView` 虚拟化换行、脏区重绘。
- **位移验证**：`content-y` 结束值精确等于 `-60 px × steps_posted`（software 362 步 → -21720.00 px；femtovg 359 步 → -21540.00 px），且 3 张截图行号正确变化（§4）。

### 1.3 性能指标与口径（两后端同法）

每轮时序：`show()` → 400 ms 后 ready（窗口诊断 + 记录）→ 100 ms 预热 → 滚动阶段 6000 ms（16 ms 步进，目标 400 步）→ active_end 快照 → 350 ms 收尾 → 隐藏窗口并退出。窗口可见时长记录在 `SCROLL_TEST exit visible_ms=`。

- **步（step）**：一次成功 `PostMessageW(WM_MOUSEWHEEL)`（1 格 = 60 逻辑 px）。`steps_posted` 为实际投递数；实际步进间隔 `step_interval_ms_*` 记录。
- **进程 CPU**：进程内 `GetProcessTimes(GetCurrentProcess())` 在 `active_start` 与 `active_end` 的 kernel+user 差值（精度 0.1 ms 级，1 个调度粒度 15.625 ms 粒度影响已被 6 s 窗口摊薄）；另由外部脚本 `Process.TotalProcessorTime` 交叉采样（`results/scroll-*/external-metrics-run*.txt`）。`cpu_ms_per_step = cpu_ms / steps_posted`；`cpu_pct_one_core = cpu_ms / phase_span_ms × 100`。
- **主事件循环唤醒/响应**：
  - 独立 `8 ms` 周期 `Timer::Repeated` 探针记录实际触发间隔 `pulse_interval_ms_*` 与 `pulse_timer_hz`（不是 Slint 自身渲染回调，只反映事件循环迭代/唤醒节奏；若一次迭代被渲染/呈现阻塞，探针也会被推迟）。
  - 步进定时器自身的触发间隔 `step_interval_ms_*` 与相对绝对计划累计滞后 `step_timer_lag_ms_*`（因实际周期略大于名义 16 ms，绝对滞后会线性累积，仅作参考；抖动以 interval 分布为准）。
  - **投递→内容位移响应延迟** `response_ms_*`：每个 `post` 时间戳入 FIFO；每次 `content-changed` 回调把当时已投递但尚未对应的所有 post 配对（`now - t_post`），即"消息投递到 `content-y` 属性可观察到变化"的延迟（不含像素上屏时间）。`response_unresolved` 为停止瞬间未配对数。
- **帧/重绘口径**：
  - femtovg：`set_rendering_notifier` 可用（`notifier=ok`），`BeforeRendering→AfterRendering` 计 `render_ms_*`，`AfterRendering` 次数计 `frames_after`（仅 active 阶段）。
  - software：Slint 软件渲染器不支持 `RenderingNotifier`（`notifier=err:The rendering backend does not support rendering notifiers.`），无法直接统计绘制次数。替代口径：
    1) `content-changed` 原始次数与频率（`content_hz`，一轮内 Slint 可能在同一迭代多次更新 `content-y`）；
    2) **content 突发批次**：把相邻间隔 ≤ 1.5 ms 的 `content-y` 变化合并为一批（`content_bursts` / `content_burst_hz` / `content_burst_interval_ms_*`），近似"每个事件循环迭代/一次绘制批次"；与 8 ms 探针的迭代频率（111 Hz）和 CPU/批对照；
    3) `cpu_ms_per_content_change`（每次 content-y 变化折合 CPU，软件≈1.02 ms）与 `cpu_ms / content_bursts`（≈1.89 ms/批）；
    4) 直接 `PrintWindow` 截图证明真实绘制结果（§4）。
- **内存**：进程内 `GetProcessMemoryInfo`（`PROCESS_MEMORY_COUNTERS_EX`）在 active_start/active_end 记 WS、Commit（PagefileUsage）、PrivateUsage；外部 PowerShell 在 ready / active_start / 滚动中 / active_end 采样 WS（`Process.WorkingSet64`）、Private/Commit（`PrivateMemorySize64`/`PagedMemorySize64`）、PWS（`Get-Counter '\Process(*)\Working Set - Private'`）。
- **截图**：进程内 `PrintWindow(hwnd, memDC, PW_CLIENTONLY|PW_RENDERFULLCONTENT = 3)` 到 32bpp top-down 无关 DIB → 写 32bpp BMP；若 PrintWindow 非黑像素 < 30%，依次回退 `PrintWindow(flags=1)`、窗口 DC `BitBlt`、屏幕 DC `BitBlt`（客户端原点）。记录方法名、非黑像素比、平均亮度。`--scroll-demo` 在滚动前/中（半程）/后+350 ms 各抓一张（demo 轮不参与性能统计；3 张抓图各耗时数 ms~数十 ms）。

### 1.4 构建与运行命令（PowerShell 7 / 5.1 均可，需先把 cargo 加入 PATH）

```powershell
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
$base = "D:\Workspace\WuGesture-refactor\prototype\ui-eval\slint-eval\profile\t02-1"
Set-Location "$base\crate"
cargo build --release                                            # femtovg（默认特性）
cargo build --release --no-default-features --features software  # software
Copy-Item target\release\slint-variant.exe ..\results\exe-femtovg.exe -Force   # 每次构建后各自复制
Copy-Item target\release\slint-variant.exe ..\results\exe-software.exe -Force
# 注意：两次构建共用 target\release\slint-variant.exe，务必构建后立即改名复制（结果 exe 已保存在 results\）

# 性能：每后端 3 轮（6 s，16 ms/步，400 步目标）
& "$base\scripts\run-scroll.ps1" -Exe "$base\results\exe-software.exe" -Backend winit-software -OutDir "$base\results\scroll-software" -Runs 3
& "$base\scripts\run-scroll.ps1" -Exe "$base\results\exe-femtovg.exe"  -Backend winit-femtovg  -OutDir "$base\results\scroll-femtovg"  -Runs 3

# 截图为证：demo（2.4 s，160 步目标）
& "$base\scripts\run-scroll.ps1" -Exe "$base\results\exe-software.exe" -Backend winit-software -OutDir "$base\results\demo-software" -Runs 1 -Mode demo -ScrollMs 2400 -Steps 160 -ShotDir "$base\results\shots-software"
& "$base\scripts\run-scroll.ps1" -Exe "$base\results\exe-femtovg.exe"  -Backend winit-femtovg  -OutDir "$base\results\demo-femtovg"  -Runs 1 -Mode demo -ScrollMs 2400 -Steps 160 -ShotDir "$base\results\shots-femtovg"

# 汇总（解析日志 -> summary.csv / summary.md；中位数）
python "$base\scripts\summarize.py"
# BMP -> PNG（仅用 Python 标准库；缩小到宽 900 供查看）
python "$base\scripts\bmp2png.py" "$base\results\shots-software\shot_before.bmp" "$base\results\shots-software\shot_before.png" --max-width 900
```

脚本说明：`run-scroll.ps1` 不使用 `Add-Type`/任何置顶/前台/输入注入 API；仅启动 exe、重定向日志、轮询日志标记、用 `Get-Process` 属性和 `Get-Counter` 采样内存、20 s 超时强杀并检查/清理残留进程。`probe-variant.ps1`/`run-bench.ps1` 的 `SetWindowPos(HWND_TOPMOST)` 辅助**未沿用**。

---

## 2. 实测数据（每后端 3 轮；主协议：1000 行，`--scroll-ms 6000 --steps 400 --step-ms 16 --settle-ms 400 --warmup-ms 100`）

原始日志：`results/scroll-software/run{1..3}.log`、`results/scroll-femtovg/run{1..3}.log`（含 `SCROLL_TEST result` 全部字段）、`external-metrics-run{1..3}.txt`；机读汇总 `results/summary.csv`、表格 `results/summary.md`。

### 2.1 中位数汇总（两后端同法）

| 指标 | software（3 轮中位） | femtovg（3 轮中位） |
|---|---:|---:|
| 实际投递步数 `steps_posted`（目标 400，6 s 内） | 362 | 359 |
| 实际步进间隔 p50 / p95 / max（ms） | 16.45 / 17.04 / 22.37 | 16.64 / 17.43 / 18.90 |
| 8 ms 探针频率（Hz）/ 间隔 p50 / p95 / max（ms） | 111.54 / 8.54 / 13.08 / 15.61 | 59.83 / 16.72 / 19.57 / 26.21 |
| `content-y` 属性变化频率（/s） | 321.3 | 195.3 |
| `content-y` 变化突发批次（近似渲染批次） | 1025（171.4/s） | 396（66.4/s，注：以 notifier 帧为准） |
| 突发批次间隔 p50 / p95 / max（ms） | 5.79 / 9.33 / 10.60 | 16.50 / 17.45 / 18.97 |
| 投递→`content-y` 变化延迟 p50 / p95 / max（ms） | 0.025 / 0.123 / 2.377 | 0.059 / 0.077 / 18.44 |
| `RenderingNotifier` 帧数 / 6 s | 不可用（notifier 不支持） | 359（59.8 Hz） |
| 渲染回调 mean / p50 / p95 / p99 / max（ms） | 不可用 | 2.892 / 2.651 / 4.412 / 4.725 / 5.303 |
| 进程 CPU / 6 s（ms） | 1937.5 | 1687.5 |
| CPU / 步（= 每次 60 px 位移）（ms） | 5.352 | 4.701 |
| CPU / content 变化（ms） | 1.018 | 1.478 |
| CPU / 帧（femtovg=帧；software 无帧定义） | —（每突发批次 ≈1.89） | 4.701 |
| 占单核（%） | 32.28 | 28.06 |
| `content-y` 起始 / 结束 / 最终（px） | 0 / -21470.31 / -21720.00 | 0 / -21302.62 / -21540.00 |
| 最终位移 = -60 × steps（px） | -21720（362×60，吻合） | -21540（359×60，吻合） |
| 起始→结束 WS（MiB） | 27.31 → 27.71（+0.40） | 80.22 → 80.86（+0.64） |
| 起始→结束 Commit（MiB） | 10.43 → 10.73（+0.30） | 148.37 → 143.21（-5.16，修剪） |
| 外部 PWS（MiB）：ready / active_start / 滚动中 | 9.84 / 9.84 / 9.86 | 外部计数器查询未命中（见 §3） |
| 窗口可见时长 `visible_ms`（上限 8000） | 6875 | 6887 |

### 2.2 每轮明细

**software**

| 轮 | steps | 步间隔 p50/p95/max (ms) | 探针 Hz | 近似帧率 burst/s | burst p50/p95/max (ms) | CPU ms | CPU/步 ms | 单核% | 最终位移 px | visible_ms |
|---|---:|---|---:|---:|---|---:|---:|---:|---:|---:|
| run1 | 362 | 16.445/17.022/31.854 | 111.28 | 171.39 | 5.794/9.344/18.685 | 1937.5 | 5.352 | 32.28 | -21720 | 6878 |
| run2 | 362 | 16.475/17.040/22.368 | 112.54 | 176.46 | 5.428/9.108/10.595 | 1875.0 | 5.180 | 31.24 | -21720 | 6875 |
| run3 | 363 | 16.450/17.058/18.765 | 111.54 | 171.16 | 5.919/9.330/10.390 | 1968.8 | 5.424 | 32.80 | -21780 | 6869 |

**femtovg**

| 轮 | steps | 步间隔 p50/p95/max (ms) | 探针 Hz | frames_after | render mean/p95/p99/max (ms) | CPU ms | CPU/步 ms | 单核% | 最终位移 px | visible_ms |
|---|---:|---|---:|---:|---|---:|---:|---:|---:|---:|
| run1 | 359 | 16.605/17.592/18.895 | 59.94 | 359 | 2.915/4.428/4.725/5.817 | 1671.9 | 4.657 | 27.86 | -21540 | 6887 |
| run2 | 358 | 16.641/17.426/30.936 | 59.83 | 358 | 2.892/4.412/5.009/5.303 | 1718.8 | 4.801 | 28.61 | -21480 | 6885 |
| run3 | 359 | 16.688/17.392/18.366 | 59.80 | 359 | 2.830/4.335/4.652/5.222 | 1687.5 | 4.701 | 28.06 | -21540 | 6889 |

- `content-y` 结束值（停在最后一帧动画中间）与最终值（停止后 350 ms 收尾，动画完成）相差约 1–2 步；最终值均精确等于 `-60 × steps_posted`。
- 响应延迟 max：software 2.4 ms；femtovg 18–26 ms（等于一次 ~16.7 ms 帧迭代的最坏等待，消息落在上一帧处理完后的等待窗口）。

### 2.3 控制面检查（每轮全部满足）

- `noactivate=true`、`topmost=false`、`foreground_is_ours=false`、`input_desktop=Default`、`covered_grid_pct=0.0`、`visible_ms ≤ 6889 ms < 8000 ms`。
- 退出：每轮日志均有 `SCROLL_MODE event_loop_exit`（`exit=clean`），无 `WATCHDOG_TIMEOUT`；`run-scroll.ps1` 每轮结束后检查进程名残留（无告警，任务结束时 `tasklist` 确认无 slint/exe 测试进程）。
- 资源：software 8 线程 / 225 句柄（外部采样）；femtovg 7 线程 / ~2450 句柄。内存细节见 `external-metrics-run*.txt`：
  - software：ready WS 27.30 / Private 10.44 / PWS 9.84；滚动中 PWS 9.86；active_end WS 27.82 / Commit 10.90。
  - femtovg：ready WS 80.22 / Private 148.37；active_end WS 80.89 / Private 143.21（滚动中工作集下降约 5 MiB，可能为 DWM/驱动缓冲释放或 OS 工作集修剪，未见增长）。
- 外部 `Process.TotalProcessorTime` 增量与进程内 `GetProcessTimes` 差值一致（如 software run1：外部 cpu 2078.1−578.1 = 1500 ms 跨度采样误差 <20%；以进程内 6 s 精确窗口为准，外部仅作交叉验证）。

---

## 3. 限制、偏差与未做项

1. **仅合成窗口消息**：滚动由 `PostMessageW(WM_MOUSEMOVE + WM_MOUSEWHEEL)` 触发，没有物理鼠标滚轮/触控板/触摸输入（未调用 `SendInput`/`mouse_event`/`SetCursorPos`，符合约束）。真实输入的事件频率、合并策略（Windows 可能合并高频率 wheel 消息）、触控板像素级 delta 路径未实测；实际用户滚轮通常 10–30 格/s，本轮采用较高强度的 62.5 格/s（16 ms/步）连续滚动，若用户滚动更慢则 CPU/时间更低。
2. **窗口为非激活后台窗口**：由于 AGENTS.md 第 11 条，窗口用 `with_active(false)`+`WS_EX_NOACTIVATE`+`SW_SHOWNOACTIVATE` 显示，未置顶、未前台激活。真实产品窗口被用户操作时处于前台激活状态，femtovg 的呈现/合成路径可能不同（见 §5 环境异常）。
3. **software 无 `RenderingNotifier`**：Slint 1.19.1 软件渲染器不支持，无法给出真实绘制次数/每帧渲染耗时。用 content-y 突发批次（~171/s）、事件循环探针（111 Hz）、`cpu_ms/content_bursts`（~1.89 ms/批）与截图替代。若 Slint 在同一迭代内多次更新 content-y 后只画一次，突发批次更接近绘制次数；不排除一次迭代内多次绘制（则单次绘制 CPU 更低）。因此 software "每帧耗时"为代理值，不是直接测量。
4. **单机单分辨率**：仅 1920×1080@60Hz@125%、Ryzen 5 5500U + AMD Radeon 核显、Win10 19045；未测 100% DPI、4K/高刷、低端 CPU、多显示器、长时滚动（>6 s）与内存漂移。6 s 内内存变化很小（WS +0.4 MiB / Commit +0.3 MiB）；未做 30 min 级别的漂移观察。
5. **环境异常（已如实保留部分原始日志，见 `results/anomaly/`）**：
   - 测试期间共享桌面出现多次状态波动：17:59 起的一段时间与 18:18–18:19，femtovg 事件循环帧节奏多次降到 **14.7–16.6 Hz**（`anomaly/tmp-desktop2.log`：2.5 s 仅 38 步、step_timer_hz=14.69、render_ms_mean≈3.04、CPU 仅约 109 ms/2.5 s；`anomaly/demo-femtovg-degraded-screencap/run1.log`：36 步、14.76 Hz、frames=35、render mean 3.039 ms）。期间 `input_desktop=Default`、`covered_grid_pct=0.0`、无 CPU 饱和（单核 ~4%），渲染回调耗时与正常轮一致（~3 ms），说明降速发生在事件循环等待/GL 呈现/合成侧而非渲染计算；随后同一 exe 又恢复到 59.8–60.0 Hz。18:04 前后的中间批次里 software 也出现过两档 CPU（同协议 6 s 曾测 1062–1281 ms，最终 3 轮为 1875–1969 ms；18:15 demo 2.4 s 为 328 ms = 2.31 ms/步，低于主测 5.35 ms/步）。T0.1 报告也记录过同类"timer 掉到 16.4–18 Hz"的系统级瞬时异常并整批重跑。最终入表数据为两后端均处于正常 60 Hz 节奏时采集的连续 3 轮（18:14–18:17）；**异常样本不参与中位数**，其中已保留的异常/早期探索日志（tmp-*.log、degraded demo、早期 smoke 日志）放在 `results/anomaly/`，被后续正常 3 轮覆盖的中间批次日志未单独保留。
   - 根因未定位：可能与共享桌面/显示电源/DWM 对非激活后台 GL 窗口的呈现节流、或并行 GUI/构建负载有关；无法在不抢前台/不置顶的前提下主动"激活"窗口来排除，故如实标注。
6. **femtovg 截图方法不稳定**：`PrintWindow(PW_CLIENTONLY|PW_RENDERFULLCONTENT=3)` 对 femtovg OpenGL 窗口有时返回 100% 非黑真实内容（17:54 采集的 `results/shots-femtovg/`，mean luma≈230.7），有时整块客户端为黑（仅窗口边框非黑，5.86%）。回退到屏幕 DC `BitBlt` 时，若本窗口被其他窗口遮挡会抓到遮挡窗口内容（`results/anomaly/shots-femtovg-invalid-screencap/` 实际抓到的是 WorkBuddy 窗口），**该回退结果已被判定无效，未用作证据**。最终 `results/shots-femtovg/` 采用 17:54 在 `PrintWindow` 正常工作时抓取的 3 张（对应日志 `results/demo-femtovg/run1-valid-shots-smoke2.log`，当时二进制仅缺少后续加入的诊断字段，UI/滚动逻辑与最终 exe 相同）；`results/shots-software/` 为最终 exe 于 18:15 抓取。
7. **外部 PWS 采样不完整**：`Get-Counter '\Process(*)\Working Set - Private'` 对 software 正常（9.84/9.84/9.86 MiB），对 femtovg 在本轮脚本中全部返回 null（手动单次查询能取到值，脚本内原因未深究）；software 的 active_end 外部 PWS 因进程在 350 ms 后退出、`Get-Counter` 查询耗时超过该窗口而缺失（进程内 Commit/Private 已记录 active_end）。femtovg 未取得外部 PWS，仅有进程内 WS/Commit/Private。
8. **构建日志**：`results/build-femtovg.log`、`results/build-software.log` 为加入 `input_desktop` 诊断字段前的构建日志；之后仅增加诊断字段再构建成功（`Finished release ... in 56.42s / 50.17s`）。`crate/target/`（约 2.1 GiB）已在交付前清理；可执行文件副本保留在 `results/exe-*.exe`（femtovg 15,899,648 B，software 14,793,728 B）。
9. **未做**：物理鼠标/触摸板/触屏输入；前台激活状态下的 A/B；Skia 后端（T0.1 已因构建失败未做）；长时间内存漂移；多 DPI/多显示器；同时拖动滚动条/触摸惯性甩动（fling）路径；真实 IME/无障碍；本报告未修改/未更新 `PROJECT_STRUCTURE.md` 与 `docs/design/低占用重构分阶段计划.md`（由主代理统一落盘）。

---

## 4. 证据截图与位移（PNG 均保存在 `results/shots-*/`，同时保留原 BMP）

### 4.1 software（最终 exe，18:15，`--scroll-demo --scroll-ms 2400 --steps 160 --step-ms 16`，日志 `results/demo-software/run1.log`）

| 截图 | 文件 | 标题栏 debug `content-y` | 列表可见行（顶部→底部） | 捕获方式/非黑 |
|---|---|---|---:|---|
| 滚动前 | `results/shots-software/shot_before.png` | `0px` | `0001`–`0015` | PrintWindow3 / 100.00% |
| 滚动中（1.2 s） | `results/shots-software/shot_mid.png` | `-4007px` | `0107`–`0121` | PrintWindow3 / 100.00% |
| 结束后 | `results/shots-software/shot_after.png` | `-8520px` | `0225`–`0239` | PrintWindow3 / 100.00% |

日志：`steps=142`，`content_y_final=-8520.00 = 142 × 60`；`delta_cpu_ms=328.125`（2.31 ms/步，demo 短轮，抓图有扰动仅作证据）；完整主测数据见 §2。

### 4.2 femtovg（17:54 抓取，`--scroll-demo --scroll-ms 1600 --steps 80 --step-ms 16`，日志 `results/demo-femtovg/run1-valid-shots-smoke2.log` / `smoke-femtovg-demo2.log`）

| 截图 | 文件 | 标题栏 debug `content-y` | 列表可见行 | 捕获方式/非黑 |
|---|---|---|---:|---|
| 滚动前 | `results/shots-femtovg/shot_before.png` | `0px` | `0001`–`0015` | PrintWindow3 / 100.00% |
| 滚动中（0.8 s） | `results/shots-femtovg/shot_mid.png` | `-2067px` | `0069`–`0083` | PrintWindow3 / 100.00% |
| 结束后 | `results/shots-femtovg/shot_after.png` | `-4800px` | `0127`–`0141` | PrintWindow3 / 100.00% |

日志：`steps=80`，`content_y_final=-4800.00 = 80 × 60`；`frames_after=91`（1601 ms 内，含动画帧），`render_ms_mean=2.745`。性能主测见 §2（`results/scroll-femtovg/`，最终 exe，18:16–18:17）。

---

## 5. 文件清单（均在 `prototype/ui-eval/slint-eval/profile/t02-1/`）

```
t02-1/
├─ REPORT.md                                   # 本报告
├─ crate/
│  ├─ Cargo.toml / Cargo.lock / build.rs       # 增加 windows features 与 [patch.crates-io]（vendored winit backend）
│  ├─ src/main.rs                              # 新增 --scroll-test / --scroll-demo 测量与 PrintWindow 抓图/诊断
│  ├─ ui/app.slint                             # 1000 行列表 + 自绘标题栏；加 content-y 调试文本/回调；移除 host content-y 绑定
│  └─ vendor/i-slint-backend-winit/            # 上游 1.19.1 源码副本，仅 winitwindowadapter.rs 加 .with_active(false)
├─ scripts/
│  ├─ run-scroll.ps1                           # 运行器：固定 SLINT_BACKEND、超时、外部 WS/PWS/CPU 采样、残留检查（无 Add-Type/置顶/前台/输入）
│  ├─ summarize.py                             # 解析日志 -> results/summary.csv / summary.md（中位数）
│  └─ bmp2png.py                               # 标准库 BMP(32bpp)->PNG（--max-width 缩小，供查看）
└─ results/
   ├─ exe-femtovg.exe / exe-software.exe        # 最终 Release 可执行文件副本
   ├─ build-femtovg.log / build-software.log    # 构建日志（见 §3.8 说明）
   ├─ scroll-software/run{1..3}.log, run{1..3}.stderr.log, external-metrics-run{1..3}.txt
   ├─ scroll-femtovg/run{1..3}.log, run{1..3}.stderr.log, external-metrics-run{1..3}.txt
   ├─ summary.csv / summary.md                  # 机读与可读汇总（3 轮中位数）
   ├─ demo-software/run1.log                    # 最终 exe 的截图轮日志
   ├─ demo-femtovg/{run1-valid-shots-smoke2.log, smoke-femtovg-demo2.log}
   ├─ shots-software/shot_{before,mid,after}.{bmp,png}
   ├─ shots-femtovg/shot_{before,mid,after}.{bmp,png}
   └─ anomaly/                                  # 环境异常与无效抓图原始证据（不参与中位数）
      ├─ tmp-desktop2.log, tmp-desktop.log, tmp-ftv-timing.log, tmp-pws.log
      ├─ smoke-femtovg-test6s.log, smoke-software-test6s.log, smoke-femtovg-demo.log,
      │  smoke-femtovg-demo2.log, smoke-femtovg-pulse.log, smoke-femtovg-test1.log,
      │  smoke-software-demo.log
      ├─ demo-femtovg-degraded-screencap/run1.log (+ external-metrics)
      └─ shots-femtovg-invalid-screencap/shot_{before,mid,after}.png（抓到遮挡窗口，已判定无效）
```

（`crate/target/` 构建缓存约 2.1 GiB 已清理；`vendor/` 约 0.7 MiB；`results/` 约 63 MiB，含两枚 exe 与 6 组 BMP/PNG。）

---

## 6. 可入档摘要

- **完成范围**：T0.2-1 全部完成。在 `profile/t02-1/` 复制并扩展 T0.1 变体 crate，保留 1000 行 `ListView` 与自绘标题栏，构建 `software`（`--no-default-features --features software`）与 `femtovg`（默认特性）两后端；用非激活窗口（`with_active(false)`+`WS_EX_NOACTIVATE`+`SW_SHOWNOACTIVATE`、非置顶、右下角 (445,90) 1475×950、可见 ≤6.9 s）向真实 HWND 经 `PostMessageW` 投递 `WM_MOUSEMOVE`+`WM_MOUSEWHEEL(-120)`（16 ms/步、6 s）触发真实 `Flickable` 滚轮动画与 `ListView` 虚拟化滚动；用 `PrintWindow` 截图证实两后端行号真实位移；每后端 3 轮测量进程 CPU、事件循环 8 ms 探针唤醒间隔、步进抖动、投递→content-y 响应延迟、content 更新/突发批次、femtovg `RenderingNotifier` 帧数与渲染回调耗时、内存（WS/Commit/Private + software 外部 PWS）。
- **涉及文件或模块**：全部新增于 `prototype/ui-eval/slint-eval/profile/t02-1/`：`REPORT.md`、`crate/{Cargo.toml,Cargo.lock,build.rs,src/main.rs,ui/app.slint,vendor/i-slint-backend-winit/}`、`scripts/{run-scroll.ps1,summarize.py,bmp2png.py}`、`results/{exe-femtovg.exe,exe-software.exe,build-*.log,scroll-software/*,scroll-femtovg/*,demo-software/*,demo-femtovg/*,shots-software/*,shots-femtovg/*,summary.csv,summary.md,anomaly/*}`。未改动 `variants/`、`attrib/`、`slint-eval/` 既有文件、docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore 或 C# 代码；未 git commit；`crate/target/` 已清理。
- **验证证据（命令与结果、实测数值）**：
  - 构建：`cargo build --release`（femtovg，15,899,648 B）、`cargo build --release --no-default-features --features software`（software，14,793,728 B）均成功。
  - 真实位移：software demo 截图行号 0001–0015 / 0px → 0107–0121 / -4007px → 0225–0239 / -8520px（=142×60）；femtovg 0001–0015 / 0px → 0069–0083 / -2067px → 0127–0141 / -4800px（=80×60）；主测最终位移 software -21720px（362×60）、femtovg -21540px（359×60），与步数精确吻合。
  - 性能（3 轮中位，18:14–18:17，`input_desktop=Default`、`covered_grid_pct=0.0`、`noactivate=true`、`topmost=false`、`foreground_is_ours=false`、`visible_ms=6875/6887`）：**software** 362 步/6 s（步间隔 p50 16.45/p95 17.04/max 22.37 ms）、探针 111.54 Hz（p50 8.54/p95 13.08/max 15.61 ms）、content-y 变化 321.3/s、突发批次 171.4/s（p50 5.79/p95 9.33/max 10.60 ms）、投递→变化 p50 0.025/p95 0.123/max 2.38 ms、CPU 1937.5 ms/6 s=32.28% 单核、5.352 ms/步、1.018 ms/content 变化、≈1.89 ms/突发；WS 27.31→27.71、Commit 10.43→10.73、PWS 9.84→9.86 MiB。**femtovg** 359 步/6 s（59.8 Hz，359 帧/6 s）、步间隔 p50 16.64/p95 17.43/max 18.90 ms、探针 59.83 Hz（p50 16.72/p95 19.57/max 26.21 ms）、渲染回调 mean 2.892/p50 2.651/p95 4.412/p99 4.725/max 5.303 ms、投递→变化 p50 0.059/p95 0.077/max 18.44 ms、CPU 1687.5 ms/6 s=28.06% 单核、4.701 ms/步(=帧)；WS 80.22→80.86、Commit 148.37→143.21 MiB。
  - 结论：**software 后端在本场景满足 60 Hz / 16.7 ms 帧预算**（每步 CPU 5.35 ms，事件循环迭代 p95 13.1 ms / max 15.6 ms，近似渲染批次 171/s，内存平稳），未见可见卡顿风险信号；femtovg 同样 60 Hz（渲染回调 2.89 ms、CPU 4.70 ms/步），CPU 略低约 12–14%，但 WS/Commit 高约 3–14 倍。与 T0.1 参考一致：software 真实滚动远低于全窗强制重绘 10.42 ms，量级介于其与列表局部失效 0.18–0.79 ms 之间；femtovg 真实滚动渲染回调（2.89 ms）高于 T0.1 无位移基准（1.2–1.7 ms）。
- **偏差与遗留**：仅合成窗口消息（无物理鼠标/触控板/触摸）、窗口为非激活后台窗口；software 无 `RenderingNotifier`，帧率/每帧耗时用 content 突发批次+探针+CPU/批代理；共享桌面出现环境性降速（femtovg 14.7–16.6 Hz 低 CPU、render 仍 ~3 ms；software CPU 两档），异常日志保留在 `results/anomaly/`，根因未定位，最终 3 轮为两后端均正常 60 Hz 时采集；femtovg `PrintWindow` 间歇性黑屏，屏幕 DC 回退抓到遮挡窗口已判定无效，femtovg 截图证据采用 17:54 正常抓取（与最终 exe 仅差诊断字段）；femtovg 外部 PWS 未取到、software 外部 PWS active_end 缺失；`Cargo.toml` 以 `[patch.crates-io]` vendored `i-slint-backend-winit` 仅加 `.with_active(false)`（1 行）以满足非激活约束；未测 100% DPI/4K/高刷/多屏/长时漂移/物理输入；`crate/target/` 已清理。
- **下一步**：① 主代理验收后把本报告结论落盘至 `docs/design/低占用重构分阶段计划.md` 与当日 memory；② 如需更强证据，可在用户同意下用真实物理鼠标/触控板（或前台激活窗口）复测 1000 行列表滚动帧率/掉帧，并对比相邻重绘区域（可尝试 Slint 私有/自定义 software renderer 统计绘制次数）；③ 产品采用 software 前，评估实际滚动轮询频率（10–30 格/s）与更长列表/更复杂行（阴影/圆角/图片）下的 CPU 余量，以及 100% DPI/4K 下的每步成本（与像素面积线性相关，需重测）；④ 若采用 femtovg，需同时接受 80 MiB WS/143 MiB Commit 的内存占用并评估非前台/被遮挡窗口的 GL 呈现节流行为（本轮观察到 14.7–16.6 Hz 降速，需用户前台场景复核）。
