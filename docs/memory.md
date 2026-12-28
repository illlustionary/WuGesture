# WuGesture 内存占用现状

> 状态：现状记录（2026-12-21 整理并补充 Process Explorer 实测，数据截至 2026-12-21）。现行行为以 docs/architecture.md 为准。
> 范围：描述当前 C# WinForms + WebView2 版本在后台常驻与打开配置窗口时的内存占用、构成与查看方法。本文只描述现状，不含重写方案与优化承诺。

## 1. 进程模型概览

WuGesture 由两部分组成：

- **宿主 `WuGesture.exe`**：C# WinForms 桌面进程，目标框架 `net10.0-windows`，框架依赖（framework-dependent）部署，依赖本机安装的 .NET 10 运行时与桌面运行时。
- **配置界面**：由 WebView2 承载的独立 Vue3 工程，宿主在需要显示配置窗口时装配 WebView2。

两种状态的进程构成与量级：

| 状态 | 进程构成 | 内存量级 |
|---|---|---|
| 后台常驻（配置窗口未打开、WebView2 已释放） | 仅 `WuGesture.exe` 单进程 | Working Set 约 76–96 MB，Private Working Set 约 14–25 MB |
| 配置窗口打开 | 宿主 + WebView2 多个子进程 | 整体约 454 MB Working Set / 约 323 MB Private（2026-12-18 快照） |

后台常驻时没有归属 WuGesture 的 WebView2 进程；打开配置窗口后由 WebView2 拉起 browser、renderer、gpu-process、utility、crashpad-handler 等子进程（见第 4 节）。后台常驻的 Working Set 明显高于 Private Working Set，原因见 3.5 节。

上表后台常驻范围与各次采样兼容：2026-12-21 16:24 的 Process Explorer 实测（见 3.3 节）为 Working Set 86,352 K（约 86 MB / 84.3 MiB）、WS Private 14,096 K（约 14 MB / 13.8 MiB），均落在该量级内；其中 14 MB 略低于原记的 15 MB 下限，故 Private Working Set 范围统一记为约 14–25 MB。

## 2. 测量环境与口径

### 2.1 口径定义

| 指标 | 含义 | 用途 |
|---|---|---|
| Working Set（WS） | 进程当前驻留在物理内存中的工作集，含进程私有页与映射进来的共享 DLL/系统页 | 用户感知口径 |
| Peak Working Set | 进程生命周期内 Working Set 的峰值 | 判断运行期间是否出现短时峰值 |
| Private Working Set | Working Set 中仅属于本进程、不与其它进程共享的部分 | 衡量进程自身驻留占用的主口径 |
| Private Bytes / Commit | 进程已提交的私有虚拟内存（含已换出到页面文件的私有部分） | 提交量而非驻留量，衡量进程自身占用的主口径 |
| 线程 / 句柄 | 进程线程数与内核句柄数 | 辅助判断常驻复杂度与资源变化 |
| WebView2 进程数 | 归属于 WuGesture 的 `msedgewebview2` 进程数量（按父进程链/命令行归属过滤） | 确认 WebView2 是否真正释放 |

口径注意：

- Working Set 含共享 DLL/系统页，**跨进程相加会重复计入同一份物理页**；比较进程自身占用时以 Private Working Set / Private Bytes 为主，Working Set 保留作用户感知口径。
- Private Bytes 是提交量而不是驻留量：页被换出时 Private Bytes 仍计入、Working Set 会下降，因此会出现“Private Bytes 高于 Private Working Set”的组合（如后台常驻 27.7 MB 对 21.9 MB）。
- 表中同时给出字节数、MiB（1024² 字节）与 MB（10⁶ 字节）换算；PowerShell 中的 `1MB` 为 1,048,576 字节（即 MiB）。
- 全部数据均为单机采样，只用于判断量级与构成，**不作发布指标**。

### 2.2 2026-12-18 快照环境

