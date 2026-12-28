import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { createExtension } from '@/utils/extensions/testFixtures'
import { createHarness } from './useGestureExtensions.testSupport'

describe('useGestureExtensions 消息与开关', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('请求扩展列表发送 get-extensions；浏览器预览标记已完成并回退空目录', () => {
    const desktop = createHarness()
    desktop.extensions.requestExtensions()
    expect(desktop.postSilent).toHaveBeenCalledWith({ type: WEBVIEW_MESSAGE_TYPES.getExtensions })

    const preview = createHarness({ available: false })
    preview.extensions.requestExtensions()
    expect(preview.state.extensions).toEqual([])
    expect(preview.state.extensionsDirectory).toBe('')
    expect(preview.state.extensionsLoaded).toBe(true)
    expect(preview.postSilent).not.toHaveBeenCalled()
  })

  it('重载与打开扩展目录发送对应消息，浏览器预览给出明确提示', () => {
    const desktop = createHarness()
    desktop.extensions.reloadExtensions()
    expect(desktop.state.pendingExtensionReload).toBe(true)
    // 等待结果期间忽略重复重载。
    desktop.extensions.reloadExtensions()
    expect(desktop.post).toHaveBeenCalledTimes(1)
    desktop.extensions.openExtensionsFolder()
    expect(desktop.post).toHaveBeenCalledWith({ type: WEBVIEW_MESSAGE_TYPES.reloadExtensions })
    expect(desktop.postSilent).toHaveBeenCalledWith({ type: WEBVIEW_MESSAGE_TYPES.openExtensionsFolder })
    desktop.extensions.openExtensionsFolder(' wugesture.taskbar-control ')
    expect(desktop.postSilent).toHaveBeenLastCalledWith({
      type: WEBVIEW_MESSAGE_TYPES.openExtensionsFolder,
      extensionId: 'wugesture.taskbar-control'
    })
    desktop.extensions.openExtensionsFolder('   ')
    expect(desktop.postSilent).toHaveBeenLastCalledWith({ type: WEBVIEW_MESSAGE_TYPES.openExtensionsFolder })
    expect(desktop.postSilent).toHaveBeenCalledTimes(3)

    const preview = createHarness({ available: false })
    preview.extensions.reloadExtensions()
    preview.extensions.openExtensionsFolder()
    expect(preview.state.pendingExtensionReload).toBe(false)
    expect(preview.setMessage).toHaveBeenCalledWith(expect.stringContaining('浏览器预览'), 'error')
    expect(preview.post).not.toHaveBeenCalled()
    expect(preview.postSilent).not.toHaveBeenCalled()
  })

  it('切换启用开关记录等待态并发送 set-extension-enabled，收到 extensions 后清除', () => {
    const { state, post, extensions } = createHarness()

    extensions.setExtensionEnabled('wugesture.taskbar-control', false)

    expect(post).toHaveBeenCalledWith({
      type: WEBVIEW_MESSAGE_TYPES.setExtensionEnabled,
      extensionId: 'wugesture.taskbar-control',
      enabled: false
    })
    expect(state.pendingExtensionToggle).toEqual({ extensionId: 'wugesture.taskbar-control', enabled: false })

    extensions.handleExtensionsMessage({
      type: WEBVIEW_MESSAGE_TYPES.extensions,
      extensions: [{ ...createExtension(), enabled: false, status: 'disabled', keywords: ['taskbar'] }],
      extensionsDirectory: 'D:/ext'
    })

    expect(state.pendingExtensionToggle).toBeNull()
    expect(state.extensions).toHaveLength(1)
    expect(state.extensions[0]).toMatchObject({ enabled: false, status: 'disabled', keywords: ['taskbar'] })
    expect(state.extensionsDirectory).toBe('D:/ext')
  })

  it('切换失败时收到 extension-toggle config-result 清除等待态', () => {
    const { state, extensions } = createHarness()

    extensions.setExtensionEnabled('wugesture.taskbar-control', true)
    expect(state.pendingExtensionToggle).toEqual({ extensionId: 'wugesture.taskbar-control', enabled: true })

    extensions.handleExtensionConfigResult({
      type: WEBVIEW_MESSAGE_TYPES.configResult,
      success: false,
      operation: 'save'
    })
    expect(state.pendingExtensionToggle).not.toBeNull()

    extensions.handleExtensionConfigResult({
      type: WEBVIEW_MESSAGE_TYPES.configResult,
      success: false,
      operation: 'extension-toggle',
      message: '未找到扩展'
    })
    expect(state.pendingExtensionToggle).toBeNull()
  })

  it('等待开关响应超时后恢复并提示', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.setExtensionEnabled('wugesture.taskbar-control', false)
    vi.advanceTimersByTime(10000)

    expect(state.pendingExtensionToggle).toBeNull()
    expect(setMessage).toHaveBeenCalledWith(expect.stringContaining('超时'), 'error')
  })
})
