import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useGestureUpdater } from './useGestureUpdater'

const { emitGestureEditorEvent } = vi.hoisted(() => ({ emitGestureEditorEvent: vi.fn() }))

vi.mock('@/gestureEditor/events/gestureEditorEventBus', () => ({
  GESTURE_EDITOR_EVENTS: Object.freeze({
    navigate: 'gesture-editor:navigate',
    notify: 'gesture-editor:notify'
  }),
  emitGestureEditorEvent
}))

beforeEach(() => {
  emitGestureEditorEvent.mockClear()
})

function createHarness(isPortable) {
  const state = {
    isPortable,
    updateChecking: false,
    updateStatus: 'idle',
    updateInfo: { latestVersion: 'v9.9.9' },
    updateError: '',
    updateProgress: 0,
    updatePhase: '',
    updateDialogOpen: false
  }
  const setMessage = vi.fn()
  const webView = {
    isAvailable: () => true,
    post: vi.fn(),
    postSilent: vi.fn()
  }
  return {
    state,
    setMessage,
    webView,
    updater: useGestureUpdater({ state, setMessage, webView })
  }
}

describe('useGestureUpdater 便携模式', () => {
  it('便携模式下仍可检查更新', () => {
    const { updater, state, setMessage, webView } = createHarness(true)

    updater.checkForUpdate()

    expect(webView.post).toHaveBeenCalledWith({ type: 'check-update' })
    expect(state.updateChecking).toBe(true)
    expect(state.updateStatus).toBe('checking')
    expect(setMessage).not.toHaveBeenCalled()
  })

  it('便携模式下仍可开始更新', () => {
    const { updater, state, setMessage, webView } = createHarness(true)

    updater.startUpdate()

    expect(webView.post).toHaveBeenCalledWith({ type: 'start-update' })
    expect(state.updateStatus).toBe('downloading')
    expect(state.updateDialogOpen).toBe(true)
    expect(setMessage).not.toHaveBeenCalled()
  })

  it('标准模式下仍发送检查更新消息', () => {
    const { updater, state, webView } = createHarness(false)

    updater.checkForUpdate()

    expect(webView.post).toHaveBeenCalledWith({ type: 'check-update' })
    expect(state.updateStatus).toBe('checking')
  })
})

describe('useGestureUpdater 更新可用消息', () => {
  it('openAbout 为 true 时打开更新弹窗并导航到关于页', () => {
    const { updater, state } = createHarness(false)

    updater.handleUpdateMessage({
      type: 'update-available',
      currentVersion: 'v1.0.0',
      latestVersion: 'v2.0.0',
      source: 'gitee',
      openAbout: true
    })

    expect(state.updateDialogOpen).toBe(true)
    expect(state.updateInfo.latestVersion).toBe('v2.0.0')
    expect(state.updateError).toBe('')
    expect(emitGestureEditorEvent).toHaveBeenCalledTimes(1)
    expect(emitGestureEditorEvent).toHaveBeenCalledWith('gesture-editor:navigate', {
      route: '/about',
      replace: true
    })
  })

  it.each([undefined, false])('openAbout 为 %s 时仅打开更新弹窗而不导航', openAbout => {
    const { updater, state } = createHarness(false)

    updater.handleUpdateMessage({
      type: 'update-available',
      latestVersion: 'v2.0.0',
      openAbout
    })

    expect(state.updateDialogOpen).toBe(true)
    expect(state.updateInfo.latestVersion).toBe('v2.0.0')
    expect(emitGestureEditorEvent).not.toHaveBeenCalled()
  })
})