| 项目 | 取值 |
|---|---|
| 机器/系统 | 本机 Windows，单显示器 |
| 构建 | Debug 构建（v1.1.11.0） |
| 运行方式 | 通过计划任务以管理员身份运行 |
| 窗口行为 | 关闭即最小化到托盘 |
| WebView 释放策略 | `webViewRelease = immediate` |
| 本机运行时 | Microsoft.NETCore.App 10.0.14、Microsoft.WindowsDesktop.App 10.0.14 |

后台常驻（3.1 节）与配置窗口打开（第 4 节）均在 2026-12-18 的同一运行实例上采集：后台常驻数据在配置窗口未打开时读取，配置窗口数据在打开配置窗口后按进程读取。

### 2.3 2026-12-21 补充实测环境

| 项目 | 取值 |
|---|---|
| 构建 | 同一仓库 Debug 构建（`dotnet build -c Debug`，0 警告 0 错误；exe 为 12-20 13:45 产物） |
| 启动方式 | `WuGesture.exe --startup` 隐藏启动 |
| 权限/完整性 | 本机执行环境拦截 `schtasks.exe`，进程以 Medium 完整性运行（未提权），与 2026-12-18 的管理员实例不同 |

限制与影响：

- 该环境下打开配置窗口时 WebView2 初始化失败（`CO_E_SERVER_EXEC_FAILURE`，0x80080005），因此 2026-12-21 受限环境只补充后台常驻数据；第 4 节配置窗口数据仍沿用 2026-12-18 快照。
- 2026-12-21 受限环境数据为单机采样，采样时点见 3.2 节，不作发布指标。

补充：2.3 的受限环境实测之外，2026-12-21 16:24 由用户在正常管理员运行的后台常驻实例（`WuGesture.exe`，PID 13928，16:03 启动）上，用 Process Explorer 读取了性能页（Performance）与 DLL 面板，结果单独记于 3.3 节。该组数据不属于上述受限环境的 Debug 采样，也不是第 4 节配置窗口快照的一部分；其中 DLL/模块明细来自截图读取，K 值存在少量读数误差（允许 ±几十 K）；性能页与 DLL 面板的总计口径可互相印证（模块 WS Total 以可共享映射页为主体，与 WS Shareable 72,160 K 量级相符；模块 WS Private 之和只是 WS Private 14,096 K 中的一小部分，其余为堆、栈与覆盖层缓冲等非映像私有页）。

## 3. 后台常驻（配置窗口未打开、WebView2 已释放）

### 3.1 2026-12-18 快照（管理员运行）

| 指标 | WuGesture 单进程 |
|---|---|
| Working Set | 95.6 MB |
| Peak Working Set | 97.6 MB |
| Private Working Set | 21.9 MB |
| Private Bytes / Commit | 27.7 MB |
| 线程 / 句柄 | 20 / 573 |
| 归属 WebView2 进程 | 0 |

要点：后台常驻只剩宿主一个进程，WebView2 已完全释放；进程自身私有占用为 20 MB 级，Working Set 约 96 MB，差额来自映射的共享页（见 3.3、3.4、3.5 节）。

### 3.2 2026-12-21 Debug 实测（`--startup` 隐藏启动，Medium 完整性）

同一构建先后启动两次 `--startup` 实例；首轮实例在启动后 12.2 s 与 98.7 s 各采样一次，第二轮实例在启动后 20 s 采样一次作为复核：

| 指标 | 首采（12.2 s，PID 12496） | 稳态（98.7 s，PID 12496） | 复核（20 s，PID 12356） |
|---|---|---|---|
| Working Set | 76,607,488 B（73.1 MiB / 76.6 MB） | 90,562,560 B（86.4 MiB / 90.6 MB） | 80,797,696 B（77.1 MiB / 80.8 MB） |
| Peak Working Set | 76,611,584 B（73.1 MiB / 76.6 MB） | 91,316,224 B（87.1 MiB / 91.3 MB） | 81,608,704 B（77.8 MiB / 81.6 MB） |
| Private Working Set | 15,110,144 B（14.4 MiB / 15.1 MB） | 24,530,944 B（23.4 MiB / 24.5 MB） | 未采集 |
| Private Bytes | 19,939,328 B（19.0 MiB / 19.9 MB） | 29,949,952 B（28.6 MiB / 29.9 MB） | 20,332,544 B（19.4 MiB / 20.3 MB） |
| 线程 | 26 | 23 | 29 |
| 句柄 | 514 | 536 | 598 |
| WebView2 子进程 | 0 | 0 | 0 |

