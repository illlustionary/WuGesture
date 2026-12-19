# 阶段 0 · T0.2-2 实测报告：Slint `software` 后端生命周期 / 托盘驻留 / 销毁重建（对照 femtovg）

> 执行者：T0.2-2 子代理。日期：2026-12-19。
> 仅新增/修改 `prototype/ui-eval/slint-eval/profile/t02-2/` 下文件；未改动 `variants/`、`attrib/`、`t02-1/`、`slint-eval/` 既有文件、docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore 或 C# 代码；未 git commit；`crate/target/` 已在交付前 `cargo clean`（回收 1.9 GiB），最终 exe 副本保留在 `results/exe-*.exe`。
> 环境：Windows 10 专业工作站版 10.0.19045（x64/MSVC），AMD Ryzen 5 5500U（6 核 12 线程），约 14.87 GiB RAM，单显示器 1920×1080 @ 60 Hz @ 125%（120 DPI），共享交互式桌面（其他任务/窗口并行）。Rust / Cargo 1.100.1，`slint = "=1.19.1"`，`slint-build = "=1.19.1"`，`windows = "0.101.0"`；winit 0.30.13（由 vendored `i-slint-backend-winit 1.19.1` 依赖，版本沿用 T0.1/T0.2-1 的 `Cargo.lock`）。
> 单位：内存均为 **MiB（1 MiB = 1,048,576 B）**；时间 ms；CPU 为进程 `TotalProcessorTime`（GetProcessTimes 粒度约 15.6 ms，表内为 5 s 静止窗归一值）。

---

## 0. 结论摘要

1. **保活与隐藏/恢复（`run_event_loop_until_quit()`）：可行，隐藏不省内存、隐藏态无渲染活动。**
   - software：B **27.38 / 9.54 / 10.39**（WS / PWS / Commit，3 轮中位，下同）→ H **27.40 / 9.54 / 10.39**（Δ +0.02 / 0 / 0 MiB）→ R（再 `show()`）**27.49 / 9.61 / 10.46**（较 B +0.11 / +0.07 / +0.07 MiB；8 线程、226 句柄全程不变）。
   - H 状态 3/3 轮静止 5 s CPU **0.000 ms**（全部 H 轮次；无渲染活动推断见 §4.3），同时 1 Hz 心跳 Timer 持续触发（每轮 22 次，H 期间 `hb_ticks` 7→14），事件循环存活；再 `show()` 后 `is_visible=true`、`minimized=false`，`PrintWindow(PW_CLIENTONLY|PW_RENDERFULLCONTENT)` 截图 100% 非黑，列表第 0001–0015 行完整可见。
2. **托盘（内置 `SystemTrayIcon`，默认 `run_event_loop()`）：可行，托盘事件程序化调用可唤起窗口。**
   - 托盘可见时（`SlintSystemTrayWindow` 辅助窗在进程窗口枚举中 `tray_helper_windows=1`），主窗 `hide()` 或 hide+drop 后默认 `run_event_loop()` **不退出**（B→H→R / B→D→R 各 3 轮完整）。
   - 向托盘辅助窗投递 `PostMessageW(hwnd, WM_APP+1 = 0x8001, wParam=1, lParam=WM_LBUTTONUP)`（与 Windows shell 真实左键回调同一消息，`i-slint-core-1.19.1/items/system_tray/windows.rs` 的 `WM_TRAYICON`/`WM_LBUTTONUP` 分支）→ `clicked` → 托盘 `show-window` 回调 → `app.show()`：**3/3 轮成功**（`reshow_source=tray_wndproc_message`，投递后 350 ms 检查 `visible=true`），无需物理点击/前台/置顶。**未触发**回调 fallback（`invoke_show_window()` 备用路径未用上）。
   - tray-hide：B **28.25 / 9.68 / 10.57** → H **28.27 / 9.68 / 10.57** → R **28.38 / 9.75 / 10.64**（较 until-quit-hide 高约 0.85 MiB WS、19 个句柄；H 静止 CPU 3/3 轮 0.000 ms）。
3. **销毁/释放主窗口：software 下确实回落，重建可用且内存回升。**
   - `until-quit-drop`：B **27.45 / 9.57 / 10.45** → D（hide+drop 组件，HWND 已不存在、事件循环存活）**21.83 / 3.72 / 4.66**（Δ **−5.62 / −5.85 / −5.79 MiB = −20.5% / −61.1% / −55.4%**；句柄 226→224）→ R（重建新窗口并 `show()`）**27.84 / 9.71 / 10.58**（较 B +0.39 / +0.14 / +0.13 MiB）。
   - `tray-drop`：B **27.82 / 9.34 / 10.22** → D **22.10 / 3.39 / 4.25**（Δ **−5.72 / −5.95 / −5.97 MiB = −20.6% / −63.7% / −58.4%**；句柄 245→243）→ R **28.12 / 9.42 / 10.31**（较 B +0.30 / +0.08 / +0.09 MiB）。
   - **托盘常驻 + 关窗销毁主窗口（D 态）software 为 WS 21.8–22.1 / PWS 3.4–3.7 / Commit 4.3–4.7 MiB**，8 线程、224/243 句柄、静止 CPU 0.000 ms/5 s；重建后 R' 截图确认 1000 行列表完整绘制（行 0001–0015 可见）。
4. **默认循环的坑复核：software 同样中招，且退出更快。** `run_event_loop()` + `hide()` 后事件循环返回耗时 **3 / 6 / 8 ms（中位 6 ms）**（femtovg 对照 34 / 40 / 41 ms，中位 40 ms；W6 femtovg 为 28–31 ms）。原因同 W6：窗口 hide 后 keep-alive 计数归零触发退出；`run_event_loop()` 的退出与 Timer/心跳无关（心跳 Timer 不持有 keep-alive）。**因此“关窗最小化到托盘”必须用可见 `SystemTrayIcon` 或 `run_event_loop_until_quit()`，不能只靠 `hide()`。**
5. **femtovg 对照（同一 T0.2-2 非激活 harness，3 轮中位）**：B→H 基本不回落（−0.06~−0.07）；D 态 **66.27 / 39.18 / 113.62**（until-quit-drop）与 **67.03 / 39.80 / 107.63**（tray-drop），与 W6（65.75–67.3 / 38.2–39.6 / 104.8–114.8）一致；重建 R 为 77.61/50.51/139.49 与 78.11/50.86/138.80。femtovg H 状态 `RenderingNotifier` 直接计数 **frames_in_H = 0**（6/6 隐藏轮），重建 R' 渲染 10–11 帧；句柄约 2,456–2,492（D 约 1,379–1,383），7 线程。
6. **托盘驻留可行性结论：`software` 后端适合“关窗最小化到托盘常驻、再唤起”的桌面应用。**
   - 推荐实现路径：**内置 `SystemTrayIcon`（托盘常驻）+ 默认 `run_event_loop()`**；关窗/隐藏时二选一：
     - **只 `hide()`（保留组件）**：实现最简单、无重建成本，但内存维持 B 水平（software 约 28.3 / 9.7 / 10.6 MiB，仍达标；femtovg 约 82 / 55 / 144 MiB 不可接受）。
     - **hide + drop 主窗口、唤起时重建（真想省内存）**：software 后台常驻 D 态可降到约 **22 / 3.5 / 4.5 MiB**（仍满足 20–40 / 8–15 目标区间且余量大）；代价是重建 1000 行模型与窗口（实测 R' 约 0.8 s 内可显示、内存回到约 28 / 9.4–9.7 / 10.3–10.6 MiB），且 `SystemTrayIcon` 与 `Window` 各有独立 Globals，重建后需重新绑定/同步状态。
   - 若不需要托盘：`run_event_loop_until_quit()` 可在无托盘情况下 hide/show/销毁重建（无托盘辅助窗、句柄 226、WS 约低 0.85 MiB），退出用显式 `quit_event_loop()`。
   - 备选全部达标：托盘图标/菜单能力依赖 Slint 1.19.1 `SystemTrayIcon`（Windows 走 `Shell_NotifyIconW`，`SlintSystemTrayWindow` 隐藏顶层窗）；**右键菜单在 Slint 内部会用 `GetCursorPos`+`TrackPopupMenu`+`SetForegroundWindow`，需用户物理右键菜单才能验证，本轮未做**；真实鼠标左键点击托盘图标、通知区图标可见性（可能折叠在溢出区）与幽灵图标检查均未做（需人工目视/物理点击）。

