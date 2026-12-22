# WuGesture 项目长期约定

## 协作与文档
- 规则以根目录 `AGENTS.md` 为准：修改代码需用户同意、每次改完先 `Stop-WuGestureProcess` 再 `dotnet build WuGesture.slnx -c Debug`、不自动 `git commit`、发版需用户确认。
- 跨仓库扩展协作文档：`D:\Workspace\WuGesture-Shared\扩展系统协作.md`（宿主与 `D:\Workspace\WuGesture-Extensions` 之间契约对齐）。修改任何影响扩展系统的代码/文档后必须同步更新该文档（`AGENTS.md` 第 10 条）。
- 扩展系统许可统一 AGPL-3.0-only（宿主、SDK `src/WuGesture.Extensibility/`、插件仓库一致），不发布 SDK nupkg；插件仓库通过 checkout 宿主仓库 `ProjectReference` 引用 SDK 工程或引用宿主 Release ZIP 内 `WuGesture.Extensibility.dll`。

## 扩展系统要点
- SDK 契约：`ExtensionApi.Version = 1`；宿主状态字符串 camelCase（`loaded`/`disabled`/`manifestInvalid`/`apiUnsupported`/`hostTooOld`/`loadFailed`/`entryNotFound`/`initFailed`）。
- 手动执行：`invoke-extension-action` → `extension-action-result`，`TargetWindow=0`、光标坐标为当前光标、`ShowToast=null`；插件动作失败必须让异常冒泡（宿主 `ExtensionManager.TryExecute` 捕获后转失败）。
- 配置：`ActionTypes.Extension="extension"`、`GestureActionConfig.ExtensionId/ExtensionActionId`、`uiSettings.extensions.disabled`（空=全启用）。
- 插件编译：推荐插件 CI `actions/checkout` 宿主仓库到 `deps/WuGesture`（固定 tag）并用 `ProjectReference` + `Private=false`。
