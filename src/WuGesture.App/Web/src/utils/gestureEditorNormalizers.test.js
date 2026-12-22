import { describe, expect, it } from 'vitest'
import {
  buildScope,
  clampFloat,
  clampInteger,
  isSameApplicationIdentity,
  normalizeActionType,
  normalizeActions,
  normalizeAmount,
  normalizeAppBehaviorSettings,
  normalizeAppearanceSettings,
  normalizeBrightnessOperation,
  normalizeEdgeAction,
  normalizeEdgeActions,
  normalizeExcludedApplications,
  normalizeFrictionCount,
  normalizeGestureHintSettings,
  normalizeModifierButtons,
  normalizeWheelModifier,
  normalizeWheelTrigger,
  normalizeLevelOsdSettings,
  normalizeMouseButton,
  normalizeMouseTrailSettings,
  normalizeObjectKeys,
  normalizeOnboardingSettings,
  normalizeSidebarSettings,
  normalizeUpdateSettings,
  normalizeVolumeOperation,
  normalizeWheelDirection,
  normalizeWindowOperation,
  parseKeys,
  parsePattern,
  parseScope,
  createDefaultUiSettings
} from './gestureEditorNormalizers'

describe('normalizeObjectKeys', () => {
  it('把首字母大写的键转换为驼峰命名', () => {
    expect(normalizeObjectKeys({ CloseButtonBehavior: 'exit' })).toEqual({ closeButtonBehavior: 'exit' })
  })

  it('对非对象输入返回空对象', () => {
    expect(normalizeObjectKeys(null)).toEqual({})
    expect(normalizeObjectKeys('text')).toEqual({})
  })
})

describe('clampInteger / clampFloat', () => {
  it('把越界数值收敛到范围内', () => {
    expect(clampInteger(5, 10, 90, 10)).toBe(10)
    expect(clampInteger(120, 10, 90, 10)).toBe(90)
    expect(clampFloat(0.5, 1, 20, 3)).toBe(1)
    expect(clampFloat(25, 1, 20, 3)).toBe(20)
  })

  it('无法解析时使用回退值', () => {
    expect(clampInteger('abc', 0, 100, 7)).toBe(7)
    expect(clampFloat(undefined, 0, 1, 0.5)).toBe(0.5)
  })
})

describe('枚举与数值规范化', () => {
  it('鼠标按键只接受 middle，其余回退到 right', () => {
    expect(normalizeMouseButton('MIDDLE')).toBe('middle')
    expect(normalizeMouseButton('left')).toBe('right')
  })

  it('修饰键按集合归一化，去掉触发键、重复和非法值', () => {
    expect(normalizeModifierButtons(['MIDDLE', 'left', 'right', 'left', ' unknown '], 'middle')).toEqual([
      'left',
      'right'
    ])
    expect(normalizeModifierButtons(['right', 'middle', 'left'], 'right')).toEqual(['left', 'middle'])
  })

  it('修饰键缺省或非法输入返回空集合', () => {
    expect(normalizeModifierButtons(undefined, 'right')).toEqual([])
    expect(normalizeModifierButtons('left', 'right')).toEqual([])
  })

  it('动作类型大小写不敏感，未知值回退到 hotkey', () => {
    expect(normalizeActionType('VOLUME')).toBe('volume')
    expect(normalizeActionType('EXTENSION')).toBe('extension')
    expect(normalizeActionType(undefined)).toBe('hotkey')
  })

  it('滚轮方向只接受 down，其余回退到 up', () => {
    expect(normalizeWheelDirection('DOWN')).toBe('down')
    expect(normalizeWheelDirection('sideways')).toBe('up')
  })

  it('步进值收敛到 1-100，非正数视为未设置', () => {
    expect(normalizeAmount(0)).toBe(5)
    expect(normalizeAmount(-3)).toBe(5)
    expect(normalizeAmount(1)).toBe(1)
    expect(normalizeAmount(200)).toBe(100)
    expect(normalizeAmount('x')).toBe(5)
  })

  it('摩擦次数收敛到 1-20', () => {
    expect(normalizeFrictionCount(0)).toBe(1)
    expect(normalizeFrictionCount(100)).toBe(20)
    expect(normalizeFrictionCount(null)).toBe(4)
  })

  it('动作操作大小写不敏感，未知值回退到默认操作', () => {
    expect(normalizeVolumeOperation(' DECREASE ')).toBe('decrease')
    expect(normalizeBrightnessOperation('Decrease')).toBe('decrease')
    expect(normalizeWindowOperation('CLOSE')).toBe('close')
    expect(normalizeWindowOperation('explode')).toBe('toggle-maximize')
  })
})