---

## 1. 方法与环境

### 1.1 Crate 与 UI（相对 `variants/crate` 的改造）

`profile/t02-2/crate/` 由 `profile/variants/crate/`（T0.1 W6 生命周期 harness，含 1000 行 `ListView`、自绘标题栏与 `TrayIcon inherits SystemTrayIcon` 的 `ui/app.slint`）与 `profile/t02-1/crate/` 的以下内容组合而成：

1. `ui/app.slint`：原样复制自 `variants/crate/ui/app.slint`（1000 行列表、`TrayIcon` 根级组件、窗口标题 `"WuGesture Slint Eval"`），未改 UI。
2. `Cargo.toml` / `Cargo.lock` / `build.rs` / `vendor/i-slint-backend-winit/`：复制自 `t02-1/crate`（同一 `slint = "=1.19.1"`、feature 组合 `femtovg` / `software`；`[patch.crates-io] i-slint-backend-winit = { path = "vendor/i-slint-backend-winit" }`，上游 1.19.1 副本仅 1 行改动：`winitwindowadapter.rs:957` 的 `WindowAttributes::default()...with_active(false)`，使首次 `ShowWindow` 走 `SW_SHOWNOACTIVATE`）。`Cargo.toml` 仅更新 `description`。
3. `src/main.rs`：重写为只实现 `--lifecycle <mode>` 的 T0.2-2 harness（约 1,700 行），保留 1000 行模型与托盘组件，新增：
   - 模式：`default-hide`、`until-quit-hide`、`until-quit-drop`、`tray-hide`、`tray-drop`（另保留 `minimize-restore` 代码路径但**本轮未运行**，避免 `SW_RESTORE` 激活窗口）；
   - **1 Hz 心跳**：`Timer::Repeated(1000 ms)` 每次输出 `HEARTBEAT t_ms=... ticks=N`（全模式；`default-hide` 在循环返回后自然停止）；
   - **状态标记** `STATE_{B,H,D,R} ... t_ms=... frames_total=... hb_ticks=... visible=... minimized=...` 与 `STATE_END`（供外部探针分态采样）；每状态附 `PROC_WINDOWS`（本进程顶层窗口枚举，识别主窗 `WuGesture Slint Eval` 与托盘辅助窗 `SlintSystemTrayWindow`）、`WIN_STATE`（`exstyle`、`WS_EX_NOACTIVATE`、`WS_EX_TOPMOST`、`visible`、`foreground_is_ours`、24×16 网格遮挡率、`input_desktop`）；
   - **截图**：`--shot-dir` 指定目录，在 B/R 状态标记时用 `PrintWindow(PW_CLIENTONLY|PW_RENDERFULLCONTENT=3)`→`PrintWindow(1)`→窗口 DC `BitBlt` 顺序抓客户区 32bpp BMP（无屏幕 DC 回退，避免抓到遮挡窗口；输出 `SHOT tag=... ok=... method=... nonblack_pct=... mean_luma=...`）；
   - **托盘事件程序化触发（tray-hide）**：找到本进程 `SlintSystemTrayWindow` 后 `PostMessageW(hwnd, 0x8001, 1, 0x0202)`（`WM_APP+1` / `uID=1` / `WM_LBUTTONUP`，即 shell 左键回调消息）→ Slint `wnd_proc` → `clicked` → `on_show_window` → `app.show()`；350 ms 后若仍不可见才调用 `invoke_show_window()` 备用回调（本轮 3/3 轮未用到备用路径）；
   - **非激活措施（三重）**：① vendored backend `.with_active(false)`（首次 `show()` 走 `SW_SHOWNOACTIVATE`）；② 线程局部 `WH_CBT` 钩子在 `HCBT_CREATEWND` 追加 `WS_EX_NOACTIVATE`；③ 实测发现 winit 每次 show/hide 转换都会用自身 flag 重写 `GWL_EXSTYLE`（`window_state.rs::apply_diff` 的 `to_window_styles`），把 ② 加上的位冲掉——因此 harness 在每次 `show()` 后 +100 ms（重建 +120 ms）、`hide()` 后 +120 ms、以及每次 re-show 前重新 `SetWindowLongPtrW(GWL_EXSTYLE, ex | WS_EX_NOACTIVATE)` 并输出 `MARK noactivate_applied tag=... prev_exstyle=... new_exstyle=...`；`WIN_STATE` 证实各状态标记时刻 `noactivate=true`（见 §3.4 的瞬时说明）。全程**无** `HWND_TOPMOST`/`SetWindowPos`/`SetForegroundWindow`/`SetCursorPos`/`SendInput`/`mouse_event` 调用；
   - 窗口位置与尺寸同 T0.2-1：逻辑 (356, 72)，物理 1475×950@(445,90)（1920×1080@125%，非置顶）。

### 1.2 各模式时序（`--hold-ms` 默认 6800，`--heartbeat-ms` 默认 1000）

| 模式 | 事件循环 | 序列（相对 `t0≈show()`） | 每轮总时长（实测 STATE_END） |
|---|---|---|---:|
| `default-hide` | `slint::run_event_loop()` | 0 显示 → +0.4 s STATE_B → +7.2 s `hide()` → 循环返回退出 | ~7.3 s |
| `until-quit-hide` | `run_event_loop_until_quit()` | 显示 → +0.4 B → +7.2 `hide()` → +7.9 H → +14.1 `show()` → +14.9 R → +21.7 STATE_END → `quit_event_loop()` | ~22.5 s |
| `until-quit-drop` | `run_event_loop_until_quit()` | 显示 → +0.4 B → +7.2 `hide()`+drop 组件 → +8.0 D → +14.8 重建新窗口并 `show()` → +15.6 R → +22.4 STATE_END | ~22.6 s |
| `tray-hide` | `slint::run_event_loop()`（托盘可见保活） | 显示 + 托盘 `show()` → +0.5 B → +7.3 `hide()` → +8.0 H → +14.8 托盘消息 → `show()` → +15.7 R → +22.5 STATE_END | ~22.6 s |
| `tray-drop` | `slint::run_event_loop()`（托盘可见保活） | 显示 + 托盘 `show()` → +0.5 B → +7.3 `hide()`+drop 组件 → +8.1 D → +14.9 重建并 `show()` → +15.8 R → +22.6 STATE_END；退出后 `tray.hide()` | ~22.7 s |

- 每轮可见时长（由日志时间戳计算，见 `results/summary-transitions.csv`）：software B 7.279–7.428 s、R/R' 7.653–7.755 s；femtovg B 7.499–7.690 s、R 7.662–7.713 s；**全部 < 8 s**。隐藏/销毁状态停留约 7.5–7.6 s（≥ 探针 1.0–6.5 s 稳定窗）。
- 看门狗：exe 内置线程 90 s 超时打印 `WATCHDOG_TIMEOUT` 并 `exit(124)`；本轮 30 轮全部自然退出（`exit=clean`），无看门狗触发。

### 1.3 外部探针（`scripts/probe-lifecycle.ps1`，无 Add-Type / 置顶 / 前台 / 输入）

