import { describe, expect, it, vi } from 'vitest'
import { createDefaultUiSettings } from '@/utils/normalizers'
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
    webDavOperation: '',
    brightnessDiagnosing: false,
    brightnessDiagnostics: null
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

describe('useGestureConfigPersistence.saveUiSettings', () => {
  it('加密密码只随本次保存发送一次，之后从前端状态清除', () => {
    const { persistence, state, webView } = createHarness()
    const nextSettings = {
      ...state.uiSettings,
      webDav: {
        ...state.uiSettings.webDav,
        password: 'dav-secret',
        passwordEncryptionEnabled: true,
        encryptionPassword: 'enc-secret'
      }
    }

    persistence.saveUiSettings(nextSettings)

    expect(webView.post).toHaveBeenCalledTimes(1)
    expect(webView.post.mock.calls[0][0]).toMatchObject({
      type: 'save-rules',
      uiSettings: {
        webDav: {
          password: 'dav-secret',
          passwordEncryptionEnabled: true,
          encryptionPassword: 'enc-secret'
        }
      }
    })
    expect(state.uiSettings.webDav.passwordEncryptionEnabled).toBe(true)
    expect(state.uiSettings.webDav.encryptionPassword).toBe('')

    persistence.saveRules({ notifyPreview: false })
    expect(webView.post.mock.calls[1][0].uiSettings.webDav.encryptionPassword).toBe('')
  })
})

describe('useGestureConfigPersistence.diagnoseBrightness', () => {
  it('发送 diagnose-brightness，等待期间忽略重复点击，回传后归一化结果', () => {
    const { persistence, state, webView } = createHarness()

    persistence.diagnoseBrightness()

    expect(state.brightnessDiagnosing).toBe(true)
    expect(webView.post).toHaveBeenCalledTimes(1)
    expect(webView.post).toHaveBeenCalledWith({ type: 'diagnose-brightness' })

    persistence.diagnoseBrightness()
    expect(webView.post).toHaveBeenCalledTimes(1)

    persistence.handleBrightnessDiagnostic({
      type: 'brightness-diagnostic',
      ok: true,
      displays: [
        {
          deviceName: '\\\\.\\DISPLAY1',
          modelId: 'LEN9053',
          displayName: 'Lenovo ThinkPad X1 Carbon',
          isPrimary: true,
          isWmiMatched: true,
          wmiOutcome: 'writable',
          ddcOutcome: 'unusable',
          channel: 'wmi',
          currentBrightness: 80,
          supported: true,
          reason: 'WMI 自检通过。'
        }
      ]
    })

    expect(state.brightnessDiagnosing).toBe(false)
    expect(state.brightnessDiagnostics).toMatchObject({
      ok: true,
      error: '',
      displays: [
        {
          modelId: 'LEN9053',
          isPrimary: true,
          channel: 'wmi',
          wmiOutcome: 'writable',
          ddcOutcome: 'unusable',
          currentBrightness: 80,
          supported: true
        }
      ]
    })
    expect(webView.post).not.toHaveBeenCalledWith({ type: 'save-rules' })
  })

  it('宿主回传失败时结束进行态并保留错误信息', () => {
    const { persistence, state } = createHarness()

    persistence.diagnoseBrightness()
    persistence.handleBrightnessDiagnostic({
      type: 'brightness-diagnostic',
      ok: false,
      error: '亮度检测失败：WMI 服务不可用'
    })

    expect(state.brightnessDiagnosing).toBe(false)
    expect(state.brightnessDiagnostics).toEqual({
      ok: false,
      error: '亮度检测失败：WMI 服务不可用',
      displays: []
    })
  })

  it('浏览器预览中不向宿主发消息，直接给出失败说明', () => {
    const { persistence, state, webView } = createHarness()
    webView.isAvailable = () => false

    persistence.diagnoseBrightness()

    expect(webView.post).not.toHaveBeenCalled()
    expect(state.brightnessDiagnosing).toBe(false)
    expect(state.brightnessDiagnostics).toMatchObject({ ok: false, displays: [] })
    expect(state.brightnessDiagnostics.error).toContain('浏览器预览')
  })
})

describe('useGestureConfigPersistence.previewGestureHint', () => {
  it('发送 preview-gesture-hint 消息，复用宿主真实手势提示预览', () => {
    const { persistence, webView } = createHarness()

    persistence.previewGestureHint()

    expect(webView.post).toHaveBeenCalledWith({ type: 'preview-gesture-hint' })
  })
})
