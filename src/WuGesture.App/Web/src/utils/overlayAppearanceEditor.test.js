import { describe, expect, it } from 'vitest'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { createDefaultUiSettings, normalizeUiSettings } from './normalizers'
import {
  OVERLAY_EDITOR_RESET_FIELDS,
  OVERLAY_EDITOR_TARGETS,
  applyOverlayEditorSave,
  createOverlayEditorDraft,
  getOverlayStyleLabel,
  normalizeOverlayEditorTarget,
  resetOverlayEditorTarget,
  resolveOverlayEditorSupport,
  resolveOverlayOsdEffectiveHeight,
  setOverlayOsdAutoHeight,
  setOverlayOsdAutoWidth
} from './overlayAppearanceEditor'

describe('全屏外观编辑器纯逻辑', () => {
  it('归一化编辑对象，支持音量/亮度/手势提示三项，非法值回落到音量提示', () => {
    expect(normalizeOverlayEditorTarget('volume')).toBe(OVERLAY_EDITOR_TARGETS.volume)
    expect(normalizeOverlayEditorTarget('brightness')).toBe(OVERLAY_EDITOR_TARGETS.brightness)
    expect(normalizeOverlayEditorTarget('gestureHint')).toBe(OVERLAY_EDITOR_TARGETS.gestureHint)
    expect(normalizeOverlayEditorTarget('levelOsd')).toBe(OVERLAY_EDITOR_TARGETS.volume)
    expect(normalizeOverlayEditorTarget(undefined)).toBe(OVERLAY_EDITOR_TARGETS.volume)
  })

  it('打开时复制音量/亮度/手势提示三份独立配置块，不共享引用', () => {
    const settings = createDefaultUiSettings()
    settings.levelOsd.volume.width = 300
    settings.levelOsd.brightness.accentColor = '#112233'
    settings.gestureHint.fontSize = 26
    const draft = createOverlayEditorDraft(settings)

    expect(draft.volume.width).toBe(300)
    expect(draft.brightness.accentColor).toBe('#112233')
    expect(draft.gestureHint.fontSize).toBe(26)

    draft.volume.width = 360
    draft.brightness.accentColor = '#445566'
    draft.gestureHint.fontSize = 32
    expect(settings.levelOsd.volume.width).toBe(300)
    expect(settings.levelOsd.brightness.accentColor).toBe('#112233')
    expect(settings.gestureHint.fontSize).toBe(26)
  })

  it('保存时合并两个 OSD 卡片与手势提示，保留 enabled 及其它 uiSettings', () => {
    const settings = createDefaultUiSettings()
    settings.appearance.uiStyle = 'expressive'
    settings.appearance.iconVariant = 'filled'
    settings.sidebar.collapsed = false
    settings.mouseTrail.activeColor = '#112233'
    settings.levelOsd.enabled = false

    const draft = createOverlayEditorDraft(settings)
    draft.volume.appearanceTheme = 'classic'
    draft.volume.backgroundColor = '#010203'
    draft.volume.width = 9999
    draft.brightness.width = 320
    draft.brightness.accentColor = '#ABCDEF'
    draft.gestureHint.fontSize = 30

    const next = applyOverlayEditorSave(settings, draft)

    expect(next.appearance.uiStyle).toBe('expressive')
    expect(next.appearance.iconVariant).toBe('filled')
    expect(next.sidebar.collapsed).toBe(false)
    expect(next.mouseTrail.activeColor).toBe('#112233')
    expect(next.levelOsd.enabled).toBe(false)
    expect(next.levelOsd.volume.appearanceTheme).toBe('classic')
    expect(next.levelOsd.volume.backgroundColor).toBe('#010203')
    expect(next.levelOsd.volume.width).toBeLessThanOrEqual(480)
    expect(next.levelOsd.brightness.width).toBe(320)
    expect(next.levelOsd.brightness.accentColor).toBe('#ABCDEF')
    expect(next.gestureHint.fontSize).toBe(30)
  })

  it('重置仅恢复当前对象的外观/内容参数（含宽度自适应与高度百分比），不影响其它对象、总开关与偏移', () => {
    const draft = createOverlayEditorDraft(createDefaultUiSettings())

    Object.assign(draft.volume, {
      backgroundColor: '#010203',
      width: 320,
      heightPercent: 180,
      autoWidth: false,
      accentColor: '#123456',
      cornerRadius: 12,
      cornerRadiusFollowPreset: false,
      displayDurationMs: 900,
      classicRowGap: 10,
      textScale: 120,
      iconScale: 80,
      shadowSpread: 8,
      shadowBlur: 40,
      shadowOpacity: 55,
      shadowOffsetX: -6,
      shadowOffsetY: 12,
      shadowColor: '#112233',
      hideIcon: true,
      hideText: true,
      appearanceTheme: 'classic',
      offsetX: 120,
      offsetY: -60
    })
    Object.assign(draft.brightness, {
      backgroundColor: '#111111',
      width: 280,
      heightPercent: 65,
      autoWidth: false,
      accentColor: '#222222'
    })
    Object.assign(draft.gestureHint, {
      textColor: '#abcdef',
      fontSize: 30,
      showGesturePath: false,
      easterEggEnabled: false,
      easterEggSoundEnabled: true,
      appearanceTheme: 'fluent',
      horizontalPadding: 48,
      heightPercent: 18,
      cornerRadius: 6,
      cornerRadiusFollowPreset: false,
      offsetX: 44
    })

    resetOverlayEditorTarget(draft, 'volume')

    expect(draft.volume.backgroundColor).toBe(DEFAULT_UI_SETTINGS.levelOsd.volume.backgroundColor)
    expect(draft.volume.width).toBe(DEFAULT_UI_SETTINGS.levelOsd.volume.width)
    expect(draft.volume.autoWidth).toBe(true)
    expect(draft.volume.heightPercent).toBe(100)
    expect(draft.volume).not.toHaveProperty('height')
    expect(draft.volume).not.toHaveProperty('autoSize')
    expect(draft.volume.accentColor).toBe(DEFAULT_UI_SETTINGS.levelOsd.volume.accentColor)
    expect(draft.volume.cornerRadiusFollowPreset).toBe(true)
    expect(draft.volume.cornerRadius).toBe(20)
    expect(draft.volume.classicRowGap).toBe(24)
    expect(draft.volume.textScale).toBe(100)
    expect(draft.volume.iconScale).toBe(100)
    expect(draft.volume.shadowSpread).toBe(0)
    expect(draft.volume.shadowBlur).toBe(29)
    expect(draft.volume.shadowOpacity).toBe(20)
    expect(draft.volume.shadowOffsetX).toBe(0)
    expect(draft.volume.shadowOffsetY).toBe(7)
    expect(draft.volume.shadowColor).toBe('#64646F')
    expect(draft.volume.hideIcon).toBe(false)
    expect(draft.volume.hideText).toBe(false)
    expect(draft.volume.displayDurationMs).toBe(300)
    expect(draft.volume.appearanceTheme).toBe('follow')
    // 当前对象的位置偏移不属于编辑器重置范围。
    expect(draft.volume.offsetX).toBe(120)
    expect(draft.volume.offsetY).toBe(-60)
    // 亮度与手势提示不受影响。
    expect(draft.brightness.backgroundColor).toBe('#111111')
    expect(draft.brightness.width).toBe(280)
    expect(draft.brightness.accentColor).toBe('#222222')
    expect(draft.gestureHint.textColor).toBe('#abcdef')
    expect(draft.gestureHint.offsetX).toBe(44)

    resetOverlayEditorTarget(draft, 'brightness')
    expect(draft.brightness.backgroundColor).toBe(DEFAULT_UI_SETTINGS.levelOsd.brightness.backgroundColor)
    expect(draft.brightness.accentColor).toBe('#FFC828')
    expect(draft.brightness.autoWidth).toBe(true)
    expect(draft.brightness.heightPercent).toBe(100)
    expect(draft.volume.offsetX).toBe(120)

    resetOverlayEditorTarget(draft, 'gestureHint')
    expect(draft.gestureHint.textColor).toBe(DEFAULT_UI_SETTINGS.gestureHint.textColor)
    expect(draft.gestureHint.fontSize).toBe(DEFAULT_UI_SETTINGS.gestureHint.fontSize)
    expect(draft.gestureHint.showGesturePath).toBe(true)
    expect(draft.gestureHint.horizontalPadding).toBe(20)
    expect(draft.gestureHint.heightPercent).toBe(5)
    expect(draft.gestureHint.cornerRadiusFollowPreset).toBe(true)
    expect(draft.gestureHint.cornerRadius).toBe(16)
    expect(draft.gestureHint.appearanceTheme).toBe('follow')
    expect(draft.gestureHint.offsetX).toBe(44)
    // 彩蛋开关与彩蛋音效属于设置页行为开关，不属于外观重置范围。
    expect(draft.gestureHint.easterEggEnabled).toBe(false)
    expect(draft.gestureHint.easterEggSoundEnabled).toBe(true)
  })

  it('草稿与保存读写 shareConfig，默认开启且关闭状态可保留', () => {
    const settings = createDefaultUiSettings()
    const defaults = createOverlayEditorDraft(settings)
    expect(defaults.shareConfig).toBe(true)

    settings.levelOsd.shareConfig = false
    const independent = createOverlayEditorDraft(settings)
    expect(independent.shareConfig).toBe(false)

    const next = applyOverlayEditorSave(settings, {
      ...independent,
      shareConfig: true,
      volume: { ...independent.volume, shadowBlur: 12 }
    })
    expect(next.levelOsd.shareConfig).toBe(true)
    expect(next.levelOsd.volume.shadowBlur).toBe(12)
  })

  it('外观编辑器草稿与保存保留彩蛋开关与彩蛋音效，不把它们当外观字段重置', () => {
    const settings = createDefaultUiSettings()
    settings.gestureHint.easterEggEnabled = false
    settings.gestureHint.easterEggSoundEnabled = true

    const draft = createOverlayEditorDraft(settings)
    expect(draft.gestureHint.easterEggEnabled).toBe(false)
    expect(draft.gestureHint.easterEggSoundEnabled).toBe(true)

    draft.gestureHint.fontSize = 30
    resetOverlayEditorTarget(draft, 'gestureHint')
    expect(draft.gestureHint.easterEggEnabled).toBe(false)
    expect(draft.gestureHint.easterEggSoundEnabled).toBe(true)

    const next = applyOverlayEditorSave(settings, draft)
    expect(next.gestureHint.easterEggEnabled).toBe(false)
    expect(next.gestureHint.easterEggSoundEnabled).toBe(true)
    expect(next.gestureHint.fontSize).toBe(DEFAULT_UI_SETTINGS.gestureHint.fontSize)
  })

  it('按对象与造型解析支持的颜色/路径/行间距参数组', () => {
    const followVolume = resolveOverlayEditorSupport('volume', 'follow', 'expressive')
    expect(followVolume.style).toBe('expressive')
    expect(followVolume.isOsd).toBe(true)
    expect(followVolume.followsTheme).toBe(true)
    expect(followVolume.usesPaletteColors).toBe(true)
    expect(followVolume.supportsCustomColors).toBe(false)
    expect(followVolume.supportsClassicRowGap).toBe(false)

    const classicVolume = resolveOverlayEditorSupport('volume', 'classic', 'default')
    expect(classicVolume.style).toBe('classic')
    expect(classicVolume.usesPaletteColors).toBe(false)
    expect(classicVolume.supportsCustomColors).toBe(true)
    expect(classicVolume.supportsClassicRowGap).toBe(true)
    expect(classicVolume.groups.find(group => group.id === 'layout')?.classicRowGap).toBe(true)

    const classicBrightness = resolveOverlayEditorSupport('brightness', 'follow', 'default')
    expect(classicBrightness.isOsd).toBe(true)
    expect(classicBrightness.style).toBe('classic')
    expect(classicBrightness.supportsClassicRowGap).toBe(true)

    const fluentBrightness = resolveOverlayEditorSupport('brightness', 'fluent', 'default')
    expect(fluentBrightness.style).toBe('fluent')
    expect(fluentBrightness.usesPaletteColors).toBe(false)
    expect(fluentBrightness.supportsCustomColors).toBe(true)
    expect(fluentBrightness.supportsClassicRowGap).toBe(false)

    const minimalHint = resolveOverlayEditorSupport('gestureHint', 'minimal', 'default')
    expect(minimalHint.isOsd).toBe(false)
    expect(minimalHint.supportsCustomColors).toBe(true)
    expect(minimalHint.supportsGesturePath).toBe(false)
    expect(minimalHint.supportsClassicRowGap).toBe(false)

    const classicHint = resolveOverlayEditorSupport('gestureHint', 'classic', 'default')
    expect(classicHint.supportsClassicRowGap).toBe(false)
    expect(classicHint.supportsGesturePath).toBe(true)

    const segmentedVolume = resolveOverlayEditorSupport('volume', 'segmented', 'default')
    expect(segmentedVolume.style).toBe('segmented')
    expect(segmentedVolume.isOsd).toBe(true)
    expect(segmentedVolume.supportsClassicRowGap).toBe(false)
    expect(segmentedVolume.usesPaletteColors).toBe(false)

    const ringBrightness = resolveOverlayEditorSupport('brightness', 'ring', 'default')
    expect(ringBrightness.style).toBe('ring')
    expect(ringBrightness.isOsd).toBe(true)

    // 极简分段与环形进度仅用于 OSD，手势提示回退经典造型与经典支持度。
    for (const theme of ['segmented', 'ring']) {
      const hint = resolveOverlayEditorSupport('gestureHint', theme, 'default')
      expect(hint.style).toBe('classic')
      expect(hint.supportsGesturePath).toBe(true)
    }
  })

  it('重置字段清单移除旧高度/autoSize，纳入 autoWidth/heightPercent 与圆角跟随开关', () => {
    expect(OVERLAY_EDITOR_RESET_FIELDS.gestureHint).not.toContain('widthPercent')
    expect(OVERLAY_EDITOR_RESET_FIELDS.gestureHint).not.toContain('autoWidth')
    expect(OVERLAY_EDITOR_RESET_FIELDS.gestureHint).not.toContain('easterEggEnabled')
    expect(OVERLAY_EDITOR_RESET_FIELDS.gestureHint).not.toContain('easterEggSoundEnabled')
    expect(OVERLAY_EDITOR_RESET_FIELDS.gestureHint).toEqual(
      expect.arrayContaining(['horizontalPadding', 'heightPercent', 'cornerRadius', 'cornerRadiusFollowPreset'])
    )
    for (const key of ['volume', 'brightness']) {
      const fields = OVERLAY_EDITOR_RESET_FIELDS[key]
      expect(fields).not.toContain('height')
      expect(fields).not.toContain('autoSize')
      expect(fields).toEqual(
        expect.arrayContaining(['width', 'autoWidth', 'heightPercent', 'cornerRadius', 'cornerRadiusFollowPreset'])
      )
    }
  })

  it('自适应宽度/高度按钮逻辑与有效高度换算', () => {
    const card = { autoWidth: false, width: 300, heightPercent: 150 }
    expect(setOverlayOsdAutoWidth(card, true)).toBe(true)
    expect(card.autoWidth).toBe(true)
    // 幂等：已自适应时再次点击仍为自适应，且不改动手动宽度与高度百分比。
    expect(setOverlayOsdAutoWidth(card)).toBe(true)
    expect(card.autoWidth).toBe(true)
    expect(card.width).toBe(300)
    expect(card.heightPercent).toBe(150)

    expect(setOverlayOsdAutoHeight(card)).toBe(true)
    expect(card.heightPercent).toBe(DEFAULT_UI_SETTINGS.levelOsd.volume.heightPercent)
    expect(card.autoWidth).toBe(true)

    // 拖动宽度滑杆会切回手动宽度，高度保持独立。
    expect(setOverlayOsdAutoWidth(card, false)).toBe(true)
    expect(card.autoWidth).toBe(false)
    expect(card.heightPercent).toBe(100)
    expect(setOverlayOsdAutoWidth(null)).toBe(false)
    expect(setOverlayOsdAutoHeight(undefined)).toBe(false)

    expect(resolveOverlayOsdEffectiveHeight(120, 50)).toBe(60)
    expect(resolveOverlayOsdEffectiveHeight(120, 100)).toBe(120)
    expect(resolveOverlayOsdEffectiveHeight(120, 150)).toBe(180)
    expect(resolveOverlayOsdEffectiveHeight(120, 200)).toBe(240)
    expect(resolveOverlayOsdEffectiveHeight(120, 10)).toBe(60)
    expect(resolveOverlayOsdEffectiveHeight(120, 999)).toBe(240)
    expect(resolveOverlayOsdEffectiveHeight(120, undefined)).toBe(120)
  })

  it('提供设置页与编辑器共用的造型文案', () => {
    expect(getOverlayStyleLabel('volume', 'classic')).toBe('MD3 经典横向卡')
    expect(getOverlayStyleLabel('brightness', 'expressive')).toBe('Expressive 圆润卡')
    expect(getOverlayStyleLabel('volume', 'fluent')).toBe('Fluent 轻量横排卡')
    expect(getOverlayStyleLabel('volume', 'segmented')).toBe('极简分段')
    expect(getOverlayStyleLabel('brightness', 'ring')).toBe('环形进度')
    expect(getOverlayStyleLabel('brightness', 'minimal')).toBe('极简胶囊')
    expect(getOverlayStyleLabel('gestureHint', 'classic')).toBe('MD3 经典轻量卡')
    expect(getOverlayStyleLabel('gestureHint', 'expressive')).toBe('Expressive 圆角卡')
    expect(getOverlayStyleLabel('gestureHint', 'fluent')).toBe('Fluent 轻量卡片')
    expect(getOverlayStyleLabel('gestureHint', 'minimal')).toBe('极简胶囊')
    // 极简分段与环形进度仅用于 OSD，手势提示标签回退经典造型。
    expect(getOverlayStyleLabel('gestureHint', 'segmented')).toBe('MD3 经典轻量卡')
    expect(getOverlayStyleLabel('gestureHint', 'ring')).toBe('MD3 经典轻量卡')
    expect(normalizeUiSettings(createDefaultUiSettings()).levelOsd.volume.appearanceTheme).toBe('follow')
  })
})