- 不使用 `Add-Type`、`SetWindowPos`、`HWND_TOPMOST`、`SetForegroundWindow`；只启动 exe（`Start-Process` 重定向 stdout/stderr，设置 `SLINT_BACKEND`）、轮询 stdout 文件、读 `Process` 属性与性能计数器。
- 标记发现：正则 `(?m)^STATE_([A-Z0-9_]+)\b.*?t_ms=(\d+)`；标记出现（≤ ~30 ms 轮询延迟）后状态时钟起算，每 ~150 ms 采样一次：`WorkingSet64`（WS）、性能计数器 `Process/Working Set - Private`（PWS）、`PrivateMemorySize64`（Commit/Private Bytes）、`Threads.Count`、`HandleCount`、`TotalProcessorTime`。
- 每状态内存取 **state_elapsed ∈ [1.0 s, 6.5 s]** 稳定窗样本中位数；静止 CPU = 首个 ≥1.0 s 样本与首个 ≥6.0 s 样本的 `TotalProcessorTime` 差值，按 5 s 归一（`static_cpu_ms_per_5s`）。每模式 3 轮，轮间取中位数（`probe-summary.json` 的 `aggregate_across_runs`）。
- 超时 `-TimeoutMs 70000` 强杀并记录；每轮结束 250 ms 后 `Get-Process -Name <exe>` 检查残留（记录 `leftover_pids` 并清理）。`ExtraArgs` 支持 `{outdir}`/`{run}` 占位符以给每轮独立 `--shot-dir`。
- 每轮产出：`run{k}.stdout.log`、`run{k}.stderr.log`、`run{k}.samples.csv`、`environment.json`、`probe-summary.json`、`probe-samples-all.csv`、`shots-run{k}/shot_{B,R}.png`。

### 1.4 构建与可执行文件（Release）

```powershell
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
$base = "D:\Workspace\WuGesture-refactor\prototype\ui-eval\slint-eval\profile\t02-2"
Set-Location "$base\crate"
cargo build --release --no-default-features --features software   # software，1m05s / 重编 58.9s
Copy-Item target\release\slint-variant.exe ..\results\exe-software.exe -Force
cargo build --release                                            # femtovg，2m48s
Copy-Item target\release\slint-variant.exe ..\results\exe-femtovg.exe -Force
```

| 后端 | 文件 | bytes | SHA-256 |
|---|---|---:|---|
| software | `results/exe-software.exe` | 14,717,952 | `754217203F81A99BE59927EDF7B3EC991F4ECC28FBFE4554AB0D8C92576DA19C` |
| femtovg | `results/exe-femtovg.exe` | 15,824,384 | `850E7BA8E13669DCD28D7E3F9D15A472610BE73E47D74A46C6C7DE52A30E4FCE` |

构建日志：`results/build-software.log`、`results/build-femtovg.log`（仅剩 3 个告警：未使用变量/命名风格/未使用 mut，无错误）。构建缓存 `crate/target/` 已 `cargo clean`。

### 1.5 复现命令

```powershell
$base = "D:\Workspace\WuGesture-refactor\prototype\ui-eval\slint-eval\profile\t02-2"
# 正式矩阵（每个后端 5 模式 × 3 轮，约 5–6 分钟/后端）
foreach ($m in @("default-hide","until-quit-hide","until-quit-drop","tray-hide","tray-drop")) {
  & "$base\scripts\probe-lifecycle.ps1" -Exe "$base\results\exe-software.exe" -Backend winit-software `
      -OutDir "$base\results\lc-software\$m" -Runs 3 -ExtraArgs @("--lifecycle",$m,"--shot-dir","{outdir}\shots-run{run}") `
      -TimeoutMs 70000 -Label "t02-2 software $m"
  & "$base\scripts\probe-lifecycle.ps1" -Exe "$base\results\exe-femtovg.exe" -Backend winit-femtovg `
      -OutDir "$base\results\lc-femtovg\$m" -Runs 3 -ExtraArgs @("--lifecycle",$m,"--shot-dir","{outdir}\shots-run{run}") `
      -TimeoutMs 70000 -Label "t02-2 femtovg $m"
}
# 汇总（生成 results/summary.csv、summary-transitions.csv、summary.md）
python "$base\scripts\summarize.py"
# 截图：日志里的 SHOT 指向 BMP（交付前已按 bmp2png.py 全分辨率无损转同名 PNG 并移走 BMP）
python "$base\scripts\bmp2png.py" "<x.bmp>" "<x.png>" --max-width 900
```

矩阵运行原始控制台日志：`results/matrix-software.log`、`results/matrix-femtovg.log`。

---

## 2. 实测数据（3 轮中位数；每状态稳定窗 1.0–6.5 s）

原始机读汇总：`results/summary.csv`（各态内存/CPU）、`results/summary-transitions.csv`（逐轮转换与控制项）、`results/summary.md`。每轮原始日志/采样 CSV 在 `results/lc-{software,femtovg}/<mode>/run{k}.*`，完整 JSON 在各自 `probe-summary.json`。

### 2.1 software 后端（主目标）

| 模式 | 状态 | WS (MiB) | PWS (MiB) | Commit (MiB) | 线程 | 句柄 | 静止 CPU ms/5 s | 各轮静止 CPU ms/5 s | 各轮 WS / PWS / Commit (MiB) |
|---|---|---:|---:|---:|---:|---:|---:|---|---|
| `default-hide` | B 显示 | 26.95 | 9.22 | 10.08 | 8 | 226 | 0.000 | 0 / 15.415 / 0 | 27.05/26.95/26.92；9.32/9.22/9.20；10.21/10.08/10.06 |
| `until-quit-hide` | B 显示 | 27.38 | 9.54 | 10.39 | 8 | 226 | 0.000 | 0 / 0 / 15.842 | 27.37/27.42/27.38；9.53/9.57/9.54；10.38/10.43/10.39 |
| `until-quit-hide` | H 隐藏（组件保留） | 27.40 | 9.54 | 10.39 | 8 | 226 | **0.000** | 0 / 0 / 0 | 27.39/27.44/27.40；9.53/9.57/9.54；10.38/10.43/10.39 |
| `until-quit-hide` | R 再显示 | 27.49 | 9.61 | 10.46 | 8 | 226 | 0.000 | 0 / 31.000 / 0 | 27.47/27.53/27.49；9.60/9.63/9.61；10.45/10.50/10.46 |
| `until-quit-drop` | B 显示 | 27.45 | 9.57 | 10.45 | 8 | 226 | 0.000 | 0 / 0 / 0 | 27.45/27.45/27.40；9.57/9.59/9.54；10.45/10.47/10.41 |
| `until-quit-drop` | D 隐藏+销毁主窗 | **21.83** | **3.72** | **4.66** | 8 | 224 | **0.000** | 0 / 0 / 0 | 21.84/21.83/21.75；3.72/3.74/3.66；4.66/4.67/4.50 |
| `until-quit-drop` | R 重建后显示 | 27.84 | 9.71 | 10.58 | 8 | 226 | 0.000 | 0 / 0 / 0 | 27.88/27.84/27.75；9.72/9.71/9.63；10.59/10.58/10.48 |
| `tray-hide` | B 显示（托盘可见） | 28.25 | 9.68 | 10.57 | 8 | 245 | 0.000 | 0 / 0 / 0 | 28.26/28.25/27.84；9.69/9.68/9.37；10.58/10.57/10.25 |
| `tray-hide` | H 隐藏（托盘保活） | 28.27 | 9.68 | 10.57 | 8 | 245 | **0.000** | 0 / 0 / 0 | 28.28/28.27/27.89；9.69/9.68/9.38；10.58/10.57/10.26 |
| `tray-hide` | R 托盘消息唤起后显示 | 28.38 | 9.75 | 10.64 | 8 | 245 | 0.000 | 0 / 0 / 0 | 28.38/28.39/28.00；9.76/9.75/9.46；10.65/10.64/10.35 |
| `tray-drop` | B 显示（托盘可见） | 27.82 | 9.34 | 10.22 | 8 | 245 | 0.000 | 0 / 0 / 0 | 27.77/27.82/27.82；9.33/9.34/9.38；10.21/10.22/10.28 |
| `tray-drop` | D 隐藏+销毁主窗（托盘保活） | **22.10** | **3.39** | **4.25** | 8 | 243 | **0.000** | 0 / 0 / 0 | 22.02/22.10/22.12；3.34/3.39/3.43；4.21/4.25/4.32 |
| `tray-drop` | R 重建后显示 | 28.12 | 9.42 | 10.31 | 8 | 245 | 0.000 | 0 / 0 / 0 | 28.05/28.16/28.12；9.34/9.42/9.42；10.23/10.32/10.31 |

