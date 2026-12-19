# T0.1 / 子代理 A：Slint 1.19.1 占用基线归因（W1–W4）

> 范围：仅 `prototype/ui-eval/slint-eval/profile/attrib/` 下新增文件；未改动 `slint-eval/` 现有文件、`profile/variants/`、docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore，未 git commit，未触碰 C# 代码。
> 日期：2026-12-19。所有内存单位为 **MiB（1 MiB = 1,048,576 bytes）**；原始字节值见 JSON/CSV。
> 对应工单假设（`docs/design/低占用重构分阶段计划.md:19`）：**H1** 图形后端与驱动（femtovg→glutin/OpenGL，GPU 驱动私有提交）；**H2** 字体与中文回退；**H3** 渲染表面与帧缓存（最小化释放约 20 MiB）；**H4** 运行时/窗口/句柄（7 线程、2480 句柄）。

---

## 0. 结论摘要

### 0.1 基线复现（W1）与波动

- 同一 `slint-eval.exe`（SHA-256 `B24DAEB6…D5D7FE2F`，15,682,560 bytes）在本会话两批 3 轮复测（共 6 轮）：
  - **B 档（显示）**：WS 中位数 **78.70 MiB**（6 轮范围 77.43–81.79），PWS **51.55**，Commit **141.10**，7–8 线程，~2,480–2,508 句柄。
  - **A 档（最小化）**：WS **78.57 MiB**（77.48–81.25），PWS **51.30**，Commit **121.00**，7–8 线程。
  - 与原报告（B 85.77 / 58.05 / 146.69；A 85.25 / 57.46 / 126.88）相比：B 档 WS/PWS/Commit 低 **7.07 / 6.50 / 5.59 MiB**，A 档低 **6.68 / 6.16 / 5.88 MiB**；A 相对 B 的 Commit 降幅 **20.09 MiB** 与原报告 19.8 MiB 一致。
  - 结论：**85.8 / 58.1 在本会话不可原样复现**，当前同机同二进制落在 77.4–81.8 / 50.1–54.0；差值约 6–7 MiB，超出单轮波动但仍属同一量级，来源无法归因于代码（二进制 SHA 相同），推测为会话级环境差异（GPU/驱动共享页、DWM/桌面状态、工作集修剪等，未证实）。**归因结论（占比结构）对 79–86 MiB 均成立，不依赖该绝对偏移。**
- 冷/热启动各 3 轮（冷 = 本会话首次执行全新路径上的 exe 副本；未重启系统）：B 档 WS 冷 80.13 vs 热 79.04（Δ +1.09，范围重叠）；PWS 52.28 vs 52.19；Commit 142.85 vs 141.58。**冷/热无显著差异**，且 OS 已开机 >3 天，文件缓存/系统 DLL/GPU 驱动均为热态（详见 §1.2 局限）。
- 静止 CPU：A 档 6/6 轮 0.000 ms/5 s、0 帧；B 档 batch2 3 轮中 2 轮为 0（另 1 轮 76 ms/5 s、3 帧），batch1 有 2 轮出现 119/140 帧重绘（0.82/1.00 s/5 s）。原因是共享桌面并发 GUI 活动导致的窗口重绘，不是 Slint 空转（详见 §4）。

### 0.2 85.8 / 58.1 MiB 的构成（相对当前复测 ~79.7 MiB B 档）

**按内容维度（W3，`attrib-variants.exe` B 档 3 轮中位数，累计增量）：**

| 组成 | WS (MiB) | 占 79.68 | PWS (MiB) | 说明 |
|---|---:|---:|---:|---|
| 空窗口底盘（Slint/winit/femtovg 初始化 + GL 上下文 + 系统 DLL + 本进程映像/堆） | **53.32** | **66.9%** | 31.33 | 其中 private 29.25、DLL 映像 14.22、GL/驱动 6.97、exe 1.68、映射 1.50（W3 页分类） |
| + ASCII 文本（首次文本渲染管线，`MS YaHei UI`） | **+18.54** | **23.3%** | +16.45 | 页分类：private **+16.2**（含单块 **16.00 MiB** `PAGE_READWRITE\|PAGE_WRITECOMBINE` 区）、exe +1.25、gfx +0.56、**字体文件仅 +0.16** |
| + 中文文本（CJK 字形） | **+0.79** | **1.0%** | −0.14 | 字体映射 +0.40、exe 代码页 +0.52 |
| + 表单控件（LineEdit/TextEdit/ComboBox/Switch/CheckBox/Button） | **+3.21** | **4.0%** | +1.73 | private +1.49、exe 代码页 +1.27、font +0.13 |
| + 1000 行 ListView（虚拟化 + 行模型） | **+3.83** | **4.8%** | +3.43 | private +2.47、exe +0.24、font +0.07；Commit +7.52 |
| 合计（= list 变体） | **79.68** | 100% | 52.79 | 与 `slint-eval` 基线 77.4–81.8 / 50.1–54.0 同档（差值来自标题栏/额外文案/弹层代码） |

**按页类型（W2，`slint-eval.exe` B 档 6 次快照中位数，总 WS 82.22 MiB）：**

| 类别 | WS (MiB) | 占比 |
|---|---:|---:|
| 私有匿名提交页（堆/栈/驱动分配的 `MEM_PRIVATE` 常驻页，含 ~21.8 MiB WC 区） | **52.67** | **64.06%** |
| 其它 DLL/EXE 映像（Windows 系统 DLL 等） | 14.29 | 17.38% |
| 图形驱动/图形栈 DLL（atio6axx 6.11、DWrite 0.49、opengl32 0.31、d3d11/dxgi/gdi32…） | 7.58 | 9.23% |
| 本进程 exe 映像 | 5.15 | 6.28% |
| 未命名映射（pagefile/共享节） | 1.32 | 1.62% |
| **字体文件映射**（msyh.ttc 0.53 + msyhbd.ttc 0.37） | **0.90** | **1.09%** |
| 其它文件映射（.nls、字体缓存 .dat、.mui） | 0.28 | 0.34% |

**字体相关总量（实测估计）**：字体文件映射 0.90 + 系统字体枚举/回退集合 ~2.1–2.6（empty 系统 vs 最小字体实测 −2.58 WS / −2.14 PWS）≈ **3.0–3.5 MiB WS（3.7–4.4%）、PWS ~2.1–2.6 MiB**；另 DWrite.dll 0.49 MiB 计在图形/系统 DLL。**字体不是 85.8/58.1 的主要来源。**

### 0.3 H1–H4 成立程度

