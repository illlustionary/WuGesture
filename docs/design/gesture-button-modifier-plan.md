# WuGesture 鼠标键修饰与全键拦截计划书

> 手势触发键扩展 + 左键/鼠标键修饰 + 手势期间拦截全部鼠标操作

| 项 | 内容 |
|---|---|
| 文档版本 | v1.1 |
| 编写日期 | 2026-11-29 |
| 状态 | 已实施 |
| 适用范围 | `src\WuGesture.App\GestureEngine`、`Configuration`、`Application`、`Overlay`、`Web` |
| 不改动 | 动作执行器、边缘操作规则模型、更新/托盘/窗口生命周期 |

---

## 1. 背景与目标

### 1.1 背景

1. 当前 `MouseHook` 只处理右键/中键的按下/抬起、鼠标移动和垂直滚轮；左键点击会直接传给目标程序。
2. 当前 `GestureInputCapture` 是“单个 activeButton”模型：手势进行中按下另一个鼠标键，会取消/替换当前手势，并吞掉旧键的抬起。这个模型无法表达“另一个键作为修饰”。
3. 每条规则本来就有 `mouseButton` 字段，录制完成后前端会自动把录到的键写回草稿。因此规则编辑器里的“按住按键”下拉是冗余的。
4. 识别器已经是“单笔 8 方向、多笔只取上下左右”，并且多笔手势的第一笔如果是对角线会被强制归一成横/竖。也就是说，“上下左右组合 + 对角线只能单独使用”已经是运行时行为，本次主要补配置校验、测试和文案。

### 1.2 目标

1. 手势期间拦截左/右/中键点击和滚轮，不让目标程序收到。
2. 允许用左键、另一个鼠标键作为手势修饰；左键只能修饰，不能起手。
3. 触发键和修饰键都由录制自动识别，移除手动“按住按键”选择。
4. 方向规则保持“上下左右组合；对角线只能单独一笔”。
5. 更新规则编辑、帮助和首次启动引导文案。

### 1.3 非目标

- 本期不实现侧键（X1/X2）的钩子、UI 和匹配；只保证模型可扩展。
- 不引入键盘修饰键（Ctrl / Shift / Alt / Win）。
- 不改动作类型、作用域优先级、边缘操作行为。
- 不做手势步骤、字符或图形识别。

---

## 2. 已确认决策

| # | 决策 | 说明 |
|---|---|---|
| D1 | 修饰键点一下即生效，整笔手势内一直有效 | 不做锁定/取消/再点一次切换；点错就重画或重录 |
| D2 | 触发键 = 先按下的右键/中键 | 不做优先级归一；顺序不同视为不同手势 |
| D3 | 左键永远不能作为触发键 | 单独左键正常点击；手势中左键只做修饰 |
| D4 | 手势开始前已按住的键不算修饰、不吞 | 避免拖选/拖拽卡死 |
| D5 | 侧键本期预留不实现 | 配置/匹配模型按可扩展设计 |
| D6 | 小位移只补发触发键点击 | 修饰键点击不补发 |
| D7 | 旧配置没有 `modifierButtons` 时按空集合处理 | SchemaVersion 不变，向后兼容 |

---

## 3. 交互模型

### 3.1 术语

- **触发键**：本次手势的第一个右键/中键。
- **修饰键**：触发键之后按下的左键/右键/中键；按集合去重。
- **修饰是单向粘滞的**：按下后本次手势内一直有效，抬起不移除。

### 3.2 规则身份

```text
作用域 + 触发键 + 修饰键集合 + 方向路径 + 滚轮修饰
```

- 修饰键集合按集合比较，顺序无关。
- 触发键不同即不同规则：`右键 → 中键` 与 `中键 → 右键` 是两条规则。
- 示例：
  - 右键 + ↑
  - 右键 + 左键 + ↑
  - 中键 + 右键 + ↓
  - 右键 + 左键 + 滚轮↑ + ↑

### 3.3 吞键矩阵