describe('作用域与手势文本', () => {
  it('解析全局、分类和程序作用域', () => {
    expect(parseScope('')).toEqual({ kind: 'global', name: '' })
    expect(parseScope('global')).toEqual({ kind: 'global', name: '' })
    expect(parseScope('Category:工具')).toEqual({ kind: 'category', name: '工具' })
    expect(parseScope('app:Code.exe')).toEqual({ kind: 'app', name: 'Code.exe' })
  })

  it('缺少名称或未知类型时回退到全局', () => {
    expect(parseScope('category:')).toEqual({ kind: 'global', name: '' })
    expect(parseScope('other:x')).toEqual({ kind: 'global', name: '' })
  })

  it('拼装作用域字符串', () => {
    expect(buildScope('category', ' 工具 ')).toBe('category:工具')
    expect(buildScope('app', '')).toBe('')
    expect(buildScope('global', 'ignored')).toBe('global')
  })

  it('按空白、逗号和中文逗号拆分手势方向', () => {
    expect(parsePattern('Down, Right 左，Up')).toEqual(['Down', 'Right', '左', 'Up'])
    expect(parsePattern('')).toEqual([])
  })

  it('按加号拆分快捷键', () => {
    expect(parseKeys('Control + W')).toEqual(['Control', 'W'])
    expect(parseKeys('')).toEqual([])
  })
})

