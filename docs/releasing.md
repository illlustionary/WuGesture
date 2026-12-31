# 发行维护

本文件面向仓库维护者。普通使用者只需安装 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0/runtime)，完整解压发行包并运行根目录的 `WuGesture.exe`。发行包保持 framework-dependent，不内置 .NET；缺少 .NET 时由 .NET Host 显示系统安装提示。应用在 .NET 已可启动后会检测 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)，缺少时显示下载引导。

## 本地发布

```pwsh
.\scripts\publish-app.ps1
```

通用发布脚本会先调用 `scripts\common.ps1` 的 `Stop-WuGestureProcess` 关闭正在运行的 `WuGesture`（优先执行 `WuGesture.exe --exit` 请求正常退出并等待进程消失，超时才回退强制结束，普通权限即可关闭管理员实例），再清理发布输出，然后将依赖框架的桌面应用直接发布为用户入口 `WuGesture.exe`。默认输出目录为 `artifacts\publish\WuGesture`。可使用 `-Version`、`-RuntimeIdentifier` 和 `-SelfContained` 指定版本与目标运行时；自动发行始终生成 framework-dependent `win-x64` 包。

## Debug 打包

直接执行：

```pwsh
.\scripts\package-debug.ps1
```

脚本会生成 `artifacts\debug\WuGesture\` 和 `artifacts\debug\WuGesture-debug-windows-x64.zip`，不需要版本号或 Git 标签。构建和发布阶段共用该应用目录，不会额外留下中间输出目录。

## 自动发行

发行更新说明取自 Git 附注标签（annotated tag）的标签正文，不进入提交历史。草稿文件保留在本地 `release-notes\`（该目录已被 `.gitignore` 忽略，不会进入远程）。确认 `main` 通过 CI 后，先生成草稿并人工改写，再把最终正文交给用户审查确认，确认后由 `tag-release.ps1` 创建附注标签并推送（示例中的版本号以当前版本为准）：

```pwsh
.\scripts\draft-release-notes.ps1 -NextVersion vX.Y.Z
# 审核并改写 release-notes\vX.Y.Z.md，删除顶部 HTML 注释与末尾「参考」区
# 把最终正文完整展示给用户，确认无误后再执行下一步
.\scripts\tag-release.ps1 -Version vX.Y.Z
# 需要时同步 main
git push origin main
```

草稿脚本会执行 `git fetch origin --tags`（可用 `-SkipFetch` 跳过）读取远程最新标签，取最新 `v*` 发行标签到 `HEAD` 的提交，按 Conventional Commit 前缀粗略分组并附上 `git diff --stat` 摘要，同时校验 `-NextVersion` 大于上一发行标签；它只写草稿，不修改标签、不提交。草稿本身带有 HTML 注释和「参考」区，且不包含校验行，发布前需要人工改写并删除这些草稿内容。确认后执行 `tag-release.ps1`：它要求说明文件存在且非空，且不能残留草稿标记（`<!--`、「（发布前删除）」、草稿声明等），并确认本地与 `origin` 均不存在同名标签，否则中止；随后用 `git tag -a -F` 读取说明文件正文创建附注标签并推送到 `origin`，`-SkipPush` 只创建本地标签，推送失败时会删除刚创建的本地标签并报错。草稿文件不会被修改或删除，继续保留在本地 `release-notes\`。推送 `v*` 标签后，GitHub Actions 的 `.github/workflows/release.yml` 在收到标签后生成 framework-dependent `win-x64` 发行包、ZIP 文件和更新说明，并创建附带 ZIP 的 GitHub Release。`package-release.ps1` 要求标签是附注标签且正文非空，否则会在构建前直接中止并提示先创建附注标签；更新说明正文原样取自标签正文，末尾自动追加 `SHA256 (WuGesture-vX.Y.Z-windows-x64.zip): <哈希>` 校验行。ZIP 内的根目录固定为 `WuGesture`，而 ZIP 文件名保留版本号，例如 `WuGesture-vX.Y.Z-windows-x64.zip`。应用内更新下载完成后直接读取发行说明（Release 描述）里的这行校验，不再附加或下载单独的校验文件；重新运行工作流覆盖 ZIP 时也会同步刷新更新说明。仅需在本地生成待检查发行包时，先创建带说明的附注标签，再执行：

```pwsh
.\scripts\package-release.ps1 -Version vX.Y.Z
```

该命令使用 `artifacts\release\` 作为唯一输出根目录，其中包含 `WuGesture\`、版本化 ZIP 和 `RELEASE_NOTES.md`；SHA256 也会打印到控制台，方便手工核对。通用发布命令单独使用 `artifacts\publish\WuGesture\`。

打包完成后，`package-release.ps1` 会自动调用 `scripts\verify-package.ps1` 校验发行包：必需文件（`WuGesture.exe`、`WuGesture.dll`、`WuGesture.Extensibility.dll`、`Web\index.html`、`WebView2Loader.dll`、WebView2 程序集等）齐全，`Web\index.html` 引用的哈希资源都存在，没有混入 `node_modules` 或 `*.test.*` / `*.spec.*`，并且 `WuGesture.exe` 的文件版本与标签版本一致。任一检查失败都不会继续生成更新说明或发布；需要单独复查已有 ZIP 时，可手动执行：

```pwsh
.\scripts\verify-package.ps1 -ArchivePath artifacts\release\WuGesture-vX.Y.Z-windows-x64.zip -Version vX.Y.Z
```

扩展契约 SDK 与宿主同为 AGPL-3.0-only，SDK 程序集随宿主发行 ZIP 提供（`WuGesture/WuGesture.Extensibility.dll`），不单独发布 SDK 包；`publish-app.ps1` 会校验宿主发布目录包含 `WuGesture.Extensibility.dll`，扩展在运行时复用宿主默认加载上下文中的同一份 SDK 程序集以保证类型恒等。插件仓库编译时引用宿主仓库的 `src\WuGesture.Extensibility` 工程，或从发行 ZIP 取该 dll。

### 发行门禁

`release.yml` 会先运行共享测试流程 `test.yml`（前端 Prettier 格式检查、前端类型检查、前端 Vitest 测试、`dotnet build -warnaserror`、`dotnet format --verify-no-changes`、带覆盖率的单元测试，以及 `scripts\check-coverage.ps1` 的覆盖率下限校验），只有全部通过才会打包和发布。各项目的 NuGet 依赖由 `packages.lock.json` 锁定：本地还原会同步更新锁文件，CI（`CI=true`）启用锁定模式，工程与锁文件不一致会直接还原失败；修改依赖后需提交更新后的锁文件。`WuGesture.App` 与 `WuGesture.Extensibility` 显式声明 `RuntimeIdentifiers` 为 `win-x64`，使锁文件包含 `win-x64` 运行时依赖组，`-r win-x64` 发布才能在 CI 锁定模式下还原；调整发布 RID 或依赖后需用 `dotnet restore --force-evaluate` 更新锁文件并提交。本地提交前可用同样的命令自查：

```pwsh
# 在 src\WuGesture.App\Web 下执行（本机执行策略禁止 pnpm.ps1，统一用 cmd 调用）
cmd /c "pnpm format:check"
cmd /c "pnpm typecheck"
cmd /c "pnpm test"