| 场景 | 处理 |
|---|---|
| 手势未开始，单独按左键 | 放行，正常点击 |
| 手势进行中，按下左键/另一个鼠标键 | 吞掉，加入修饰集合；本次手势内一直有效 |
| 手势进行中，修饰键抬起 | 吞掉，但不从修饰集合移除 |
| 手势进行中，触发键抬起 | 吞掉并结束手势 |
| 手势进行中，滚轮/横向滚轮 | 吞掉；垂直滚轮作为修饰，横向滚轮只吞不参与匹配 |
| 手势开始前已经按住的键 | 不吞、不算修饰 |
| 手势太短 | 只补发触发键点击；修饰键点击不补发 |
| 暂停/排除项/全屏 | 不启动或取消手势；已吞掉 down 的键，up 继续吞到松开 |
| 录制中，没有触发键时按左键 | 放行，保证能点“停止录制” |

### 3.4 状态机

`GestureInputCapture` 维护：

- `pressedButtons`：当前物理按住的左/右/中键（无论是否手势）。
- `activeTrigger`：本次触发键。
- `modifierButtons`：本次修饰集合（粘滞）。
- `swallowedDowns`：被吞掉 down 的键；对应 up 必须继续吞。
- `suppressedReleaseButton`：暂停时待吞的触发键抬起。

规则：

1. **没有 activeTrigger 时**
   - 左键 down/up：放行，更新 `pressedButtons`。
   - 右键/中键 down：若 gate 允许，开始手势；`preHeld = pressedButtons - trigger`，预按键不加入修饰、不吞其 up。
   - 右键/中键 up：放行。
2. **有 activeTrigger 时**
   - 触发键 up：吞掉，结束手势，清空 `modifierButtons`；`swallowedDowns` 保留到对应 up。
   - 其他键 down：吞掉，加入 `modifierButtons` 和 `swallowedDowns`。
   - 其他键 up：若在 `swallowedDowns` 中，吞掉并移除；否则放行（预按键）。
   - 移动：上报。
   - 滚轮：吞掉，作为滚轮修饰。
3. **手势结束后**：`modifierButtons` 清空；`swallowedDowns` 继续吞对应 up。
4. **暂停/录制/排除/全屏**：按现有 gate；录制时无触发键的左键必须放行。

### 3.5 小位移回退

- 只补发触发键点击（右键/中键）。
- 修饰键点击不补发。
- 本次会话消费过滚轮时不补发（沿用现有逻辑）。

---

## 4. 配置与消息契约

### 4.1 JSON 结构

```json
{
  "scope": "global",
  "mouseButton": "right",
  "modifierButtons": ["left"],
  "pattern": ["Up"],
  "wheelModifier": "",
  "executeOnWheel": false,
  "actionName": "右键+左键 ↑",
  "action": { "type": "hotkey", "keys": ["Ctrl", "C"] }
}
```

- `mouseButton`：`right` / `middle`。
- `modifierButtons`：`left` / `right` / `middle` 的子集；去重、去掉触发键、固定顺序 `left,right,middle`。
- 缺省：`[]`。
- 旧配置无需迁移；SchemaVersion 保持 1。

### 4.2 运行时模型

- `GestureRule.ModifierButtons`：`GestureModifierButtons` flags（None / Left / Right / Middle）。
- `GestureMatcher.Match` / `MatchWheel`：要求 `rule.ModifierButtons == currentModifiers`。
- `GestureService`：维护 `activeModifiers`，在开始、移动、滚轮、结束、录制时使用。
- `GestureRecordingCompletedEventArgs`：增加 `Modifiers`；`gesture-recorded` 消息增加 `modifiers: ["left"]`。

### 4.3 归一化

- 触发键白名单：`right` / `middle`；`left` 回退为 `right`；未知值回退为 `right`。
- 修饰键白名单：`left` / `right` / `middle`；去掉触发键；去重；固定顺序。
- 多笔 + 对角线的旧规则：保留但不可命中，记录一次警告；不删除用户数据。

