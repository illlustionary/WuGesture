import {
  ACTION_TYPES,
  APP_START_MODES,
  BRIGHTNESS_OPERATIONS,
  CLOSE_BUTTON_BEHAVIORS,
  EDGE_LOCATIONS,
  EDGE_TRIGGER_TYPES,
  MOUSE_BUTTONS,
  OPERATIONS,
  SCOPE_KINDS,
  UPDATE_SOURCES,
  VOLUME_OPERATIONS,
  WEB_VIEW_RELEASE_MODES,
  WINDOW_TARGET_MODES,
  WHEEL_DIRECTIONS,
  WINDOW_OPERATIONS
} from '@/constants/gestureEditorOptions'
import { DEFAULT_EDGE_ACTIONS, DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'

export function createDefaultUiSettings() {
  return cloneUiSettings(DEFAULT_UI_SETTINGS)
}

export function cloneUiSettings(settings) {
  const source = normalizeObjectKeys(settings)
  return {
    appearance: normalizeAppearanceSettings(source.appearance),
    sidebar: normalizeSidebarSettings(source.sidebar),
    mouseTrail: normalizeMouseTrailSettings(source.mouseTrail),
    gestureHint: normalizeGestureHintSettings(source.gestureHint),
    levelOsd: normalizeLevelOsdSettings(source.levelOsd),
    gestureSensitivity: normalizeGestureSensitivitySettings(source.gestureSensitivity),
    appBehavior: normalizeAppBehaviorSettings(source.appBehavior),
    webDav: normalizeWebDavSettings(source.webDav),
    update: normalizeUpdateSettings(source.update),
    onboarding: normalizeOnboardingSettings(source.onboarding)
  }
}

export function normalizeUiSettings(settings) {
  return cloneUiSettings(settings)
}

export function normalizeOnboardingSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    welcomeCompleted: Boolean(settings?.welcomeCompleted ?? DEFAULT_UI_SETTINGS.onboarding.welcomeCompleted)
  }
}

export function normalizeSidebarSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    collapsed: Boolean(settings?.collapsed ?? DEFAULT_UI_SETTINGS.sidebar.collapsed),
    revealDistance: clampInteger(
      settings?.revealDistance,
      GESTURE_EDITOR_LIMITS.sidebarRevealDistance.min,
      GESTURE_EDITOR_LIMITS.sidebarRevealDistance.max,
      GESTURE_EDITOR_LIMITS.sidebarRevealDistance.fallback
    )
  }
}

export function normalizeMouseTrailSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    enabled: Boolean(settings?.enabled ?? DEFAULT_UI_SETTINGS.mouseTrail.enabled),
    inactiveColor: normalizeMouseTrailColor(settings?.inactiveColor, DEFAULT_UI_SETTINGS.mouseTrail.inactiveColor),
    activeColor: normalizeMouseTrailColor(settings?.activeColor, DEFAULT_UI_SETTINGS.mouseTrail.activeColor),
    inactiveThickness: clampFloat(
      settings?.inactiveThickness,
      GESTURE_EDITOR_LIMITS.mouseTrailThickness.min,
      GESTURE_EDITOR_LIMITS.mouseTrailThickness.max,
      DEFAULT_UI_SETTINGS.mouseTrail.inactiveThickness
    ),
    activeThickness: clampFloat(
      settings?.activeThickness,
      GESTURE_EDITOR_LIMITS.mouseTrailThickness.min,
      GESTURE_EDITOR_LIMITS.mouseTrailThickness.max,
      DEFAULT_UI_SETTINGS.mouseTrail.activeThickness
    ),
    inactiveOpacity: clampInteger(
      settings?.inactiveOpacity,
      GESTURE_EDITOR_LIMITS.opacityPercent.min,
      GESTURE_EDITOR_LIMITS.opacityPercent.max,
      DEFAULT_UI_SETTINGS.mouseTrail.inactiveOpacity
    ),
    activeOpacity: clampInteger(
      settings?.activeOpacity,
      GESTURE_EDITOR_LIMITS.opacityPercent.min,
      GESTURE_EDITOR_LIMITS.opacityPercent.max,
      DEFAULT_UI_SETTINGS.mouseTrail.activeOpacity
    )
  }
}