复核实例的启动过程：启动到 `services-started` 约 1.1 s，首次更新检查约 10.1 s 完成（结果 `up-to-date`）。

要点：

- 启动后前 1–2 分钟内，Working Set 与 Private Working Set 明显上升（JIT 编译、后台服务初始化、更新检查等活动），单次采样受采样时点影响很大。
- 因此，2026-12-18 的 95.6 MB 与 2026-12-21 的 76.6 → 90.6 MB **不应直接当作精确差异**，只能说明后台常驻的量级与运行期波动：Working Set 约 76–96 MB，Private Working Set 约 14–25 MB。3.3 节 Process Explorer 实测的 Working Set 86,352 K、WS Private 14,096 K 也落在该范围内。
- 三个采样点的归属 WebView2 子进程均为 0，与 `webViewRelease = immediate` 下后台常驻不持有 Chromium 进程的行为一致。
- 本节为受限环境（Medium 完整性）下的 Debug 采样；3.3 节为管理员运行的后台常驻实例上的 Process Explorer 实测，两者相互独立。

### 3.3 2026-12-21 Process Explorer 实测（后台常驻，PID 13928）

2026-12-21 16:24，由用户在本机管理员身份运行的 Process Explorer 中，对正在后台常驻的 `WuGesture.exe`（PID 13928，16:03 启动，采样时已稳定运行约 20 分钟，无归属 WuGesture 的 WebView2 子进程）读取了性能页（Performance）与 DLL 面板。这组数据来自正常管理员运行的后台常驻实例，独立于 3.2 节的受限环境 Debug 采样，也不是第 4 节配置窗口快照的一部分。

> 单位与读法：表中数值为 Process Explorer 界面显示的 K（1 K = 1024 字节），保留界面原始整数；括号内 MiB 按 1024 K = 1 MiB 换算，文中“约 xx MB”为按 1,000 K ≈ 1 MB 的口语化量级表述，与 2.1 节 MB（10⁶ 字节）/ MiB（1024² 字节）的严格换算略有出入，精确值以 K 及括号内 MiB 为准。DLL 面板各 K 值来自截图读取，允许 ±几十 K 的读数误差。

**性能页（Performance）**

| 指标 | 数值 | 说明 |
|---|---|---|
| Working Set | 86,352 K（约 86 MB / 84.3 MiB） | 进程当前驻留工作集 |
| Peak Working Set | 98,376 K（约 98 MB / 96.1 MiB） | 生命周期内 Working Set 峰值 |
| WS Private | 14,096 K（约 14 MB / 13.8 MiB） | 进程独占的驻留页 |
| WS Shareable | 72,160 K（约 72 MB / 70.5 MiB） | 可共享的映射页 |
| WS Shared | 44,836 K（约 45 MB / 43.8 MiB） | 其中当前确实与其他进程共享的页 |
| Private Bytes | 19,480 K（约 19 MB / 19.0 MiB） | 已提交的私有虚拟内存（提交量，含已换出部分） |
| Peak Private Bytes | 32,096 K（约 32 MB / 31.3 MiB） | 提交量峰值 |
| Page Faults | 37,962 次（累计） | 缺页次数 |
| 线程 | 19 | 主线程 Wait:WrUserRequest，多数线程停在 coreclr 等待 |
| 句柄 | 511 | 其中 GDI 句柄 43、USER 句柄 39 |

说明：

