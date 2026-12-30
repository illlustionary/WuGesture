import {
  ACTION_TYPES,
  APP_START_MODES,
  CLOSE_BUTTON_BEHAVIORS,
  EDGE_CLICK_MOUSE_BUTTON_OPTIONS,
  EDGE_LOCATIONS,
  EDGE_TRIGGER_TYPES,
  MOUSE_BUTTONS,
  OPERATIONS,
  UPDATE_SOURCES,
  WINDOW_TARGET_MODES,
  WEB_VIEW_RELEASE_MODES,
  WHEEL_DIRECTIONS
} from './gestureEditorOptions'
import { createEmptyOverlayPalette } from '@/theme/overlayPalette'

export const DEFAULT_UI_SETTINGS = {
  appearance: {
    theme: 'system',
    colorSource: 'preset',
    seedColor: '#529EF1',
    schemeVariant: 'tonalSpot',
    // 界面风格注册表 id（theme/uiStyles.ts）；当前注册 default、expressive 与 fluent，默认仍为基线 default。
    uiStyle: 'default',
    // 图标风格偏好：default 默认（未选中线性、选中/激活实心），auto 跟随界面风格联动（default 线性，expressive / fluent 填充），line / filled 全局手动覆盖。
    iconVariant: 'default',
    // 是否隐藏自绘标题栏（默认 false）；隐藏后页面铺满窗口，仍可用 Win+方向键 / Alt+F4 / Alt+Space 操作窗口。
    hideTitleBar: false,
    // 仅运行时存在：宿主下发的 Windows 强调色，不写入配置文件。
    systemAccent: '',
    lightTitleBarColor: '#FFFFFF',
    lightTitleBarTextColor: '#16202B',
    darkTitleBarColor: '#1B222B',
    darkTitleBarTextColor: '#EDF2F7',
    // 宿主自绘浮层跟随界面主题色板时使用的浅/深两套关键颜色；空字符串表示尚未回写（宿主回退到自定义颜色）。
    overlayPalette: createEmptyOverlayPalette()
  },
  sidebar: {
    collapsed: true,
    iconOnly: false,
    width: 256,
    revealDistance: 24,
    railHoverDelay: 500
  },
  mouseTrail: {
    enabled: true,
    inactiveColor: '#BDBDBD',
    activeColor: '#87CEEB',
    inactiveThickness: 3,
    activeThickness: 3,
    inactiveOpacity: 74,
    activeOpacity: 100
  },
  gestureHint: {
    enabled: true,
    // 是否在提示窗右侧显示识别到的手势方向（Classic 路径文字 / Expressive 路径徽章；极简胶囊不显示路径）。
    showGesturePath: true,
    // 未匹配手势方向数超过 20 时是否启用彩蛋短语；关闭后仍显示方向箭头且不播放语音。
    easterEggEnabled: true,
    // 是否播放彩蛋语音（仅在 easterEggEnabled 开启时生效）；默认关闭，关闭时仍显示彩蛋短语但不播放。
    easterEggSoundEnabled: false,
    displayDurationMs: 300,
    fadeDurationMs: 240,
    fontFamily: 'Segoe UI Semibold',
    fontSize: 22,
    textColor: '#FFFFFF',
    backgroundColor: '#12181F',
    backgroundOpacity: 90,
    // 左右内边距（DIP）；提示宽度始终按内容自适应。
    horizontalPadding: 20,
    heightPercent: 5,
    // 是否跟随外观造型预设圆角（classic 16 / expressive 32 / fluent 8 / minimal 胶囊高度一半）。
    cornerRadiusFollowPreset: true,
    // 自定义圆角（像素）；仅在 cornerRadiusFollowPreset 为 false 时生效。
    cornerRadius: 16,
    // follow（跟随界面风格）/ classic / expressive / fluent / minimal。
    appearanceTheme: 'follow',
    offsetX: 0,
    offsetY: 0
  },
  levelOsd: {
    enabled: true,
    shareConfig: true,
    volume: {
      displayDurationMs: 300,
      fadeDurationMs: 240,
      backgroundColor: '#28282C',
      backgroundOpacity: 88,
      textColor: '#DCDCDC',
      trackColor: '#464646',
      accentColor: '#64C8FF',
      width: 210,
      autoWidth: true,
      heightPercent: 100,
      cornerRadiusFollowPreset: true,
      cornerRadius: 20,
      appearanceTheme: 'follow',
      classicRowGap: 24,
      textScale: 100,
      iconScale: 100,
      shadowSpread: 0,
      shadowBlur: 29,
      shadowOpacity: 20,
      shadowOffsetX: 0,
      shadowOffsetY: 7,
      shadowColor: '#64646F',
      hideIcon: false,
      hideText: false,
      offsetX: 0,
      offsetY: 0
    },
    brightness: {
      displayDurationMs: 300,
      fadeDurationMs: 240,
      backgroundColor: '#28282C',
      backgroundOpacity: 88,
      textColor: '#DCDCDC',
      trackColor: '#464646',
      accentColor: '#FFC828',
      width: 210,
      autoWidth: true,
      heightPercent: 100,
      cornerRadiusFollowPreset: true,
      cornerRadius: 20,
      appearanceTheme: 'follow',
      classicRowGap: 24,
      textScale: 100,
      iconScale: 100,
      shadowSpread: 0,
      shadowBlur: 29,
      shadowOpacity: 20,
      shadowOffsetX: 0,
      shadowOffsetY: 7,
      shadowColor: '#64646F',
      hideIcon: false,
      hideText: false,
      offsetX: 0,
      offsetY: 0
    }
  },
  gestureSensitivity: {
    percent: 110
  },
  appBehavior: {
    launchAtStartup: false,
    showConfigWindowOnLaunch: true,
    startMode: APP_START_MODES.normal,
    disableGesturesInFullscreen: false,
    disableGesturesOnDesktop: false,
    disableEdgeActionsInFullscreen: false,
    edgeClickThickness: 5,
    edgeClickHintEnabled: true,
    edgeScrollHintEnabled: true,
    closeButtonBehavior: CLOSE_BUTTON_BEHAVIORS.minimizeToTray,
    targetWindowMode: WINDOW_TARGET_MODES.startWindow,
    webViewRelease: WEB_VIEW_RELEASE_MODES.immediate,
    webViewReleaseMinutes: 5,
    excludedApplications: []
  },
  webDav: {
    address: '',
    userName: '',
    password: '',
    remotePath: '',
    autoBackupEnabled: false,
    autoBackupIntervalHours: 24,
    passwordEncryptionEnabled: false,
    encryptionPassword: ''
  },
  update: {
    checkForUpdates: true,
    notifyOnUpdateAvailable: true,
    source: UPDATE_SOURCES.gitee
  },
  onboarding: {
    welcomeCompleted: false
  },
  // 扩展禁用列表：空数组表示全部启用，新安装扩展默认启用。
  // taskbarHidden：任务栏控制扩展的目标隐藏状态（默认 false＝显示），由宿主在隐藏/显示动作执行后维护；前端只透传，保存时宿主以自身状态为准。
  extensions: {
    disabled: [],
    taskbarHidden: false
  }
}