# 在仓库根目录执行
dotnet build WuGesture.slnx --nologo -warnaserror
dotnet format WuGesture.slnx --verify-no-changes
dotnet test WuGesture.slnx --no-build --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory artifacts\test-results
.\scripts\check-coverage.ps1
```

开发与门禁命令默认使用 PowerShell 7（`pwsh`），不要再用 Windows PowerShell 5.1（`powershell.exe`）：5.1 会按 GBK 解析 UTF-8 脚本，含中文路径时容易乱码并静默跑错目录。例外是应用运行时的更新器（updater），它仍固定调用系统自带的 `powershell.exe` 5.1，以兼容未安装 PowerShell 7 的用户，不要改成 `pwsh`。pnpm 命令则始终用 `cmd /c "..."` 调用。

覆盖率统计使用仓库根目录的 `coverlet.runsettings`，显式排除 WinForms 窗体、WebView2 宿主、覆盖层绘制表面与窗口壳层、低级 hook 和系统硬件/Shell 原生封装等 UI/原生壳层，渲染器与调度器等可测试逻辑保留在统计中，避免这些难以单测的代码稀释真实分母。覆盖率下限由 `scripts\check-coverage.ps1` 的默认值（行 42%、分支 41%）单点确定，`test.yml` 直接调用脚本、不重复传参；脚本只比较最新一批报告（10 分钟窗口）并要求同批次每份报告都达标，补测试后应同步上调，避免门禁随代码增长而失效。标签指向的提交如果编译失败或测试不通过，GitHub 和 Gitee 都不会产生新的发行版；此时需要修复代码后删除并重建标签（本仓库的 GitHub 远程为 `origin`，其他远程名按你的配置替换）：

```pwsh
git tag -d vX.Y.Z
git push origin :refs/tags/vX.Y.Z
```

日常提交由 `ci.yml` 在推送 `main` 和提交 PR 时运行同一套流程，因此正常情况下标签流水线的测试不会失败；它主要用于拦住“给历史提交打标签”这类操作。

## 自动更新

应用启动时默认检查一次最新发行版（更新源与自动检查开关在侧栏最外层的「关于&更新」页，检查更新按钮也在该页），默认更新源为 Gitee，也可切换为 GitHub。检查会同时考虑两个源并取版本号较高者，任一源落后或暂时没有发行版都不会导致回退安装，只有更新包版本高于当前版本时才会提示。发现新版本后，用户在弹窗中确认才会下载。下载的 ZIP 在 `%LocalAppData%\WuGesture\updates\<版本>` 解压，随后启动独立的 PowerShell 辅助脚本：

1. 等待当前 `WuGesture` 进程退出。
2. 把现有安装目录移动到同级的 `WuGesture.old-<时间戳>` 备份目录。
3. 把解压后的新版本移动到原安装目录并重启应用（保留原启动参数并附加 `--updated`）；新版本会强制显示配置窗口，并自动打开“关于&更新”页提示已更新到的版本，用户不需要自己从托盘找入口。
4. 启动成功且旧版本退出后删除备份；任一替换步骤失败会回滚到备份。

安装目录不可写时会先弹出 UAC 请求管理员权限；用户取消则更新中止。替换过程写入 `%LocalAppData%\WuGesture\logs\update-*.log`，应用日志保留 7 天的同类文件可供排查。因为更新是按完整发行包替换，发布 ZIP 必须保持 `WuGesture\` 根目录和完整的 `Web\` 目录。

## 其他维护脚本

- `scripts\generate-app-icon.ps1`：由 `src\WuGesture.App\Resources\wu.svg` 调用本机 Microsoft Edge 无头模式栅格化生成多尺寸 `wu.ico`（16–64px DIB 帧、128/256px PNG 帧）；只在需要更新应用图标时手动运行（`pwsh -NoProfile -File .\scripts\generate-app-icon.ps1`），生成的 `wu.ico` 提交进仓库，不参与构建。
- `scripts\upload-gitee-release.ps1`：`release.yml` 同步 Gitee 时调用的上传辅助脚本，通过 Gitee API 创建 Release 并上传发行 ZIP 与更新说明；由工作流传入仓库、令牌、版本与附件路径，令牌通过 `Authorization: Bearer` 请求头传递、不进入 URL，本地一般不需要单独运行。

## 预览站点

GitHub Pages 站点源文件在 `site/`。`scripts\build-site.ps1` 会执行前端 `pnpm build`，把 `site/`、`docs/images/` 与 `artifacts\site\demo\app`（前端构建产物）一起组装到 `artifacts\site`：

```pwsh
pwsh -NoProfile -File .\scripts\build-site.ps1
```

本地构建后用任意静态服务器预览 `artifacts\site` 即可；加 `-SkipWebBuild` 可复用现有的 `src\WuGesture.App\Web\dist`。推送到 `main` 且改动 `site/`、`docs/images/`、前端或脚本时，`.github/workflows/pages.yml` 会自动部署到 `https://illlustionary.github.io/WuGesture/`，其中 `/demo/` 用 iframe 嵌入 `/demo/app/`（现有前端构建产物，浏览器预览模式，示例数据不保存）。站点图片的单一来源是 `docs/images/`，不要在 `site/` 内另存副本。