- 计数口径：WS Private 14,096 K + WS Shareable 72,160 K = 86,256 K，与 Working Set 86,352 K 相差 96 K，属计数口径/舍入差异，不影响量级判断。
- WS Shareable 与 WS Shared 的关系：WS Shareable 是工作集中可共享的映射页，WS Shared 是其中当前确实与其他进程共享的页。本机同时运行着其它应用的 12 个 `msedgewebview2` 进程以及其它 .NET 进程，WS Shared 44,836 K 说明约有 44 MB 的映射页当前正与这些进程共享同一份物理页；其余可共享页虽可共享，但当前只有本进程映射（见 3.5 节）。
- 与 3.2 节受限环境 Debug 采样相比，线程数 19 对 23–29、句柄 511 对 514–598，量级一致；线程与句柄的绝对值受运行时长、更新检查等后台活动影响，不作精确对比。

**DLL 面板代表条目（按 WS Total 降序，约值，来自截图读取）**

| 模块 | WS Total（约） | WS Private（约） | 类别/说明 |
|---|---|---|---|
| System.Private.CoreLib.dll | 6,480 K | 240 K | .NET 运行时核心库 |
| System.Windows.Forms.dll | 3,750 K | 208 K | WinForms |
| 某 .NET 绘图程序集（名称未记录） | 3,100 K | 124 K | 截图中该条目名称未逐一辨认，仅记录为绘图相关程序集 |
| ntdll.dll | 2,000 K | 36 K | Windows 系统 DLL |
| clrjit.dll | 1,770 K | 24 K | .NET JIT 编译器 |
| System.Windows.Forms.Primitives.dll | 1,560 K | 56 K | WinForms |
| System.Private.Windows.Core.dll | 1,390 K | 76 K | .NET Windows 桌面运行时 |
| System.Private.Windows.GdiPlus.dll | 1,200 K | 52 K | GDI+ 托管封装 |
| WindowsCodecs.dll | 1,110 K | —（未读取） | Windows 图像编解码 |
| gdiplus.dll | 1,110 K | —（未读取） | Windows GDI+ |
| System.Drawing.Common.dll | 1,060 K | 28 K | .NET 绘图程序集 |
| 其余大量几十到几百 KB 的 System.* / Microsoft.* / Windows.* DLL | 累加 | 很小 | 未逐条记录 |

要点：

- 没有单个巨大文件：最大的 System.Private.CoreLib.dll 仅约 6,480 K（约 6.3 MiB / 6.6 MB），其后是 WinForms、绘图程序集与系统/图形 DLL，代表性大文件均在 1–4 MB 量级；其余为大量几十到几百 KB 的 System.* / Microsoft.* / Windows.* DLL 累加。
- 单个大文件均以可共享映射页为主、WS Private 很小：表中大多数文件私有部分仅几十到两百多 K（最大 240 K），其余都在可共享列。
- 结论：后台常驻约 86 MB 的 Working Set 中，进程独占约 14 MB（WS Private 14,096 K），约 70 MB（WS Shareable 72,160 K）为 .NET 运行时、WinForms 与 Windows 系统/图形 DLL 的映射页；其中约 44 MB（WS Shared 44,836 K）当前确实与其他进程共享。不能据此认为这约 70 MB 会全部从系统中释放（见 3.5 节）。

### 3.4 后台常驻由什么构成

