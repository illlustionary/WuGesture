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