---

## 5. 实施计划

### 阶段 0：准备

- 查找并关闭正在运行的 `WuGesture`，避免构建文件锁定。
- 确认 Debug 构建基线：`dotnet build WuGesture.slnx -c Debug`。

### 阶段 1：输入捕获与匹配

| 文件 | 改动 |
|---|---|
| `GestureEngine/MouseHook.cs` | 增加 `WM_LBUTTONDOWN/UP`、`WM_MOUSEHWHEEL`；保持注入事件过滤和 `Handled` 返回逻辑 |
| `GestureEngine/GestureInputCapture.cs` | 从单 activeButton 改为“触发键 + 修饰集合 + 已吞 down 集合 + 物理按键集合” |
| `GestureEngine/GestureService.cs` | 订阅左键事件；维护 `activeModifiers`；匹配、滚轮、录制、结束都带修饰集合；小位移只补发触发键 |
| `GestureEngine/GestureMouseButton.cs` | 增加修饰键 flags 枚举；触发键枚举暂保持 Right/Middle |
| `GestureEngine/GestureRule.cs` | 增加 `ModifierButtons` |
| `GestureEngine/GestureMatcher.cs` | `Match` / `MatchWheel` 精确比较修饰集合 |
| `GestureEngine/GestureRecordingCompletedEventArgs.cs` | 增加 `Modifiers` |
| `Overlay/GestureFeedbackCoordinator.cs` | `gesture-recorded` 消息带 `modifiers` |
| `GestureEngine/GestureStartDiagnostics.cs` | 可选：日志带触发键 + 修饰集合 |

说明：

- 本期不改 `MouseInput.cs`：左键不能作为触发键，不需要补发左键点击。
- 本期不改 `EdgeActionService.cs`：左键已经包含在“任意鼠标键按住”判断里；侧键未实现。
- 修饰键按下后可以触发一次预览刷新，让提示立即切换到对应规则；不强制。

### 阶段 2：配置与 WebView 契约

| 文件 | 改动 |
|---|---|
| `Configuration/GestureConfig.cs` | `GestureRuleConfig` 增加 `ModifierButtons` |
| `Configuration/GestureConfigContract.cs` | 增加 `MouseButtons.Left`；触发键白名单仍为 right/middle |
| `Configuration/GestureConfigNormalizer.cs` | 触发键白名单、修饰键去重/去触发键/固定顺序、旧对角线规则警告 |
| `Configuration/GestureConfigMapper.cs` | 读写 `modifierButtons`；解析新触发键 |
| `Application/WebViewRulesPayloadFactory.cs` | `rules` payload 下发 `modifierButtons` |
| `Configuration/DefaultGestureRules.cs` | 默认规则不需要改（修饰集合为空） |

### 阶段 3：前端 UI 与文案

| 文件 | 改动 |
|---|---|
| `Web/src/constants/gestureEditorOptions.js` | 增加左键标签/符号；修饰键常量 |
| `Web/src/utils/gestureEditorNormalizers.js` | 增加 `normalizeModifierButtons`；更新 `normalizeMouseButton` |
| `Web/src/utils/gestureEditorViewModels.js` | 读写 `modifierButtons`；默认空集合 |
| `Web/src/utils/gestureEditorPayloads.js` | payload 写入 `modifierButtons` |
| `Web/src/utils/gestureEditorFormatters.js` | 助记符包含修饰键，如 `右键+左键 ↑` |
| `Web/src/gestureEditor/modules/useGestureRuleEditor.js` | 录制结果写入触发键 + 修饰键；重复判断加入修饰键；录制提示更新 |
| `Web/src/gestureEditor/context/gestureEditorContext.js` | 规则身份 key 加入修饰键 |
| `Web/src/components/gesture/rule-dialog/fields/GestureRuleGestureField.vue` | 删除“按住按键”下拉；在录制行内以只读键帽展示触发键/修饰键；替换提示文案 |
| `Web/src/components/gesture/GestureRuleList.vue` | 列表显示修饰键 chip |
| `Web/src/components/dialog/HelpDialog.vue` | 新增“手势玩法”小节 |
| `Web/src/components/dialog/WelcomeDialog.vue` | 新增首次引导步骤 |
| `Web/src/pages/about/components/AboutUpdatePanel.vue` | 同步“右键或中键”的描述 |
| `Web/src/constants/gestureEditorBrowserPreviewData.js` | 增加带修饰键的预览数据 |