describe('界面设置规范化', () => {
  it('轨迹颜色去掉不透明的 #FF 前缀', () => {
    const trail = normalizeMouseTrailSettings({ inactiveColor: '#ff112233', activeColor: '   ' })

    expect(trail.inactiveColor).toBe('#112233')
    expect(trail.activeColor).toBe('#87CEEB')
  })

  it('OSD 音量/亮度各自拥有独立完整卡片配置，默认值来自同一来源且无旧扁平字段', () => {
    const osd = normalizeLevelOsdSettings({})

    expect(osd.enabled).toBe(true)
    expect(osd.volume).toEqual({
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
      offsetX: 0,
      offsetY: 0
    })
    expect(osd.brightness).toEqual({ ...osd.volume, accentColor: '#FFC828' })
    expect(osd).not.toHaveProperty('width')
    expect(osd).not.toHaveProperty('accentColor')
    expect(osd).not.toHaveProperty('volumeOffsetX')
    expect(osd).not.toHaveProperty('brightnessColor')
  })

  it('OSD 卡片字段按契约边界夹紧且音量/亮度互不影响', () => {
    const osd = normalizeLevelOsdSettings({
      enabled: false,
      volume: {
        displayDurationMs: 9999,
        width: 9999,
        heightPercent: 999,
        cornerRadius: 999,
        classicRowGap: 999,
        textScale: 1,
        iconScale: 9999,
        offsetX: -9999,
        offsetY: 9999,
        appearanceTheme: ' EXPRESSIVE ',
        accentColor: '#112233',
        backgroundOpacity: 150
      },
      brightness: {
        displayDurationMs: -1,
        width: 300,
        heightPercent: 25,
        cornerRadius: 50,
        classicRowGap: -5,
        textScale: 400,
        iconScale: 25,
        offsetX: 5000,
        offsetY: -5000,
        appearanceTheme: ' Fluent ',
        accentColor: '   '
      }
    })

    expect(osd.enabled).toBe(false)
    expect(osd.volume).toMatchObject({
      displayDurationMs: 5000,
      width: 480,
      autoWidth: true,
      heightPercent: 200,
      cornerRadiusFollowPreset: false,
      cornerRadius: 210,
      classicRowGap: 48,
      textScale: 25,
      iconScale: 400,
      offsetX: -2000,
      offsetY: 2000,
      appearanceTheme: 'expressive',
      accentColor: '#112233',
      backgroundOpacity: 100
    })
    expect(osd.brightness).toMatchObject({
      displayDurationMs: 0,
      width: 300,
      autoWidth: true,
      heightPercent: 50,
      cornerRadiusFollowPreset: false,
      cornerRadius: 50,
      classicRowGap: 0,
      textScale: 400,
      iconScale: 25,
      offsetX: 2000,
      offsetY: -2000,
      appearanceTheme: 'fluent',
      accentColor: '#FFC828'
    })
    expect(osd.volume.width).not.toBe(osd.brightness.width)
  })

  it('OSD 新 schema 不读取旧扁平字段（不提供迁移兼容分支）', () => {
    const osd = normalizeLevelOsdSettings({
      width: 300,
      height: 240,
      backgroundColor: '#010203',
      volumeColor: '#000000',
      brightnessColor: '#ffffff',
      volumeOffsetX: 120
    })

    expect(osd.volume.width).toBe(210)
    expect(osd.volume.backgroundColor).toBe('#28282C')
    expect(osd.volume.accentColor).toBe('#64C8FF')
    expect(osd.volume.offsetX).toBe(0)
    expect(osd.brightness.accentColor).toBe('#FFC828')
  })

  it('OSD 新 schema：autoWidth 缺省按旧 autoSize 推断，heightPercent 夹紧 50–200 默认 100，旧 height 忽略', () => {
    const defaults = normalizeLevelOsdSettings({})
    expect(defaults.volume).not.toHaveProperty('height')
    expect(defaults.volume).not.toHaveProperty('autoSize')
    expect(defaults.volume.autoWidth).toBe(true)
    expect(defaults.volume.heightPercent).toBe(100)

    const legacyOff = normalizeLevelOsdSettings({
      volume: { autoSize: false, height: 320, width: 300 },
      brightness: { autoSize: false, autoWidth: true }
    })
    expect(legacyOff.volume.autoWidth).toBe(false)
    expect(legacyOff.volume.heightPercent).toBe(100)
    expect(legacyOff.volume).not.toHaveProperty('height')
    expect(legacyOff.volume).not.toHaveProperty('autoSize')
    expect(legacyOff.brightness.autoWidth).toBe(true)

    // PascalCase 兼容与边界：autoWidth 优先于 autoSize；heightPercent 夹紧到 50–200。
    const clamped = normalizeLevelOsdSettings({
      volume: { AutoWidth: false, AutoSize: true, HeightPercent: 10, Height: 400 },
      brightness: { AutoSize: false, HeightPercent: 999 }
    })
    expect(clamped.volume.autoWidth).toBe(false)
    expect(clamped.volume.heightPercent).toBe(50)
    expect(clamped.volume).not.toHaveProperty('height')
    expect(clamped.brightness.autoWidth).toBe(false)
    expect(clamped.brightness.heightPercent).toBe(200)
    expect(normalizeLevelOsdSettings({ volume: { heightPercent: 150 } }).volume.heightPercent).toBe(150)
  })

  it('OSD 外观主题只接受白名单，未知值回退 follow', () => {
    expect(normalizeLevelOsdSettings({ volume: { appearanceTheme: ' EXPRESSIVE ' } }).volume.appearanceTheme).toBe(
      'expressive'
    )
    expect(normalizeLevelOsdSettings({ volume: { appearanceTheme: 'minimal' } }).volume.appearanceTheme).toBe('minimal')
    expect(normalizeLevelOsdSettings({ volume: { appearanceTheme: ' Fluent ' } }).volume.appearanceTheme).toBe('fluent')
    expect(normalizeLevelOsdSettings({ volume: { appearanceTheme: 'neon' } }).volume.appearanceTheme).toBe('follow')
  })

  it('旧手势提示底部偏移不再换算位置：偏移回落居中并把旧默认圆角归为跟随预设', () => {
    const hint = normalizeGestureHintSettings({ bottomOffsetPercent: 6, heightPercent: 5, cornerRadius: 28 })

    expect(hint.offsetX).toBe(0)
    expect(hint.offsetY).toBe(0)
    expect(hint.cornerRadiusFollowPreset).toBe(true)
    expect(hint.cornerRadius).toBe(16)
    expect(hint.appearanceTheme).toBe('follow')
    expect(hint).not.toHaveProperty('bottomOffsetPercent')
    expect(hint).not.toHaveProperty('widthPercent')
    expect(hint).not.toHaveProperty('autoWidth')
  })

  it('手势提示默认使用左右内边距、高度百分比与跟随预设圆角，不再包含宽度字段', () => {
    const hint = normalizeGestureHintSettings({})

    expect(hint.horizontalPadding).toBe(20)
    expect(hint.heightPercent).toBe(5)
    expect(hint.cornerRadiusFollowPreset).toBe(true)
    expect(hint.cornerRadius).toBe(16)
    expect(hint).not.toHaveProperty('widthPercent')
    expect(hint).not.toHaveProperty('autoWidth')
  })

  it('手势提示左右内边距夹紧到 0–64、默认 20，高度百分比夹紧到 2–25、默认 5', () => {
    expect(normalizeGestureHintSettings({ horizontalPadding: -8 }).horizontalPadding).toBe(0)
    expect(normalizeGestureHintSettings({ horizontalPadding: 120 }).horizontalPadding).toBe(64)
    expect(normalizeGestureHintSettings({ horizontalPadding: 33 }).horizontalPadding).toBe(33)
    expect(normalizeGestureHintSettings({ heightPercent: 0 }).heightPercent).toBe(2)
    expect(normalizeGestureHintSettings({ heightPercent: 99 }).heightPercent).toBe(25)
    expect(normalizeGestureHintSettings({ heightPercent: 12 }).heightPercent).toBe(12)
  })

  it('手势提示圆角跟随预设：兼容旧 0 哨兵与默认值推断，显式关闭后允许 0 直角', () => {
    expect(normalizeGestureHintSettings({ cornerRadius: 0 })).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 16
    })
    expect(normalizeGestureHintSettings({ cornerRadius: 16 })).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 16
    })
    expect(normalizeGestureHintSettings({ cornerRadius: 30 })).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 30
    })
    expect(normalizeGestureHintSettings({ cornerRadiusFollowPreset: false, cornerRadius: 0 })).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 0
    })
    expect(normalizeGestureHintSettings({ cornerRadiusFollowPreset: true, cornerRadius: 0 })).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 16
    })
    expect(normalizeGestureHintSettings({ CornerRadiusFollowPreset: false, CornerRadius: 999 })).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 80
    })
    expect(normalizeGestureHintSettings({ CornerRadiusFollowPreset: true, CornerRadius: 42 })).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 42
    })
  })

  it('OSD 卡片圆角跟随预设：旧 0 哨兵/默认值视为跟随，其余正值保留自定义，允许显式 0 直角', () => {
    expect(normalizeLevelOsdSettings({}).volume).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 20
    })
    expect(normalizeLevelOsdSettings({ volume: { cornerRadius: 0 } }).volume).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 20
    })
    expect(normalizeLevelOsdSettings({ volume: { cornerRadius: 20 } }).volume).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 20
    })
    expect(normalizeLevelOsdSettings({ volume: { cornerRadius: 50 } }).volume).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 50
    })
    expect(
      normalizeLevelOsdSettings({ volume: { cornerRadiusFollowPreset: false, cornerRadius: 0 } }).volume
    ).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 0
    })
    expect(
      normalizeLevelOsdSettings({ volume: { cornerRadiusFollowPreset: true, cornerRadius: 0 } }).volume
    ).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 20
    })
    expect(
      normalizeLevelOsdSettings({ volume: { CornerRadiusFollowPreset: false, CornerRadius: 999 } }).volume
    ).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 210
    })
  })

  it('手势提示显示手势路径默认开启，并保留用户关闭后的值', () => {
    expect(normalizeGestureHintSettings({}).showGesturePath).toBe(true)
    expect(normalizeGestureHintSettings(undefined).showGesturePath).toBe(true)
    expect(normalizeGestureHintSettings({ ShowGesturePath: false }).showGesturePath).toBe(false)
  })

  it('手势提示彩蛋开关默认开启，并保留用户关闭后的值', () => {
    expect(normalizeGestureHintSettings({}).easterEggEnabled).toBe(true)
    expect(normalizeGestureHintSettings(undefined).easterEggEnabled).toBe(true)
    expect(normalizeGestureHintSettings({ EasterEggEnabled: false }).easterEggEnabled).toBe(false)
    expect(normalizeGestureHintSettings({ easterEggEnabled: true }).easterEggEnabled).toBe(true)
  })

  it('手势提示彩蛋音效默认关闭，保留用户开启后的值并兼容 PascalCase', () => {
    expect(normalizeGestureHintSettings({}).easterEggSoundEnabled).toBe(false)
    expect(normalizeGestureHintSettings(undefined).easterEggSoundEnabled).toBe(false)
    expect(normalizeGestureHintSettings({ easterEggSoundEnabled: false }).easterEggSoundEnabled).toBe(false)
    expect(normalizeGestureHintSettings({ easterEggSoundEnabled: true }).easterEggSoundEnabled).toBe(true)
    expect(normalizeGestureHintSettings({ EasterEggSoundEnabled: true }).easterEggSoundEnabled).toBe(true)
    expect(normalizeGestureHintSettings({ EasterEggEnabled: true }).easterEggSoundEnabled).toBe(false)
    expect(createDefaultUiSettings().gestureHint.easterEggSoundEnabled).toBe(false)
  })

  it('手势提示新偏移字段保留并收敛到契约范围', () => {
    const hint = normalizeGestureHintSettings({
      bottomOffsetPercent: 6,
      offsetX: -12,
      offsetY: 4000,
      appearanceTheme: 'MINIMAL'
    })

    expect(hint.offsetX).toBe(-12)
    expect(hint.offsetY).toBe(2000)
    expect(hint.appearanceTheme).toBe('minimal')
    expect(normalizeGestureHintSettings({ appearanceTheme: ' FLUENT ' }).appearanceTheme).toBe('fluent')
  })

  it('外观色板的浮层颜色只接受合法 hex，缺失或非法值保留空字符串', () => {
    const appearance = normalizeAppearanceSettings({
      overlayPalette: {
        light: { surface: '#abc', primary: 'zzz', onSurface: '#112233' },
        dark: { surface: '#445566' }
      }
    })

    expect(appearance.overlayPalette.light.surface).toBe('#AABBCC')
    expect(appearance.overlayPalette.light.onSurface).toBe('#112233')
    expect(appearance.overlayPalette.light.primary).toBe('')
    expect(appearance.overlayPalette.dark.surface).toBe('#445566')
    expect(appearance.overlayPalette.dark.onSurface).toBe('')
  })

  it('更新源大小写不敏感，未知值回退到 gitee', () => {
    expect(normalizeUpdateSettings({ source: 'GITHUB' }).source).toBe('github')
    expect(normalizeUpdateSettings({}).source).toBe('gitee')
  })

  it('新版本系统通知开关默认开启，保留显式关闭并按布尔值归一化', () => {
    expect(normalizeUpdateSettings({}).notifyOnUpdateAvailable).toBe(true)
    expect(normalizeUpdateSettings({ notifyOnUpdateAvailable: false }).notifyOnUpdateAvailable).toBe(false)
    expect(normalizeUpdateSettings({ notifyOnUpdateAvailable: 0 }).notifyOnUpdateAvailable).toBe(false)
    expect(normalizeUpdateSettings({ notifyOnUpdateAvailable: '' }).notifyOnUpdateAvailable).toBe(false)
    expect(normalizeUpdateSettings({ NotifyOnUpdateAvailable: false }).notifyOnUpdateAvailable).toBe(false)
  })

  it('主题大小写不敏感，未知值回退到默认主题', () => {
    expect(normalizeAppearanceSettings({ theme: 'DARK' }).theme).toBe('dark')
    expect(normalizeAppearanceSettings({ theme: 'neon' }).theme).toBe('system')
  })

  it('配色来源与变体只接受白名单，未知值回退默认', () => {
    expect(normalizeAppearanceSettings({ colorSource: 'SYSTEM' }).colorSource).toBe('system')
    expect(normalizeAppearanceSettings({ colorSource: 'wallpaper' }).colorSource).toBe('preset')
    expect(normalizeAppearanceSettings({ schemeVariant: 'vibrant' }).schemeVariant).toBe('vibrant')
    expect(normalizeAppearanceSettings({ schemeVariant: 'unknown' }).schemeVariant).toBe('tonalSpot')
  })

  it('界面风格只接受已注册 id，空白和大小写归一化，未知值回退 default', () => {
    expect(normalizeAppearanceSettings({}).uiStyle).toBe('default')
    expect(normalizeAppearanceSettings({ uiStyle: ' DEFAULT ' }).uiStyle).toBe('default')
    expect(normalizeAppearanceSettings({ uiStyle: ' EXPRESSIVE ' }).uiStyle).toBe('expressive')
    expect(normalizeAppearanceSettings({ uiStyle: 'unknown-style' }).uiStyle).toBe('default')
    expect(normalizeAppearanceSettings({ uiStyle: 42 }).uiStyle).toBe('default')
  })

  it('图标风格只接受 default/auto/line/filled 白名单，空白和大小写归一化，未知值回退 default', () => {
    expect(normalizeAppearanceSettings({}).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: ' DEFAULT ' }).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: ' FILLED ' }).iconVariant).toBe('filled')
    expect(normalizeAppearanceSettings({ iconVariant: 'Line' }).iconVariant).toBe('line')
    expect(normalizeAppearanceSettings({ iconVariant: ' AUTO ' }).iconVariant).toBe('auto')
    expect(normalizeAppearanceSettings({ iconVariant: 'outline' }).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: '' }).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: null }).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: 42 }).iconVariant).toBe('default')
  })

  it('隐藏标题栏默认关闭，保留用户开启后的值并兼容 PascalCase', () => {
    expect(normalizeAppearanceSettings({}).hideTitleBar).toBe(false)
    expect(normalizeAppearanceSettings(undefined).hideTitleBar).toBe(false)
    expect(normalizeAppearanceSettings({ hideTitleBar: false }).hideTitleBar).toBe(false)
    expect(normalizeAppearanceSettings({ hideTitleBar: true }).hideTitleBar).toBe(true)
    expect(normalizeAppearanceSettings({ HideTitleBar: true }).hideTitleBar).toBe(true)
    expect(createDefaultUiSettings().appearance.hideTitleBar).toBe(false)
  })

  it('种子色接受三位或六位十六进制并统一为六位大写', () => {
    expect(normalizeAppearanceSettings({ seedColor: '#529ef1' }).seedColor).toBe('#529EF1')
    expect(normalizeAppearanceSettings({ seedColor: '5af' }).seedColor).toBe('#55AAFF')
    expect(normalizeAppearanceSettings({ seedColor: '#12345' }).seedColor).toBe('#529EF1')
    expect(normalizeAppearanceSettings({ seedColor: '#GGGGGG' }).seedColor).toBe('#529EF1')
  })

  it('启动模式只接受白名单，旧布尔字段迁移为管理员启动', () => {
    expect(normalizeAppBehaviorSettings({ startMode: 'skip-uac' }).startMode).toBe('skip-uac')
    expect(normalizeAppBehaviorSettings({ startMode: 'ujustu' }).startMode).toBe('normal')
    expect(normalizeAppBehaviorSettings({}).startMode).toBe('normal')
    expect(normalizeAppBehaviorSettings({ runAsAdministrator: true }).startMode).toBe('admin')
  })

  it('托盘隐藏后的配置界面释放策略只接受白名单并收敛自定义分钟数', () => {
    expect(normalizeAppBehaviorSettings({}).webViewRelease).toBe('immediate')
    expect(normalizeAppBehaviorSettings({ webViewRelease: 'never' }).webViewRelease).toBe('never')
    expect(normalizeAppBehaviorSettings({ webViewRelease: 'custom' }).webViewRelease).toBe('custom')
    expect(normalizeAppBehaviorSettings({ webViewRelease: 'tomorrow' }).webViewRelease).toBe('immediate')
    expect(normalizeAppBehaviorSettings({}).webViewReleaseMinutes).toBe(5)
    expect(normalizeAppBehaviorSettings({ webViewReleaseMinutes: 0 }).webViewReleaseMinutes).toBe(1)
    expect(normalizeAppBehaviorSettings({ webViewReleaseMinutes: 120 }).webViewReleaseMinutes).toBe(120)
    expect(normalizeAppBehaviorSettings({ webViewReleaseMinutes: 9999 }).webViewReleaseMinutes).toBe(1440)
  })

  it('排除项去除空白、忽略空项并按路径去重', () => {
    const result = normalizeExcludedApplications([
      { name: 'code.exe', path: ' C:\\Code\\Code.exe ' },
      { name: 'code.exe', path: 'c:\\code\\code.exe' },
      { name: '', path: '' }
    ])

    expect(result).toHaveLength(1)
    expect(result[0]).toMatchObject({ name: 'code', displayName: 'code', path: 'C:\\Code\\Code.exe' })
  })

  it('排除项按进程名归一化，扩展名和目录不参与身份比较', () => {
    const names = entries => normalizeExcludedApplications(entries).map(item => item.name)

    expect(names([{ name: 'C:\\Tools\\notepad.exe' }])).toEqual(['notepad'])
    expect(names([{ name: 'notepad.exe' }, { name: 'notepad' }])).toEqual(['notepad'])
    expect(isSameApplicationIdentity({ name: 'Code.EXE' }, { name: 'C:\\Code\\code' })).toBe(true)
    expect(isSameApplicationIdentity({ name: 'code.exe' }, { name: 'other.exe' })).toBe(false)
  })

  it('排除项缺少显示名时回退到名称', () => {
    expect(normalizeExcludedApplications([{ name: 'notepad' }])[0].displayName).toBe('notepad')
  })

  it('排除项两个开关缺省为禁用手势且不禁用边缘操作，显式 false 原样保留', () => {
    const defaults = normalizeExcludedApplications([{ name: 'notepad' }])[0]
    expect(defaults.disableGestures).toBe(true)
    expect(defaults.disableEdgeActions).toBe(false)

    const edgeOnly = normalizeExcludedApplications([
      { name: 'code', disableGestures: false, disableEdgeActions: true }
    ])[0]
    expect(edgeOnly.disableGestures).toBe(false)
    expect(edgeOnly.disableEdgeActions).toBe(true)

    const neither = normalizeExcludedApplications([
      { name: 'calc', disableGestures: false, disableEdgeActions: false }
    ])[0]
    expect(neither.disableGestures).toBe(false)
    expect(neither.disableEdgeActions).toBe(false)

    const both = normalizeExcludedApplications([{ name: 'term', disableGestures: true, disableEdgeActions: true }])[0]
    expect(both.disableGestures).toBe(true)
    expect(both.disableEdgeActions).toBe(true)
  })

  it('引导完成标记缺省为 false，并按布尔值归一化', () => {
    expect(normalizeOnboardingSettings(undefined)).toEqual({ welcomeCompleted: false })
    expect(normalizeOnboardingSettings({})).toEqual({ welcomeCompleted: false })
    expect(normalizeOnboardingSettings({ welcomeCompleted: true })).toEqual({ welcomeCompleted: true })
    expect(normalizeOnboardingSettings({ WelcomeCompleted: 1 })).toEqual({ welcomeCompleted: true })
  })
})