- **单进程宿主**：WinForms 消息循环、全局鼠标钩子、手势解析/匹配（解析线程与手势服务）、托盘、计划任务与更新检查等后台服务；没有 WebView2 子进程。
- **覆盖层缓冲**：全屏 DIB 缓冲按需延迟分配，启动时只创建覆盖层窗口句柄，首次真正绘制/测量/显示时才创建像素缓冲；覆盖层隐藏且 60 秒无任何显示内容后释放，下次使用时重建。1080p、32 位色深的全屏 DIB 理论约 7.9 MB（1920 × 1080 × 4 字节，计算值，未计额外对象开销）。因此后台常驻占用会随覆盖层“是否刚使用过”在小范围内波动。
- **配置窗口释放策略**：默认 `immediate`，配置窗口关闭（最小化到托盘）即释放 WebView2；可选 5/10/30 分钟、自定义 1–1440 分钟与 `never`。非立即释放时，隐藏窗口会挂起 WebView2：保留 DOM，内存占用仍保留但在后台的 CPU 活动降低，空闲时间到期后再释放。`never` 对应的设置页文案为“‘永不释放’打开最快，额外增加约 90 MB 内存”（界面文案值，非实测数据）。
- **.NET 运行时、WinForms 与 Windows 系统/图形 DLL 的映射页**：Working Set 中约 70 MB 量级（95.6 − 21.9 粗算；3.3 节 Process Explorer 实测为 WS Shareable 72,160 K）来自映射进来的共享/可共享页，典型包括 `coreclr`（`System.Private.CoreLib`、`clrjit`）、`System.Windows.Forms`、`System.Drawing.Common` 等 .NET 运行时与 WinForms 程序集，以及 `ntdll`、`gdiplus`、`WindowsCodecs` 等 Windows 系统/图形 DLL 与字体、主题相关共享段等。2026-12-21 16:24 的 Process Explorer 实测（见 3.3 节）已取得代表性模块的 WS Total / WS Private 数据，.NET 运行时、WinForms、Windows 系统/图形 DLL 的具体占比不再只是纯推断；但仍没有逐模块全量清单（未做 VMMap / RAMMap 页级拆分，DLL 面板只按截图记录了代表条目），因此不对逐模块精确占比下结论。不能据此认为这约 70 MB 会全部从系统中释放（见 3.5 节）。

### 3.5 为什么 Working Set 高而 Private 低

- 进程启动后会把 .NET 运行时、WinForms 程序集、系统/图形 DLL、GDI+ 等文件映射进自己的地址空间。这些文件页在当前进程看来“在内存里”，全部计入它的 Working Set，但同一份物理页可与其它进程共享，系统只需要在物理内存中保留一份。
- 因此 2026-12-18 快照的“Working Set 95.6 MB、Private Working Set 21.9 MB”，应理解为约 22 MB 是 WuGesture 独有的驻留页，其余约 70 MB 量级是映射进来的 .NET 运行时、WinForms 与 Windows 系统/图形 DLL 的共享映射页（见 3.3 节实测）；去掉单一进程时，能够随之释放的是它的私有占用，而不是曾被其计入 Working Set 的全部共享页（其它进程仍在使用同一份共享页时，这些物理页不会消失）。
- 2026-12-21 16:24 的 Process Explorer 实测（见 3.3 节）把这一差额进一步拆成两个口径：WS Shareable 72,160 K 是可共享的映射页，其中 WS Shared 44,836 K（约 44 MB）表示当前确实有约 44 MB 的页正与其他进程共享（如本机的 `msedgewebview2` 等其它 .NET 进程）；其余可共享页虽可共享，但当前只有本进程映射。两部分都不属于 WuGesture 的私有占用（私有部分见 WS Private 14,096 K / Private Bytes 19,480 K）。
- 类比：共享 DLL 像图书馆里的一本书，多个读者同时在看，每个人的“在读清单”（Working Set）里都记了一本，但书架上只有一本；真正只属于某个读者的是他的私人笔记（Private 部分）。退掉一个读者，只相当于拿走他的笔记，书只要还有别人在看就仍留在书架上。

## 4. 配置窗口打开时的占用（2026-12-18 快照）

在与 3.1 节相同的运行实例上打开配置窗口后，按进程分别读取：

| 进程 | Working Set | Private Bytes |
|---|---|---|
| WuGesture 宿主 | 103.4 MB | 24.7 MB |
| WebView2 browser | 116.0 MB | 33.1 MB |
| WebView2 renderer | 84.2 MB | 38.6 MB |
| WebView2 gpu-process | 83.9 MB | 206.1 MB |
| WebView2 utility ×2 | 55.2 MB | 17.1 MB |
| WebView2 crashpad-handler | 11.2 MB | 2.9 MB |
| **WebView2 合计（6 进程）** | **350.5 MB** | **297.8 MB** |
| **整体合计** | **约 454 MB** | **约 323 MB** |

各子进程职责简述：