| 假设 | 结论 | 实测证据 |
|---|---|---|
| **H1 图形后端与驱动（femtovg/OpenGL/GPU 驱动）** | **🟡 部分成立，是最大单一可削减方向之一，但不能解释全部** | ① 图形/驱动 DLL 常驻 7.58 MiB（9.2%，atio6axx.dll 6.11 为主；另有 atiadlxx 0.56 归在其它 DLL），且**空窗口**已有 gfx 6.97 MiB → GL 上下文初始化即加载驱动；② 私有区中 **WC 页 21.8 MiB**（baseline B，12 个 region），其中 **16.00 MiB 单块（16,777,216 B，prot=0x404）在首次渲染任意文本时出现**（empty WC 3.90 → ascii 20.87 MiB），本机为 AMD Ryzen 5 5500U 集成 Radeon（UMA），高度疑似 GL/GPU 纹理/图集或表面背衬；③ 空窗口仍是 53.3 MiB WS 底盘（private 29.25），其中 GL/驱动分配与 Slint/winit/堆无法仅凭页分类拆分；④ 因此“GPU 驱动占大头”方向成立，但可确证的驱动直接占用约 7.6（DLL）+ ~17–22（WC 私有页）≈ **25–30 MiB（31–37%）**，剩余匿名私有页需靠 W5（software 后端对照）或堆/ETW 跟踪才能定量。 |
| **H2 字体与中文回退** | **❌ 不成立（作为主因）；弱成立（仅作小项）** | 字体文件常驻仅 0.90 MiB（1.1%）；中文文本相对 ASCII 仅 +0.79 MiB；禁用系统字体发现仅 −1.1~−2.6 MiB；`SLINT_DEFAULT_FONT` 反而 +20.2 MiB。首次文本渲染的 +18.5 MiB 是文本管线/驱动 WC 区（16 MiB）+ exe 代码页，不是字体数据或 CJK 回退。 |
| **H3 渲染表面与帧缓存（最小化释放 ~20 MiB）** | **🟡 对 Commit 成立，对 WS/PWS 贡献≈0** | B→A Commit 中位数 141.10→121.00（**−20.09 MiB**，复现原报告 −19.8），但 WS 78.70→78.57（−0.13）、PWS 51.55→51.30（−0.25）；W2 页分类 A 干净样本各分类与 B 基本一致（private 52.09 vs 52.67）。释放的 ~20 MiB 是**已提交但非常驻**的私有页（最小化时释放，运行期间本就不在工作集中），另有 WC 20+ MiB 常驻私有页与渲染表面相关（见 H1）。Commit 总降幅占总 Commit 14.2%。 |
| **H4 运行时/窗口/句柄** | **✅ 成立（低，非内存来源）；但“运行时基础底盘”是最大项** | 线程 7–8、句柄 ~2,480–2,508，确实低，排除句柄/线程泄漏。但原假设未覆盖的**空窗口基础运行时+系统 DLL 内存底盘 = 53.32 MiB（66.9% WS）**：private 29.25 + 系统 DLL 14.22 + GL 驱动 6.97 + exe 1.68 + 映射 1.50。也就是说 85.8 MiB 里最大一块不是字体/列表/最小化，而是 Slint+winit+femtovg+GL 的最小底盘与首次文本渲染的 16 MiB 驱动 WC 区。 |

**对“达标（WS 20–40 / PWS 8–15 MB）”的判断**：仅靠字体裁剪（上限 ~3 MiB）无意义；可削减空间集中在后端/驱动/表面与首次文本渲染的 16 MiB WC 区（W5 的 software/femtovg 对照、W6 生命周期是决定性实验；空窗口底盘已 53.3 MiB WS / 31.3 PWS，其中系统 DLL+GL 驱动映像 ~21 MiB 为不可压缩的共享映像，匿名私有 ~29 MiB 是真正可争取的部分）。本子代理不包含 W5–W7，不对最终去留下结论。

---

## 1. 测量条件与可复现命令

### 1.1 环境

| 项 | 值 |
|---|---|
| OS | Microsoft Windows 10 专业工作站版 10.0.19045（x64），LastBootUpTime 2026-12-16 17:15:17（已开机 >3 天） |
| CPU / 内存 | AMD Ryzen 5 5500U with Radeon Graphics（集成 Radeon，UMA）/ 14,870,372,352 bytes（14.87 GB） |
| 显示器/会话 | 单显示器 1920×1080 @125%，交互式桌面会话（与另一子代理共享；测量期间存在 cargo/rustc 编译及并发 GUI 活动） |
| 工具链 | Rust / Cargo 1.100.1（`x86_64-pc-windows-msvc`），Windows PowerShell 5.1（64 位进程，`Is64BitProcess=True`） |
| Slint / 渲染器 | `slint = "=1.19.1"` 默认特性（`std, backend-default, renderer-femtovg, renderer-software, accessibility, compat-1-2, system-tray`）+ `unstable-fontique-012`（仅 `attrib-variants` 启用，用于 W4 API；不改变渲染路径）；`SLINT_BACKEND=winit-femtovg`；解析版本 winit 0.30.13、femtovg 0.28.0、fontique 0.12.0、parley 0.12.0、skrifa 0.44/0.50 |
| Release 配置 | `opt-level=3, lto="thin", codegen-units=1, strip="symbols", debug=false` |
| `slint-eval.exe` | 15,682,560 bytes，SHA-256 `B24DAEB6D08AD30F1B4C8A5AA28C308CB1689865E47DF189FD859C71D5D7FE2F`（未重建，直接使用现有产物） |
| `attrib-variants.exe` | 15,682,560 bytes，SHA-256 `D9709F3790B132A015E09A0DFCB2E9EC9D034A0CA761D31F4E781DE3506B8747`（`probes/attrib-variants/target/release/`，首次完整构建 244 s，二次修正 92 s；target 目录约 1.53 GB） |

### 1.2 口径

- **外部探针**（`scripts/probe-attrib.ps1`，由原 `slint-eval/scripts/probe-self-test.ps1` 复制扩展，口径不变）：启动 `<exe> --self-test`（+ 额外参数），轮询 stdout 日志的 `STATE_B` / `STATE_A` 标记；每 ~150 ms 采样 `Process.WorkingSet64`（WS）、性能计数器 `Process/Working Set - Private`（PWS）、`Process.PrivateMemorySize64`（Commit）、`Threads.Count`、`HandleCount`、`TotalProcessorTime`；取标记后 **+1.0 s…+6.5 s** 稳定窗口样本中位数；每配置 3 轮，报告轮间中位数；静止 CPU 为状态内第一笔 ≥+1.0 s 与第一笔 ≥+6.0 s 样本的 `TotalProcessorTime` 差值（按 5 s 归一）。自测内部看门狗 90 s，探针超时 75 s 强杀，结束后确认无残留进程。
- **A/B 档**：沿用现有定义：B = 窗口显示主界面；A = `set_minimized(true)` 最小化（Slint 1.19 桌面端 `window.hide()` 会结束最后一个窗口的事件循环，故不是隐藏）；`attrib-variants.exe` 使用同样的 `--self-test` 控制流（400 ms 后打印 STATE_B，保持 8 s，最小化，500 ms 后打印 STATE_A，保持 8 s，退出）。
- **执行命令**（PowerShell 工具内，`$a = ...\profile\attrib`）：
  ```powershell
  # W1 基线（两批各 3 轮；第二批次写入 w1-baseline-rerun）
  powershell -NoProfile -ExecutionPolicy Bypass -File "$a\scripts\probe-attrib.ps1" -Exe "...\slint-eval\target\release\slint-eval.exe" -Runs 3 -Backend winit-femtovg -OutDir "$a\data\w1-baseline" -Tag baseline
  # W1 冷启动：每轮把 exe 复制到全新路径（data\w1-cold\exe-coldN\slint-eval.exe，SHA 相同），-Runs 1 -StartupSamples
  # W1 热启动：原 exe 连续 3 轮，-OutDir data\w1-warm -Tag warm -StartupSamples
  # W2 页面分类：3 轮 capture，每轮在 STATE_B/STATE_A 后 +2.0 s 与 +4.5 s 各采样一次
  powershell -NoProfile -ExecutionPolicy Bypass -File "$a\scripts\capture-ws-pages.ps1" -Exe "...\slint-eval.exe" -OutDir "$a\data\w2-pages" -Tag cap1
  # W3/W4：
  powershell -NoProfile -ExecutionPolicy Bypass -File "$a\scripts\probe-attrib.ps1" -Exe "$a\probes\attrib-variants\target\release\attrib-variants.exe" -Runs 3 -Backend winit-femtovg -OutDir "$a\data\w3-variants" -Tag "v-empty" -ExtraArgs "--variant=empty"
  # 多参数需用 -Command 传递：-ExtraArgs '--variant=chinese','--font-mode=minimal'（-File 会把逗号数组当单个参数）
  # 聚合：powershell -NoProfile -ExecutionPolicy Bypass -File "$a\scripts\aggregate-results.ps1"
  ```
  构建 `attrib-variants`：`$env:PATH="$env:USERPROFILE\.cargo\bin;$env:PATH"; cd profile\attrib\probes\attrib-variants; cargo build --release`（Cargo.lock 复制自 `slint-eval/Cargo.lock` 锁定同版本）。

