import { describe, expect, it, vi } from 'vitest'
import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { useEditorConfigBridge } from './useEditorConfigBridge'

function createBridge() {
  const callbacks = {
    addSelectedApplication: vi.fn(),
    applyRecordedGesture: vi.fn(),
    applyRecordedHotkey: vi.fn(),
    handleBrightnessDiagnostic: vi.fn(),
    handleConfigResult: vi.fn(),
    handleUpdateMessage: vi.fn(),
    handleWebDavResult: vi.fn()
  }
  const state = {
    rules: [],
    applications: [],
    edgeActions: [],
    actions: [],
    uiSettings: {},
    incoming: []
  }
  const bridge = useEditorConfigBridge({
    state,
    initialized: { value: true },
    webView: {
      addMessageListener: handler => state.incoming.push(handler),
      isAvailable: () => true,
      postSilent: vi.fn()
    },
    notifications: { showToast: vi.fn() },
    shouldShowActionFailure: () => true,
    getRuleIdentity: () => '',
    toViewRule: rule => rule,
    ensureSelection: vi.fn(),
    shouldPreserveLocalEdgeActions: () => false,
    ...callbacks
  })

  return { bridge, callbacks }
}

describe('useEditorConfigBridge brightness diagnostic messages', () => {
  it('把 brightness-diagnostic 消息交给回调处理，不再走其他分支', () => {
    const { bridge, callbacks } = createBridge()
    const message = {
      type: WEBVIEW_MESSAGE_TYPES.brightnessDiagnostic,
      ok: true,
      displays: [{ deviceName: '\\\\.\\DISPLAY1', modelId: 'LEN9053', channel: 'wmi', supported: true }]
    }

    bridge.handleMessage(message)

    expect(callbacks.handleBrightnessDiagnostic).toHaveBeenCalledTimes(1)
    expect(callbacks.handleBrightnessDiagnostic).toHaveBeenCalledWith(message)
    expect(callbacks.handleConfigResult).not.toHaveBeenCalled()
    expect(callbacks.handleWebDavResult).not.toHaveBeenCalled()
    expect(callbacks.handleUpdateMessage).not.toHaveBeenCalled()
  })

  it('消息枚举中的入站/出站类型与宿主契约一致', () => {
    expect(WEBVIEW_MESSAGE_TYPES.diagnoseBrightness).toBe('diagnose-brightness')
    expect(WEBVIEW_MESSAGE_TYPES.brightnessDiagnostic).toBe('brightness-diagnostic')
  })
})