- 每轮稳定窗样本数：H/D 33–35 个（~150 ms 间隔 ×5.5 s）；`STATE_END` 后不再采样。
- **内存回落量**：hide 不回落（B→H：WS +0.02、PWS 0.00、Commit 0.00）；hide+drop 后 D 相对 B 回落 WS −5.62/−5.72、PWS −5.85/−5.95、Commit −5.79/−5.97 MiB（−20.5%/−20.6%、−61.1%/−63.7%、−55.4%/−58.4%）；重建 R' 后相对 B 仅高 +0.39/+0.30 (WS)、+0.14/+0.08 (PWS)、+0.13/+0.09 (Commit)。
- **句柄**：until-quit 系列 226（D 224），tray 系列 245（D 243；其中 tray-hide run3 H/R 见到 247 的瞬时值，中位 245）；线程恒为 8。
- **静止 CPU 离群**：30 个状态轮中仅 3 个非零：`until-quit-hide` B run3 = 15.842、R run2 = 31.000（2 个 ~15.5 ms 时钟 tick），`default-hide` B run2 = 15.415；均为 5 s 窗内 1–2 个调度/心跳 tick 量级，中位数 0.000。H/D 状态 6+6 轮全部为 0.000 ms。

### 2.2 femtovg 对照（同一 T0.2-2 harness，3 轮中位数）

| 模式 | 状态 | WS | PWS | Commit | 线程 | 句柄 | frames_in_H / R | 静止 CPU ms/5 s（各轮） |
|---|---|---:|---:|---:|---:|---:|---|---|
| `default-hide` | B 显示 | 82.49 | 55.72 | 144.38 | 7 | 2456 | — | 0 / 109.803 / 0 |
| `until-quit-hide` | B 显示 | 81.75 | 54.92 | 142.56 | 7 | 2456 | — | 0 / 0 / 0 |
| `until-quit-hide` | H 隐藏 | 81.68 | 54.83 | 142.40 | 7 | 2456 | **0**（3/3） | 0 / 0 / 0 |
| `until-quit-hide` | R 再显示 | 81.69 | 54.82 | 142.40 | 7 | 2460 | 0（3/3） | 0 / 0 / 0 |
| `until-quit-drop` | B 显示 | 80.57 | 53.77 | 142.69 | 7 | 2456 | — | 0 / 0 / 15.653 |
| `until-quit-drop` | D 销毁主窗 | 66.27 | 39.18 | 113.62 | 7 | 1379 | — | 0 / 0 / 0 |
| `until-quit-drop` | R 重建后显示 | 77.61 | 50.51 | 139.49 | 7 | 2484 | **10–11** | 0 / 0 / 15.777 |
| `tray-hide` | B 显示 | 82.14 | 55.19 | 143.60 | 7 | 2460 | — | 0 / 0 / 0 |
| `tray-hide` | H 隐藏 | 82.08 | 55.12 | 143.53 | 7 | 2460 | **0**（3/3） | 0 / 0 / 0 |
| `tray-hide` | R 托盘消息唤起 | 82.12 | 55.12 | 143.53 | 7 | 2464 | 0（3/3） | 0 / 0 / 0 |
| `tray-drop` | B 显示 | 81.31 | 54.37 | 142.82 | 7 | 2460 | — | 0 / 0 / 0 |
| `tray-drop` | D 销毁主窗 | 67.03 | 39.80 | 107.63 | 7 | 1383 | — | 0 / 0 / 0 |
| `tray-drop` | R 重建后显示 | 78.11 | 50.86 | 138.80 | 7 | 2492 | **10–11** | 0 / 0 / 0 |

- femtovg 逐轮范围：D（until-quit-drop）WS 65.02–66.31、PWS 37.95–39.24、Commit 112.50–114.17；D（tray-drop）WS 66.08–67.27、PWS 38.87–40.06、Commit 107.31–118.20；与 W6 的 65.75–67.3 / 38.2–39.6 / 104.8–114.8 吻合。
- 与 W6（T0.1）对照：W6 `default-hide` hide 后 28/31/31 ms（本次 34/40/41 ms，量级一致，略高）；W6 `until-quit-hide` B/H/R ≈ 81.97/81.87/81.89（本次 81.75/81.68/81.69）；W6 `tray-hide` ≈ 81.11/81.07/81.12（本次 82.14/82.08/82.12）；W6 `until-quit-drop` D 65.75–67.32 / 38.23–39.87 / 104.81–116.17、R 78.04–79.27 / 50.50–51.79 / 139.55–139.75（本次 D 66.27/39.18/113.62、R 77.61/50.51/139.49）；W6 `tray-drop` D 65.79–67.68 / 38.19–40.05 / 114.02–117.11、R 77.59–78.50 / 49.94–50.88 / 139.40–140.03（本次 D 67.03/39.80/107.63、R 78.11/50.86/138.80）。差异在共享桌面/GL 驱动波动量级内。
- **software 与 femtovg 对比**：software B 内存约为 femtovg 的 1/3（WS 27–28 vs 81–82）、PWS 约 1/6（9.3–9.7 vs 54–56）、Commit 约 1/13（10.1–10.6 vs 142–144）；D 后 software 22 vs femtovg 66–67；句柄 226–245 vs 2,456–2,492。PWS/Commit/句柄差异与 W5 判断一致（software 不加载 GL/GPU 驱动与大量 GDI/USER 句柄）。

### 2.3 转换、可见时长与控制项（逐轮明细见 `results/summary-transitions.csv`）

| 后端 | 模式 | hide→循环返回 ms（3 轮） | 可见时长 B / R（逐轮） | 心跳总数 | 说明 |
|---|---|---|---:|---:|---|
| software | `default-hide` | **3 / 6 / 8**（中位 6） | 7293/7299/7284 ms；— | 7 | hide 后循环返回，进程自行退出（`exit=clean`）；仅采到 B |
| software | `until-quit-hide` | — | B 7291/7289/7279；R 7681/7679/7703 | 22 | 循环在 H/R 持续存活；R 后退出用 `quit_event_loop()` |
| software | `until-quit-drop` | — | B 7286/7290/7293；R' 7663/7668/7662 | 22 | D 时 `main_present=0`，循环存活 |
| software | `tray-hide` | — | B 7428/7405/7404；R 7675/7755/7670 | 22 | 默认循环由托盘保活；3/3 经托盘消息唤起 |
| software | `tray-drop` | — | B 7398/7414/7409；R' 7653/7671/7657 | 22 | 默认循环由托盘保活；重建成功 |
| femtovg | `default-hide` | **34 / 40 / 41**（中位 40） | 7528/7550/7557 ms；— | 7 | 同上 |
| femtovg | `until-quit-hide` | — | B 7515/7519/7499；R 7701/7692/7713 | 22 | `frames_in_H=0`、`frames_in_R=0` |
| femtovg | `until-quit-drop` | — | B 7501/7515/7564；R' 7672/7664/7701 | 22 | D 时 `main_present=0`；R' 渲染 11/10/10 帧 |
| femtovg | `tray-hide` | — | B 7665/7658/7628；R 7668/7682/7672 | 22 | 3/3 经托盘消息唤起 |
| femtovg | `tray-drop` | — | B 7690/7650/7651；R' 7666/7662/7697 | 22 | R' 渲染 11/11/11 帧 |