---

## 2. W1 基线复现（`results/baseline.json` / `baseline.csv`，原始数据 `data/w1-baseline*`、`data/w1-cold`、`data/w1-warm`）

### 2.1 A/B 两档 6 轮（同一 `slint-eval.exe`）

| 批次 | 轮 | B WS | B PWS | B Commit | A WS | A PWS | A Commit | B frames | 备注 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| batch1（12-19 15:47–15:49） | 1 | 79.51 | 52.57 | 140.95 | 79.36 | 52.15 | 121.25 | 2（A 行 frames_b） | 线程 8 |
| batch1 | 2 | 77.79 | 50.53 | 141.25 | 77.78 | 50.45 | 120.76 | 119 | B 档静止期重绘 119 帧，CPU +824 ms/5 s（共享桌面干扰） |
| batch1 | 3 | 77.43 | 50.12 | 140.09 | 77.59 | 50.24 | 120.29 | 140 | B 档重绘 140 帧，CPU +1000 ms/5 s |
| batch1 **中位数** | — | **77.79** (77.43–79.51) | **50.53** | **140.94** | **77.78** (77.59–79.36) | **50.45** | **120.76** | — | |
| batch2_rerun（16:02–16:05） | 1 | 80.86 | 53.06 | 142.31 | 80.26 | 52.39 | 122.61 | 0 | CPU 0 |
| batch2_rerun | 2 | 77.89 | 50.10 | 139.96 | 77.48 | 49.62 | 119.07 | 3 | CPU +76 ms/5 s |
| batch2_rerun | 3 | 81.79 | 53.97 | 142.38 | 81.25 | 53.33 | 122.50 | 32 | CPU 0 |
| batch2 **中位数** | — | **80.86** (77.89–81.79) | **53.06** | **142.31** | **80.26** (77.48–81.25) | **52.39** | **122.50** | — | |
| **全部 6 轮中位数** | — | **78.70** (77.43–81.79) | **51.55** | **141.10** | **78.57** (77.48–81.25) | **51.30** | **121.00** | — | 7–8 线程，~2,480–2,508 句柄 |
| 原报告（12:48）参考值 | — | 85.77 | 58.05 | 146.69 | 85.25 | 57.46 | 126.88 | 0 | 3 轮均 0 CPU / 0 重绘 |

- 逐轮 WS 极差：B 77.43–81.79（极差 4.36，约 ±2.2 MiB），A 77.48–81.25；相对原报告的 85.8/58.1 系统性低约 6–7 MiB，**判定为“可复现量级与结构，不可复现绝对数值”**；原报告 B Commit 轮间也有 134.9–147.3 的 ~12 MiB 波动。
- A−B：WS −0.13、PWS −0.25、**Commit −20.09 MiB**（与原报告 −19.8 一致）。
- 静止 CPU：A 档 6/6 轮 = 0 ms/5 s、0 帧；B 档 3/6 轮 = 0，另 3 轮出现重绘/CPU（batch1 run2/3 与 batch2 run2）。重绘由共享桌面并发 GUI 活动（遮挡/激活）触发，非 Slint 自身轮询；`attrib-variants` 全部 15 轮 B/A 基本为 0 帧（见 W3），亦印证。

### 2.2 冷启动 vs 热启动（各 3 轮，`-StartupSamples`）

| 模式 | B WS | B PWS | B Commit | A WS | A PWS | A Commit | 首次样本（耗时/WS） | 启动峰值 WS | B_t（STATE_B 时刻） |
|---|---:|---:|---:|---:|---:|---:|---|---|---:|
| **cold**（每轮全新 exe 副本路径） | **80.13** (79.86–83.34) | 52.28 | 142.85 | 79.86 | 51.94 | 121.66 | 166–336 ms / 2.63 MiB（PWS 0.34） | 79.97 / 83.51 / 89.29 | 460 / 408 / 403 ms |
| **warm**（原 exe 连续 3 轮） | **79.04** (78.62–81.15) | 52.19 | 141.58 | 79.07 | 51.86 | 121.77 | 121–226 ms / 2.63 MiB（PWS 0.34） | 82.08 / 88.74 / 85.31 | 405 / 1641 / 1356 ms |
| cold − warm | +1.09 | +0.09 | +1.27 | +0.79 | +0.08 | −0.11 | — | — | — |

- **“冷”的定义与局限**：无法重启系统（OS 已开机 3 天）。这里的“冷”= 在本归因会话中首次执行一个**从未运行过的新路径副本**（`data\w1-cold\exe-cold{1..3}\slint-eval.exe`，SHA 与基线一致），以规避该 exe 映像自身的进程复用/历史；但 Windows 文件缓存/standby list、系统 DLL、GPU 驱动、字体缓存仍处于热态，因此只近似“映像文件冷”，**不是 OS 级冷启动**。3 个“冷”轮次之间也仅相隔数十秒。
- 数据表明冷/热差异在轮间噪声内（+1.09 MiB 落在 77.4–83.3 总范围），冷启动首屏时间无稳定劣化（冷 403–460 ms vs 热 405 ms/1356 ms/1641 ms，后者受并发编译/桌面负载影响）。启动轨迹：首样本 ~2.6 MiB → 首帧后稳态 ~79–83 MiB；warm run2 峰值 88.74 MiB 且 B_t 1.6 s，为负载噪声。

---

## 3. W2 页面级归因（`results/w2-page-categories.json|csv`、`w2-modules-top10-get-process.csv`、`w2-modules-top25-by-measured-ws.csv`；原始 `data/w2-pages/cap{1..3}_{B1,B2,A1,A2}.json` 与 `.regions.csv`）

### 3.1 方法（`scripts/ws-pages-lib.ps1` / `ws-pages.ps1` / `capture-ws-pages.ps1`）