export function normalizeGestureHintSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    enabled: Boolean(settings?.enabled ?? DEFAULT_UI_SETTINGS.gestureHint.enabled),
    displayDurationMs: clampInteger(
      settings?.displayDurationMs,
      GESTURE_EDITOR_LIMITS.hintDisplayDuration.min,
      GESTURE_EDITOR_LIMITS.hintDisplayDuration.max,
      DEFAULT_UI_SETTINGS.gestureHint.displayDurationMs
    ),
    fadeDurationMs: clampInteger(
      settings?.fadeDurationMs,
      GESTURE_EDITOR_LIMITS.hintFadeDuration.min,
      GESTURE_EDITOR_LIMITS.hintFadeDuration.max,
      DEFAULT_UI_SETTINGS.gestureHint.fadeDurationMs
    ),
    fontFamily:
      String(settings?.fontFamily ?? DEFAULT_UI_SETTINGS.gestureHint.fontFamily).trim() ||
      DEFAULT_UI_SETTINGS.gestureHint.fontFamily,
    fontSize: clampFloat(
      settings?.fontSize,
      GESTURE_EDITOR_LIMITS.hintFontSize.min,
      GESTURE_EDITOR_LIMITS.hintFontSize.max,
      DEFAULT_UI_SETTINGS.gestureHint.fontSize
    ),
    textColor:
      String(settings?.textColor ?? DEFAULT_UI_SETTINGS.gestureHint.textColor).trim() ||
      DEFAULT_UI_SETTINGS.gestureHint.textColor,
    backgroundColor:
      String(settings?.backgroundColor ?? DEFAULT_UI_SETTINGS.gestureHint.backgroundColor).trim() ||
      DEFAULT_UI_SETTINGS.gestureHint.backgroundColor,
    backgroundOpacity: clampInteger(
      settings?.backgroundOpacity,
      GESTURE_EDITOR_LIMITS.opacityPercent.min,
      GESTURE_EDITOR_LIMITS.opacityPercent.max,
      DEFAULT_UI_SETTINGS.gestureHint.backgroundOpacity
    ),
    widthPercent: clampInteger(
      settings?.widthPercent,
      GESTURE_EDITOR_LIMITS.hintWidthPercent.min,
      GESTURE_EDITOR_LIMITS.hintWidthPercent.max,
      DEFAULT_UI_SETTINGS.gestureHint.widthPercent
    ),
    autoWidth: Boolean(settings?.autoWidth ?? DEFAULT_UI_SETTINGS.gestureHint.autoWidth),
    heightPercent: clampInteger(
      settings?.heightPercent,
      GESTURE_EDITOR_LIMITS.hintHeightPercent.min,
      GESTURE_EDITOR_LIMITS.hintHeightPercent.max,
      DEFAULT_UI_SETTINGS.gestureHint.heightPercent
    ),
    cornerRadius: clampFloat(
      settings?.cornerRadius,
      GESTURE_EDITOR_LIMITS.hintCornerRadius.min,
      GESTURE_EDITOR_LIMITS.hintCornerRadius.max,
      DEFAULT_UI_SETTINGS.gestureHint.cornerRadius
    ),
    bottomOffsetPercent: clampInteger(
      settings?.bottomOffsetPercent,
      GESTURE_EDITOR_LIMITS.hintBottomOffsetPercent.min,
      GESTURE_EDITOR_LIMITS.hintBottomOffsetPercent.max,
      DEFAULT_UI_SETTINGS.gestureHint.bottomOffsetPercent
    )
  }
}