- 30 轮全部 `exit=clean`、`timed_out=False`、`leftover_pids=[]`；`WATCHDOG_TIMEOUT`/`ERROR` 行 0 条。矩阵结束后 `Get-Process` 检查无 `slint-variant`/`exe-software`/`exe-femtovg` 残留进程。
- 每轮 `input_desktop=Default`（解锁会话交互桌面）；全部 `WIN_STATE` 行中 `topmost=true` 0 次、`foreground_is_ours=true` 0 次。
- `visible_B_ms` 为 `MARK hide_called t_ms`（`t0≈show()`，show 之后 ~10–20 ms 才打印 LIFECYCLE）；`visible_R_ms` 为 `STATE_END − (reshow_called | tray_show_window_cb | recreated_shown)`。全部 ≤ 7755 ms < 8000 ms。

---

## 3. 关键证据摘录

### 3.1 默认循环 + hide：software 与 femtovg 都在毫秒级退出

```
# software default-hide run1（results/lc-software/default-hide/run1.stdout.log）
LIFECYCLE mode=default-hide ... backend_env=winit-software notifier=err:The rendering backend does not support rendering notifiers.
STATE_B t_ms=419 frames_total=0 hb_ticks=0 visible=true ...
MARK hide_called t_ms=7293 is_visible=false hb_ticks=7
MARK event_loop_returned t_ms=7296 hide_to_return_ms=3 hb_ticks=7
STATE_END t_ms=7296 exit_reason=default_loop_returned

# femtovg default-hide run1
MARK hide_called t_ms=7528 is_visible=false hb_ticks=7
MARK event_loop_returned t_ms=7562 hide_to_return_ms=34 hb_ticks=7
```

结论：software 下 `hide()` 使 `run_event_loop()` 在 3–8 ms 内返回（与 femtovg 同样“最后一个可见窗口隐藏 → keep-alive 归零 → 退出”）；1 Hz 心跳 Timer 不持有 keep-alive，故不能靠 Timer 保活。

### 3.2 心跳证明隐藏态事件循环存活（software until-quit-hide run1）

```
HEARTBEAT t_ms=7020 ticks=7
MARK hide_called t_ms=7291 is_visible=false hb_ticks=7
STATE_H t_ms=8002 ... hb_ticks=7 visible=false ...
HEARTBEAT t_ms=8020 ticks=8 ...（每 1000 ms 持续，至 ticks=14）
MARK state_H_end t_ms=14809 frames_in_H=0 hb_ticks=14
MARK reshow_called t_ms=14811 result_ok=true is_visible=true
```

- H 期间共 7 次心跳（ticks 8–14），`hb_ticks` 到 `STATE_END` 为 22；`frames_in_H=0` 为 software 的占位（`set_rendering_notifier` 返回 `err:The rendering backend does not support rendering notifiers.`，不可用），软件后端无直接帧计数，见 §4.3。

### 3.3 托盘：默认循环保活 + 真实 wndproc 消息唤起（software tray-hide run1/2/3）

```
LIFECYCLE mode=tray-hide ... notifier=err:... tray_shown=true tray_hwnd_present=true
PROC_WINDOWS tag=B ... main_present=1 main_visible=1 tray_helper_windows=1 detail=[Window Class:WuGesture Slint Eval:vis,SlintSystemTrayWindow::hid,Winit Thread Event Target::vis,...]
MARK hide_called t_ms=7428 is_visible=false
PROC_WINDOWS tag=H ... main_present=1 main_visible=0 tray_helper_windows=1
STATE_H t_ms=8146 ... hb_ticks=8 visible=false ...
HEARTBEAT t_ms=...（每 1000 ms 持续）
MARK state_H_end t_ms=14952 frames_in_H=0 hb_ticks=14
WIN_STATE tag=PRE_TRAY_POST t_ms=14953 ... exstyle=0x08040110 noactivate=true topmost=false visible=false foreground_is_ours=false
MARK tray_event_post t_ms=14957 hwnd=0x1270594 ok=true msg=0x8001 uid=1 event=WM_LBUTTONUP
WIN_STATE tag=PRE_TRAY_CB_SHOW t_ms=14959 ... noactivate=true topmost=false visible=false
MARK tray_show_window_cb t_ms=14958           # Slint wnd_proc → clicked → show-window 回调
MARK tray_cb_reshow t_ms=14968 result_ok=true is_visible=true
MARK tray_event_check t_ms=15309 visible_350ms_after_post=true
STATE_R t_ms=15766 ... visible=true ... reshown_after_tray=1 reshow_source=tray_wndproc_message
WIN_STATE tag=R t_ms=15776 ... noactivate=true topmost=false visible=true foreground_is_ours=false
PROC_WINDOWS tag=R ... main_visible=1 tray_helper_windows=1
STATE_END t_ms=22633 visible=true minimized=false frames_in_R=0 hb_ticks=22 exit_reason=tray_hide_done
MARK tray_hidden t_ms=22633 tray_hwnd_present=true   # tray.hide() 后 helper HWND 仍在，进程退出释放
```

- 3/3 轮 `src=['tray_wndproc_message']`、`tray_event_check=true`，fallback 回调 0 次。`tray.hide()` 只发 `NIM_MODIFY(NIS_HIDDEN)`（Slint 源码），helper 窗口在进程结束 `PlatformTray::drop` 时 `NIM_DELETE + DestroyWindow`。
- 说明：这是程序化投递与 shell 左键相同的回调消息，走的是 Slint 托盘窗口过程与业务回调；**不是**物理鼠标点击（未调用 `SendInput`/`SetCursorPos`），也**不是**对通知区图标位置的点击验证。

### 3.4 非激活显示的实际行为（重要偏差，已如实记录）

- `WIN_STATE` 统计（software+femtovg 全部 30 轮）：状态标记 `B`（30 次）、`H`（12 次）、`R`（24 次）、`PRE_RESHOW`/`PRE_TRAY_CB_SHOW`/`PRE_TRAY_POST` 全部 `noactivate=true`、`topmost=false`、`foreground_is_ours=false`；`topmost=true` 或 `foreground_is_ours=true` 出现 **0 次**。
- 但 winit 在 show/hide 转换时会用内部 flag 重建 `GWL_EXSTYLE`，把 `WH_CBT` 钩子加的 `WS_EX_NOACTIVATE` 冲掉，因此以下**瞬时日志**显示 `noactivate=false`：`JUST_HIDDEN`（6）、`HIDDEN`（12）、`HIDDEN_BEFORE_DROP`（12）、`RESHOWN_AT_CALL`（6）。harness 随即重新置位并记录 `MARK noactivate_applied ... new_exstyle=0x08040110`（show 后 ~100 ms / hide 后 ~120 ms / 重建 show 后 ~120 ms）。示例（software until-quit-hide run1）：

```
MARK noactivate_applied tag=AFTER_SHOW t_ms=115 prev_exstyle=0x00040110 new_exstyle=0x08040110
WIN_STATE tag=B ... exstyle=0x08040110 noactivate=true ...
MARK hide_called ...                          → WIN_STATE tag=HIDDEN ... exstyle=0x00040110 noactivate=false
MARK noactivate_applied tag=HIDDEN_AFTER_HIDE t_ms=7422 prev_exstyle=0x00040110 new_exstyle=0x08040110
WIN_STATE tag=H ... noactivate=true visible=false ...
WIN_STATE tag=PRE_RESHOW ... noactivate=true   # re-show 的 ShowWindow(SW_SHOW) 执行时该位在场
MARK reshow_called ... is_visible=true
WIN_STATE tag=RESHOWN_AT_CALL ... exstyle=0x00040110 noactivate=false  # winit 在 ShowWindow 之后重写
MARK noactivate_applied tag=AFTER_RESHOW t_ms=14899 ... new_exstyle=0x08040110
WIN_STATE tag=R ... noactivate=true visible=true foreground_is_ours=false
```