- 64 位 PowerShell `Add-Type` C# P/Invoke：`OpenProcess(PROCESS_QUERY_INFORMATION|PROCESS_VM_READ)` → 从 `0` 到 `0x7FFFFFFF0000` 以 `VirtualQueryEx` 遍历地址空间（记录 State/Type/Protect/AllocationBase）→ 对每个 `MEM_COMMIT` 区域按 4 KiB 页构造 `PSAPI_WORKING_SET_EX_INFORMATION[]`（每块最多 65,536 页）调用 `QueryWorkingSetEx`，`Valid` 位计为常驻页、`Shared` 位另计；对 `MEM_IMAGE`/`MEM_MAPPED` 用 `GetMappedFileNameW` 取路径并把 `\Device\HarddiskVolumeN` 归一化为盘符；`GetProcessMemoryInfo` 取 `WorkingSetSize/PrivateUsage/PagefileUsage` 做对账。
- 分类：`image_exe`（映像名等于被测 exe）；`image_graphics_driver`（文件名匹配 opengl32/atio6axx/atiadlxx…/nvoglv/igd*/libEGL/libGLESv2/dxgi/d3d*/dwrite/gdi32 等 27 条正则，实测命中见下表；`atiadlxx.dll` 0.56 MiB 未命中正则而留在 `image_other_dll`）；`image_other_dll`；`font_mapped`（映射路径以 `.ttf/.ttc/.otf/.fon` 结尾或含 `\fonts\`）；`mapped_other_file`；`mapped_unnamed`（无文件名映射，如 pagefile 节）；`private`（`MEM_PRIVATE` 常驻页）。所有类别按区域粒度聚合，页面不重叠。
- 采样时序：每轮在 `--self-test` 的 STATE_B 后 +2.0 s 与 +4.5 s、STATE_A 后 +2.0 s 与 +4.5 s 各拍一次（单次 0.08–0.45 s）；3 轮共 B 6 张、A 6 张快照。
- **对账与误差**：每张快照 `Σ常驻页×4096` 与 `GetProcessMemoryInfo.WorkingSetSize` 差值 **20,480–28,672 bytes（5–7 页，≤0.04 MiB，占 WS 0.03%）**；与 `Process.WorkingSet64` 差 ≤0.2 MiB（采样瞬间漂移）。误差来源：① 快照扫描期间页状态可能变化（+2 s 与 +4.5 s 两张同类快照差 0.3–0.6 MiB）；② `MEM_PRIVATE` 无法区分堆/栈/驱动 `VirtualAlloc`（只能给总量）；③ 5–7 页未纳入（大页/边界/扫描竞态）；④ 共享页按进程 WS 口径全额计入。

### 3.2 分类汇总（`slint-eval.exe`，3 轮 capture；MiB）

| 类别 | **B 中位数（6 快照）** | B 占比 | B 范围 | **A 中位数（6 快照）** | A 占比 | A 干净子集（4 快照，排除 IME 异常） |
|---|---:|---:|---|---:|---:|---:|
| private（私有匿名常驻） | **52.672** | **64.06%** | 52.15–52.91 | 52.336 | 63.66% | 52.09 |
| image_other_dll | 14.289 | 17.38% | 14.29–14.30 | 14.289 | 17.55% | 14.29 |
| image_graphics_driver | 7.582 | 9.23% | 7.58–7.58 | 7.582 | 9.31% | 7.58 |
| image_exe | 5.145 | 6.28% | 5.15–5.23 | 5.199 | 6.35% | 5.20 |
| mapped_unnamed | 1.324 | 1.62% | 1.30–1.34 | 1.348 | 1.62% | 1.34 |
| **font_mapped** | **0.898** | **1.09%** | 0.90–0.90 | 0.902 | 1.10% | 0.90 |
| mapped_other_file | 0.281 | 0.34% | 0.28–0.28 | 0.281 | 0.34% | 0.28 |
| image_unknown | 0 | 0% | — | 0 | 0% | 0 |
| **合计 WS** | **82.219**（快照中位） | 100% | 81.73–82.43 | 81.956 | 100% | **81.706** |

- **B/A 几乎相同**：A 干净子集与 B 的各类差异 <0.6 MiB。最小化释放的 ~20 MiB Commit **不是常驻页**（快照的 `PrivateUsage`：B +2 s 142.2–148.8 → B +4.5 s 142.3–143.7 → A +4.5 s 122.5–123.5 MiB），与 W1 的 Commit 下降一致；页分类看不到这部分，因为它未驻留。
- **异常留证（已剔除并单列）**：`cap3_A1`/`cap3_A2` WS 102.90/102.43 MiB（比干净 A 高 ~21 MiB），线程 9/11（干净为 7），多出 `atidxx64.dll` 7.31 MiB、`d3d11.dll` 0.89、`DWrite.dll` +0.42、`weasel.dll` 0.65（Rime 输入法）、`TextInputFramework.dll` 0.63、`msctf.dll` +0.40 等 → 该轮被测进程被输入法/焦点激活注入了 IME 与 D3D 相关模块，与最小化无关；说明共享桌面上“窗口被激活/IME 切换”可给进程带来 +7~+25 MiB 的偶发模块与私有内存。

### 3.3 字体 / 图形模块明细（代表快照 `cap1_B2`，B 档干净）

- 字体映射：`C:\Windows\Fonts\msyh.ttc` 0.53 MiB、`C:\Windows\Fonts\msyhbd.ttc` 0.37 MiB（Regular+Bold 两个 face；全部为 shared 页）。
- 图形栈模块（`image_graphics_driver`，合计 7.58）：`atio6axx.dll` 6.11（AMD OpenGL ICD，位于 `C:\Windows\System32\DriverStore\FileRepository\u0369826.inf_amd64_…\B369681\`）、`DWrite.dll` 0.49、`opengl32.dll` 0.31、`gdi32full.dll` 0.25、`gdi32.dll` 0.15、`d3d11.dll` 0.13、`dxgi.dll` 0.12、`glu32.dll` 0.04。另有 `atiadlxx.dll` 0.56（`image_other_dll`）。
- 未命名映射 1.32 MiB、其它文件映射 0.28（`SortDefault.nls` 0.11、`~FontCache-FontFace.dat` 0.08、`locale.nls` 0.07 等）。

### 3.4 `Get-Process -Module` 占用最大的前 10 个模块（`cap1_B2`，按 `ModuleMemorySize` 映像虚拟大小排序；附本工具实测 WS）

| # | 模块 | ModuleMemorySize (MiB) | 实测常驻 WS (MiB) |
|---:|---|---:|---:|
| 1 | atio6axx.dll | 45.91 | 6.11 |
| 2 | slint-eval.exe | 14.96 | 5.14 |
| 3 | windows.storage.dll | 7.67 | 0.58 |
| 4 | shell32.dll | 7.46 | 0.32 |
| 5 | d2d1.dll | 5.75 | 0.13 |
| 6 | SETUPAPI.dll | 4.44 | 0.19 |
| 7 | CoreUIComponents.dll | 3.36 | 0.12 |
| 8 | combase.dll | 3.33 | 1.35 |
| 9 | KERNELBASE.dll | 2.96 | 0.79 |
| 10 | uiautomationcore.dll | 2.95 | 0.26 |

> `ModuleMemorySize` 是映像映射的虚拟大小（含未访问代码/只读页），不等于常驻内存；常驻 Top（`results/w2-modules-top25-by-measured-ws.csv`）：atio6axx 6.11、slint-eval.exe 5.15、ntdll 1.97、combase 1.35、tsbx.dll 0.88、KernelBase 0.79、windows.storage 0.58、rpcrt4 0.56、atiadlxx 0.56、DWrite 0.49。

---

## 4. W3 内容维度 A/B（`results/w3-increments.json|csv`、`w3-page-categories.json|csv`；原始 `data/w3-variants`、`data/w3-pages`）

### 4.1 单二进制多模式样例（`probes/attrib-variants/`）

- `--variant=empty|ascii|chinese|form|list`（累计）：`empty` 仅空白窗口（`no-frame`，1180×760 逻辑，`#F1F5F9`）；`ascii` 加 4 行 ASCII 文案；`chinese` 加 4 行中文文案（与样例同风格的标题/手势名/备注/状态词）；`form` 加 `LineEdit`/`TextEdit`/`ComboBox`/`Switch`/`CheckBox`/2×`Button`；`list` 加 1000 行虚拟化 `ListView`（`RowData` 同结构、每行 6 列+状态药丸）。
- `default-font-family: "Microsoft YaHei UI"` 与样例一致；`attrib-variants` 未画自绘标题栏/模态弹层；**rows 模型仅在 list 变体填充**（1000 行字符串分配计入 list 增量，不污染 empty..form）。
- **运行时条件渲染说明**：5 个分支编译进同一二进制（`if root.variant >= n : Rectangle`），只有激活分支被实例化并参与布局/文本整形/字体映射；代码页随实际执行的渲染路径按需缺页（页分类中 exe 映像随变体 1.68→4.96 MiB）。所以 empty 仍链接全部控件代码，测的是运行时内存而非二进制体积差异；各分支互不影响字体加载，因为 Slint 文本仅在 item 实际渲染时通过 `FontContext::query_font` 解析/映射字体。