## Gitee 同步

若需在 GitHub Actions 同步发布至 Gitee，请在 GitHub 仓库 Actions secrets 中配置（同名配置项与占位值也可参考根目录 `.env.example`）：

- `GITEE_REPOSITORY`：Gitee 仓库路径，例如 `<your-gitee-name>/WuGesture`。
- `GITEE_TOKEN`：拥有仓库写入权限的 Gitee 私人令牌。

两个 secret 都已配置时，工作流会镜像 `main` 和发行标签到 Gitee，并发布相同的 ZIP 附件和更新说明（含 SHA256 校验行）。未配置时，Gitee 同步会被跳过，GitHub Release 不受影响。令牌只在这两个 Gitee 步骤的步骤级环境变量中注入，检出、依赖安装和打包步骤无法读取；git 推送在该步骤内临时添加带 `oauth2` 令牌的 remote，推送完成后在 `finally` 中移除，runner 为一次性环境。Gitee 的 Git HTTPS 只接受 URL 内嵌 `oauth2` 凭据，使用 `GIT_CONFIG_*` 注入预置 `Authorization` 头会被拒绝。

### 本地同步提交

在本地打包发行包时，`scripts\package-release.ps1` 会在打包、校验和更新说明全部生成成功后，自动调用 `scripts\sync-gitee.ps1`，把 `main` 分支和本地所有 `v*` 标签推送到 Gitee。推送前会先执行 `git fetch origin main`，要求本地 `main` 与 `origin/main` 完全一致；不一致时直接报错并提示先推送 GitHub，避免把尚未推送到 GitHub 的提交带到 Gitee。在 GitHub Actions 中运行时该步骤会自动跳过，仍由 `release.yml` 的镜像步骤负责；本地不想同步时可以给打包命令加 `-SkipGiteeSync`。

也可以单独手动执行：

```pwsh
.\scripts\sync-gitee.ps1
```

脚本默认远程名为 `gitee-origin`、分支 `main`、上游远程 `origin`，可用 `-Remote`、`-Branch`、`-Upstream` 覆盖；`-SkipTags` 只同步提交、不推送标签。推送使用普通 `push`，Gitee 与 GitHub 分叉时会报错而不会覆盖 Gitee 历史。

当前仓库的 GitHub 远程为 `origin`。如需同时维护 Gitee 远程，可另行添加（示例远程名为 `gitee-origin`，按你的配置替换）：

```pwsh
git remote add gitee-origin git@gitee.com:<your-gitee-name>/WuGesture.git
git push -u origin main
git push origin --tags
git push gitee-origin main
git push gitee-origin --tags
```

更多构建与发行脚本说明见 [项目结构](../PROJECT_STRUCTURE.md)。
