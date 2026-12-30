import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { useOverlayAppearanceEditor } from './useOverlayAppearanceEditor'
import { createEditorStub } from './useOverlayAppearanceEditor.testSupport'

describe('useOverlayAppearanceEditor：预览与字段影响', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.clearAllTimers()
    vi.useRealTimers()
  })

  it('三项参数修改各自实时影响自己的预览，不串到其它对象', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')

    const initialWidth = controller.activeOsdPreviewStyle.value['--osd-width']
    const initialHeight = controller.activeOsdPreviewStyle.value['--osd-height']
    controller.draft.volume.autoWidth = false
    controller.draft.volume.width = 380
    controller.draft.volume.heightPercent = 150
    controller.draft.volume.backgroundOpacity = 35
    controller.draft.volume.appearanceTheme = 'classic'
    controller.draft.volume.backgroundColor = '#112233'
    const defaultTrackTop = controller.activeOsdPreviewStyle.value['--osd-track-top']
    const defaultNumberSize = controller.activeOsdPreviewStyle.value['--osd-number-size']
    const defaultIconSize = controller.activeOsdPreviewStyle.value['--osd-icon-size']
    const defaultShadowSpread = controller.activeOsdPreviewStyle.value['--osd-shadow-spread']
    controller.draft.volume.classicRowGap = 0
    controller.draft.volume.textScale = 200
    controller.draft.volume.iconScale = 25
    controller.draft.volume.shadowSpread = 24
    controller.draft.volume.shadowBlur = 40

    const volumeStyle = controller.activeOsdPreviewStyle.value
    expect(volumeStyle['--osd-width']).not.toBe(initialWidth)
    expect(volumeStyle['--osd-height']).not.toBe(initialHeight)
    expect(volumeStyle['--osd-background']).toBe('rgba(17, 34, 51, 0.35)')
    expect(volumeStyle['--osd-track-top']).not.toBe(defaultTrackTop)
    expect(volumeStyle['--osd-number-size']).not.toBe(defaultNumberSize)
    expect(volumeStyle['--osd-icon-size']).not.toBe(defaultIconSize)
    expect(volumeStyle['--osd-shadow-spread']).not.toBe(defaultShadowSpread)
    // 手动宽度 380 / 高度 150% 时预览单位收敛为 250/260。
    expect(volumeStyle['--osd-shadow-blur']).toBe(`${Math.round(((40 * 250) / 260) * 100) / 100}px`)
    expect(volumeStyle['--osd-accent']).toBe('#64C8FF')

    // 默认共享开启：亮度沿用音量配置（包括宽度、背景与阴影），仅保留自身黄色强调色，且编辑器控件锁定。
    controller.selectTarget('brightness')
    expect(controller.brightnessShared.value).toBe(true)
    expect(controller.brightnessLocked.value).toBe(true)
    controller.selectAppearanceTheme('expressive')
    const brightnessStyle = controller.activeOsdPreviewStyle.value
    expect(brightnessStyle['--osd-accent']).toBe('#FFC828')
    expect(brightnessStyle['--osd-width']).toBe(volumeStyle['--osd-width'])
    expect(brightnessStyle['--osd-background']).toBe(volumeStyle['--osd-background'])
    expect(brightnessStyle['--osd-shadow-spread']).toBe(volumeStyle['--osd-shadow-spread'])
    expect(controller.draft.brightness.appearanceTheme).toBe('follow')

    // 关闭共享后亮度恢复独立配置，可单独编辑造型与宽度。
    controller.draft.shareConfig = false
    expect(controller.brightnessLocked.value).toBe(false)
    const independentStyle = controller.activeOsdPreviewStyle.value
    expect(independentStyle['--osd-width']).not.toBe(volumeStyle['--osd-width'])
    // 独立配置默认跟随界面主题（使用主题三级色），切到显式造型后回到亮度自身黄色。
    controller.selectAppearanceTheme('classic')
    const classicBrightnessStyle = controller.activeOsdPreviewStyle.value
    expect(classicBrightnessStyle['--osd-accent']).toBe('#FFC828')
    controller.selectAppearanceTheme('expressive')
    expect(controller.draft.brightness.appearanceTheme).toBe('expressive')
    expect(controller.activeOsdPreviewStyle.value['--osd-width']).not.toBe(classicBrightnessStyle['--osd-width'])

    controller.selectTarget('gestureHint')
    controller.draft.gestureHint.appearanceTheme = 'fluent'
    controller.draft.gestureHint.textColor = '#ABCDEF'
    controller.draft.gestureHint.fontSize = 32
    expect(controller.gestureHintPreviewStyle.value['--hint-font-size']).toBe('32px')
    expect(controller.gestureHintPreviewStyle.value['--hint-color']).toBe('#ABCDEF')
  })

  it('手势提示预览随高度百分比、左右内边距与圆角跟随开关实时变化', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('gestureHint')

    const initial = controller.gestureHintPreviewStyle.value
    controller.draft.gestureHint.heightPercent = 25
    controller.draft.gestureHint.horizontalPadding = 44
    controller.draft.gestureHint.cornerRadiusFollowPreset = false
    controller.draft.gestureHint.cornerRadius = 0
    const custom = controller.gestureHintPreviewStyle.value
    expect(custom['--hint-min-height']).not.toBe(initial['--hint-min-height'])
    expect(custom['--hint-padding-x']).toBe('44px')
    expect(custom['--hint-radius']).toBe('0px')

    controller.draft.gestureHint.cornerRadiusFollowPreset = true
    controller.draft.gestureHint.appearanceTheme = 'classic'
    expect(controller.gestureHintPreviewStyle.value['--hint-radius']).toBe('16px')
  })

  it('重置仅重置当前对象的编辑字段（含圆角跟随开关），不影响其它对象、总开关与偏移', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')
    controller.draft.volume.backgroundColor = '#010203'
    controller.draft.volume.classicRowGap = 10
    controller.draft.volume.textScale = 120
    controller.draft.volume.iconScale = 80
    controller.draft.volume.shadowSpread = 24
    controller.draft.volume.shadowOpacity = 70
    controller.draft.volume.cornerRadiusFollowPreset = false
    controller.draft.volume.cornerRadius = 12
    controller.draft.volume.offsetX = 120
    controller.draft.brightness.textColor = '#040506'
    controller.draft.gestureHint.textColor = '#070809'

    controller.requestReset()
    expect(controller.resetConfirmOpen.value).toBe(true)
    controller.cancelReset()
    expect(controller.resetConfirmOpen.value).toBe(false)
    expect(controller.draft.volume.backgroundColor).toBe('#010203')

    controller.requestReset()
    controller.confirmReset()

    expect(controller.resetConfirmOpen.value).toBe(false)
    expect(controller.draft.volume.backgroundColor).toBe(DEFAULT_UI_SETTINGS.levelOsd.volume.backgroundColor)
    expect(controller.draft.volume.classicRowGap).toBe(24)
    expect(controller.draft.volume.textScale).toBe(100)
    expect(controller.draft.volume.iconScale).toBe(100)
    expect(controller.draft.volume.shadowSpread).toBe(0)
    expect(controller.draft.volume.shadowOpacity).toBe(20)
    expect(controller.draft.volume.cornerRadiusFollowPreset).toBe(true)
    expect(controller.draft.volume.cornerRadius).toBe(20)
    expect(controller.draft.volume.offsetX).toBe(120)
    expect(controller.draft.brightness.textColor).toBe('#040506')
    expect(controller.draft.gestureHint.textColor).toBe('#070809')

    controller.selectTarget('brightness')
    controller.draft.brightness.accentColor = '#123456'
    controller.requestReset()
    controller.confirmReset()
    expect(controller.draft.brightness.accentColor).toBe('#FFC828')
    expect(controller.draft.volume.offsetX).toBe(120)

    controller.selectTarget('gestureHint')
    controller.draft.gestureHint.horizontalPadding = 40
    controller.draft.gestureHint.cornerRadiusFollowPreset = false
    controller.draft.gestureHint.cornerRadius = 4
    controller.requestReset()
    controller.confirmReset()
    expect(controller.draft.gestureHint.horizontalPadding).toBe(20)
    expect(controller.draft.gestureHint.cornerRadiusFollowPreset).toBe(true)
    expect(controller.draft.gestureHint.cornerRadius).toBe(16)
  })

  it('OSD 宽度自适应与高度百分比实时影响各自预览，重置恢复 autoWidth=true、heightPercent=100 与默认宽度', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')

    const initialStyle = controller.activeOsdPreviewStyle.value
    // 手动宽度切换：宽度预览改变，但高度百分比保持 100% 不变。
    controller.draft.volume.width = 400
    controller.draft.volume.autoWidth = false
    const manualStyle = controller.activeOsdPreviewStyle.value
    expect(manualStyle['--osd-width']).not.toBe(initialStyle['--osd-width'])
    expect(manualStyle['--osd-width']).toBe('250px')
    // 高度百分比仍为 100%，预览高度按宽度 400 缩放为 75px（宽高各自独立计算）。
    expect(manualStyle['--osd-height']).toBe('75px')

    // 高度百分比 150%：高度实时变化，宽度仍保持手动值对应缩放。
    controller.draft.volume.heightPercent = 150
    const scaledStyle = controller.activeOsdPreviewStyle.value
    expect(scaledStyle['--osd-height']).not.toBe(manualStyle['--osd-height'])
    expect(scaledStyle['--osd-height']).toBe('112.5px')
    expect(scaledStyle['--osd-width']).toBe(manualStyle['--osd-width'])

    // 切回自适应宽度：忽略手动宽度，使用当前造型预设宽度，高度按当前百分比独立计算。
    controller.draft.volume.autoWidth = true
    const autoStyle = controller.activeOsdPreviewStyle.value
    expect(autoStyle['--osd-width']).toBe('223.6px')
    expect(autoStyle['--osd-height']).toBe('154.8px')
    expect(autoStyle['--osd-height']).not.toBe(initialStyle['--osd-height'])
    expect(autoStyle['--osd-width']).not.toBe(manualStyle['--osd-width'])

    // 高度恢复自适应（100%）不会改动宽度自适应开关与宽度值。
    controller.draft.volume.heightPercent = 100
    expect(controller.activeOsdPreviewStyle.value['--osd-height']).toBe(initialStyle['--osd-height'])
    expect(controller.draft.volume.autoWidth).toBe(true)

    controller.draft.volume.width = 320
    controller.draft.volume.autoWidth = false
    controller.draft.volume.heightPercent = 180
    controller.requestReset()
    controller.confirmReset()
    expect(controller.draft.volume.autoWidth).toBe(true)
    expect(controller.draft.volume.heightPercent).toBe(100)
    expect(controller.draft.volume.width).toBe(DEFAULT_UI_SETTINGS.levelOsd.volume.width)
    expect(controller.draft.volume).not.toHaveProperty('height')
    expect(controller.draft.volume).not.toHaveProperty('autoSize')
  })

  it('旧配置打开编辑器时按 autoSize 推断 autoWidth，并以 100% 高度保存新字段', () => {
    const editor = createEditorStub()
    editor.state.uiSettings.levelOsd.volume = {
      ...editor.state.uiSettings.levelOsd.volume,
      autoWidth: undefined,
      autoSize: false,
      height: 260
    }
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')
    expect(controller.draft.volume.autoWidth).toBe(false)
    expect(controller.draft.volume.heightPercent).toBe(100)
    expect(controller.draft.volume).not.toHaveProperty('height')

    controller.draft.volume.autoWidth = true
    controller.draft.volume.width = 300
    const next = controller.save()
    expect(next.levelOsd.volume.autoWidth).toBe(true)
    expect(next.levelOsd.volume.heightPercent).toBe(100)
    expect(next.levelOsd.volume.width).toBe(300)
    expect(next.levelOsd.volume).not.toHaveProperty('height')
    expect(next.levelOsd.volume).not.toHaveProperty('autoSize')
  })

  it('显式 save 立即提交三份草稿并保留其它设置，不产生额外防抖保存', () => {
    const editor = createEditorStub()
    editor.state.uiSettings.appearance.uiStyle = 'expressive'
    editor.state.uiSettings.sidebar.collapsed = false
    editor.state.uiSettings.levelOsd.enabled = false
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')

    controller.draft.volume.autoWidth = false
    controller.draft.volume.width = 360
    controller.draft.volume.heightPercent = 140
    controller.draft.volume.appearanceTheme = 'classic'
    controller.draft.shareConfig = false
    controller.selectTarget('brightness')
    controller.selectAppearanceTheme('minimal')
    controller.draft.brightness.accentColor = '#AABBCC'
    controller.selectTarget('gestureHint')
    controller.selectAppearanceTheme('minimal')
    controller.draft.gestureHint.fontSize = 30
    controller.draft.gestureHint.showGesturePath = false
    controller.draft.gestureHint.horizontalPadding = 28

    const next = controller.save()

    expect(editor.saved).toHaveLength(1)
    expect(next.levelOsd.enabled).toBe(false)
    expect(next.levelOsd.volume.width).toBe(360)
    expect(next.levelOsd.volume.autoWidth).toBe(false)
    expect(next.levelOsd.volume.heightPercent).toBe(140)
    expect(next.levelOsd.shareConfig).toBe(false)
    expect(next.levelOsd.volume.appearanceTheme).toBe('classic')
    expect(next.levelOsd.brightness.appearanceTheme).toBe('minimal')
    expect(next.levelOsd.brightness.accentColor).toBe('#AABBCC')
    expect(next.gestureHint.fontSize).toBe(30)
    expect(next.gestureHint.showGesturePath).toBe(false)
    expect(next.gestureHint.horizontalPadding).toBe(28)
    expect(next.gestureHint.appearanceTheme).toBe('minimal')
    expect(next.appearance.uiStyle).toBe('expressive')
    expect(next.sidebar.collapsed).toBe(false)
    expect(editor.state.uiSettings.levelOsd.volume.width).toBe(360)

    vi.advanceTimersByTime(1000)
    expect(editor.saved).toHaveLength(1)
  })

  it('提供三项测试预览入口', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')
    editor.previewLevelOsd('volume')
    editor.previewLevelOsd('brightness')
    editor.previewGestureHint()
    expect(editor.previewedOsd).toEqual(['volume', 'brightness'])
    expect(editor.previewHintCount).toBe(1)
  })
})
