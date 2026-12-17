import { describe, expect, it, vi } from 'vitest'
import { useGestureUpdater } from './useGestureUpdater'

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