export function normalizeLevelOsdSettings(settings) {
  settings = normalizeObjectKeys(settings)
  const width = clampInteger(
    settings?.width,
    GESTURE_EDITOR_LIMITS.levelOsdWidth.min,
    GESTURE_EDITOR_LIMITS.levelOsdWidth.max,
    DEFAULT_UI_SETTINGS.levelOsd.width
  )
  const height = clampInteger(
    settings?.height,
    GESTURE_EDITOR_LIMITS.levelOsdHeight.min,
    GESTURE_EDITOR_LIMITS.levelOsdHeight.max,
    DEFAULT_UI_SETTINGS.levelOsd.height
  )
  const maxRadius = Math.min(width, height) / 2

  return {
    enabled: Boolean(settings?.enabled ?? DEFAULT_UI_SETTINGS.levelOsd.enabled),
    displayDurationMs: clampInteger(
      settings?.displayDurationMs,
      GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.min,
      GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.max,
      DEFAULT_UI_SETTINGS.levelOsd.displayDurationMs
    ),
    fadeDurationMs: clampInteger(
      settings?.fadeDurationMs,
      GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.min,
      GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.max,
      DEFAULT_UI_SETTINGS.levelOsd.fadeDurationMs
    ),
    backgroundColor: normalizeColor(settings?.backgroundColor, DEFAULT_UI_SETTINGS.levelOsd.backgroundColor),
    backgroundOpacity: clampInteger(
      settings?.backgroundOpacity,
      GESTURE_EDITOR_LIMITS.opacityPercent.min,
      GESTURE_EDITOR_LIMITS.opacityPercent.max,
      DEFAULT_UI_SETTINGS.levelOsd.backgroundOpacity
    ),
    textColor: normalizeColor(settings?.textColor, DEFAULT_UI_SETTINGS.levelOsd.textColor),
    trackColor: normalizeColor(settings?.trackColor, DEFAULT_UI_SETTINGS.levelOsd.trackColor),
    volumeColor: normalizeColor(settings?.volumeColor, DEFAULT_UI_SETTINGS.levelOsd.volumeColor),
    brightnessColor: normalizeColor(settings?.brightnessColor, DEFAULT_UI_SETTINGS.levelOsd.brightnessColor),
    width,
    height,
    cornerRadius: Math.min(
      maxRadius,
      clampInteger(
        settings?.cornerRadius,
        GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.min,
        GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.max,
        DEFAULT_UI_SETTINGS.levelOsd.cornerRadius
      )
    ),
    position: normalizeLevelOsdPosition(settings?.position),
    offsetX: clampInteger(
      settings?.offsetX,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.min,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.max,
      DEFAULT_UI_SETTINGS.levelOsd.offsetX
    ),
    offsetY: clampInteger(
      settings?.offsetY,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.min,
      GESTURE_EDITOR_LIMITS.levelOsdOffset.max,
      DEFAULT_UI_SETTINGS.levelOsd.offsetY
    )
  }
}

function normalizeOptionalBoolean(value) {
  return value === true || value === false ? value : null
}

function normalizeColor(value, fallback) {
  const normalized = String(value ?? '').trim()
  return normalized || fallback
}

function normalizeSeedColor(value, fallback) {
  const normalized = String(value ?? '').trim()
  const match = /^#?([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(normalized)
  if (!match) {
    return fallback
  }

  const digits = match[1]
  const expanded = digits.length === 3 ? digits.replace(/./g, digit => digit + digit) : digits
  return `#${expanded.toUpperCase()}`
}

function normalizeMouseTrailColor(value, fallback) {
  const normalized = normalizeColor(value, fallback)
  return /^#ff[0-9a-f]{6}$/i.test(normalized) ? `#${normalized.slice(3)}` : normalized
}

export function normalizeGestureSensitivitySettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    percent: clampInteger(
      settings?.percent,
      GESTURE_EDITOR_LIMITS.gestureSensitivityPercent.min,
      GESTURE_EDITOR_LIMITS.gestureSensitivityPercent.max,
      DEFAULT_UI_SETTINGS.gestureSensitivity.percent
    )
  }
}

function normalizeLevelOsdPosition(value) {
  const normalized = String(value ?? '').trim()
  return ['center', 'top-center', 'bottom-center', 'top-left', 'top-right', 'bottom-left', 'bottom-right'].includes(
    normalized
  )
    ? normalized
    : DEFAULT_UI_SETTINGS.levelOsd.position
}