### 4.2 每变体 B/A 3 轮中位数（MiB；括号为 3 轮 WS 中位数）

| 变体 | B WS | B PWS | B Commit | A WS | A PWS | A Commit | B WS 3 轮 | ΔWS(B) 相对上一变体 |
|---|---:|---:|---:|---:|---:|---:|---|---:|
| empty | **53.32** | 31.33 | 100.87 | 53.05 | 31.02 | 73.35 | 78.68 / 51.73 / 53.32 | — |
| ascii | **71.86** | 47.77 | 111.70 | 71.30 | 47.19 | 91.53 | 79.35 / 71.86 / 71.83 | **+18.54** |
| chinese | **72.65** | 47.63 | 111.61 | 71.98 | 46.94 | 91.64 | 72.65 / 73.91 / 71.67 | **+0.79** |
| form | **75.86** | 49.36 | 112.73 | 75.10 | 48.59 | 92.93 | 82.53 / 75.86 / 74.73 | **+3.21** |
| list | **79.68** | 52.79 | 120.25 | 78.99 | 52.03 | 100.64 | 89.56 / 77.31 / 79.68 | **+3.83** |

- 轮间离群：empty/ascii/form/list 的 **run1 偏高 +7~+25 MiB**（如 empty run1 78.68 MiB、10 线程、启动 CPU 859 ms，而 run2/3 为 51.7–53.3 MiB、7 线程；推测为共享桌面激活/IME/驱动模块加载，同 W2 的 cap3_A 异常）；按“每变体 3 轮取中位数”口径取中位数后与随后独立 capture 快照（empty 52–53、ascii ~71、chinese ~72、form ~75、list ~78 MiB）一致。chinese run2 73.91 偏高 1.3 MiB。
- A 档 WS 仅比 B 低 0.3–0.7 MiB；Commit 低 18–29 MiB（最小化释放非常驻提交页），与 W1 一致。

### 4.3 各变体 B 档页分类（单次干净 capture `data/w3-pages/cap-<v>_B1.json`，MiB）

| 变体 | WS | private | other_dll | gfx_driver | exe | font_mapped | mapped_other | mapped_unnamed |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| empty | 53.64 | **29.25** | 14.22 | 6.97 | 1.68 | 0.00 | 0.20 | 1.30 |
| ascii | 71.97 | **45.45** | 14.25 | 7.53 | 2.93 | 0.16 | 0.28 | 1.33 |
| chinese | 72.77 | **45.36** | 14.25 | 7.53 | 3.45 | 0.57 | 0.28 | 1.31 |
| form | 75.75 | **46.85** | 14.31 | 7.56 | 4.72 | 0.70 | 0.28 | 1.31 |
| list | 78.57 | **49.32** | 14.29 | 7.58 | 4.96 | 0.77 | 0.28 | 1.33 |

**关键观察**：

1. **empty→ascii 的 +18.3 MiB 几乎全是私有匿名页（+16.2 MiB）**：其中出现一块精确 **16.00 MiB（16,777,216 bytes）`PAGE_READWRITE|PAGE_WRITECOMBINE (0x404)`** 的完全常驻私有区；WC 类私有区合计 empty 3.90 → ascii 20.87 MiB（baseline B 为 21.84 MiB/12 regions，同样含该 16 MiB 块）。它与首批字形栅格化/纹理上传同时发生，结合本机为 AMD 集成 Radeon（UMA），推断为 GPU 驱动/GL 文本图集或表面背衬（**推断，非直接栈证据**）。另有 exe 代码页 +1.25 MiB（文本整形/渲染代码路径首次缺页）、gfx +0.56 MiB、字体文件仅 +0.16 MiB。
2. **ascii→chinese 仅 +0.8 MiB**：字体映射 +0.40（msyh.ttc 0.08→0.33、msyhbd 0.08→0.24）、exe 代码页 +0.52，私有页不变 → CJK 字形/回退本身开销很小。
3. **form +3.2 MiB**：private +1.49、exe +1.27、font +0.13。
4. **list +2.82~3.83 MiB**：private +2.47、exe +0.24、font +0.07；Commit +7.5 MiB（含 1000 行 `VecModel<RowData>` 字符串与虚拟化委托缓存）。

---

## 5. W4 字体专项（`results/w4-font-summary.json|csv`；原始 `data/w4-font`；源码路径均在 `C:\Users\illusionary\.cargo\registry\src\index.crates.io-1949cf8c6b5b557f\`）

### 5.1 Slint 1.19.1 字体加载行为（源码查证，文件名:行号）

| 行为 | 证据（crate 相对路径:行） |
|---|---|
| 默认特性开启 femtovg 与 shared-parley（fontique 0.12） | `slint-1.19.1/Cargo.toml:123-131`（`default=[std, backend-default, renderer-femtovg, renderer-software, accessibility, compat-1-2, system-tray]`）、`:158`（`renderer-femtovg`）、`:213`（`unstable-fontique-012`）；`i-slint-core-1.19.1/Cargo.toml:52-56,82-88`（`default` 含 `shared-parley` → `shared-fontique`）；`i-slint-common-1.19.1/Cargo.toml:56-60,89-91`（fontique 0.12.0 可选依赖，未关默认特性） |
| fontique 默认启用系统字体后端 | `fontique-0.12.0/Cargo.toml:42`（`default=["system"]`）、`:50-60`（`system` 含 windows/windows-core 等） |
| 创建集合时**总是**枚举系统字体（Windows 桌面） | `i-slint-common-1.19.1/sharedfontique.rs:25-35`：`system_collection()` → `fontique::Collection::new(CollectionOptions { shared, system_fonts: !cfg!(miri) })` → Windows 上 `system_fonts=true`；`:19-21` `create_collection()` = `init_collection(system_collection(shared), shared)` |
| **无内置/默认字体**（桌面 Windows） | `sharedfontique.rs:49-69` 内嵌 `Inter-VariableFont.ttf` 仅在 `#[cfg(any(target_family="wasm", target_os="nto"))]` 注册；Windows 不注册任何内置字体 |
| 后台预取线程 | `i-slint-core-1.19.1/font_collection.rs:31-42`（`prefetch()` 在平台上下文创建前 `spawn` 名为 `slint-font-collection` 的线程执行 `system_collection(true)`）；`context.rs:583`、`:232`（`take_or_create()`），`font_collection.rs:58-76` |
| 默认字体族与回退链 | `i-slint-core-1.19.1/graphics.rs:124-168` `FontRequest::query_fontique`：`请求的 family（若有） + FALLBACK_FAMILIES`；`sharedfontique.rs:221-222` `FALLBACK_FAMILIES=[SystemUi, SansSerif]`；`textlayout/sharedparley/shaping.rs:92-116` 同一族列表。Windows 通用族映射：`fontique-0.12.0/src/backend/dwrite.rs:31-41`（SystemUi→"Segoe UI"，SansSerif→"Arial"，Monospace→"Consolas"…）。样例的 `default-font-family:"Microsoft YaHei UI"` 会作为 named family 优先查询 |
| 系统字体枚举方式（DirectWrite） | `fontique-0.12.0/src/backend/dwrite.rs:52-84`：`SystemFonts::new()` → `DWriteCreateFactory(SHARED)` + `GetSystemFontCollection`，遍历**所有家族名**写入 `FamilyNameMap`（本机 `C:\Windows\Fonts` 有 372 个 .ttf/.ttc/.otf）；`:86-112` `family()` 按需加载某家族的字体描述（经 `IDWriteLocalFontFileLoader` 取文件路径，`:300-324`）；`:125-131` `from_dwrite` → `SourceKind::Path` |
| CJK/缺字回退路径 | parley 整形时按脚本/locale 查询 `fontique::Collection::fallback_families`（`fontique-0.12.0/src/collection/mod.rs:433-463`）；未预置 fallback 时调 `system.fallback()` → `dwrite.rs:114-122`：无 DWrite 的按脚本查接口，用脚本样本字符 + locale 调 `IDWriteFontFallback`（`:199-252` `family_name_for_text`）得到家族名，再懒加载该家族字体文件 → 中文文本实际映射到 `msyh.ttc`/`msyhbd.ttc` |
| 字体文件读取方式 = **mmap 按需缺页** | `fontique-0.12.0/src/source.rs:64-71`（`SourceKind::Path`）；`source_cache.rs:95-145`（`get()` 首次加载）；`:250-254` `load_blob()` → `memmap2::Mmap::map`。所以工作集只体现被访问的字体页（实测 0.90 MiB），而非 18.8 MiB 的 `msyh.ttc` 全文件。`SLINT_DEFAULT_FONT` 路径例外：用 `std::fs::read` 整文件读入堆（见下） |
| femtovg 渲染侧 | `i-slint-renderer-femtovg-1.19.1/font_cache.rs:24-32`：把 parley 已解析的 `FontData` blob 注册进 femtovg `TextContext`（`add_shared_font_with_index`），无独立字体枚举 |

