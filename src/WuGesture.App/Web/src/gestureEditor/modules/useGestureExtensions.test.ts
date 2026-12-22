import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { useGestureExtensions, type ExtensionsModuleState } from './useGestureExtensions'
import type { ExtensionSnapshot } from '@/utils/extensions'

function createExtension(overrides: Partial<ExtensionSnapshot> = {}): ExtensionSnapshot {
  return {
    id: 'wugesture.taskbar-control',
    name: '任务栏控制',
    version: '1.0.0',
    author: 'tester',
    description: null,
    license: 'MIT',
    status: 'loaded',
    enabled: true,
    apiVersion: 1,
    minHostVersion: '1.18.0',
    error: null,
    actions: [{ id: 'hide', displayName: '隐藏任务栏', description: null }],
    ...overrides
  }
}

function createHarness({ available = true }: { available?: boolean } = {}) {
  const state: ExtensionsModuleState = {
    extensions: [createExtension()],
    extensionsDirectory: 'C:/extensions',
    extensionsLoaded: true,
    pendingExtensionAction: null,
    pendingExtensionToggle: null,
    extensionActionResult: null
  }
  const post = vi.fn()
  const postSilent = vi.fn()
  const setMessage = vi.fn()
  const extensions = useGestureExtensions({
    state,
    webView: {
      isAvailable: () => available,
      post,
      postSilent
    },
    setMessage
  })
  return { state, post, postSilent, setMessage, extensions }
}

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
    desktop.extensions.openExtensionsFolder()
    expect(desktop.post).toHaveBeenCalledWith({ type: WEBVIEW_MESSAGE_TYPES.reloadExtensions })
    expect(desktop.postSilent).toHaveBeenCalledWith({ type: WEBVIEW_MESSAGE_TYPES.openExtensionsFolder })

    const preview = createHarness({ available: false })
    preview.extensions.reloadExtensions()
    preview.extensions.openExtensionsFolder()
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
      extensions: [{ ...createExtension(), enabled: false, status: 'disabled' }],
      extensionsDirectory: 'D:/ext'
    })

    expect(state.pendingExtensionToggle).toBeNull()
    expect(state.extensions).toHaveLength(1)
    expect(state.extensions[0]).toMatchObject({ enabled: false, status: 'disabled' })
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

describe('useGestureExtensions 动作执行', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('执行动作发送 invoke-extension-action（actionId）并进入等待态', () => {
    const { state, post, extensions } = createHarness()

    extensions.invokeExtensionAction('wugesture.taskbar-control', 'hide')

    expect(post).toHaveBeenCalledWith({
      type: WEBVIEW_MESSAGE_TYPES.invokeExtensionAction,
      extensionId: 'wugesture.taskbar-control',
      actionId: 'hide'
    })
    expect(state.pendingExtensionAction).toMatchObject({
      extensionId: 'wugesture.taskbar-control',
      actionId: 'hide'
    })
    expect(state.extensionActionResult).toBeNull()
  })

  it('只接受匹配 extensionId + actionId 的结果，成功时写入结果并提示', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.invokeExtensionAction('wugesture.taskbar-control', 'hide')
    extensions.handleExtensionActionResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionActionResult,
      extensionId: 'wugesture.taskbar-control',
      actionId: 'show',
      success: false,
      error: '不匹配'
    })
    expect(state.pendingExtensionAction).not.toBeNull()
    expect(state.extensionActionResult).toBeNull()

    extensions.handleExtensionActionResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionActionResult,
      extensionId: 'wugesture.taskbar-control',
      actionId: 'hide',
      success: true,
      error: null
    })

    expect(state.pendingExtensionAction).toBeNull()
    expect(state.extensionActionResult).toMatchObject({
      extensionId: 'wugesture.taskbar-control',
      actionId: 'hide',
      success: true,
      message: '已执行扩展动作「隐藏任务栏」。'
    })
    expect(setMessage).toHaveBeenCalledWith('已执行扩展动作「隐藏任务栏」。', 'success')
  })

  it('失败结果返回宿主错误文案并提示', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.invokeExtensionAction('wugesture.taskbar-control', 'hide')
    extensions.handleExtensionActionResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionActionResult,
      extensionId: 'wugesture.taskbar-control',
      actionId: 'hide',
      success: false,
      error: '任务栏窗口未找到'
    })

    expect(state.extensionActionResult).toMatchObject({
      success: false,
      error: '任务栏窗口未找到',
      message: '扩展动作「隐藏任务栏」执行失败：任务栏窗口未找到'
    })
    expect(setMessage).toHaveBeenCalledWith('扩展动作「隐藏任务栏」执行失败：任务栏窗口未找到', 'error')
  })

  it('15 秒未收到结果时恢复按钮状态并提示超时', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.invokeExtensionAction('wugesture.taskbar-control', 'hide')
    vi.advanceTimersByTime(14999)
    expect(state.pendingExtensionAction).not.toBeNull()

    vi.advanceTimersByTime(1)
    expect(state.pendingExtensionAction).toBeNull()
    expect(state.extensionActionResult).toMatchObject({
      success: false,
      timedOut: true,
      message: '扩展动作「隐藏任务栏」执行超时，请稍后重试。'
    })
    expect(setMessage).toHaveBeenCalledWith('扩展动作「隐藏任务栏」执行超时，请稍后重试。', 'error')
  })

  it('禁用或加载失败的扩展不会发送执行消息，直接给出失败提示', () => {
    const state: ExtensionsModuleState = {
      extensions: [createExtension({ enabled: false, status: 'disabled' })],
      extensionsDirectory: '',
      extensionsLoaded: true,
      pendingExtensionAction: null,
      pendingExtensionToggle: null,
      extensionActionResult: null
    }
    const post = vi.fn()
    const setMessage = vi.fn()
    const extensions = useGestureExtensions({
      state,
      webView: { isAvailable: () => true, post, postSilent: vi.fn() },
      setMessage
    })

    extensions.invokeExtensionAction('wugesture.taskbar-control', 'hide')

    expect(post).not.toHaveBeenCalled()
    expect(state.pendingExtensionAction).toBeNull()
    expect(state.extensionActionResult).toMatchObject({ success: false })
    expect(setMessage).toHaveBeenCalledWith(expect.stringContaining('扩展已禁用'), 'error')
  })

  it('执行中忽略重复触发，清除结果只清空提示数据', () => {
    const { state, post, extensions } = createHarness()

    extensions.invokeExtensionAction('wugesture.taskbar-control', 'hide')
    extensions.invokeExtensionAction('wugesture.taskbar-control', 'show')
    expect(post).toHaveBeenCalledTimes(1)

    extensions.handleExtensionActionResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionActionResult,
      extensionId: 'wugesture.taskbar-control',
      actionId: 'hide',
      success: true,
      error: null
    })
    expect(state.extensionActionResult).not.toBeNull()
    extensions.clearExtensionActionResult()
    expect(state.extensionActionResult).toBeNull()
  })
})
