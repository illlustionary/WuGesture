export const MOUSE_BUTTON_SYMBOLS = {
  left: '◐',
  right: '◑',
  middle: '●'
}

export const MOUSE_BUTTONS = {
  left: 'left',
  right: 'right',
  middle: 'middle'
}

export const WHEEL_MODIFIERS = {
  none: '',
  up: 'up',
  down: 'down'
}

export const WHEEL_MODIFIER_OPTIONS = [
  { value: WHEEL_MODIFIERS.none, label: '无（仅方向手势）' },
  { value: WHEEL_MODIFIERS.up, label: '滚轮向上' },
  { value: WHEEL_MODIFIERS.down, label: '滚轮向下' }
]

export const WHEEL_TRIGGERS = {
  repeat: 'repeat',
  once: 'once'
}

export const WHEEL_TRIGGER_OPTIONS = [
  { value: WHEEL_TRIGGERS.repeat, label: '每格执行（连续）' },
  { value: WHEEL_TRIGGERS.once, label: '松开时执行一次' }
]

export const SCOPE_KINDS = {
  global: 'global',
  category: 'category',
  app: 'app'
}

export const ACTION_TYPES = {
  hotkey: 'hotkey',
  window: 'window',
  volume: 'volume',
  brightness: 'brightness',
  program: 'program',
  extension: 'extension'
}

export const OPERATIONS = {
  toggleTopmost: 'toggle-topmost',
  toggleMaximize: 'toggle-maximize',
  minimize: 'minimize',
  close: 'close',
  increase: 'increase',
  decrease: 'decrease',
  mute: 'mute'
}

export const EDGE_TRIGGER_TYPES = {
  corner: 'corner',
  friction: 'friction',
  wheel: 'wheel',
  click: 'click'
}

export const EDGE_CLICK_MOUSE_BUTTONS = {
  left: MOUSE_BUTTONS.left,
  middle: MOUSE_BUTTONS.middle,
  right: MOUSE_BUTTONS.right
}

export const EDGE_CLICK_MOUSE_BUTTON_OPTIONS = [
  { value: MOUSE_BUTTONS.left, label: '左键' },
  { value: MOUSE_BUTTONS.middle, label: '中键' },
  { value: MOUSE_BUTTONS.right, label: '右键' }
]

export const WHEEL_DIRECTIONS = {
  up: 'up',
  down: 'down'
}

export const WHEEL_DIRECTION_OPTIONS = [
  { value: WHEEL_DIRECTIONS.up, label: '滚轮向上' },
  { value: WHEEL_DIRECTIONS.down, label: '滚轮向下' }
]

export const MOUSE_BUTTON_OPTIONS = [
  { value: MOUSE_BUTTONS.right, label: '右键' },
  { value: MOUSE_BUTTONS.middle, label: '中键' }
]

export const MODIFIER_BUTTON_OPTIONS = [
  { value: MOUSE_BUTTONS.left, label: '左键' },
  { value: MOUSE_BUTTONS.right, label: '右键' },
  { value: MOUSE_BUTTONS.middle, label: '中键' }
]

export const CLOSE_BUTTON_BEHAVIORS = {
  minimizeToTray: 'minimize-to-tray',
  minimizeToTaskbar: 'minimize-to-taskbar',
  exit: 'exit'
}

export const WINDOW_TARGET_MODES = {
  startWindow: 'start-window',
  currentWindow: 'current-window'
}

export const APP_START_MODES = {
  normal: 'normal',
  admin: 'admin',
  skipUac: 'skip-uac'
}

export const UPDATE_SOURCES = {
  gitee: 'gitee',
  github: 'github'
}

export const OVERLAY_APPEARANCE_THEME_VALUES = [
  'follow',
  'classic',
  'expressive',
  'fluent',
  'minimal',
  'segmented',
  'ring'
]

