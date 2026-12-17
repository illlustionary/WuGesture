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

  return { bridge, callbacks, state }
}

describe('useEditorConfigBridge status and portable fields', () => {
  it('status 消息写入便携状态、数据目录与程序目录，并更新运行状态', () => {
    const { bridge, state } = createBridge()

    bridge.handleMessage({
      type: WEBVIEW_MESSAGE_TYPES.status,
      status: 'running',
      isPortable: true,
      dataDirectory: 'D:/Portable/WuGesture',
      windowMaximized: true
    })

    expect(state.isPortable).toBe(true)
    expect(state.isWindowMaximized).toBe(true)
    expect(state.dataDirectory).toBe('D:/Portable/WuGesture')
    expect(state.statusText).toBe('运行中')
    expect(state.statusState).toBe('running')
  })

  it('便携状态字段缺失时回落为非便携与空路径', () => {
    const { bridge, state } = createBridge()

    bridge.handleMessage({ type: WEBVIEW_MESSAGE_TYPES.status, status: 'paused' })

    expect(state.isPortable).toBe(false)
    expect(state.isWindowMaximized).toBe(false)
    expect(state.dataDirectory).toBe('')
    expect(state.statusText).toBe('已暂停')
  })
})

describe('useEditorConfigBridge window state messages', () => {
  it('window-state 消息同步窗口最大化状态', () => {
    const { bridge, state } = createBridge()

    bridge.handleMessage({ type: WEBVIEW_MESSAGE_TYPES.windowState, maximized: true })
    expect(state.isWindowMaximized).toBe(true)

    bridge.handleMessage({ type: WEBVIEW_MESSAGE_TYPES.windowState, maximized: false })
    expect(state.isWindowMaximized).toBe(false)
  })

  it('window-state 缺少 maximized 字段时回落为非最大化', () => {
    const { bridge, state } = createBridge()
    state.isWindowMaximized = true

    bridge.handleMessage({ type: WEBVIEW_MESSAGE_TYPES.windowState })

    expect(state.isWindowMaximized).toBe(false)
  })
})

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