**可配置项**：

| 开关 | 类型 | 行为 | 证据 |
|---|---|---|---|
| `SLINT_DEFAULT_FONT=<ttf/ttc 路径>` | 环境变量 | 启动集合初始化时 `std::fs::read(path)` 整文件读入内存并 `register_fonts`，设为默认字体并把 `SansSerif/SystemUi/UiSansSerif` 通用族**替换**为该字体链（若同时无显式 `font-family`，文本会用它）；**不会停用系统字体枚举** | `sharedfontique.rs:99-108`（fs::read 在 `register_path` :81-82）、`:137-145` |
| `SLINT_FONT_PATH=<路径列表>` | 环境变量 | OS-PATH 风格列表（文件或非递归目录）；追加到回退链并覆盖通用族；同样 `fs::read` 整文件读入；不关闭系统字体 | `sharedfontique.rs:110-135,137-145` |
| `unstable-fontique-012` feature + `slint::fontique_012::set_shared_collection(collection)` | 编译 feature + Rust API（**unstable**，文档标注可能随 fontique 版本变动/移除） | **唯一**可跳过系统字体发现的官方途径：`Collection::new(CollectionOptions{shared:true, system_fonts:false})`，注册自带/指定字体并设置通用族，须在平台初始化前调用；`shared_collection()` 可取回集合并追加字体/fallback | `slint-1.19.1/lib.rs:747-834`（`:800-802` 文档明确 “To skip system font discovery, create the collection with `system_fonts: false`”；`:829-833` 调 `i_slint_core::font_collection::supply`）；`font_collection.rs:45-55,65-72` |
| 特性裁剪能否关闭系统字体 | **不能** | `slint` 无相关特性；`slint/Cargo.toml:202 software-renderer-systemfonts` 只作用于 `renderer-software`；`i-slint-common` 对 fontique 未提供关闭 `system` 的 feature；要禁用只能走上述 API 或自行 patch fork fontique | `i-slint-common-1.19.1/Cargo.toml:56-60,89-91`；`fontique-0.12.0/Cargo.toml:42,50-60` |
| 运行时 `.slint` 内 `import { ... } from "xxx.ttf"` / `register_fonts` | API | 追加字体（`FontContext::register_static_font` / `shared_collection().register_fonts`），不关闭系统枚举 | `i-slint-core-1.19.1/textlayout/sharedparley.rs:110-130` |

### 5.2 实测（`attrib-variants.exe`，3 轮中位数，MiB；`--font-mode=minimal --font-file=C:\Windows\Fonts\msyh.ttc`）

`minimal` 模式：在创建组件前 `set_shared_collection(Collection::new(CollectionOptions{shared:true, system_fonts:false}))`，仅注册 mmap 的 `msyh.ttc`（日志输出 `FONT_MINIMAL file=C:\Windows\Fonts\msyh.ttc families=2 family_names=["Microsoft YaHei","Microsoft YaHei UI"]`），通用族设为该字体。

| 配置 | B WS | B PWS | B Commit | A WS | A PWS | A Commit | Δ(B, minimal−system) |
|---|---:|---:|---:|---:|---:|---:|---|
| empty，system | 53.32 | 31.33 | 100.87 | 53.05 | 31.02 | 73.35 | — |
| empty，minimal | 50.74 | 29.19 | 91.15 | 50.84 | 29.26 | 72.06 | **WS −2.58，PWS −2.14，Commit −9.72** |
| chinese，system | 72.65 | 47.63 | 111.61 | 71.98 | 46.94 | 91.64 | — |
| chinese，minimal | 71.53 | 47.42 | 111.39 | 70.73 | 46.58 | 91.37 | **WS −1.12，PWS −0.22，Commit −0.23** |
| list，system | 79.68 | 52.79 | 120.25 | 78.99 | 52.03 | 100.64 | — |
| list，minimal | 77.66 | 51.87 | 119.81 | 77.07 | 51.22 | 100.19 | **WS −2.02，PWS −0.92，Commit −0.44** |
| chinese，system + `SLINT_DEFAULT_FONT=C:\Windows\Fonts\msyh.ttc` | **92.85** | **67.77** | **131.25** | 92.23 | 67.13 | 110.75 | **WS +20.20，PWS +20.14，Commit +19.63** |

- `minimal` 页分类（`data/w4-font/cap-list-minimal_B1.json`）：总 WS 78.12，字体映射仅 `C:\Windows\Fonts\msyh.ttc` 0.53 MiB（系统模式为 0.77：msyh+msyhbd），private 49.45（vs 系统 49.32），DWrite.dll 常驻 0.19（vs 0.49，仍被 winit/系统加载但驻留更少）。
- **字体占用实测估计（B 档）**：字体文件映射 **0.90 MiB** + 系统字体发现/名称表/回退集合 **~2.1–2.6 MiB**（空窗口系统 vs 最小字体差；整 UI 实测净差 1.1–2.0）+ 字体管线代码页/GL 字形的增量无法从文本管线中完全剥离（首次文本渲染 +18.5 MiB 主要是 16 MiB WC 私有页）。合计约 **3.0–3.5 MiB WS（约 4%）**、PWS 约 2.1–2.6 MiB；其中字体文件本身只占 1.1%。
- `SLINT_DEFAULT_FONT` 额外实测：设定 `msyh.ttc`（18.8 MiB）后 chinese 变体 B 档 WS/PWS/Commit 全部 +20 MiB 左右（约等于文件大小 + 注册结构），且系统字体枚举仍执行 → **该环境变量不能用于省内存，反而是负优化**。

### 5.3 可削减手段与副作用