- 首次显示由 vendored `.with_active(false)` 保证 winit 使用 `SW_SHOWNOACTIVATE`（`MARK noactivate_applied tag=AFTER_SHOW` 发生在 show 后 ~110 ms，说明此前首次 show 不依赖 exstyle 位）；re-show（同一窗口）时 `PRE_RESHOW`/`PRE_TRAY_CB_SHOW` 均确认 `noactivate=true` 在 `ShowWindow` 前已置位；重建的新窗口首次 show 同样因 `with_active(false)` 走 `SW_SHOWNOACTIVATE`，随后 `AFTER_RECREATE_SHOW` 补位。全部状态 `foreground_is_ours=false`，`WIN_STATE`/`PROC_WINDOWS` 中无前台抢占。
- 遮挡：`covered_grid_pct` 随共享桌面上其他窗口遮挡情况在 0.0（未被遮挡）与 100.0（被完全遮挡）之间变化（120 条 `WIN_STATE`：19 条 0.0、101 条 100.0；其中 B/R 状态 54 条：17 条 0.0、37 条 100.0）。窗口始终非置顶；被遮挡时仍 `visible=true`，内容验证依赖 `PrintWindow` 截图而非屏幕可见性。

### 3.5 销毁与重建（software tray-drop run2，节选）

```
LIFECYCLE mode=tray-drop ... tray_shown=true tray_hwnd_present=true
STATE_B t_ms=534 ... visible=true ... tray_shown=1
PROC_WINDOWS tag=B ... main_present=1 main_visible=1 tray_helper_windows=1
MARK hide_called t_ms=7414 is_visible=false
MARK component_dropped t_ms=7428
PROC_WINDOWS tag=AFTER_DROP ... main_present=1 main_visible=0 tray_helper_windows=1   # drop 后立即：HWND 尚未销毁
STATE_D t_ms=8230 ... hb_ticks=8 main_window_destroyed_tray_alive=1
PROC_WINDOWS tag=D ... main_present=0 main_visible=0 tray_helper_windows=1           # +800 ms：主窗 HWND 已不存在
MARK state_D_start ... main_hwnd_present=false tray_hwnd_present=true
MARK state_D_end t_ms=15042 hb_ticks=15 main_hwnd_present=false tray_hwnd_present=true
MARK recreated_shown t_ms=15045 notifier2=err:...
MARK noactivate_applied tag=AFTER_RECREATE_SHOW t_ms=15166 prev_exstyle=0x00040110 new_exstyle=0x08040110
STATE_R t_ms=15846 ... visible=true ... recreated_window_tray_alive=1
PROC_WINDOWS tag=R ... main_present=1 main_visible=1 tray_helper_windows=1
SHOT tag=B ... ok=true method=printwindow3 nonblack_pct=100.00 ...   # 见 §3.6
STATE_END t_ms=22716 visible=true minimized=false ... exit_reason=tray_drop_done
MARK tray_hidden t_ms=22716 tray_hwnd_present=true
```

- `drop(app)` 后 `AFTER_DROP`（同一回调内）仍枚举到隐藏的主窗 HWND；`STATE_D`（drop 后 800 ms）时 `main_present=0`——即窗口销毁在事件循环后续迭代完成（异步）。D 状态持续 6.8 s 内 `main_hwnd_present=false`、托盘 helper 存在、心跳从 8 到 15（事件循环存活）。
- `until-quit-drop` 同机制，`D_start main_hwnd_present=false` 3/3 轮，重建后 `STATE_R visible=true`。

### 3.6 截图与“再显示后内容可见”

- 全部截图在 B/R 状态标记时刻用 `PrintWindow` 抓取：software 15 张 B + 12 张 R **全部 `method=printwindow3`、`nonblack_pct=100.00`、`mean_luma≈230.2–230.7`**；femtovg 27 张也全部 `printwindow3` 100% 非黑（mean_luma≈230.6–230.7；smoke 中曾出现 `printwindow1` 6.11% 的无效抓取，未计入正式数据）。
- 人工目视（已看渲染图）：`results/shots-software/until-quit-hide_R_run1.png`、`tray-hide_R_run1.png`、`tray-drop_R_run1.png`、`until-quit-drop_R_run1.png` 均显示完整界面：左侧“手势配置表单”各控件（下拉框/开关/勾选/按钮/中文文本），右侧“手势列表”表头与 **0001–0015 行**（含“三指下滑…长按拖拽”、快捷键、范围、状态“已禁用/已启用”、分类），标题栏 `WuGesture · Slint 评估样例`，状态栏完整；隐藏前 B 截图与 R 截图内容一致（无空白/无花屏）。femtovg 代表图 `results/shots-femtovg/tray-hide_R_run1.png` 同样显示完整界面（行 0001–0015）。
- 全部 54 张原始截图（每轮 shots-run{k}/shot_B、shot_R）位于 `results/lc-{software,femtovg}/<mode>/shots-run{1..3}/shot_{B,R}.png`。**说明**：exe 原始输出为 BMP（日志 `SHOT path=...bmp`）；交付前用 `bmp2png.py`（无缩放，全分辨率 1475×950 无损转 PNG）转换并移除了 54 个 BMP（约 330 MiB → 约 11 MiB），日志文本未改、路径后缀为 `.bmp` 的历史引用对应同目录同名 `.png`；`results/shots-*` 下为 738×475 的缩略代表图。
- 日志中另有 `SHOT` 的原始统计行保留于各 `run*.stdout.log`（如 `tag=R ... method=printwindow3 nonblack_pct=100.00 mean_luma=230.69`）。

---

## 4. 限制、偏差与未做项

### 4.1 非激活机制的偏差
- 见 §3.4：`WH_CBT` 钩子被 winit 的 `GWL_EXSTYLE` 重写覆盖，实际依赖 ①vendored `.with_active(false)`（首次 show `SW_SHOWNOACTIVATE`）+ ②harness 在每次 show/hide 后重加 `WS_EX_NOACTIVATE` 并在 re-show 前确认在位。因此存在 `JUST_HIDDEN`/`HIDDEN`/`HIDDEN_BEFORE_DROP`/`RESHOWN_AT_CALL` 四类瞬时日志 `noactivate=false`（紧接着被 `MARK noactivate_applied` 修复）；状态采样点（B/H/R）与 re-show 前时刻均 `noactivate=true`，且全程 `foreground_is_ours=false`、`topmost=false`。产品若采用此路径，应在自身窗口生命周期中同样在 hide/show 后显式维护 `WS_EX_NOACTIVATE`（或修改/替换 winit 样式逻辑）。
- 未使用任何置顶/前台/物理输入 API；窗口遮挡率随桌面情况在 0–100% 间变化（多数采样时刻为 100%，见 §3.4），不影响进程级内存/CPU 采样，截图用 `PrintWindow` 独立验证。

### 4.2 心跳与测量噪声
- 1 Hz 心跳是**测试 instrumentation**（产品不需要），引入每秒一次 Timer 唤醒 + 一行 stdout 输出；software 3 个非零静止 CPU 样本（15.4 / 15.8 / 31.0 ms/5 s）为 1–2 个 15.6 ms 时钟 tick（心跳/调度/抓图尾帐），H/D 全为 0.000。femtovg `default-hide` B run2 的 109.803 ms/5 s 为异常轮（同期 H/R 为 0，且该模式无 H/R 可对照；最可能为共享桌面/GL 环境波动），中位数取 0.000；正式矩阵中未见帧率/时序异常。
- 探针 PWS 来自性能计数器 `Process/Working Set - Private`，其首次 `NextValue` 在每轮启动后预热；`H`/`D` 与 `B` 同轮同实例，口径一致。在 software 上 PWS 稳定可比（波动 ≤0.05 MiB）；femtovg 也全部取到。
- 可见时长按日志时间戳近似（show 时刻以 `t0` 近似，误差 ~10–20 ms 的 LIFECYCLE 打印/窗口创建），最大值 7755 ms，距 8 s 上限余量 ≥245 ms。