/** 外观设置 `appearance.iconVariant` 的取值白名单，与 C# `GestureConfigContract.IconVariants` 一致。 */
export const ICON_VARIANT_PREFERENCES = ['default', 'auto', 'line', 'filled']
export const WEBVIEW_MESSAGE_TYPES = {
  getStatus: 'get-status',
  uiReady: 'ui-ready',
  openApplicationFolder: 'open-application-folder',
  openDataFolder: 'open-data-folder',
  openExtensionsFolder: 'open-extensions-folder',
  setPortableMode: 'set-portable-mode',
  selectApplication: 'select-application',
  pickApplicationWindow: 'pick-application-window',
  startGestureRecording: 'start-gesture-recording',
  stopGestureRecording: 'stop-gesture-recording',
  setGesturePaused: 'set-gesture-paused',
  setUserPaused: 'set-user-paused',
  startHotkeyRecording: 'start-hotkey-recording',
  stopHotkeyRecording: 'stop-hotkey-recording',
  saveRules: 'save-rules',
  webDavTest: 'webdav-test',
  webDavSave: 'webdav-save',
  webDavRestore: 'webdav-restore',
  exportConfig: 'export-config',
  importConfig: 'import-config',
  reloadRules: 'reload-rules',
  resetRules: 'reset-rules',
  previewLevelOsd: 'preview-level-osd',
  previewGestureHint: 'preview-gesture-hint',
  diagnoseBrightness: 'diagnose-brightness',
  startOverlayPositioning: 'start-overlay-positioning',
  stopOverlayPositioning: 'stop-overlay-positioning',
  checkUpdate: 'check-update',
  startUpdate: 'start-update',
  cancelUpdate: 'cancel-update',
  openUpdatePage: 'open-update-page',
  getExtensions: 'get-extensions',
  setExtensionEnabled: 'set-extension-enabled',
  reloadExtensions: 'reload-extensions',
  invokeExtensionAction: 'invoke-extension-action',
  getExtensionCatalog: 'get-extension-catalog',
  installExtension: 'install-extension',
  uninstallExtension: 'uninstall-extension',
  updateExtension: 'update-extension',
  status: 'status',
  windowState: 'window-state',
  rules: 'rules',
  extensions: 'extensions',
  extensionActionResult: 'extension-action-result',
  extensionCatalog: 'extension-catalog',
  extensionOperationResult: 'extension-operation-result',
  configResult: 'config-result',
  webDavResult: 'webdav-result',
  overlayPositioning: 'overlay-positioning',
  brightnessDiagnostic: 'brightness-diagnostic',
  applicationSelected: 'application-selected',
  gestureRecorded: 'gesture-recorded',
  gestureActionFailed: 'gesture-action-failed',
  edgeActionFailed: 'edge-action-failed',
  hotkeyRecorded: 'hotkey-recorded',
  updateAvailable: 'update-available',
  updateNone: 'update-none',
  updateError: 'update-error',
  updateProgress: 'update-progress',
  updateFailed: 'update-failed',
  updateRestarting: 'update-restarting',
  updateCompleted: 'update-completed'
}

export const DIRECTION_SYMBOLS = {
  Up: '↑',
  Down: '↓',
  Left: '←',
  Right: '→',
  UpLeft: '↖',
  UpRight: '↗',
  DownLeft: '↙',
  DownRight: '↘'
}

export const WINDOW_OPERATIONS = [
  { value: OPERATIONS.toggleTopmost, label: '置顶/取消置顶' },
  { value: OPERATIONS.toggleMaximize, label: '最大化/还原' },
  { value: OPERATIONS.minimize, label: '最小化' },
  { value: OPERATIONS.close, label: '关闭窗口' }
]

export const VOLUME_OPERATIONS = [
  { value: OPERATIONS.increase, label: '音量 +' },
  { value: OPERATIONS.decrease, label: '音量 -' },
  { value: OPERATIONS.mute, label: '静音' }
]

export const BRIGHTNESS_OPERATIONS = [
  { value: OPERATIONS.increase, label: '亮度 +' },
  { value: OPERATIONS.decrease, label: '亮度 -' }
]

export const EDGE_LOCATIONS = {
  corner: [
    { value: 'top-left', label: '左上角' },
    { value: 'top-right', label: '右上角' },
    { value: 'bottom-left', label: '左下角' },
    { value: 'bottom-right', label: '右下角' }
  ],
  edge: [
    { value: 'left', label: '左边' },
    { value: 'right', label: '右边' },
    { value: 'top', label: '上边' },
    { value: 'bottom', label: '下边' }
  ]
}

/**
 * 手势命令的完整选项集，只供手势规则编辑使用。
 * 边缘操作不复用手势选项，而是继承下面独立的边缘基类。
 */
export const ACTION_TYPE_OPTIONS = [
  { value: ACTION_TYPES.hotkey, label: '快捷键' },
  { value: ACTION_TYPES.window, label: '窗口控制' },
  { value: ACTION_TYPES.volume, label: '音量控制' },
  { value: ACTION_TYPES.brightness, label: '亮度控制' },
  { value: ACTION_TYPES.program, label: '打开文件/程序' }
]

