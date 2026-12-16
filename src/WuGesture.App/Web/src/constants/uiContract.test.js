import { describe, expect, it } from 'vitest'
import {
  ACTION_TYPES,
  APP_START_MODES,
  CLOSE_BUTTON_BEHAVIORS,
  EDGE_LOCATIONS,
  EDGE_TRIGGER_TYPES,
  ICON_VARIANT_PREFERENCES,
  OVERLAY_APPEARANCE_THEME_VALUES,
  MOUSE_BUTTONS,
  OPERATIONS,
  SCOPE_KINDS,
  UPDATE_SOURCES,
  WEBVIEW_MESSAGE_TYPES,
  WEB_VIEW_RELEASE_MODES,
  WHEEL_DIRECTIONS,
  WINDOW_TARGET_MODES
} from './gestureEditorOptions'
import { GESTURE_EDITOR_LIMITS } from './gestureEditorLimits'
import { DEFAULT_UI_SETTINGS } from './gestureEditorUiDefaults'
import snapshot from './uiContract.snapshot.json'
import { COLOR_SOURCES, SCHEME_VARIANTS, THEME_MODES } from '../theme/scheme'

function sorted(values) {
  return [...values].sort()
}

function optionValues(options) {
  return options.map(option => option.value)
}

const ENUM_SOURCES = {
  scopes: Object.values(SCOPE_KINDS),
  mouseButtons: Object.values(MOUSE_BUTTONS),
  actionTypes: Object.values(ACTION_TYPES),
  operations: Object.values(OPERATIONS),
  edgeTriggerTypes: Object.values(EDGE_TRIGGER_TYPES),
  edgeLocations: [...optionValues(EDGE_LOCATIONS.corner), ...optionValues(EDGE_LOCATIONS.edge)],
  wheelDirections: Object.values(WHEEL_DIRECTIONS),
  closeButtonBehaviors: Object.values(CLOSE_BUTTON_BEHAVIORS),
  windowTargetModes: Object.values(WINDOW_TARGET_MODES),
  webViewReleaseModes: Object.values(WEB_VIEW_RELEASE_MODES),
  appStartModes: Object.values(APP_START_MODES),
  appearanceThemes: [...THEME_MODES],
  appearanceColorSources: [...COLOR_SOURCES],
  appearanceSchemeVariants: [...SCHEME_VARIANTS],
  updateSources: Object.values(UPDATE_SOURCES),
  overlayAppearanceThemes: [...OVERLAY_APPEARANCE_THEME_VALUES],
  iconVariants: [...ICON_VARIANT_PREFERENCES]
}

describe('前后端共享契约快照', () => {
  it('WebView 消息类型与快照一致', () => {
    const messageTypes = Object.values(WEBVIEW_MESSAGE_TYPES)
    expect(sorted(messageTypes)).toEqual(sorted(snapshot.webViewMessageTypes))
    expect(new Set(messageTypes).size).toBe(messageTypes.length)
  })

  it('配置枚举与快照一致', () => {
    expect(sorted(Object.keys(ENUM_SOURCES))).toEqual(sorted(Object.keys(snapshot.enums)))

    for (const [key, values] of Object.entries(ENUM_SOURCES)) {
      expect(sorted(values), `枚举 ${key} 与快照不一致`).toEqual(sorted(snapshot.enums[key]))
    }
  })

  it('界面数值边界与快照一致', () => {
    expect(sorted(Object.keys(GESTURE_EDITOR_LIMITS))).toEqual(sorted(Object.keys(snapshot.limits)))

    for (const [key, limit] of Object.entries(GESTURE_EDITOR_LIMITS)) {
      expect(limit.min, `边界 ${key}.min 与快照不一致`).toBe(snapshot.limits[key].min)
      expect(limit.max, `边界 ${key}.max 与快照不一致`).toBe(snapshot.limits[key].max)
    }
  })

  it('界面默认值与快照一致（侧栏折叠为前端已知差异）', () => {
    // systemAccent 只参与前端配色、不写入配置，后端模型没有这个字段。
    const { systemAccent: _systemAccent, ...appearance } = DEFAULT_UI_SETTINGS.appearance
    // 已知差异：配置模型默认展开侧栏（collapsed=false），前端首次打开默认折叠（collapsed=true）。
    const { collapsed: actualCollapsed, ...sidebar } = DEFAULT_UI_SETTINGS.sidebar
    const expected = structuredClone(snapshot.uiDefaults)
    const { collapsed: _expectedCollapsed, ...expectedSidebar } = expected.sidebar

    expect(actualCollapsed).toBe(true)
    expect({
      ...DEFAULT_UI_SETTINGS,
      appearance,
      sidebar
    }).toEqual({
      ...expected,
      sidebar: expectedSidebar
    })
  })
})
