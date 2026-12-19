# Agent Instructions

0. 只有用户允许才能修改代码，否则需要询问用户是否允许开始修改代码
1. 每次新会话开始处理本项目之前，先阅读 `PROJECT_STRUCTURE.md`。
2. 每次修改项目后，检查是否需要同步更新 `PROJECT_STRUCTURE.md`。如果改动影响项目结构、启动流程、配置、构建发布、WebView 消息、核心模块职责或测试结构，必须更新。
3. 每次修改完成后，都要先构建一次，再给出最终结果。
4. 每次构建前，先自动查找并关闭正在运行的 `WuGesture`，避免文件锁定。
5. 日常开发与验证默认使用 Debug（`dotnet build WuGesture.slnx -c Debug` / `artifacts\debug\WuGesture`）。`Release` 仅用于发布前验证发行包（`scripts\package-release.ps1`）或排查仅在 Release 出现的问题。
6. 任务完成后不要自动执行 `git commit`。改完代码、构建并验证通过后，只在回复里写好建议的提交信息（标题 + 说明），等用户明确要求提交时再提交。
7. 创建 `v*` 发行标签（或推送标签）之前，必须先在本地跑完与 `.github/workflows/test.yml` 相同的门禁，确认全绿后再打标签：
   ```pwsh
   # 在 src\WuGesture.App\Web 下执行
   cmd /c "pnpm format:check"
   cmd /c "pnpm typecheck"
   cmd /c "pnpm test"
   
   # 在仓库根目录执行
   dotnet build WuGesture.slnx --nologo -warnaserror
   dotnet format WuGesture.slnx --verify-no-changes
   dotnet test WuGesture.slnx --no-build --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory artifacts\test-results
   .\scripts\check-coverage.ps1
   ```
   本机 PowerShell 执行策略禁止运行 `pnpm.ps1`，pnpm 命令一律用 `cmd /c "..."` 调用。标签一旦推送就会触发发行流水线，门禁失败只能删除远程标签再重建，所以不要跳过这一步；只跑 `dotnet build` 不足以发现前端 Prettier、类型和测试问题。
8. 执行命令默认使用 PowerShell 7（`pwsh`），不要再用 Windows PowerShell 5.1（`powershell.exe`）。5.1 会按 GBK 解析 UTF-8 脚本，含中文路径的脚本会乱码并静默跑错目录。例外：应用运行时的 `Updater` 仍固定调用系统自带的 `powershell.exe` 5.1，以兼容未安装 PowerShell 7 的用户，不要改成 `pwsh`。
9. 用户说「发版」时：默认先用 `scripts/draft-release-notes.ps1 -NextVersion vX.Y.Z` 生成 `release-notes/vX.Y.Z.md`，人工改写为面向用户的说明后，把最终正文完整展示给用户请其审查；未经用户明确确认不得创建或推送 `v*` 标签，不允许自行发行。版本号按改动范围选择：修复与小型体验改进只升 patch 位（如 `v1.15.0 → v1.15.1`），有面向用户的新功能或较大改动才升 minor 位（如 `v1.15.0 → v1.16.0`）。用户确认无误后，直接运行 `.\scripts\tag-release.ps1 -Version vX.Y.Z` 完成附注标签与推送，无需再次询问；执行前须按第 7 条跑完本地门禁。草稿保留在本地 `release-notes/`（被 `.gitignore` 忽略），不要删除、不要 `git add -f` 强制提交。
10. 阶段性进展必须即时入档：主代理或子代理每完成一个可验收的里程碑或子任务（不要求完整大阶段），立即把该段结果写入文档，不得积压到最后汇总。落点为 `docs/design/低占用重构分阶段计划.md` 各阶段下的「执行记录」小节（按里程碑追加），当日细节同步追加到 `.workbuddy/memory/YYYY-MM-DD.md`。每条记录至少写明：完成范围、涉及文件/模块、验证证据（构建/测试命令与结果、实测数值）、偏差与遗留、下一步；无验证证据不得记为完成。子代理完成任务的回报必须附「可入档摘要」，由主代理验收后统一落盘，避免多个子代理并发写同一文档。
11. 测试与原型运行不得置顶或干扰桌面：禁止 `HWND_TOPMOST`/置顶属性、`SetForegroundWindow` 等置顶或抢焦点调用；样例窗口使用 `SW_SHOWNOACTIVATE`/`WS_EX_NOACTIVATE`，默认非置顶、置于屏幕角落、限时显示。仅采集内存/静止 CPU 时可最小化或隐藏（隐藏须规避 `Window::hide()` 结束事件循环的坑）。确需置顶、前台激活或自动化输入（如钩子原型 `SendInput`）必须先征得用户同意并限时运行；结束时关闭进程、恢复窗口与鼠标位置并确认无残留；截图优先 `PrintWindow`/离屏渲染。

## 文档放置与维护

1. 根目录只保留 `README.md`、`PROJECT_STRUCTURE.md`、`AGENTS.md` 等入口/规则文件，不放计划、审查、迁移、排障等过程性文档。
2. `docs/` 只放长期有效的现状型文档：`docs/architecture.md`（架构与关键行为）、`docs/releasing.md`（构建与发行）、`docs/images/`（README 引用素材）。
3. `docs/design/待办项.md` 统一记录未完成、搁置或仍在思考的想法与需求，每项写明状态与范围；已完成条目立即删除。`docs/design/assets/` 仅在对应设计未完成时保留，完成后随文档一并删除。
4. 审查清单、整改计划、阶段重构/界面改造计划、走查产物等过程性文档完成并入结论后直接删除，历史由 git 提交记录承载；不要新建 `docs/archive/` 之类归档目录。
5. 两份 `PROJECT_STRUCTURE.md`（根目录与 `src/WuGesture.App/Web/`）只写文件/模块位置索引与极短职责，不写功能长文、配置细节、计划、测试明细或变更日志；行为细节分别写 `docs/architecture.md` 与 `docs/releasing.md`。
6. 新增、移动或删除文档后同步更新 `PROJECT_STRUCTURE.md` 索引与仓库内引用，删除文档时清理失效引用。
