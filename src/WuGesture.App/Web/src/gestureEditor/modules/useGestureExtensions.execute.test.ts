import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { createExtension } from '@/utils/extensions/testFixtures'
import { useGestureExtensions } from './useGestureExtensions'
import { createHarness, createState } from './useGestureExtensions.testSupport'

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
    const state = createState({
      extensions: [createExtension({ enabled: false, status: 'disabled' })],
      extensionsDirectory: '',
      extensionsLoaded: true
    })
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