export function normalizeAppBehaviorSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    launchAtStartup: Boolean(settings?.launchAtStartup ?? DEFAULT_UI_SETTINGS.appBehavior.launchAtStartup),
    showConfigWindowOnLaunch: Boolean(
      settings?.showConfigWindowOnLaunch ?? DEFAULT_UI_SETTINGS.appBehavior.showConfigWindowOnLaunch
    ),
    startMode: normalizeAppStartMode(
      settings?.startMode ?? (settings?.runAsAdministrator ? APP_START_MODES.admin : undefined)
    ),
    disableGesturesInFullscreen: Boolean(
      settings?.disableGesturesInFullscreen ?? DEFAULT_UI_SETTINGS.appBehavior.disableGesturesInFullscreen
    ),
    disableGesturesOnDesktop: Boolean(
      settings?.disableGesturesOnDesktop ?? DEFAULT_UI_SETTINGS.appBehavior.disableGesturesOnDesktop
    ),
    disableEdgeActionsInFullscreen: Boolean(
      settings?.disableEdgeActionsInFullscreen ?? DEFAULT_UI_SETTINGS.appBehavior.disableEdgeActionsInFullscreen
    ),
    edgeClickThickness: clampInteger(
      settings?.edgeClickThickness ?? DEFAULT_UI_SETTINGS.appBehavior.edgeClickThickness,
      GESTURE_EDITOR_LIMITS.edgeClickThickness.min,
      GESTURE_EDITOR_LIMITS.edgeClickThickness.max,
      GESTURE_EDITOR_LIMITS.edgeClickThickness.fallback
    ),
    edgeClickHintEnabled: Boolean(
      settings?.edgeClickHintEnabled ?? DEFAULT_UI_SETTINGS.appBehavior.edgeClickHintEnabled
    ),
    edgeScrollHintEnabled: Boolean(
      settings?.edgeScrollHintEnabled ?? DEFAULT_UI_SETTINGS.appBehavior.edgeScrollHintEnabled
    ),
    closeButtonBehavior: normalizeCloseButtonBehavior(settings?.closeButtonBehavior),
    targetWindowMode: normalizeWindowTargetMode(settings?.targetWindowMode),
    webViewRelease: normalizeWebViewReleaseMode(settings?.webViewRelease),
    webViewReleaseMinutes: clampInteger(
      settings?.webViewReleaseMinutes ?? DEFAULT_UI_SETTINGS.appBehavior.webViewReleaseMinutes,
      GESTURE_EDITOR_LIMITS.webViewReleaseMinutes.min,
      GESTURE_EDITOR_LIMITS.webViewReleaseMinutes.max,
      GESTURE_EDITOR_LIMITS.webViewReleaseMinutes.fallback
    ),
    excludedApplications: normalizeExcludedApplications(settings?.excludedApplications)
  }
}

export function normalizeAppearanceSettings(settings) {
  settings = normalizeObjectKeys(settings)
  const theme = String(settings?.theme ?? DEFAULT_UI_SETTINGS.appearance.theme).toLowerCase()
  const colorSource = String(settings?.colorSource ?? DEFAULT_UI_SETTINGS.appearance.colorSource).toLowerCase()
  const schemeVariant = String(settings?.schemeVariant ?? DEFAULT_UI_SETTINGS.appearance.schemeVariant).trim()
  return {
    theme: ['system', 'light', 'dark'].includes(theme) ? theme : DEFAULT_UI_SETTINGS.appearance.theme,
    colorSource: ['preset', 'custom', 'system'].includes(colorSource)
      ? colorSource
      : DEFAULT_UI_SETTINGS.appearance.colorSource,
    seedColor: normalizeSeedColor(settings?.seedColor, DEFAULT_UI_SETTINGS.appearance.seedColor),
    schemeVariant: ['tonalSpot', 'neutral', 'vibrant', 'expressive', 'monochrome'].includes(schemeVariant)
      ? schemeVariant
      : DEFAULT_UI_SETTINGS.appearance.schemeVariant,
    // 宿主读取的 Windows 强调色只参与前端配色，不写回配置文件。
    systemAccent: normalizeSeedColor(settings?.systemAccent, DEFAULT_UI_SETTINGS.appearance.systemAccent),
    lightTitleBarColor: normalizeColor(settings?.lightTitleBarColor, DEFAULT_UI_SETTINGS.appearance.lightTitleBarColor),
    lightTitleBarTextColor: normalizeColor(
      settings?.lightTitleBarTextColor,
      DEFAULT_UI_SETTINGS.appearance.lightTitleBarTextColor
    ),
    darkTitleBarColor: normalizeColor(settings?.darkTitleBarColor, DEFAULT_UI_SETTINGS.appearance.darkTitleBarColor),
    darkTitleBarTextColor: normalizeColor(
      settings?.darkTitleBarTextColor,
      DEFAULT_UI_SETTINGS.appearance.darkTitleBarTextColor
    )
  }
}

