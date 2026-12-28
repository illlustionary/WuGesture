import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { createCatalogEntry, createExtension } from '@/utils/extensions/testFixtures'
import { createHarness } from './useGestureExtensions.testSupport'

describe('useGestureExtensions 重载结果', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('重载成功且 changed 为 true：写入结果并提示「扩展已重载。」，清除等待态', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.reloadExtensions()
    expect(state.pendingExtensionReload).toBe(true)
    expect(state.extensionOperationResult).toBeNull()

    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'reload',
      extensionId: '',
      success: true,
      error: null,
      changed: true
    })

    expect(state.pendingExtensionReload).toBe(false)
    expect(state.extensionOperationResult).toMatchObject({
      extensionId: '',
      operation: 'reload',
      success: true,
      changed: true,
      message: '扩展已重载。'
    })
    expect(setMessage).toHaveBeenCalledWith('扩展已重载。', 'success')
  })

  it('重载成功但 changed 为 false：提示「扩展没有变化。」', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.reloadExtensions()
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'reload',
      extensionId: '',
      success: true,
      error: null,
      changed: false
    })

    expect(state.pendingExtensionReload).toBe(false)
    expect(state.extensionOperationResult).toMatchObject({
      operation: 'reload',
      success: true,
      changed: false,
      message: '扩展没有变化。'
    })
    expect(setMessage).toHaveBeenCalledWith('扩展没有变化。', 'success')
  })

  it('重载失败优先使用宿主 error 文案，缺省回退「重载扩展失败。」', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.reloadExtensions()
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'reload',
      extensionId: '',
      success: false,
      error: '扩展清单解析失败'
    })

    expect(state.pendingExtensionReload).toBe(false)
    expect(state.extensionOperationResult).toMatchObject({
      operation: 'reload',
      success: false,
      error: '扩展清单解析失败',
      message: '扩展清单解析失败'
    })
    expect(setMessage).toHaveBeenCalledWith('扩展清单解析失败', 'error')

    extensions.reloadExtensions()
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'reload',
      extensionId: '',
      success: false,
      error: null
    })

    expect(state.extensionOperationResult).toMatchObject({
      operation: 'reload',
      success: false,
      message: '重载扩展失败。'
    })
    expect(setMessage).toHaveBeenCalledWith('重载扩展失败。', 'error')
  })

  it('15 秒未收到重载结果时清除等待态并提示超时', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.reloadExtensions()
    vi.advanceTimersByTime(14999)
    expect(state.pendingExtensionReload).toBe(true)

    vi.advanceTimersByTime(1)
    expect(state.pendingExtensionReload).toBe(false)
    expect(state.extensionOperationResult).toMatchObject({
      operation: 'reload',
      success: false,
      timedOut: true
    })
    expect(setMessage).toHaveBeenCalledWith(expect.stringContaining('重载扩展超时'), 'error')
  })

  it('extensions 列表先于重载结果到达时不会清除重载等待态，随后仍能提示结果', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.reloadExtensions()
    extensions.handleExtensionsMessage({
      type: WEBVIEW_MESSAGE_TYPES.extensions,
      extensions: [createExtension({ version: '1.1.0' })],
      extensionsDirectory: 'C:/extensions'
    })

    expect(state.pendingExtensionReload).toBe(true)

    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'reload',
      extensionId: '',
      success: true,
      error: null,
      changed: true
    })

    expect(state.pendingExtensionReload).toBe(false)
    expect(setMessage).toHaveBeenCalledWith('扩展已重载。', 'success')
  })

  it('重载与安装/卸载等待态互不干扰', () => {
    const { state, setMessage, extensions } = createHarness({
      state: { extensionCatalog: [createCatalogEntry()] }
    })

    extensions.installExtension('wugesture.volume-wheel')
    extensions.reloadExtensions()
    expect(state.pendingExtensionOperation).toEqual({
      extensionId: 'wugesture.volume-wheel',
      operation: 'install'
    })
    expect(state.pendingExtensionReload).toBe(true)

    // 重载结果不要求存在挂起的安装/卸载，也不会清除它。
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'reload',
      extensionId: '',
      success: true,
      error: null,
      changed: false
    })

    expect(state.pendingExtensionReload).toBe(false)
    expect(state.pendingExtensionOperation).toEqual({
      extensionId: 'wugesture.volume-wheel',
      operation: 'install'
    })
    expect(setMessage).toHaveBeenCalledWith('扩展没有变化。', 'success')

    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'install',
      extensionId: 'wugesture.volume-wheel',
      success: true,
      error: null
    })
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      operation: 'install',
      success: true,
      message: '已安装扩展「滚轮音量」。'
    })
  })
})