/**
 * 边缘操作动作选项的独立基类。触发角、摩擦边、边缘滚动和边缘点击都直接继承它，
 * 因此四类边缘操作默认都支持快捷键、窗口、音量、亮度和打开文件/程序。
 */
export const EDGE_ACTION_TYPE_OPTIONS_BASE = [
  { value: ACTION_TYPES.hotkey, label: '快捷键' },
  { value: ACTION_TYPES.window, label: '窗口控制' },
  { value: ACTION_TYPES.volume, label: '音量控制' },
  { value: ACTION_TYPES.brightness, label: '亮度控制' },
  { value: ACTION_TYPES.program, label: '打开文件/程序' }
]

/**
 * 各类边缘操作目前都只继承基类，没有独有动作。后续新增某类专属动作时，
 * 只扩展对应的列表，不会影响其它边缘触发方式。
 */
export const EDGE_CORNER_ACTION_TYPE_OPTIONS = [...EDGE_ACTION_TYPE_OPTIONS_BASE]
export const EDGE_FRICTION_ACTION_TYPE_OPTIONS = [...EDGE_ACTION_TYPE_OPTIONS_BASE]
export const EDGE_SCROLL_ACTION_TYPE_OPTIONS = [...EDGE_ACTION_TYPE_OPTIONS_BASE]
export const EDGE_CLICK_ACTION_TYPE_OPTIONS = [...EDGE_ACTION_TYPE_OPTIONS_BASE]

export function getEdgeActionTypeOptions(triggerType) {
  switch (triggerType) {
    case EDGE_TRIGGER_TYPES.corner:
      return EDGE_CORNER_ACTION_TYPE_OPTIONS
    case EDGE_TRIGGER_TYPES.friction:
      return EDGE_FRICTION_ACTION_TYPE_OPTIONS
    case EDGE_TRIGGER_TYPES.wheel:
      return EDGE_SCROLL_ACTION_TYPE_OPTIONS
    case EDGE_TRIGGER_TYPES.click:
      return EDGE_CLICK_ACTION_TYPE_OPTIONS
    default:
      return EDGE_ACTION_TYPE_OPTIONS_BASE
  }
}

export const CLOSE_BUTTON_BEHAVIOR_OPTIONS = [
  { value: CLOSE_BUTTON_BEHAVIORS.minimizeToTray, label: '最小化到托盘' },
  { value: CLOSE_BUTTON_BEHAVIORS.minimizeToTaskbar, label: '最小化到任务栏' },
  { value: CLOSE_BUTTON_BEHAVIORS.exit, label: '直接关闭' }
]

export const WINDOW_TARGET_MODE_OPTIONS = [
  { value: WINDOW_TARGET_MODES.startWindow, label: '起始窗口' },
  { value: WINDOW_TARGET_MODES.currentWindow, label: '当前窗口' }
]

export const APP_START_MODE_OPTIONS = [
  { value: APP_START_MODES.normal, label: '普通启动' },
  { value: APP_START_MODES.admin, label: '管理员启动' },
  { value: APP_START_MODES.skipUac, label: '跳过 UAC 管理员启动' }
]

export const WEB_VIEW_RELEASE_MODES = {
  immediate: 'immediate',
  fiveMinutes: '5m',
  tenMinutes: '10m',
  thirtyMinutes: '30m',
  custom: 'custom',
  never: 'never'
}

export const WEB_VIEW_RELEASE_OPTIONS = [
  { value: WEB_VIEW_RELEASE_MODES.immediate, label: '立即释放' },
  { value: WEB_VIEW_RELEASE_MODES.fiveMinutes, label: '5 分钟后释放' },
  { value: WEB_VIEW_RELEASE_MODES.tenMinutes, label: '10 分钟后释放' },
  { value: WEB_VIEW_RELEASE_MODES.thirtyMinutes, label: '30 分钟后释放' },
  { value: WEB_VIEW_RELEASE_MODES.custom, label: '自定义时长' },
  { value: WEB_VIEW_RELEASE_MODES.never, label: '永不释放' }
]

export const UPDATE_SOURCE_OPTIONS = [
  { value: UPDATE_SOURCES.gitee, label: 'Gitee（推荐）' },
  { value: UPDATE_SOURCES.github, label: 'GitHub' }
]