| 手段 | 实测削减量 | 副作用/成本 | 建议 |
|---|---|---|---|
| `unstable-fontique-012` + `set_shared_collection(system_fonts:false)` + 只注册必需字体（如自带或指定 `msyh.ttc`/Noto Sans SC） | B 档 WS **−1.1~−2.6 MiB**（empty −2.58、list −2.02、chinese −1.12）；PWS −0.2~−2.1；空窗口 Commit −9.7 | ① 依赖 **unstable** feature，升级 Slint/fontique 小版本可能破；② 失去系统字体回退：缺字（Emoji、罕见符号、其他语言）直接 tofu，必须保证自带字体覆盖全部 UI 字符，且中文 IME 预编辑/候选界面由系统绘制不受影响但仍需人工回归；③ 字体分发：若打包 msyh.ttc 有微软许可限制，需换可再分发字体（如 Noto Sans SC ~17 MB 增体）或依赖系统字体路径（回退到“系统字体存在”假设）；④ 需注意不能在平台初始化后调用（返回错误） | 收益 <3 MiB，**不建议优先做**；若最终底盘已压到目标附近再考虑 |
| 不硬编码 `default-font-family`，用 `SLINT_DEFAULT_FONT` 指定单一小字体 | 不可直接类推；对当前硬编码 YaHei 的样例实测 **+20.2 MiB**（fs::read 整文件进私有堆） | 大字体文件包进私有内存；仍枚举系统字体；`SLINT_FONT_PATH` 同理（源码 `fs::read`） | 不推荐用于压占用；仅用于字体一致性/自带字体场景，且应改用 API 注册 mmap |
| 字体子集化（`pyftsubset` 等，Slint 外工具） | 理论减少字体文件体积，但常驻只映射被访问页（0.90 MiB），削减上限 ≈0.5 MiB | 需维护字符集清单、影响 IME 未知字符回退 | 不必要 |
| 依赖 W5 的软件渲染后端/表面策略 | 不在本报告范围（由 W5–W7 子代理实测） | — | **真正的削减重点**：首次文本渲染触发的 16 MiB WC 私有区（~20% WS）、GL 驱动 DLL ~7.6 MiB、空窗口 private 29.25 MiB 中的 GL/堆部分、以及仅存在于 Commit 的 20 MiB 表面 |

---

## 6. 偏差、噪声与遗留

1. **基线绝对数值差异**：同一 `slint-eval.exe`（SHA 相同）本会话复测 B 78.70 / 51.55 / 141.10，比原报告 85.77 / 58.05 / 146.69 低 ~6–7 MiB；6 轮范围 77.4–81.8 / 50.1–54.0。已按实测报告，不伪造回 85.8/58.1；占比与结构由 W2/W3 相对数据给出，对两者均适用。
2. **共享桌面并发干扰**（另一子代理同时 cargo 编译与运行 GUI）：① batch1 两轮 B 档出现 119/140 帧重绘与 0.82/1.00 s/5 s CPU（batch2 大多为 0，A 档 6/6 为 0）；② `cap3_A1/A2` 被 IME/焦点激活注入 `weasel.dll/atidxx64.dll/d3d11.dll` 等 → +21 MiB、线程 9–11，已留证并单列 `A_clean_excluding_IME_outlier`；③ W3 中 empty/ascii/form/list 的 run1 较 run2/3 偏高 7–25 MiB（empty run1 线程 10、启动 CPU 3×；chinese 为 run2 偏高 1.3 MiB），已按“3 轮中位数”口径处理并附逐轮值；④ warm run2 启动被拖慢（B_t 1641 ms、B_seen 5233 ms）。所有离群数据保留在原始 CSV/JSON，未删除。受“外部键鼠/并发污染”的轮次按工单口径“剔除留证”体现在中位数与干净子集列，未从原始文件中擦除。
3. **A 档定义**：沿用现有“最小化”，不是隐藏或销毁窗口；最小化释放的 ~20 MiB 仅在 Commit 可见、不在 WS。`window.hide()` 会结束事件循环，隐藏/销毁路径留给 W6。
4. **冷启动定义**：无法重启系统（已开机 3 天）；冷 = 全新路径 exe 副本的首次执行，OS 缓存/驱动/字体均热态，仅近似“映像冷”；cold3 的 83.34 MiB 偏高 3 MiB 属轮间波动（该轮 17 帧重绘）。
5. **页分类误差与边界**：对账差 5–7 页（20–28 KiB）；`MEM_PRIVATE` 不能区分堆/驱动分配；**16 MiB WC 块归因 GPU 驱动是强推断**（精确 16 MiB、prot=0x404、首次文本渲染出现、UMA 集成 GPU），无调用栈/ETW 直接证据；`image_graphics_driver` 由文件名正则决定，`atiadlxx.dll` 0.56 MiB 未计入 gfx；全进程常驻字体页仅统计映射文件页，fontique 内部堆结构在 private 中（用 minimal 对比估算）。
6. **未做项**：OS 级真冷启动；软件渲染器/skia 对照（W5，另一子代理）；隐藏/销毁/托盘释放（W6）；`SLINT_FONT_PATH` 独立实测（仅源码查证，行为与 `SLINT_DEFAULT_FONT` 同路径）；非 msyh 字体或字体子集的实测；用 ETW/堆栈把私有页拆分到具体模块；多显示器/真 IME 验证（不在本工单范围）。
7. **构建产物**：`probes/attrib-variants/target/` 约 1.53 GB（依赖编译缓存 + exe），可随时 `cargo clean` 重建（首建约 4 分钟）；`data/w1-cold/exe-cold{1..3}/slint-eval.exe` 为 3 份冷启动副本（共 ~45 MB），保留用于复现。

---

## 7. 文件清单（均在 `prototype/ui-eval/slint-eval/profile/attrib/`）

```
REPORT.md                                    # 本报告
scripts/
  probe-attrib.ps1                           # 外部探针（原 probe-self-test.ps1 扩展：Tag/EnvJson/StartupSamples/JSON+CSV）
  ws-pages-lib.ps1                           # W2 分类库（Add-Type C#: VirtualQueryEx/QueryWorkingSetEx/GetMappedFileNameW/GetProcessMemoryInfo）
  ws-pages.ps1                               # 单次快照 CLI（对运行中 PID）
  capture-ws-pages.ps1                       # 启动 --self-test 并在 B/A 的 +2.0s/+4.5s 采样的驱动
  aggregate-results.ps1                      # 读 data/ 生成 results/ 汇总表
probes/attrib-variants/
  Cargo.toml, Cargo.lock, build.rs, ui/variants.slint, src/main.rs
  target/release/attrib-variants.exe         # 15,682,560 bytes, SHA-256 D9709F37…3506B8747
results/
  baseline.json / baseline.csv               # W1 两批 6 轮 + 原报告参考 + 聚合
  cold-warm.json / cold-warm.csv             # W1 冷/热各 3 轮 + 启动采样
  w2-page-categories.json / .csv             # W2 分类中位数/范围（B、A、A 干净子集）+ 代表快照明细（字体/gfx/模块）
  w2-modules-top10-get-process.csv           # Get-Process -Module 前 10（ModuleMemorySize + 实测 WS）
  w2-modules-top25-by-measured-ws.csv        # 实测常驻 WS 前 25 模块
  w3-increments.json / .csv                  # W3 变体 B/A 中位数、逐轮、增量
  w3-page-categories.json / .csv             # W3 各变体 B 档页分类
  w4-font-summary.json / .csv                # W4 system/minimal/env 实验表与差值
data/
  w1-baseline/ (baseline.summary.json, baseline.run{1..3}.{stdout,stderr}.log, .samples.csv, baseline.samples.all.csv)
  w1-baseline-rerun/ (同结构)
  w1-cold/ (cold{1..3}.summary.json, coldN.run1.*, exe-cold{1..3}/slint-eval.exe)
  w1-warm/ (warm.summary.json, warm.run{1..3}.*)
  w2-pages/ (cap{1..3}.capture.json/.stdout.log/.stderr.log, cap{1..3}_{B1,B2,A1,A2}.json 与 .regions.csv)
  w3-variants/ (v-{empty,ascii,chinese,form,list}.summary.json 与 .run{1..3}.*)
  w3-pages/ (cap-{empty,ascii,chinese,form,list}.* 快照与区域 CSV)
  w4-font/ (w4-{empty,chinese,list}-minimal.*, w4-env-defaultfont-chinese.*, cap-list-minimal.*)
  build-variants.log, build-variants-2.log
```