### 阶段 4：测试、文档与验收

| 文件 | 改动 |
|---|---|
| `tests/WuGesture.App.Tests/GestureInputCaptureTests.cs` | 修饰粘滞、预按键、待吞 up、暂停、录制、左键放行 |
| `tests/WuGesture.App.Tests/GestureMatcherTests.cs` | 修饰集合精确匹配、滚轮 + 修饰 |
| `tests/WuGesture.App.Tests/GestureConfigMapperTests.cs` | `modifierButtons` 往返 |
| `tests/WuGesture.App.Tests/GestureConfigNormalizerTests.cs` | 去重、去触发键、非法值、对角线警告 |
| `tests/WuGesture.App.Tests/WebViewRulesPayloadFactoryTests.cs` | payload 下发修饰键 |
| `Web/src/**/*.test.js` | normalizer / payload / view model / formatter |
| `PROJECT_STRUCTURE.md` | 手势方向、配置字段、输入捕获行为、UI 说明 |
| `README.md` | 手势玩法说明 |
| `docs/architecture.md` | 手势流水线与修饰键说明 |

---

## 6. UI 文案

以下文案按已确认的“点一下即生效、整笔有效、无取消”模型编写。

### 6.1 规则编辑弹窗

动态摘要保留一行：

> 按住右键划动，松开时执行；划得太短会当作普通点击。

有滚轮修饰时：

> 先按住右键画 ↑，再滚动滚轮向上；每格执行一次。

下面固定显示三行小字：

> · 方向只支持 ↑ ↓ ← → 的组合；单独一笔可以用 ↖ ↗ ↙ ↘。
> · 绘制中点一下左键或另一个鼠标键，会一直作为这一笔的修饰。
> · 左键只能做修饰，不能起手；先按下的右键/中键决定触发键。

### 6.2 帮助弹窗新增「手势玩法」

> **手势玩法**
>
> · **触发**：按住右键或中键划动，松开触发键时执行。先按下的那个键就是这一笔的触发键；划得太短会当作一次普通点击。
>
> · **方向**：只支持 ↑ ↓ ← → 的组合；单独一笔手势可以使用 ↖ ↗ ↙ ↘ 四条对角线。
>
> · **修饰**：绘制过程中点一下左键或另一个鼠标键，就会给当前手势加上修饰，本次手势内一直有效；滚动滚轮也可以作为修饰。同一个方向配合不同修饰，可以绑定不同动作。
>
> · **识别**：触发键和修饰键都由录制自动识别，不需要手动选择；左键只能做修饰，不能起手。修饰结果不符合预期时，重新录一遍即可。

### 6.3 首次启动欢迎引导新增一页

> **标题**：一笔手势，多个动作
>
> **正文**：按住右键划动时，点一下左键或滚动滚轮，就能给手势加修饰。
>
> **备注**：先按下的键决定触发键；方向只支持上下左右组合，单独一笔还能用对角线。左键只能做修饰。

### 6.4 其他文案

录制中提示：

> 录制中，再点一次停止。按住右键或中键绘制手势；绘制中可点按左键或滚动滚轮加修饰。

帮助里“第一次使用”第 1 条：

> 按住右键或中键，在任意窗口上划一道方向，松开即执行；绘制中可点按左键或滚动滚轮加修饰。

---

## 7. 测试计划

### 7.1 C# 单测