### 4.3 software 无 `RenderingNotifier`（无法直接数帧）
- `set_rendering_notifier` 在 software 后端返回 `err:The rendering backend does not support rendering notifiers.`，因此 `frames_total` / `frames_in_H` / `frames_in_R` 在 software 下为 0 占位（**不是**帧计数）。隐藏态“0 重绘”的证据为间接：(a) 窗口 `visible=false`（`IsWindowVisible` 与 Slint `is_visible()` 一致）；(b) H/D 状态 33–35 个稳定窗样本的静止 5 s CPU 中位数 **0.000 ms**（12 个 H/D 轮全部 0），而 1 Hz 心跳 Timer 在该状态持续触发（`hb_ticks` 增长、日志可见），说明事件循环未被饿死；按 T0.2-1 的 software 实测，列表区域一次局部重绘约 0.18–0.79 ms、全窗强制重绘约 10.4 ms，若 H 期间存在周期性重绘，5 s 窗口内 CPU 不可能维持 0.000 ms。(c) 再显示后截图内容正确。**software 下“真实绘制次数/每帧耗时”仍未直接测量**；femtovg 对照的 `frames_in_H=0`（6/6 隐藏轮）提供了直接帧计数参照。

### 4.4 未做 / 需人工验证
1. **托盘真实点击与菜单**：未做物理鼠标左键点击托盘图标；仅程序化 `PostMessage` 调用 Slint 托盘窗口过程（等同 shell 左键回调消息）。托盘右键菜单（Slint 内部 `GetCursorPos` + `TrackPopupMenu` + `SetForegroundWindow`）、托盘图标在通知区的实际可见/折叠（溢出区）、点击后的焦点行为，以及程序退出后是否残留“幽灵托盘图标”，均**需人工目视/物理操作验证**（受“禁止前台/物理输入”约束）。本轮进程正常退出、无残留进程，`PlatformTray::drop` 会发 `NIM_DELETE`，但未目视确认图标消失。
2. `minimize-restore` 模式代码保留但**未运行**（`set_minimized(false)` 走 `SW_RESTORE`，可能激活窗口，超出本轮“hide/show/drop”范围）；W6 已有 femtovg 最小化/还原数据。
3. 真实用户交互（再显示后鼠标点击/键盘输入/IME/滚动）未测；重建后业务状态需由产品重新绑定（本轮只重设 1000 行模型与 `selected_row=3`）。
4. 长时托盘驻留（小时级内存漂移、反复 hide/show 与反复 drop/重建的累积泄漏）未测；每组仅 1 次转换 ×3 轮。
5. 多显示器、100% DPI、4K/高刷、锁屏/切换桌面、低端 CPU 未测；`input_desktop` 全程 `Default`。
6. `tray.hide()` 后 `SlintSystemTrayWindow` 仍存在直到进程/托盘对象销毁（`AFTER_TRAY_HIDE tray_helper_windows=1`），属 Slint 1.19.1 行为；产品若长期运行但隐藏托盘需评估该 helper 窗口。
7. 环境：共享桌面其他窗口覆盖样例窗口 100%；测试期间无人工干预；3 轮中位数对瞬时噪声不敏感但样本量有限。

---

## 5. 文件清单（全部新增于 `prototype/ui-eval/slint-eval/profile/t02-2/`）

```
t02-2/
├─ REPORT.md                                   # 本报告
├─ crate/
│  ├─ Cargo.toml / Cargo.lock / build.rs       # 复制自 t02-1（vendored winit patch + windows features；仅改 description）
│  ├─ src/main.rs                              # T0.2-2 lifecycle harness（5 模式 + 心跳/状态/截图/托盘消息/非激活维护）
│  ├─ ui/app.slint                             # 复制自 variants（1000 行 ListView + TrayIcon，未改）
│  └─ vendor/i-slint-backend-winit/            # 上游 1.19.1 副本，仅 winitwindowadapter.rs `.with_active(false)`
├─ scripts/
│  ├─ probe-lifecycle.ps1                      # 无 Add-Type/置顶/前台的通用多状态探针（3 轮中位、稳定窗 1.0–6.5 s、超时/残留检查）
│  ├─ summarize.py                             # 汇总 probe-summary.json → results/summary.csv / summary-transitions.csv / summary.md
│  └─ bmp2png.py                               # 复制自 t02-1（标准库 BMP→PNG，缩略/全分辨率）
└─ results/
   ├─ exe-software.exe / exe-femtovg.exe        # Release 可执行文件副本（SHA-256 见 §1.4）
   ├─ build-software.log / build-femtovg.log    # 最终成功构建日志
   ├─ matrix-software.log / matrix-femtovg.log  # 矩阵运行控制台 transcript（每模式 3 轮打印）
   ├─ summary.csv / summary-transitions.csv / summary.md
   ├─ shots-software/*.png                      # 8 张 738×475 代表图（default-hide B、until-quit-hide B/R、until-quit-drop B/R、tray-hide B/R、tray-drop R）
   ├─ shots-femtovg/*.png                       # 5 张代表图（until-quit-hide B/R、until-quit-drop R、tray-hide R、tray-drop R）
   └─ lc-{software,femtovg}/<mode>/             # mode ∈ {default-hide, until-quit-hide, until-quit-drop, tray-hide, tray-drop}
      ├─ probe-summary.json / probe-samples-all.csv / environment.json
      ├─ run{1..3}.stdout.log / run{1..3}.stderr.log / run{1..3}.samples.csv
      └─ shots-run{1..3}/shot_{B,R}.png         # 每轮 B/R 截图（全分辨率 PNG；BMP 原始件已无损转 PNG 后移除）
```

- `crate/target/`（约 2.0 GiB 构建缓存）已清理；`results/` 约 41 MiB（含两枚 exe 约 30.5 MiB，不含 exe 约 10.6 MiB）；`t02-2` 总计约 43 MiB。
- 矩阵每模式每后端均生成完整 3 轮；软件 5 模式共 15 轮，femtovg 5 模式共 15 轮，全部自然退出。

---

## 6. 可入档摘要