| 进程 | 职责 |
|---|---|
| browser | WebView2 主控进程，负责环境、导航与子进程管理 |
| renderer | 页面渲染进程，承载配置界面的 DOM、样式与脚本 |
| gpu-process | GPU 合成进程，负责合成与硬件/软件 GPU 相关提交 |
| utility ×2 | 辅助进程（网络、存储、音频等辅助服务） |
| crashpad-handler | 崩溃捕获与上报处理 |

说明：

- 表中 Working Set 与 Private Bytes 均为各进程分别读取后相加；整体合计中的 Working Set 同样存在共享页跨进程重复计入的问题，只作量级参考，进程自身占用以 Private 列为主。
- WebView2 合计为 6 个进程（browser、renderer、gpu-process、utility ×2、crashpad-handler）之和。
- gpu-process 的 Private Bytes 约 206 MB 为本机实测值（含 D3D 相关提交），不同显卡驱动与显示配置下会有波动。
- 与 3.1 节后台常驻对比：打开配置窗口后宿主自身 Working Set 由 95.6 MB 升至 103.4 MB、Private Bytes 由 27.7 MB 变为 24.7 MB，变化不大；整体占用的增量几乎全部来自 WebView2 的 6 个进程。

## 5. 如何查看当前占用（只读命令）

以下命令均为只读，使用 `pwsh`（PowerShell 7）执行；读取以管理员运行的 WuGesture 实例时，应在管理员身份的 `pwsh` 中运行。

### 5.1 单进程基础指标

```pwsh
Get-Process -Name WuGesture | Select-Object Id, StartTime,
  @{ n = 'WS(MB)';           e = { [math]::Round($_.WorkingSet64 / 1MB, 1) } },
  @{ n = 'PeakWS(MB)';       e = { [math]::Round($_.PeakWorkingSet64 / 1MB, 1) } },
  @{ n = 'PrivateBytes(MB)'; e = { [math]::Round($_.PrivateMemorySize64 / 1MB, 1) } },
  @{ n = 'Threads';          e = { $_.Threads.Count } },
  HandleCount |
  Format-Table -AutoSize
```

- `WorkingSet64`：Working Set；`PeakWorkingSet64`：Working Set 峰值；`PrivateMemorySize64`：Private Bytes / Commit。
- 存在多个 WuGesture 进程（多实例或旧实例尚未退出）时，每行对应一个 PID，按 PID 区分。

### 5.2 Private Working Set（性能计数器）

```pwsh
Get-Counter '\Process(WuGesture)\Working Set - Private' | ForEach-Object {
  $_.CounterSamples | Select-Object InstanceName,
    @{ n = 'PrivateWS(MB)'; e = { [math]::Round($_.CookedValue / 1MB, 1) } }
} | Format-Table -AutoSize
```

备选方式（CIM 性能类）：

```pwsh
Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Filter "Name='WuGesture'" |
  Select-Object Name, IDProcess,
    @{ n = 'PrivateWS(MB)'; e = { [math]::Round($_.WorkingSetPrivate / 1MB, 1) } } |
  Format-Table -AutoSize
```

- 计数器只匹配实例名为 `WuGesture` 的进程；存在多个同名实例时还会出现 `WuGesture#1` 等实例。
- 非英文系统上性能计数器名称会本地化，若提示找不到路径，可先用 `(Get-Counter -ListSet Process).Paths` 确认本地名称。

### 5.3 按归属过滤 WebView2 进程

