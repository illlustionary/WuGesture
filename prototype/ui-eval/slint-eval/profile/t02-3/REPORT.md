# T0.2-3 补充：交互式托盘人工验证样例

目的：补齐 T0.2-3 项 E——在**可激活**的交互样例中确认软件渲染后端的 `SystemTrayIcon` 物理可见、左键点击可恢复窗口。

## 背景

用户人工回报：A IME、B 混合 DPI、D 标题栏通过；C 读屏不需要（已移出验收范围）；E 通知区域看不到托盘图标。

排查结论：交互样例未实例化托盘图标——`prototype/ui-eval/slint-eval/profile/variants/crate/src/main.rs` 原交互分支只有 `app.show()?; schedule_window_diagnostics(...); app.run()`，`TrayIcon::new()` 仅存在于自动化生命周期函数（`lifecycle_tray_hide`、`lifecycle_tray_drop`）。因此 T0.2-2 的程序化唤起证据有效，但物理图标可见性/点击尚未验证。

## 本次改动（仅测试样例）

`profile/variants/crate/src/main.rs` 交互分支：

- 创建 `TrayIcon`（16×16 生成图标、tip `WuGesture Slint Variant`），`tray.show()`；
- 标题栏关闭（`on_close_window`）改为 `window().hide()`（隐藏到托盘，不退出；托盘可见时默认 `run_event_loop()` 保活，依据 T0.2-2）；
- 托盘左键回调（`on_show_window`）→ `set_minimized(false)` + `show()`；
- 启动 `start_watchdog()`：90 秒后自动退出（exit 124），避免遗留进程/幽灵图标。

**未改**其他交互行为与既有 `--self-test` / `--scroll-bench` / `--lifecycle` 模式（`--lifecycle tray-*` 仍可复现 T0.2-2）。

## 构建与运行

构建（software 后端，复用既有 target 增量编译，本次 1m01s）：

```powershell
cd D:\Workspace\WuGesture-refactor\prototype\ui-eval\slint-eval\profile\variants\crate
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
cargo build --release --no-default-features --features software
```

运行（普通可激活窗口，非置顶；90 秒后自动退出）：

```powershell
.\target\release\slint-variant.exe --rows 50
```

或直接运行既有 exe：`D:\Workspace\WuGesture-refactor\prototype\ui-eval\slint-eval\profile\variants\crate\target\release\slint-variant.exe`

## 人工验证步骤（约 30 秒）

1. 启动后看右下角通知区域（新图标可能折叠在「^」浮出区里），应出现托盘图标，悬停提示 `WuGesture Slint Variant`。
2. 点窗口标题栏右侧 ×：窗口应隐藏，但进程仍在运行（托盘图标仍在）。
3. 用真实鼠标左键单击托盘图标：窗口应重新显示（若此前最小化也应还原）。
4. 结束：等待约 90 秒看门狗自动退出，或在任务管理器结束 `slint-variant.exe`；确认托盘图标随进程消失、无幽灵图标。
5. 回传：`E 托盘：通过 / 失败 —— 现象`。

## 冒烟记录（自动）

- `results/smoke.stdout.log`：启动 2.2 s 后进程存活；`WINDOW_DIAG tag=INTERACTIVE_TRAY found=true visible=true pmv2=true dpi=120 window_px=1475x950`；`smoke.stderr.log` 为空（`TrayIcon::new()?`/`tray.show()?` 未返回错误）。
- 结束后 `Get-Process` 无残留。
- 本次自动启动仅 2.2 s 用于确认不崩溃；图标**可见性**与物理左键点击必须由用户人工确认。

## 限制

- 托盘图标是样例代码生成的 16×16 纯色/条纹位图，观感不代表最终产品；右键菜单未实现（Slint `SystemTrayIcon` 需产品自建菜单，见 T0.2-2 报告）。
- 90 秒看门狗自动退出仅用于测试；产品需自有退出入口（托盘菜单/设置）。
- 修改了已提交的 `variants/crate/src/main.rs`（仅交互分支），此前 T0.1/T0.2-1/2 数据不受影响。