export const DEFAULT_EDGE_ACTIONS = [
  createDefaultEdgeAction(EDGE_TRIGGER_TYPES.corner, 'top-left', '', {
    enabled: true,
    keysText: 'Win + Tab'
  }),
  createDefaultEdgeAction(EDGE_TRIGGER_TYPES.corner, 'top-right', '', {
    enabled: true,
    keysText: 'Win + Tab'
  }),
  createDefaultEdgeAction(EDGE_TRIGGER_TYPES.corner, 'bottom-left', '', {
    enabled: true,
    keysText: 'Win'
  }),
  createDefaultEdgeAction(EDGE_TRIGGER_TYPES.corner, 'bottom-right', '', {
    enabled: false,
    keysText: 'Win + D'
  }),
  ...EDGE_LOCATIONS.edge.map(edge =>
    createDefaultEdgeAction(EDGE_TRIGGER_TYPES.friction, edge.value, '', {
      enabled: edge.value === 'right',
      keysText: edge.value === 'right' ? 'Control + Shift + Escape' : ''
    })
  ),
  ...EDGE_LOCATIONS.edge.flatMap(edge => [
    createDefaultEdgeAction(EDGE_TRIGGER_TYPES.wheel, edge.value, WHEEL_DIRECTIONS.up, {
      enabled: edge.value === 'right' || edge.value === 'top',
      actionType:
        edge.value === 'right'
          ? ACTION_TYPES.volume
          : edge.value === 'top'
            ? ACTION_TYPES.brightness
            : ACTION_TYPES.hotkey,
      volumeOperation: OPERATIONS.increase,
      brightnessOperation: OPERATIONS.increase,
      amount: edge.value === 'right' ? 2 : 5
    }),
    createDefaultEdgeAction(EDGE_TRIGGER_TYPES.wheel, edge.value, WHEEL_DIRECTIONS.down, {
      enabled: edge.value === 'right' || edge.value === 'top',
      actionType:
        edge.value === 'right'
          ? ACTION_TYPES.volume
          : edge.value === 'top'
            ? ACTION_TYPES.brightness
            : ACTION_TYPES.hotkey,
      volumeOperation: OPERATIONS.decrease,
      brightnessOperation: OPERATIONS.decrease,
      amount: edge.value === 'right' ? 2 : 5
    })
  ]),
  ...EDGE_LOCATIONS.edge.flatMap(edge =>
    EDGE_CLICK_MOUSE_BUTTON_OPTIONS.map(option =>
      createDefaultEdgeAction(EDGE_TRIGGER_TYPES.click, edge.value, '', {
        mouseButton: option.value
      })
    )
  )
]

export function createDefaultEdgeAction(triggerType, location, wheelDirection = '', overrides = {}) {
  return {
    enabled: false,
    triggerType,
    location,
    wheelDirection,
    mouseButton: MOUSE_BUTTONS.left,
    frictionCount: 4,
    actionName: '',
    hintEnabled: null,
    keysText: '',
    actionType: ACTION_TYPES.hotkey,
    windowOperation: OPERATIONS.toggleMaximize,
    volumeOperation: OPERATIONS.increase,
    brightnessOperation: OPERATIONS.increase,
    amount: 5,
    programPath: '',
    programName: '',
    programIcon: '',
    programMissing: false,
    programArguments: [],
    extensionId: '',
    extensionActionId: '',
    ...overrides
  }
}