```pwsh
# 仅按名称计数：只能看到总数，不能区分归属
(Get-Process -Name msedgewebview2 -ErrorAction SilentlyContinue | Measure-Object).Count

# 沿父进程链归属过滤：WuGesture -> WebView2 browser -> renderer/gpu/utility/crashpad
$roots = @(Get-Process -Name WuGesture -ErrorAction SilentlyContinue).Id
$v2 = Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe'" |
  Select-Object ProcessId, ParentProcessId, CommandLine

$owned = [System.Collections.Generic.List[object]]::new()
$frontier = $roots
while ($frontier.Count -gt 0) {
  $next = @()
  foreach ($p in $v2) {
    if ($p.ParentProcessId -in $frontier -and -not ($owned | Where-Object ProcessId -eq $p.ProcessId)) {
      $owned.Add($p); $next += $p.ProcessId
    }
  }
  $frontier = $next
}

# 命令行复核：匹配 WuGesture 或 %LocalAppData%\WuGesture\WebView2
$byCmd = $v2 | Where-Object { $_.CommandLine -match 'WuGesture|AppData\\Local\\WuGesture\\WebView2' }

$owned | Select-Object ProcessId, ParentProcessId, CommandLine | Format-Table -AutoSize
"归属于 WuGesture 的 WebView2 进程数（父进程链）: $($owned.Count)"
"命令行匹配 WuGesture 标识的 WebView2 进程数: $(($byCmd | Measure-Object).Count)"
"本机 msedgewebview2 总数: $(($v2 | Measure-Object).Count)"
```

- 本机同时运行着 12 个属于其它应用的 `msedgewebview2` 进程（2026-12-21 观测），**不能直接数 `msedgewebview2` 总数**；判定“WebView2 已释放”应以归属 WuGesture 的过滤结果为 0 为准。
- 父进程链过滤在组件刚启动/退出、父进程号被复用等瞬间可能漏判，命令行复核用于互补；`CommandLine` 在跨权限读取时可能为空，以管理员身份运行 `pwsh` 可提高可读性。

### 5.4 模块/页面级拆分（需提权）

若要区分共享映像页与进程私有页，在提权环境下（管理员 `pwsh` 启动，或以管理员身份运行工具）使用：

| 工具 | 可查看内容 |
|---|---|
| Process Explorer | 进程的 Private Bytes、Working Set、WS Private 等列，进程属性中按 DLL/模块查看各自占用 |
| VMMap | 按 Image、Mapped File、Shareable、Private Data、Heap、Stack 等类型拆分虚拟内存与提交量 |
| RAMMap | 系统层面的 Mapped File / Shareable 等物理内存分布，辅助理解共享页只占一份物理内存 |

注意事项：

- 普通权限下读取以管理员运行的 WuGesture 进程模块列表通常会“拒绝访问”；`Get-Process -Module` / `.Modules` 只给出模块文件大小（`ModuleMemorySize`），不等于该模块的 Working Set 或私有字节。
- 页级数据受采样时点影响（启动、更新检查、覆盖层分配与释放都会改变当时数值），且共享页在每个映射它的进程中都会被计入，解读时需结合 2.1 节口径。
- 2026-12-21 16:24 的实测即由用户以管理员身份运行 Process Explorer，对后台常驻实例读取性能页与 DLL 面板完成，代表性结果见 3.3 节；VMMap / RAMMap 的页级拆分尚未采集。

### 5.5 2026-12-21 的复现限制

在受限环境（无法提权、WebView2 初始化失败 `CO_E_SERVER_EXEC_FAILURE`）下，只能采到宿主后台常驻的数据；配置窗口打开的数据需在可正常初始化 WebView2 的环境中复现，本文该部分沿用 2026-12-18 快照。

模块级拆分在受限环境中无法采集（缺少 Process Explorer / VMMap / RAMMap，脚本策略亦阻断页级归因）；2026-12-21 16:24 已由用户以管理员身份运行 Process Explorer，对正常管理员运行的后台常驻实例（PID 13928）取得代表性模块数据（见 3.3 节），但完整逐模块清单未逐项记录，VMMap / RAMMap 的页级拆分亦未采集。该组 Process Explorer 数据是独立的后台常驻实测，不属于本节所述受限环境 Debug 采样。

## 6. 关联文档

- [`architecture.md`](./architecture.md) — 现行架构与关键行为（WebView2 释放策略、覆盖层 DIB 延迟分配与空闲释放等）。
- [`releasing.md`](./releasing.md) — 本地发布与维护流程。
- 延伸阅读：`refactor/main` 分支的 `docs/design/低占用重构方案.md`、`docs/design/低占用重构分阶段计划.md` — 低占用重构路线与阶段 0 实测记录（已搁置）。