- `GestureInputCaptureTests`
  - 右键开始后按左键：左键 down/up 被吞，修饰集合包含 Left。
  - 修饰键抬起后修饰集合不移除。
  - 触发键抬起结束；修饰键抬起不结束。
  - 手势开始前已按住的左键：不吞、不算修饰。
  - 手势结束后遗留的修饰键 up 继续被吞。
  - 暂停/录制/Dispose 的边界。
  - 滚轮捕获只在触发键按住时开启。
- `GestureMatcherTests`
  - 同一方向、不同修饰集合匹配不同规则。
  - 触发键不同不匹配。
  - `MatchWheel` 同时比较修饰集合。
- `GestureConfigMapperTests`
  - `modifierButtons` 往返；缺省为空。
  - 触发键 left 回退 right。
- `GestureConfigNormalizerTests`
  - 修饰键去重、去触发键、非法值清理、固定顺序。
  - 多笔 + 对角线旧规则保留但不删除。
- `WebViewRulesPayloadFactoryTests`
  - payload 包含 `modifierButtons`。

### 7.2 前端单测

- `normalizeModifierButtons`：白名单、去重、去触发键。
- `toPayloadRule`：写入 `modifierButtons`。
- `toViewRule` / `createRuleModel`：读取与默认值。
- `getGestureMnemonic`：包含修饰键。
- 重复手势判断：修饰集合不同不算重复。
- 录制结果应用：`button` + `modifiers` 同时写入草稿。

### 7.3 手工验收

- 右键 ↑ 与 右键 + 左键 ↑ 命中不同规则。
- 中键 ↓ 与 中键 + 右键 ↓ 命中不同规则。
- 右键 + 左键 + 滚轮↑ + ↑ 命中滚轮规则。
- 手势中左键点击不会传到记事本/浏览器（不会选中文字、不会触发点击）。
- 单独左键点击正常。
- 手势太短仍能弹出右键/中键菜单。
- 手势开始前按住左键再右键划动：左键不吞、不算修饰。
- 暂停、录制、排除项、全屏下不误吞。
- 修饰键按住时边缘操作不触发。
- 旧配置加载后修饰集合为空，原右键/中键手势不受影响。
- 录制时自动识别触发键和修饰键，编辑器不再出现“按住按键”下拉。

---

## 8. 验收标准

- [ ] 手势期间左/右/中键和滚轮都被拦截，目标程序收不到。
- [ ] 左键只能做修饰，不能起手。
- [ ] 修饰键点一下即整笔有效，无取消逻辑。
- [ ] 触发键按先按下者确定；顺序不同可形成不同规则。
- [ ] 规则编辑、帮助、首次引导文案与新行为一致。
- [ ] 旧配置向后兼容。
- [ ] C# 与前端单测通过。
- [ ] Debug 构建通过。
- [ ] `PROJECT_STRUCTURE.md`、`README.md`、`docs/architecture.md` 已同步。

---

## 9. 风险与兼容性

1. **左键吞键导致拖选/拖拽卡死**：通过“预按键不吞、不算修饰”和 `swallowedDowns` 跟踪抬起规避。
2. **粘滞修饰没有取消**：按错只能重画/重录；这是已确认的取舍。
3. **触发键顺序敏感**：`右键 → 中键` 与 `中键 → 右键` 是两条规则；文案中明确“先按下的键决定触发键”。
4. **Raw Input 应用**：低层钩子无法拦截使用 Raw Input 的游戏/程序；与现有右键/中键行为一致。
5. **侧键未实现**：配置和匹配模型可扩展，但本期不解析 `WM_XBUTTON*`，也不在 UI 中出现侧键选项。
6. **旧对角线多笔规则**：保留但不可命中，不删除用户数据；只在加载时记录警告。

---

## 10. 后续扩展

- 侧键 X1/X2 作为触发键和修饰键。
- 键盘修饰键（Ctrl / Shift / Alt / Win）。
- 轨迹旁显示当前触发键/修饰键提示。
- 规则编辑器允许手动调整修饰键集合（本期只自动识别）。