export function normalizeExcludedApplications(applications) {
  const normalized = []
  for (const application of Array.isArray(applications) ? applications : []) {
    const exclusion = normalizeExcludedApplication(application)
    if (!exclusion.name && !exclusion.path) {
      continue
    }

    if (!normalized.some(item => isSameApplicationIdentity(item, exclusion))) {
      normalized.push(exclusion)
    }
  }

  return normalized
}

export function normalizeExcludedApplication(application) {
  application = normalizeObjectKeys(application)
  const name = toProcessName(application?.name)
  const path = String(application?.path ?? '').trim()
  return {
    name,
    displayName: String(application?.displayName ?? name).trim() || name || path,
    path,
    icon: String(application?.icon ?? '').trim(),
    disableEdgeActions: Boolean(application?.disableEdgeActions ?? false)
  }
}

export function isSameApplicationIdentity(left, right) {
  const leftPath = String(left?.path ?? '')
    .trim()
    .toLowerCase()
  const rightPath = String(right?.path ?? '')
    .trim()
    .toLowerCase()
  if (leftPath && rightPath) {
    return leftPath === rightPath
  }

  return toProcessName(left?.name).toLowerCase() === toProcessName(right?.name).toLowerCase()
}

// 与宿主 Path.GetFileNameWithoutExtension 对齐：排除项只保存进程名，路径和扩展名不作为身份的一部分。
function toProcessName(value) {
  const trimmed = String(value ?? '').trim()
  if (!trimmed) {
    return ''
  }

  const fileName = trimmed.split(/[\\/]/).pop() ?? ''
  const extensionIndex = fileName.lastIndexOf('.')
  const name = extensionIndex > 0 ? fileName.slice(0, extensionIndex) : fileName
  return name || trimmed
}

export function normalizeWebDavSettings(settings) {
  settings = normalizeObjectKeys(settings)
  return {
    address: String(settings?.address ?? DEFAULT_UI_SETTINGS.webDav.address).trim(),
    userName: String(settings?.userName ?? DEFAULT_UI_SETTINGS.webDav.userName).trim(),
    password: String(settings?.password ?? DEFAULT_UI_SETTINGS.webDav.password),
    remotePath: String(settings?.remotePath ?? DEFAULT_UI_SETTINGS.webDav.remotePath).trim()
  }
}

export function normalizeUpdateSettings(settings) {
  settings = normalizeObjectKeys(settings)
  const source = String(settings?.source ?? '').toLowerCase()
  return {
    checkForUpdates: Boolean(settings?.checkForUpdates ?? DEFAULT_UI_SETTINGS.update.checkForUpdates),
    source: Object.values(UPDATE_SOURCES).includes(source) ? source : DEFAULT_UI_SETTINGS.update.source
  }
}

export function normalizeAppStartMode(value) {
  const normalized = String(value ?? '').trim()
  return Object.values(APP_START_MODES).includes(normalized) ? normalized : DEFAULT_UI_SETTINGS.appBehavior.startMode
}

export function normalizeCloseButtonBehavior(value) {
  const normalized = String(value ?? '').trim()
  return Object.values(CLOSE_BUTTON_BEHAVIORS).includes(normalized)
    ? normalized
    : DEFAULT_UI_SETTINGS.appBehavior.closeButtonBehavior
}