- **完成范围**：T0.2-2 全部完成。在 `profile/t02-2/` 基于 T0.1 的 W6 生命周期 crate 与 T0.2-1 的非激活/`PrintWindow` 工具，保留 1000 行 `ListView` 与 `TrayIcon inherits SystemTrayIcon`，构建 `software`（`--no-default-features --features software`，14,717,952 B，SHA-256 `754217…`）与 `femtovg`（默认特性，15,824,384 B，SHA-256 `850E7B…`）两后端；以非置顶、非激活（vendored `.with_active(false)` + show/hide 后重加 `WS_EX_NOACTIVATE`）、屏幕右下角 (445,90)、每次可见 ≤7.76 s 的窗口，用无 `Add-Type`/置顶/前台的外部探针（3 轮中位，稳定窗 1.0–6.5 s）实测 5 种生命周期模式（`default-hide`、`until-quit-hide`、`until-quit-drop`、`tray-hide`、`tray-drop`）各 3 轮 ×2 后端：B（显示）/H（隐藏保留组件）/D（隐藏并销毁组件）/R（再显示或重建）/R'，各态 WS/PWS/Commit/线程/句柄/静止 5 s CPU；1 Hz 心跳证明事件循环存活；`PrintWindow` 截图验证再显示/重建后 1000 行列表内容可见；tray-hide 通过向 `SlintSystemTrayWindow` 投递 `WM_APP+1/1/WM_LBUTTONUP` 程序化触发托盘左键回调路径。
- **涉及文件或模块**：全部新增于 `prototype/ui-eval/slint-eval/profile/t02-2/`：`REPORT.md`、`crate/{Cargo.toml,Cargo.lock,build.rs,src/main.rs,ui/app.slint,vendor/i-slint-backend-winit/}`、`scripts/{probe-lifecycle.ps1,summarize.py,bmp2png.py}`、`results/{exe-software.exe,exe-femtovg.exe,build-*.log,matrix-*.log,summary*.csv,summary.md,shots-software/*,shots-femtovg/*,lc-software/*,lc-femtovg/*}`。未改动 `variants/`、`attrib/`、`t02-1/`、`slint-eval/` 既有文件、docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore 或 C# 代码；未 git commit；`crate/target/` 已 `cargo clean`。
- **验证证据（命令与结果、实测数值）**：
  - 构建：`cargo build --release --no-default-features --features software`（成功，Release 14,717,952 B）、`cargo build --release`（femtovg 成功，15,824,384 B）；构建日志 `results/build-software.log`、`results/build-femtovg.log`。
  - 运行：`scripts/probe-lifecycle.ps1 -Exe exe-{software,femtovg}.exe -Backend winit-{software,femtovg} -Runs 3 -ExtraArgs @("--lifecycle",<mode>,"--shot-dir","{outdir}\shots-run{run}")`，5 模式×2 后端×3 轮 = 30 轮全部 `exit=clean`、超时 0、残留进程 0、`topmost=true`/`foreground_is_ours=true` 0 次、`input_desktop=Default`；全部可见时长 <8 s（software B 7.279–7.428 s、R 7.653–7.755 s；femtovg B 7.499–7.690 s、R 7.662–7.713 s）；每轮心跳 22 次（default-hide 7 次）。
  - **software 3 轮中位（WS/PWS/Commit MiB；8 线程；226 句柄 for until-quit、245 for tray）**：`until-quit-hide` B 27.38/9.54/10.39 → H 27.40/9.54/10.39（Δ +0.02/0/0，静止 CPU 0.000×3）→ R 27.49/9.61/10.46；`tray-hide` B 28.25/9.68/10.57 → H 28.27/9.68/10.57（静止 CPU 0.000×3）→ R 28.38/9.75/10.64，3/3 轮 `reshow_source=tray_wndproc_message`、350 ms 后 `visible=true`；`until-quit-drop` B 27.45/9.57/10.45 → D 21.83/3.72/4.66（Δ −5.62/−5.85/−5.79；−20.5%/−61.1%/−55.4%，句柄 224，静止 CPU 0.000×3）→ R' 27.84/9.71/10.58；`tray-drop` B 27.82/9.34/10.22 → D 22.10/3.39/4.25（Δ −5.72/−5.95/−5.97，句柄 243，静止 CPU 0.000×3）→ R' 28.12/9.42/10.31；`default-hide` B 26.95/9.22/10.08，hide 后循环返回 **3/6/8 ms（中位 6）**；D 时 `main_hwnd_present=false`、循环存活、重建后 `visible=true` 且截图行 0001–0015 完整。software 静止 CPU 仅 3 个离群（15.415/15.842/31.000 ms/5 s，单/双时钟 tick），全部 H/D 状态 0.000。
  - **femtovg 3 轮中位对照**：`default-hide` hide→返回 34/40/41 ms（中位 40）、B 82.49/55.72/144.38；`until-quit-hide` B 81.75/54.92/142.56 → H 81.68/54.83/142.40（frames_in_H=0×3、CPU 0×3）→ R 81.69/54.82/142.40；`tray-hide` B 82.14/55.19/143.60 → H 82.08/55.12/143.53（frames_in_H=0×3）→ R 82.12/55.12/143.53；`until-quit-drop` B 80.57/53.77/142.69 → D 66.27/39.18/113.62 → R 77.61/50.51/139.49（R 渲染 10–11 帧）；`tray-drop` B 81.31/54.37/142.82 → D 67.03/39.80/107.63 → R 78.11/50.86/138.80（R 渲染 10–11 帧）；7 线程、句柄 2456–2492（D 1379/1383）。与 W6 对照一致（W6 D 65.75–67.3/38.2–39.6/104.8–114.8；W6 default-hide 28–31 ms）。
  - 截图：software 27 张、femtovg 27 张 `PrintWindow` 抓取全部 `printwindow3 nonblack_pct=100.00`；目视 `shots-software/until-quit-hide_R_run1.png`、`tray-hide_R_run1.png`、`tray-drop_R_run1.png`、`until-quit-drop_R_run1.png` 及 `shots-femtovg/tray-hide_R_run1.png` 均显示完整界面与行 0001–0015。
  - 结论：**software 后端满足目标内存（B 27–28/9.3–9.7/10.1–10.6；托盘常驻隐藏并销毁主窗 D 21.8–22.1/3.4–3.7/4.3–4.7 MiB，远低于 femtovg 的 66–67/39–40/108–114），支持关闭到托盘常驻与再唤起**；默认 `run_event_loop()` + hide 会 3–8 ms 退出（坑与 femtovg 相同）；隐藏保留组件不省内存，销毁组件可回落约 5.6–6.0 MiB 并在重建后回升且可用。推荐 `SystemTrayIcon` + 默认循环（或 `run_event_loop_until_quit()` 无托盘），按内存要求选择“仅 hide”或“hide+drop 重建”。
- **偏差与遗留**：① 非激活：winit 在 show/hide 时重写 `GWL_EXSTYLE` 冲掉 `WH_CBT` 钩子的 `WS_EX_NOACTIVATE`，harness 在每次 show/hide 后及 re-show 前显式重加并记录（`JUST_HIDDEN`/`HIDDEN`/`HIDDEN_BEFORE_DROP`/`RESHOWN_AT_CALL` 瞬时 `noactivate=false`；B/H/R 与 re-show 前均 `noactivate=true`，`topmost=true`/`foreground_is_ours=true` 0 次）；② 1 Hz 心跳为测试 instrumentation，software 少量 15.4–31.0 ms/5 s 离群为时钟 tick/噪声，femtovg default-hide B run2 109.803 ms/5 s 为异常轮；③ software 不支持 `RenderingNotifier`（H/R frames 不可测，用隐藏态 CPU 0.000+心跳持续+截图代替）；④ 托盘真实物理点击、右键菜单（Slint 内部 `SetForegroundWindow`+`TrackPopupMenu`）、通知区图标可见性/溢出与退出后幽灵图标目视未测（需人工验证）；⑤ `minimize-restore` 代码保留未运行；⑥ 未测真实交互、反复转换长时漂移、多屏/100% DPI/锁屏；⑦ 共享桌面下窗口遮挡率在 0.0–100.0 间波动（B/R 状态 17/54 条为 0.0，其余 100.0；非置顶预期）；⑧ 截图 BMP 原件已无损转 PNG（日志中的 `.bmp` 路径对应同名 `.png`）；⑨ `tray.hide()` 后 `SlintSystemTrayWindow` helper 窗口常驻至进程/托盘对象释放；⑩ `crate/target/` 已清理，仅保留 exe 副本。
- **下一步**：① 主代理验收后把结论落盘至 `docs/design/低占用重构分阶段计划.md` 与当日 memory；② 在获得用户同意物理点击/前台的前提下，人工验证 `SystemTrayIcon` 真实左键唤起、右键菜单、通知区图标显示/清理；③ 产品实现按所选策略验证：仅 hide（software 约 28.3/9.7/10.6 MiB）或 hide+drop 重建（后台 22/3.5/4.5 MiB，验证重建状态同步、重建耗时与反复 100+ 次循环的漂移）；④ 若采用该方案，将 vendored winit 改动与 `WS_EX_NOACTIVATE` 维护策略正式收敛进产品代码（不在本工单范围）；⑤ 如需与 WPF/WebView2 常驻托盘方案同口径对比，可按相同状态/采样协议补测。
