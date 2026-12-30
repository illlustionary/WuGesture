import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { effectScope } from 'vue'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { OVERLAY_EDITOR_SAVE_DEBOUNCE_MS, useOverlayAppearanceEditor } from './useOverlayAppearanceEditor'
import { createEditorStub } from './useOverlayAppearanceEditor.testSupport'

describe('useOverlayAppearanceEditor', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.clearAllTimers()
    vi.useRealTimers()
  })

  it('按入口对象打开编辑器草稿，并支持在音量/亮度/手势提示之间切换对象与造型', () => {
    const editor = createEditorStub()
    editor.state.uiSettings.levelOsd.shareConfig = false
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

  it('打开编辑器初始化草稿不会触发保存', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)

    controller.open('volume')
    controller.selectTarget('brightness')
    controller.selectTarget('gestureHint')
    vi.advanceTimersByTime(1000)
    expect(editor.saved).toHaveLength(0)

    controller.close()
    expect(editor.saved).toHaveLength(0)
  })

  it('修改草稿后 250ms 防抖调用 saveUiSettings 一次，并保留其它完整 uiSettings', () => {
    const editor = createEditorStub()
    editor.state.uiSettings.appearance.uiStyle = 'expressive'
    editor.state.uiSettings.sidebar.collapsed = false
    editor.state.uiSettings.levelOsd.enabled = false
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')

    controller.draft.volume.autoWidth = false
    controller.draft.volume.width = 360
    controller.draft.volume.heightPercent = 150
    controller.draft.volume.cornerRadiusFollowPreset = false
    controller.draft.volume.cornerRadius = 0

    vi.advanceTimersByTime(OVERLAY_EDITOR_SAVE_DEBOUNCE_MS - 1)
    expect(editor.saved).toHaveLength(0)
    vi.advanceTimersByTime(1)
    expect(editor.saved).toHaveLength(1)

    const next = editor.saved[0]
    expect(next.levelOsd.volume.width).toBe(360)
    expect(next.levelOsd.volume.autoWidth).toBe(false)
    expect(next.levelOsd.volume.heightPercent).toBe(150)
    expect(next.levelOsd.volume.cornerRadiusFollowPreset).toBe(false)
    expect(next.levelOsd.volume.cornerRadius).toBe(0)
    expect(next.levelOsd.volume.cornerRadiusFollowPreset).not.toBe(
      DEFAULT_UI_SETTINGS.levelOsd.volume.cornerRadiusFollowPreset
    )
    expect(next.levelOsd.enabled).toBe(false)
    expect(next.appearance.uiStyle).toBe('expressive')
    expect(next.sidebar.collapsed).toBe(false)
    expect(editor.state.uiSettings.levelOsd.volume.width).toBe(360)
  })

  it('连续快速调整只落盘最后一次；切换编辑对象不丢草稿且计时器按最后一次修改重置', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')

    controller.draft.volume.width = 230
    vi.advanceTimersByTime(100)
    controller.draft.volume.width = 240
    vi.advanceTimersByTime(100)
    controller.selectTarget('gestureHint')
    controller.draft.gestureHint.horizontalPadding = 36
    vi.advanceTimersByTime(OVERLAY_EDITOR_SAVE_DEBOUNCE_MS - 1)
    expect(editor.saved).toHaveLength(0)
    vi.advanceTimersByTime(1)
    expect(editor.saved).toHaveLength(1)

    const next = editor.saved[0]
    expect(next.levelOsd.volume.width).toBe(240)
    expect(next.gestureHint.horizontalPadding).toBe(36)
    expect(controller.draft.volume.width).toBe(240)
  })

  it('关闭时立即 flush 待保存改动，之后不再重复保存', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')
    controller.draft.volume.width = 330
    vi.advanceTimersByTime(120)

    controller.close()
    expect(editor.saved).toHaveLength(1)
    expect(editor.saved[0].levelOsd.volume.width).toBe(330)
    expect(controller.flushPendingSave()).toBe(false)

    vi.advanceTimersByTime(1000)
    expect(editor.saved).toHaveLength(1)
  })

  it('组件卸载（effect scope 销毁）时立即 flush 待保存改动', () => {
    const editor = createEditorStub()
    const scope = effectScope()
    let controller = null
    scope.run(() => {
      controller = useOverlayAppearanceEditor(editor)
    })
    controller.open('volume')
    controller.draft.volume.backgroundOpacity = 40
    vi.advanceTimersByTime(100)

    scope.stop()
    expect(editor.saved).toHaveLength(1)
    expect(editor.saved[0].levelOsd.volume.backgroundOpacity).toBe(40)
    vi.advanceTimersByTime(1000)
    expect(editor.saved).toHaveLength(1)
  })

  it('重置确认后立即应用并保存一次，不等待防抖也不重复保存', () => {
    const editor = createEditorStub()
    const controller = useOverlayAppearanceEditor(editor)
    controller.open('volume')
    controller.draft.volume.width = 360
    controller.draft.volume.cornerRadiusFollowPreset = false
    controller.draft.volume.cornerRadius = 8

    controller.requestReset()
    expect(controller.resetConfirmOpen.value).toBe(true)
    controller.cancelReset()
    expect(controller.resetConfirmOpen.value).toBe(false)
    expect(controller.draft.volume.width).toBe(360)
    expect(editor.saved).toHaveLength(0)

    controller.requestReset()
    controller.confirmReset()
    expect(controller.resetConfirmOpen.value).toBe(false)
    expect(editor.saved).toHaveLength(1)
    expect(editor.saved[0].levelOsd.volume.width).toBe(DEFAULT_UI_SETTINGS.levelOsd.volume.width)
    expect(editor.saved[0].levelOsd.volume.cornerRadiusFollowPreset).toBe(true)
    expect(editor.saved[0].levelOsd.volume.cornerRadius).toBe(DEFAULT_UI_SETTINGS.levelOsd.volume.cornerRadius)

    vi.advanceTimersByTime(1000)
    expect(editor.saved).toHaveLength(1)
  })
})