export function normalizeWindowTargetMode(value) {
  const normalized = String(value ?? '').trim()
  return Object.values(WINDOW_TARGET_MODES).includes(normalized)
    ? normalized
    : DEFAULT_UI_SETTINGS.appBehavior.targetWindowMode
}

export function normalizeWebViewReleaseMode(value) {
  const normalized = String(value ?? '').trim()
  return Object.values(WEB_VIEW_RELEASE_MODES).includes(normalized)
    ? normalized
    : DEFAULT_UI_SETTINGS.appBehavior.webViewRelease
}

export function normalizeObjectKeys(source) {
  if (!source || typeof source !== 'object') {
    return {}
  }

  const normalized = {}
  for (const [key, value] of Object.entries(source)) {
    const normalizedKey = key.charAt(0).toLowerCase() + key.slice(1)
    normalized[normalizedKey] = value
  }

  return normalized
}

export function clampInteger(value, min, max, fallback) {
  const parsed = Number.parseInt(value, 10)
  if (!Number.isFinite(parsed)) {
    return fallback
  }

  return Math.min(max, Math.max(min, parsed))
}

// 步进值 0 或负数等同于“未设置”，与宿主 GestureConfigMapper.NormalizeAmount 保持一致。
export function normalizeAmount(value) {
  const parsed = Number.parseInt(value, 10)
  const candidate = Number.isFinite(parsed) && parsed <= 0 ? GESTURE_EDITOR_LIMITS.amount.fallback : value
  return clampInteger(
    candidate,
    GESTURE_EDITOR_LIMITS.amount.min,
    GESTURE_EDITOR_LIMITS.amount.max,
    GESTURE_EDITOR_LIMITS.amount.fallback
  )
}

export function clampFloat(value, min, max, fallback) {
  const parsed = Number.parseFloat(value)
  if (!Number.isFinite(parsed)) {
    return fallback
  }

  return Math.min(max, Math.max(min, parsed))
}

export function normalizeMouseButton(button) {
  return String(button ?? '').toLowerCase() === MOUSE_BUTTONS.middle ? MOUSE_BUTTONS.middle : MOUSE_BUTTONS.right
}

// 修饰键按集合处理：白名单、去重、去掉触发键，并固定为 left,right,middle 顺序。
export function normalizeModifierButtons(buttons, triggerButton) {
  const trigger = normalizeMouseButton(triggerButton)
  const allowed = [MOUSE_BUTTONS.left, MOUSE_BUTTONS.right, MOUSE_BUTTONS.middle]
  const values = new Set(
    (Array.isArray(buttons) ? buttons : [])
      .map(button =>
        String(button ?? '')
          .trim()
          .toLowerCase()
      )
      .filter(button => allowed.includes(button) && button !== trigger)
  )

  return allowed.filter(button => values.has(button))
}

export function normalizeWheelModifier(value) {
  const normalized = String(value ?? '')
    .trim()
    .toLowerCase()
  return normalized === WHEEL_DIRECTIONS.up || normalized === WHEEL_DIRECTIONS.down ? normalized : ''
}

export function normalizeWheelTrigger(value) {
  return String(value ?? '').toLowerCase() === 'once' ? 'once' : 'repeat'
}

export function normalizeActionType(actionType) {
  const normalized = String(actionType ?? '').toLowerCase()
  return Object.values(ACTION_TYPES).includes(normalized) ? normalized : ACTION_TYPES.hotkey
}

export function normalizeWindowOperation(operation) {
  const normalized = String(operation ?? '')
    .trim()
    .toLowerCase()
  return WINDOW_OPERATIONS.some(item => item.value === normalized) ? normalized : OPERATIONS.toggleMaximize
}

export function normalizeVolumeOperation(operation) {
  const normalized = String(operation ?? '')
    .trim()
    .toLowerCase()
  return VOLUME_OPERATIONS.some(item => item.value === normalized) ? normalized : OPERATIONS.increase
}

export function normalizeBrightnessOperation(operation) {
  const normalized = String(operation ?? '')
    .trim()
    .toLowerCase()
  return BRIGHTNESS_OPERATIONS.some(item => item.value === normalized) ? normalized : OPERATIONS.increase
}