---

## 8. 可入档摘要

- **完成范围**：T0.1 子代理 A（W1–W4）：① W1 用现有 `slint-eval.exe --self-test` 复测 A/B 两档两批各 3 轮 + 冷/热启动各 3 轮（含启动期采样）；② W2 编写 `QueryWorkingSetEx`+`VirtualQueryEx`+`GetMappedFileNameW` 页级分类工具，对 A/B 各 3 轮 6 次快照分类并列出 `Get-Process -Module` 前 10 模块；③ W3 在 `profile/attrib/probes/attrib-variants` 建单二进制 5 模式（empty/ascii/chinese/form/list）样例，各 3 轮测 A/B 并做增量与页分类；④ W4 查证 Slint 1.19.1/fontique 0.12 字体源码（含路径与行号），并用 `unstable-fontique-012` + `set_shared_collection(system_fonts:false)` 实测最小字体集与 `SLINT_DEFAULT_FONT` 环境变量。
- **涉及文件或模块**：仅 `prototype/ui-eval/slint-eval/profile/attrib/` 下新增：`REPORT.md`、`scripts/{probe-attrib,ws-pages-lib,ws-pages,capture-ws-pages,aggregate-results}.ps1`、`probes/attrib-variants/{Cargo.toml,Cargo.lock,build.rs,ui/variants.slint,src/main.rs}` 及构建产物、`results/*`（14 个汇总文件）、`data/*`（251 个原始日志/JSON/CSV）。未修改现有 `slint-eval/` 文件、`profile/variants/`、docs、AGENTS.md、PROJECT_STRUCTURE.md、.gitignore，未 commit，未碰 C#。报告引用的 Slint 源码位于 `C:\Users\illusionary\.cargo\registry\src\index.crates.io-1949cf8c6b5b557f\{slint-1.19.1,i-slint-core-1.19.1,i-slint-common-1.19.1,i-slint-renderer-femtovg-1.19.1,fontique-0.12.0}`。
- **验证证据**：
  - 构建：`cargo build --release`（`probes/attrib-variants`）成功，exe 15,682,560 bytes，SHA-256 `D9709F3790B132A015E09A0DFCB2E9EC9D034A0CA761D31F4E781DE3506B8747`；`slint-eval.exe` SHA-256 `B24DAEB6…D5D7FE2F` 未变；所有自测退出码 0、无残留进程（90 s 看门狗）。
  - W1（Win10 19045，Ryzen 5 5500U，1920×1080@125%，slint 1.19.1 默认特性，`SLINT_BACKEND=winit-femtovg`，MiB=1,048,576 B）：6 轮中位数 B **WS 78.70（77.43–81.79）/ PWS 51.55 / Commit 141.10**，A **78.57（77.48–81.25）/ 51.30 / 121.00**，7–8 线程，~2,480–2,508 句柄；A−B Commit −20.09 MiB；A 档静止 CPU 6/6 轮 0 ms/5 s；原报告 85.77/58.05/146.69 未原样复现（系统性低 6–7 MiB，二进制相同）。冷（新路径 exe 副本首启）B 80.13 vs 热 B 79.04（Δ+1.09，范围重叠；未重启系统，OS 缓存热态）。
  - W2（B 档 6 快照 WS 中位 82.22，对账差 20–28 KiB）：private **52.67 MiB（64.06%）**、其它 DLL 14.29（17.38%）、图形/驱动 DLL 7.58（9.23%，atio6axx 6.11）、exe 5.15（6.28%）、未命名映射 1.32（1.62%）、**字体映射 0.90（1.09%，msyh.ttc 0.53+msyhbd.ttc 0.37）**、其它映射 0.28（0.34%）；A 干净子集与 B 基本一致（private 52.09）；`Get-Process -Module` 前 10：atio6axx.dll 45.91（实测 WS 6.11）、slint-eval.exe 14.96（5.14）、windows.storage.dll 7.67（0.58）、shell32.dll 7.46（0.32）、d2d1.dll 5.75（0.13）、SETUPAPI.dll 4.44（0.19）、CoreUIComponents.dll 3.36（0.12）、combase.dll 3.33（1.35）、KERNELBASE.dll 2.96（0.79）、uiautomationcore.dll 2.95（0.26）MiB。
  - W3（3 轮中位数，B 档 WS / PWS / Commit）：empty 53.32/31.33/100.87 → ascii 71.86/47.77/111.70（**+18.54**，private +16.2 含单块 16.00 MiB WC 区，字体仅 +0.16）→ chinese 72.65/47.63/111.61（**+0.79**）→ form 75.86/49.36/112.73（**+3.21**）→ list 79.68/52.79/120.25（**+3.83**）；A 档 WS 对应 53.05/71.30/71.98/75.10/78.99，Commit 低 18–29 MiB。
  - W4：`SLINT_DEFAULT_FONT`（`fs::read` + 覆盖通用族，不关系统字体）使 chinese B 档 +20.20/+20.14/+19.63；`set_shared_collection(system_fonts:false)`+仅 msyh.ttc：empty B WS −2.58/PWS −2.14/Commit −9.72，chinese −1.12/−0.22/−0.23，list −2.02/−0.92/−0.44；字体总占用估计 3.0–3.5 MiB WS（~4%），其中字体文件 0.90 MiB + 系统字体集合 ~2.1–2.6 MiB。
  - H1 部分成立（驱动 DLL 7.6 + WC 私有页 21.8 含 16 MiB 文本触发块 ≈ 25–30 MiB，31–37%；其余私有页无法仅凭页分类拆分，待 W5）；H2 不成立为主因（字体/CJK 回退 ~3–4%，中文增量 0.79）；H3 对 Commit 成立（−20.09 MiB，14.2%）、对 WS 贡献≈0；H4 线程/句柄低成立，但空窗口基础运行时底盘 53.32 MiB（66.9%）为原假设未覆盖的最大单项。
- **偏差与遗留**：同二进制基线比原报告低 6–7 MiB（环境差异，不伪造）；共享桌面并发导致部分轮次 B 档重绘/CPU 噪声、`cap3_A1/A2` 被 IME 注入 +21 MiB（已单列并排除）、W3 run1 偏高 7–25 MiB（取 3 轮中位数并保留逐轮）；A=最小化非隐藏；冷启动仅“新路径映像冷”；16 MiB WC 块归因 GPU 为推断；未做 OS 真冷启动、软件/skia 后端（W5）、隐藏/销毁（W6）、`SLINT_FONT_PATH` 独立实测、非 msyh 字体/子集、私有页堆栈级拆分。
- **下一步**：① 主代理汇总 W5–W7：用 `renderer-software`（与可选 skia）对照验证 29 MiB 匿名私有 + 16 MiB WC 区中 GL/驱动占比，测隐藏/销毁窗口与托盘驻留的 WS/Commit 释放；② 如需压占用，优先动渲染后端/表面缓存/文本首次渲染（16 MiB WC），字体裁剪收益上限 ~3 MiB 列为低优先（若采纳需接受 unstable API 与失去系统回退的副作用）；③ 将“共享桌面 IME/激活可给进程增加 7–25 MiB、最小化仅释放非常驻 Commit”写入测量规范；④ W8 结合本报告评估“达标可行 / 修订目标 / 换路线”。
