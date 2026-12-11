import { describe, expect, it, vi } from 'vitest'
import { createDefaultUiSettings } from '@/utils/gestureEditorNormalizers'
import { useGestureConfigPersistence } from './useGestureConfigPersistence'

function createHarness() {
  const edgeAction = {
    enabled: true,
    triggerType: 'corner',
    location: 'top-left',
    wheelDirection: '',
    mouseButton: 'left',
    frictionCount: 4,
    actionName: '',
    keysText: 'Win + Tab',
    actionType: 'hotkey',
    windowOperation: 'toggle-maximize',
    volumeOperation: 'increase',
    brightnessOperation: 'increase',
    amount: 5,
    programPath: '',
    programName: '',
    programIcon: '',
    programMissing: false,
    programArguments: []
  }
  const state = {
    rules: [
      {
        scopeKind: 'global',
        scopeName: '',
        patternText: 'Up',
        mouseButton: 'right',
        keysText: 'Control + C',
        actionType: 'hotkey'
      }
    ],
    applications: [],
    categories: [],
    edgeActions: [edgeAction],
    uiSettings: createDefaultUiSettings(),
    webDavOperation: ''
  }
  let autoSaveTimer = 0
  const setAutoSaveTimer = vi.fn(value => {
    autoSaveTimer = value
  })
  const webView = { isAvailable: () => true, post: vi.fn() }
  const persistence = useGestureConfigPersistence({
    getAutoSaveTimer: () => autoSaveTimer,
    setAutoSaveTimer,
    state,
    initialized: { value: true },
    setConfigResultMessage: vi.fn(),
    setMessage: vi.fn(),
    webView
  })

  return { edgeAction, persistence, setAutoSaveTimer, state, webView }
}

describe('useGestureConfigPersistence.updateEdgeAction', () => {
  it('关闭边缘弹窗时立即保存，不再等 250ms 防抖', () => {
    const { edgeAction, persistence, setAutoSaveTimer, webView } = createHarness()

    persistence.updateEdgeAction(edgeAction, { keysText: 'Alt + Tab' })

    expect(setAutoSaveTimer).not.toHaveBeenCalled()
    expect(webView.post).toHaveBeenCalledTimes(1)
    expect(webView.post.mock.calls[0][0]).toMatchObject({
      type: 'save-rules',
      edgeActions: [{ location: 'top-left', action: { type: 'hotkey', keys: ['Alt', 'Tab'] } }]
    })
  })

  it('保存成功后继续保持本地边缘动作，避免迟到的 rules 快照覆盖', () => {
    const { edgeAction, persistence } = createHarness()

    persistence.updateEdgeAction(edgeAction, { keysText: 'Alt + Tab' })
    persistence.handleConfigResult({ success: true, message: '配置已保存。', operation: 'save' })

    expect(persistence.shouldPreserveLocalEdgeActions()).toBe(true)
  })

  it('重新加载配置时解除本地保护', () => {
    const { edgeAction, persistence, webView } = createHarness()

    persistence.updateEdgeAction(edgeAction, { keysText: 'Alt + Tab' })
    persistence.reloadRules()

    expect(persistence.shouldPreserveLocalEdgeActions()).toBe(false)
    expect(webView.post).toHaveBeenLastCalledWith({ type: 'reload-rules' })
  })

  it('WebDAV 恢复配置时解除本地保护', () => {
    const { edgeAction, persistence, state } = createHarness()

    persistence.updateEdgeAction(edgeAction, { keysText: 'Alt + Tab' })
    state.uiSettings.webDav.address = 'https://example.com/dav'
    state.webDavTestedSignature = persistence.getWebDavSignature(state.uiSettings.webDav)
    persistence.restoreConfigFromWebDav()

    expect(persistence.shouldPreserveLocalEdgeActions()).toBe(false)
  })
})