export function normalizeFrictionCount(value) {
  return clampInteger(
    value,
    GESTURE_EDITOR_LIMITS.frictionCount.min,
    GESTURE_EDITOR_LIMITS.frictionCount.max,
    GESTURE_EDITOR_LIMITS.frictionCount.fallback
  )
}

export function normalizeEdgeActions(edgeActions) {
  const merged = new Map()
  for (const action of DEFAULT_EDGE_ACTIONS) {
    merged.set(getEdgeActionKey(action), { ...action })
  }

  for (const action of Array.isArray(edgeActions) ? edgeActions : []) {
    const normalized = normalizeEdgeAction(action)
    merged.set(getEdgeActionKey(normalized), normalized)
  }

  return [...merged.values()]
}

export function normalizeEdgeAction(action) {
  const normalized = {
    enabled: Boolean(action?.enabled ?? false),
    triggerType: normalizeEdgeTriggerType(action?.triggerType),
    location: '',
    wheelDirection: '',
    mouseButton: normalizeEdgeMouseButton(action?.mouseButton),
    frictionCount: normalizeFrictionCount(action?.frictionCount),
    actionName: String(action?.actionName ?? '').trim(),
    actionId: String(action?.actionId ?? '').trim(),
    hintEnabled: normalizeOptionalBoolean(action?.hintEnabled),
    keysText: Array.isArray(action?.action?.keys)
      ? action.action.keys.join(' + ')
      : String(action?.keysText ?? '').trim(),
    actionType: normalizeEdgeActionType(action?.action?.type ?? action?.actionType),
    windowOperation: normalizeWindowOperation(action?.action?.operation ?? action?.windowOperation),
    volumeOperation: normalizeVolumeOperation(action?.action?.operation ?? action?.volumeOperation),
    brightnessOperation: normalizeBrightnessOperation(action?.action?.operation ?? action?.brightnessOperation),
    amount: normalizeAmount(action?.action?.amount ?? action?.amount),
    programPath: String(action?.action?.path ?? action?.programPath ?? '').trim(),
    programName: String(action?.action?.programName ?? action?.programName ?? '').trim(),
    programIcon: String(action?.action?.programIcon ?? action?.programIcon ?? '').trim(),
    programMissing: Boolean(action?.action?.programMissing ?? action?.programMissing ?? false),
    programArguments: normalizeProgramArguments(action?.action?.arguments ?? action?.programArguments)
  }
  normalized.location = normalizeEdgeLocation(action?.location, normalized.triggerType)
  normalized.wheelDirection =
    normalized.triggerType === EDGE_TRIGGER_TYPES.wheel ? normalizeWheelDirection(action?.wheelDirection) : ''
  return normalized
}

function normalizeEdgeActionType(actionType) {
  // 所有边缘操作都继承同一套动作类型，打开文件/程序不再按触发方式限制。
  return normalizeActionType(actionType)
}

function normalizeProgramArguments(argumentsList) {
  return (Array.isArray(argumentsList) ? argumentsList : [])
    .map(argument => String(argument ?? '').trim())
    .filter(Boolean)
}

export function normalizeEdgeMouseButton(button) {
  const normalized = String(button ?? '')
    .trim()
    .toLowerCase()
  return Object.values(MOUSE_BUTTONS).includes(normalized) ? normalized : MOUSE_BUTTONS.left
}

export function normalizeEdgeActionInPlace(action) {
  Object.assign(action, normalizeEdgeAction(action))
}

/**
 * Normalises one reusable action from the host payload. The host sends the command fields flat
 * (`type` / `keys` / `operation` / ...) while older dumps may still nest them in `action`, so both
 * shapes are accepted.
 */