describe('边缘操作规范化', () => {
  it('滚轮操作保留方向并收敛步进值', () => {
    const action = normalizeEdgeAction({
      triggerType: 'wheel',
      location: 'left',
      wheelDirection: 'DOWN',
      action: { type: 'volume', operation: 'decrease', amount: 0 }
    })

    expect(action).toMatchObject({
      triggerType: 'wheel',
      location: 'left',
      wheelDirection: 'down',
      actionType: 'volume',
      volumeOperation: 'decrease',
      amount: 5
    })
  })

  it('所有边缘操作都保留程序动作，非法位置回退到首个默认位置', () => {
    const corner = normalizeEdgeAction({
      triggerType: 'corner',
      location: 'not-a-corner',
      action: { type: 'program', path: 'C:\\a.exe' }
    })
    const friction = normalizeEdgeAction({
      triggerType: 'friction',
      location: 'left',
      action: { type: 'program', path: 'C:\\b.exe' }
    })
    const wheel = normalizeEdgeAction({
      triggerType: 'wheel',
      location: 'right',
      wheelDirection: 'down',
      action: { type: 'program', path: 'C:\\c.exe' }
    })

    expect(corner).toMatchObject({
      actionType: 'program',
      location: 'top-left',
      programPath: 'C:\\a.exe'
    })
    expect(friction).toMatchObject({
      actionType: 'program',
      programPath: 'C:\\b.exe'
    })
    expect(wheel).toMatchObject({
      actionType: 'program',
      wheelDirection: 'down',
      programPath: 'C:\\c.exe'
    })
  })

  it('合并默认边缘操作并覆盖相同触发位置的配置', () => {
    const defaults = normalizeEdgeActions([])
    const merged = normalizeEdgeActions([
      { triggerType: 'corner', location: 'top-left', enabled: true, keysText: 'Alt + Tab' }
    ])

    expect(defaults).toHaveLength(28)
    expect(merged).toHaveLength(28)
    expect(merged.find(action => action.triggerType === 'corner' && action.location === 'top-left').keysText).toBe(
      'Alt + Tab'
    )
  })

  it('默认边缘动作只启用四角、右侧摩擦边与右侧/顶部边缘滚轮', () => {
    const defaults = normalizeEdgeActions([])
    const enabled = defaults
      .filter(action => action.enabled)
      .map(action => `${action.triggerType}:${action.location}:${action.wheelDirection}`)

    expect(enabled).toEqual([
      'corner:top-left:',
      'corner:top-right:',
      'corner:bottom-left:',
      'friction:right:',
      'wheel:right:up',
      'wheel:right:down',
      'wheel:top:up',
      'wheel:top:down'
    ])

    const find = (triggerType, location, wheelDirection = '') =>
      defaults.find(
        action =>
          action.triggerType === triggerType && action.location === location && action.wheelDirection === wheelDirection
      )

    expect(find('corner', 'top-left')).toMatchObject({ enabled: true, keysText: 'Win + Tab' })
    expect(find('corner', 'top-right')).toMatchObject({ enabled: true, keysText: 'Win + Tab' })
    expect(find('corner', 'bottom-left')).toMatchObject({ enabled: true, keysText: 'Win' })
    expect(find('corner', 'bottom-right')).toMatchObject({ enabled: false, keysText: 'Win + D' })
    expect(find('friction', 'left')).toMatchObject({ enabled: false, keysText: '', actionType: 'hotkey' })
    expect(find('friction', 'right')).toMatchObject({ enabled: true, keysText: 'Control + Shift + Escape' })
    expect(find('friction', 'top')).toMatchObject({ enabled: false, keysText: '', actionType: 'hotkey' })
    expect(find('friction', 'bottom')).toMatchObject({ enabled: false, keysText: '', actionType: 'hotkey' })

    for (const location of ['left', 'bottom']) {
      expect(find('wheel', location, 'up')).toMatchObject({ enabled: false, actionType: 'hotkey', keysText: '' })
      expect(find('wheel', location, 'down')).toMatchObject({ enabled: false, actionType: 'hotkey', keysText: '' })
    }

    expect(find('wheel', 'right', 'up')).toMatchObject({
      enabled: true,
      actionType: 'volume',
      volumeOperation: 'increase',
      amount: 2
    })
    expect(find('wheel', 'right', 'down')).toMatchObject({
      enabled: true,
      actionType: 'volume',
      volumeOperation: 'decrease',
      amount: 2
    })
    expect(find('wheel', 'top', 'up')).toMatchObject({
      enabled: true,
      actionType: 'brightness',
      brightnessOperation: 'increase',
      amount: 5
    })
    expect(find('wheel', 'top', 'down')).toMatchObject({
      enabled: true,
      actionType: 'brightness',
      brightnessOperation: 'decrease',
      amount: 5
    })

    for (const action of defaults.filter(item => item.triggerType === 'click')) {
      expect(action.enabled).toBe(false)
      expect(action.keysText).toBe('')
    }
  })

  it('边缘点击保留程序动作并区分左中右键', () => {
    const program = normalizeEdgeAction({
      triggerType: 'click',
      location: 'right',
      mouseButton: 'LEFT',
      actionName: ' 截图 ',
      action: { type: 'program', path: 'C:\\a.exe', arguments: ['--flag'] }
    })
    const middle = normalizeEdgeAction({ triggerType: 'click', location: 'right', mouseButton: 'middle' })

    expect(program).toMatchObject({
      triggerType: 'click',
      location: 'right',
      mouseButton: 'left',
      actionName: '截图',
      actionType: 'program',
      programPath: 'C:\\a.exe',
      programArguments: ['--flag']
    })
    expect(middle.mouseButton).toBe('middle')
  })

  it('边缘点击感应宽度收敛到 1–16', () => {
    expect(normalizeAppBehaviorSettings({ edgeClickThickness: 0 }).edgeClickThickness).toBe(1)
    expect(normalizeAppBehaviorSettings({ edgeClickThickness: 9 }).edgeClickThickness).toBe(9)
    expect(normalizeAppBehaviorSettings({ edgeClickThickness: 40 }).edgeClickThickness).toBe(16)
  })

  it('边缘点击提示支持跟随全局、始终显示和不显示三态', () => {
    expect(normalizeEdgeAction({ hintEnabled: null }).hintEnabled).toBeNull()
    expect(normalizeEdgeAction({ hintEnabled: true }).hintEnabled).toBe(true)
    expect(normalizeEdgeAction({ hintEnabled: false }).hintEnabled).toBe(false)
    expect(normalizeEdgeAction({}).hintEnabled).toBeNull()
  })

  it('边缘点击全局提示开关默认开启', () => {
    expect(normalizeAppBehaviorSettings({}).edgeClickHintEnabled).toBe(true)
    expect(normalizeAppBehaviorSettings({ edgeClickHintEnabled: false }).edgeClickHintEnabled).toBe(false)
  })

  it('边缘滚动全局提示开关默认开启', () => {
    expect(normalizeAppBehaviorSettings({}).edgeScrollHintEnabled).toBe(true)
    expect(normalizeAppBehaviorSettings({ edgeScrollHintEnabled: false }).edgeScrollHintEnabled).toBe(false)
  })
})

