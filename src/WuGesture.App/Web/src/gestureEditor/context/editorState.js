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
  updateDialogOpen: false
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