export function normalizeActionDefinition(action, fallbackId = '') {
  const command = action?.action ?? null
  return {
    id: String(action?.id ?? fallbackId ?? '').trim(),
    name: String(action?.name ?? '').trim(),
    actionType: normalizeActionType(command?.type ?? action?.type ?? action?.actionType),
    keysText: Array.isArray(command?.keys)
      ? command.keys.join(' + ')
      : Array.isArray(action?.keys)
        ? action.keys.join(' + ')
        : String(action?.keysText ?? '').trim(),
    windowOperation: normalizeWindowOperation(command?.operation ?? action?.operation ?? action?.windowOperation),
    volumeOperation: normalizeVolumeOperation(command?.operation ?? action?.operation ?? action?.volumeOperation),
    brightnessOperation: normalizeBrightnessOperation(
      command?.operation ?? action?.operation ?? action?.brightnessOperation
    ),
    amount: normalizeAmount(command?.amount ?? action?.amount),
    programPath: String(command?.path ?? action?.path ?? action?.programPath ?? '').trim(),
    programName: String(command?.programName ?? action?.programName ?? '').trim(),
    programIcon: String(command?.programIcon ?? action?.programIcon ?? '').trim(),
    programMissing: Boolean(command?.programMissing ?? action?.programMissing ?? false),
    programArguments: normalizeProgramArguments(command?.arguments ?? action?.arguments ?? action?.programArguments)
  }
}

/**
 * Normalises the host action library and drops entries without an id. Duplicate ids keep the
 * first entry, matching the host normaliser.
 */
export function normalizeActions(actions) {
  const seen = new Set()
  const result = []
  for (const action of Array.isArray(actions) ? actions : []) {
    const normalized = normalizeActionDefinition(action)
    if (!normalized.id || seen.has(normalized.id)) {
      continue
    }

    seen.add(normalized.id)
    result.push(normalized)
  }

  return result
}

export function normalizeEdgeTriggerType(triggerType) {
  const normalized = String(triggerType ?? '').toLowerCase()
  return Object.values(EDGE_TRIGGER_TYPES).includes(normalized) ? normalized : EDGE_TRIGGER_TYPES.corner
}

export function normalizeEdgeLocation(location, triggerType) {
  const locations = triggerType === EDGE_TRIGGER_TYPES.corner ? EDGE_LOCATIONS.corner : EDGE_LOCATIONS.edge
  const normalized = String(location ?? '').trim()
  return locations.some(item => item.value === normalized) ? normalized : locations[0].value
}

export function normalizeWheelDirection(direction) {
  return String(direction ?? '').toLowerCase() === WHEEL_DIRECTIONS.down ? WHEEL_DIRECTIONS.down : WHEEL_DIRECTIONS.up
}

export function getEdgeActionKey(action) {
  const base = `${action.triggerType}:${action.location}:${action.wheelDirection || ''}`
  return action.triggerType === EDGE_TRIGGER_TYPES.click ? `${base}:${action.mouseButton || ''}` : base
}

export function parseScope(scope) {
  const normalized = String(scope ?? '').trim()
  if (normalized.length === 0 || normalized.toLowerCase() === SCOPE_KINDS.global) {
    return { kind: SCOPE_KINDS.global, name: '' }
  }

  const colonIndex = normalized.indexOf(':')
  if (colonIndex === -1) {
    return { kind: SCOPE_KINDS.global, name: '' }
  }

  const kind = normalized.slice(0, colonIndex).trim().toLowerCase()
  const name = normalized.slice(colonIndex + 1).trim()
  if ((kind === SCOPE_KINDS.category || kind === SCOPE_KINDS.app) && name.length > 0) {
    return { kind, name }
  }

  return { kind: SCOPE_KINDS.global, name: '' }
}

export function buildScope(kind, name) {
  if (kind === SCOPE_KINDS.category || kind === SCOPE_KINDS.app) {
    const trimmed = String(name ?? '').trim()
    return trimmed ? `${kind}:${trimmed}` : ''
  }

  return SCOPE_KINDS.global
}

export function parsePattern(text) {
  return String(text ?? '')
    .split(/[\s,，]+/)
    .map(part => part.trim())
    .filter(Boolean)
}

export function parseKeys(text) {
  return String(text ?? '')
    .split('+')
    .map(part => part.trim())
    .filter(Boolean)
}

export function toPatternText(pattern) {
  if (!Array.isArray(pattern) || pattern.length === 0) {
    return ''
  }

  return pattern.join(', ')
}