describe('wheel modifier normalizers', () => {
  it('滚轮修饰只接受 up/down，空值表示仅方向手势', () => {
    expect(normalizeWheelModifier(' DOWN ')).toBe('down')
    expect(normalizeWheelModifier('up')).toBe('up')
    expect(normalizeWheelModifier('sideways')).toBe('')
    expect(normalizeWheelModifier(undefined)).toBe('')
  })

  it('触发方式未知时回退为连续执行', () => {
    expect(normalizeWheelTrigger('ONCE')).toBe('once')
    expect(normalizeWheelTrigger('repeat')).toBe('repeat')
    expect(normalizeWheelTrigger(undefined)).toBe('repeat')
  })
})

describe('normalizeSidebarSettings', () => {
  it('把侧栏唤醒距离收敛到 4-80 像素，缺失时使用默认值', () => {
    expect(normalizeSidebarSettings({ revealDistance: 1 }).revealDistance).toBe(4)
    expect(normalizeSidebarSettings({ revealDistance: 999 }).revealDistance).toBe(80)
    expect(normalizeSidebarSettings({}).revealDistance).toBe(24)
    expect(normalizeSidebarSettings({ collapsed: true }).collapsed).toBe(true)
  })
})

describe('normalizeActions', () => {
  it('解析宿主下发的动作库并保留 id 和名称', () => {
    const actions = normalizeActions([
      {
        id: ' act_1 ',
        name: ' 任务视图 ',
        type: 'hotkey',
        keys: ['Win', 'Tab'],
        operation: '',
        amount: 5,
        path: '',
        arguments: []
      }
    ])

    expect(actions).toEqual([
      {
        id: 'act_1',
        name: '任务视图',
        actionType: 'hotkey',
        keysText: 'Win + Tab',
        windowOperation: 'toggle-maximize',
        volumeOperation: 'increase',
        brightnessOperation: 'increase',
        amount: 5,
        programPath: '',
        programName: '',
        programIcon: '',
        programMissing: false,
        programArguments: [],
        extensionId: '',
        extensionActionId: ''
      }
    ])
  })

  it('丢弃缺少 id 的条目和重复 id', () => {
    const actions = normalizeActions([
      { id: '', name: '无 id' },
      { id: 'act_1', name: '第一个' },
      { id: 'act_1', name: '重复' }
    ])

    expect(actions).toHaveLength(1)
    expect(actions[0].name).toBe('第一个')
  })
})

describe('normalizeEdgeAction actionId', () => {
  it('保留边缘操作对动作库的引用', () => {
    const normalized = normalizeEdgeAction({
      triggerType: 'corner',
      location: 'top-left',
      actionId: ' act_1 ',
      action: { type: 'hotkey', keys: ['Win'] }
    })

    expect(normalized.actionId).toBe('act_1')
  })
})
