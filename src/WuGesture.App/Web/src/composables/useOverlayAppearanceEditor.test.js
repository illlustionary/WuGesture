import { describe, expect, it } from 'vitest'
import { reactive } from 'vue'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { cloneUiSettings, createDefaultUiSettings, normalizeUiSettings } from '@/utils/gestureEditorNormalizers'
import { useOverlayAppearanceEditor } from './useOverlayAppearanceEditor'

function createEditorStub() {
  const state = reactive({
    uiSettings: createDefaultUiSettings()
  })
  const saved = []
  const previewedOsd = []
  let previewHintCount = 0
  return {
    state,
    saved,
    previewedOsd,
    get previewHintCount() {
      return previewHintCount
    },
    getUiSettingsSnapshot: () => cloneUiSettings(state.uiSettings),
    saveUiSettings: next => {
      const normalized = normalizeUiSettings(next)
      saved.push(normalized)
      state.uiSettings = normalized
    },
    previewLevelOsd: kind => previewedOsd.push(kind),
    previewGestureHint: () => {
      previewHintCount += 1
    }
  }
}

describe('useOverlayAppearanceEditor', () => {
  it('按入口对象打开编辑器草稿，并支持在音量/亮度/手势提示之间切换对象与造型', () => {
    const editor = createEditorStub()
    editor.state.uiSettings.levelOsd.volume.width = 340
    editor.state.uiSettings.levelOsd.brightness.accentColor = '#FF00FF'
    editor.state.uiSettings.gestureHint.fontSize = 28
    const controller = useOverlayAppearanceEditor(editor)

    controller.open('gestureHint')
    expect(controller.activeTarget.value).toBe('gestureHint')
    expect(controller.draft.gestureHint.fontSize).toBe(28)
    expect(controller.support.value.isOsd).toBe(false)
    expect(controller.support.value.style).toBe('classic')

    controller.selectTarget('volume')
    expect(controller.activeTarget.value).toBe('volume')
    expect(controller.activeSettings.value).toBe(controller.draft.volume)
    expect(controller.draft.volume.width).toBe(340)

    controller.selectTarget('brightness')
    expect(controller.activeSettings.value).toBe(controller.draft.brightness)
    expect(controller.draft.brightness.accentColor).toBe('#FF00FF')

    controller.selectAppearanceTheme('classic')
    expect(controller.draft.brightness.appearanceTheme).toBe('classic')
    expect(controller.support.value.supportsCustomColors).toBe(true)
    expect(controller.support.value.supportsClassicRowGap).toBe(true)

    controller.selectAppearanceTheme('fluent')
    expect(controller.support.value.style).toBe('fluent')
    expect(controller.support.value.usesPaletteColors).toBe(false)
    expect(controller.support.value.supportsCustomColors).toBe(true)
    expect(controller.support.value.supportsClassicRowGap).toBe(false)
  })

  it('三项参数修改各自实时影响自己的预览，不串到其它对象', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')

    const initialWidth = controller.activeOsdPreviewStyle.value['--osd-width']
    controller.draft.volume.autoSize = false
    controller.draft.volume.width = 380
    controller.draft.volume.backgroundOpacity = 35
    controller.draft.volume.appearanceTheme = 'classic'
    controller.draft.volume.backgroundColor = '#112233'
    const defaultTrackTop = controller.activeOsdPreviewStyle.value['--osd-track-top']
    const defaultNumberSize = controller.activeOsdPreviewStyle.value['--osd-number-size']
    const defaultIconSize = controller.activeOsdPreviewStyle.value['--osd-icon-size']
    controller.draft.volume.classicRowGap = 0
    controller.draft.volume.textScale = 200
    controller.draft.volume.iconScale = 25

    const volumeStyle = controller.activeOsdPreviewStyle.value
    expect(volumeStyle['--osd-width']).not.toBe(initialWidth)
    expect(volumeStyle['--osd-background']).toBe('rgba(17, 34, 51, 0.35)')
    expect(volumeStyle['--osd-track-top']).not.toBe(defaultTrackTop)
    expect(volumeStyle['--osd-number-size']).not.toBe(defaultNumberSize)
    expect(volumeStyle['--osd-icon-size']).not.toBe(defaultIconSize)
    expect(volumeStyle['--osd-accent']).toBe('#64C8FF')

    controller.selectTarget('brightness')
    controller.selectAppearanceTheme('classic')
    const brightnessStyle = controller.activeOsdPreviewStyle.value
    expect(brightnessStyle['--osd-accent']).toBe('#FFC828')
    expect(brightnessStyle['--osd-width']).toBe(controller.brightnessPreviewStyle.value['--osd-width'])
    expect(brightnessStyle['--osd-width']).not.toBe(volumeStyle['--osd-width'])

    controller.selectTarget('gestureHint')
    controller.draft.gestureHint.appearanceTheme = 'fluent'
    controller.draft.gestureHint.textColor = '#ABCDEF'
    controller.draft.gestureHint.fontSize = 32
    expect(controller.gestureHintPreviewStyle.value['--hint-font-size']).toBe('32px')
    expect(controller.gestureHintPreviewStyle.value['--hint-color']).toBe('#ABCDEF')
  })

  it('重置需确认，确认后仅重置当前编辑对象，其它对象不受影响', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')
    controller.draft.volume.backgroundColor = '#010203'
    controller.draft.volume.classicRowGap = 10
    controller.draft.volume.textScale = 120
    controller.draft.volume.iconScale = 80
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
    expect(controller.draft.volume.offsetX).toBe(120)
    expect(controller.draft.brightness.textColor).toBe('#040506')
    expect(controller.draft.gestureHint.textColor).toBe('#070809')

    controller.selectTarget('brightness')
    controller.draft.brightness.accentColor = '#123456'
    controller.requestReset()
    controller.confirmReset()
    expect(controller.draft.brightness.accentColor).toBe('#FFC828')
    expect(controller.draft.volume.offsetX).toBe(120)
  })

  it('保存通过现有 saveUiSettings 链路提交三份草稿，并保留其它设置', () => {
    const editor = createEditorStub()
    editor.state.uiSettings.appearance.uiStyle = 'expressive'
    editor.state.uiSettings.sidebar.collapsed = false
    editor.state.uiSettings.levelOsd.enabled = false
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')

    controller.draft.volume.autoSize = false
    controller.draft.volume.width = 360
    controller.draft.volume.appearanceTheme = 'classic'
    controller.selectTarget('brightness')
    controller.selectAppearanceTheme('minimal')
    controller.draft.brightness.accentColor = '#AABBCC'
    controller.selectTarget('gestureHint')
    controller.selectAppearanceTheme('minimal')
    controller.draft.gestureHint.fontSize = 30
    controller.draft.gestureHint.showGesturePath = false

    const next = controller.save()

    expect(editor.saved).toHaveLength(1)
    expect(next.levelOsd.enabled).toBe(false)
    expect(next.levelOsd.volume.width).toBe(360)
    expect(next.levelOsd.volume.appearanceTheme).toBe('classic')
    expect(next.levelOsd.brightness.appearanceTheme).toBe('minimal')
    expect(next.levelOsd.brightness.accentColor).toBe('#AABBCC')
    expect(next.gestureHint.fontSize).toBe(30)
    expect(next.gestureHint.showGesturePath).toBe(false)
    expect(next.gestureHint.appearanceTheme).toBe('minimal')
    expect(next.appearance.uiStyle).toBe('expressive')
    expect(next.sidebar.collapsed).toBe(false)
    expect(editor.state.uiSettings.levelOsd.volume.width).toBe(360)
  })

  it('取消/关闭丢弃编辑器本地草稿，再次打开回到最新配置快照', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')
    controller.draft.volume.backgroundColor = '#123456'
    controller.draft.gestureHint.fontSize = 40

    controller.close()
    expect(editor.saved).toHaveLength(0)

    controller.open('brightness')
    expect(controller.activeTarget.value).toBe('brightness')
    expect(controller.draft.volume.backgroundColor).toBe(DEFAULT_UI_SETTINGS.levelOsd.volume.backgroundColor)
    expect(controller.draft.gestureHint.fontSize).toBe(DEFAULT_UI_SETTINGS.gestureHint.fontSize)
  })

  it('提供三项测试预览入口', () => {
    const editor = createEditorStub()
    editor.previewLevelOsd('volume')
    editor.previewLevelOsd('brightness')
    editor.previewGestureHint()
    expect(editor.previewedOsd).toEqual(['volume', 'brightness'])
    expect(editor.previewHintCount).toBe(1)
  })
})
