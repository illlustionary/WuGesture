import { reactive, ref } from 'vue'
import { SCOPE_KINDS } from '@/constants/gestureEditorOptions'
import { createDefaultUiSettings } from '@/utils/gestureEditorNormalizers'
import { createEmptyGestureDraft } from '@/utils/gestureEditorViewModels'

// 模块级单例：所有 useGestureEditorContext() 调用方共享同一份状态，不能改成每次调用新建实例。
const editorState = reactive({
  statusText: '启动中',
  statusState: 'idle',
  appVersion: 'v0.0.0',
  configPath: '读取中',
  isPortable: false,
  // 宿主窗口当前是否最大化，由 status / window-state 消息同步，用于无边框模式下的圆角内缩切换。
  isWindowMaximized: false,
  dataDirectory: '',
  configMessage: '',
  configMessageState: 'idle',
  // 主机配置到达前 state 里只是默认值，首次引导必须等这个标记为 true 再判断，否则会先弹一次。
  hostConfigLoaded: false,
  rules: [],
  actions: [],
  applications: [],
  categories: [],
  edgeActions: [],
  uiSettings: createDefaultUiSettings(),
  // 主机下发的键名 → 可读文本映射，仅用于展示，不参与保存。
  keyDisplayNames: {},
  nextId: 1,
  selectedCategory: '',
  selectedApp: '',
  applicationPickerOpen: false,
  applicationPickerCategory: '',
  applicationPickerScopeKind: '',
  applicationPickerTarget: 'scope',
  pendingActionRemoval: null,
  recordingHotkeyTarget: null,
  recordingHotkeyRequestId: '',
  gestureEditorOpen: false,
  gestureEditorMode: 'add',
  gestureEditorRuleId: '',
  gestureEditorScopeKind: SCOPE_KINDS.global,
  gestureEditorScopeName: '',
  gestureDraft: createEmptyGestureDraft(),
  gestureRecognitionMessage: '',
  gestureRecordingActive: false,
  gestureRecordingRequestId: '',
  webDavOperation: '',
  webDavTestState: 'idle',
  webDavTestedSignature: '',
  // 全屏外观编辑器（App 根部固定覆盖层）：open 与初始编辑对象（levelOsd / gestureHint）。
  overlayAppearanceEditorOpen: false,
  overlayAppearanceEditorTarget: 'levelOsd',
  // 最近一次宿主回传的浮层拖拽定位状态：{ target, phase, offsetX, offsetY }；null 表示尚未收到。
  overlayPositioning: null,
  // 亮度调节检测状态：diagnosing 为等待宿主回传期间；diagnostics 为 null 或 { ok, error, displays }。
  brightnessDiagnosing: false,
  brightnessDiagnostics: null,
  updateChecking: false,
  updateStatus: 'idle',
  updateInfo: null,
  updateProgress: 0,
  updatePhase: '',
  updateError: '',
  updateDialogOpen: false,
  // 宿主下发的扩展列表与目录；extensionsLoaded 用于区分“尚未收到 extensions 消息”和“确实没有扩展”。
  extensions: [],
  extensionsDirectory: '',
  extensionsLoaded: false,
  // 扩展页手动执行动作：等待 extension-action-result 期间记录当前动作，按 extensionId + actionId 匹配。
  pendingExtensionAction: null,
  // 扩展启用开关请求：等待宿主推送新列表或 config-result 期间记录目标状态，用于禁用开关并显示处理中。
  pendingExtensionToggle: null,
  // 最近一次扩展动作执行结果（含展示文案），供扩展页页内提示与 toast 共用。
  extensionActionResult: null,
  // 插件索引（可浏览列表）：extensionCatalogLoaded 区分“尚未请求/收到索引”和“索引为空”。
  extensionCatalog: [],
  extensionCatalogLoaded: false,
  extensionCatalogLoading: false,
  extensionCatalogError: null,
  // 安装/卸载请求：等待 extension-operation-result 期间记录，用于禁用按钮并显示处理中。
  pendingExtensionOperation: null,
  // 最近一次安装/卸载结果（含展示文案），供扩展页页内提示与 toast 共用。
  extensionOperationResult: null,
  // 重载扩展请求进行中：等待 extension-operation-result（operation === 'reload'）。
  pendingExtensionReload: false
})

const activeScope = ref(SCOPE_KINDS.global)
const initialized = ref(false)
let autoSaveTimer = 0

export function getAutoSaveTimer() {
  return autoSaveTimer
}

export function setAutoSaveTimer(timer) {
  autoSaveTimer = timer
}

export { activeScope, editorState, initialized }
