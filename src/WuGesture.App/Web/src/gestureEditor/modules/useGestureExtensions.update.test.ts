import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { createCatalogEntry, createExtension } from '@/utils/extensions/testFixtures'
import { createHarness } from './useGestureExtensions.testSupport'

describe('useGestureExtensions 更新', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('更新发送 update-extension 并记录等待态；忽略空 id 与进行中的重复触发', () => {
    const { state, post, extensions } = createHarness({
      state: {
        extensions: [createExtension({ id: 'wugesture.taskbar-control', version: '1.0.0' })],
        extensionCatalog: [
          createCatalogEntry({ id: 'wugesture.taskbar-control', name: '任务栏控制', version: '1.2.0' }),
          createCatalogEntry({ id: 'ext.other', version: '5.0.0' })
        ]
      }
    })

    extensions.updateExtension('  ')
    expect(post).not.toHaveBeenCalled()

    extensions.updateExtension(' wugesture.taskbar-control ')
    expect(post).toHaveBeenCalledWith({
      type: WEBVIEW_MESSAGE_TYPES.updateExtension,
      extensionId: 'wugesture.taskbar-control'
    })
    expect(state.pendingExtensionOperation).toEqual({
      extensionId: 'wugesture.taskbar-control',
      operation: 'update'
    })
    expect(state.extensionOperationResult).toBeNull()

    extensions.updateExtension('ext.other')
    expect(post).toHaveBeenCalledTimes(1)
  })

  it('更新在浏览器预览、未安装、索引缺失或已是最新版本时直接给出失败结果', () => {
    const preview = createHarness({
      available: false,
      state: {
        extensions: [createExtension({ id: 'ext.target', version: '1.0.0' })],
        extensionCatalog: [createCatalogEntry({ id: 'ext.target', version: '2.0.0' })]
      }
    })
    preview.extensions.updateExtension('ext.target')
    expect(preview.post).not.toHaveBeenCalled()
    expect(preview.state.pendingExtensionOperation).toBeNull()
    expect(preview.state.extensionOperationResult).toMatchObject({
      operation: 'update',
      extensionId: 'ext.target',
      success: false,
      error: '浏览器预览中无法更新扩展，请在 WuGesture 桌面应用中操作。',
      message: '更新扩展失败：浏览器预览中无法更新扩展，请在 WuGesture 桌面应用中操作。'
    })
    expect(preview.setMessage).toHaveBeenCalledWith(expect.stringContaining('浏览器预览'), 'error')

    const missingExtension = createHarness({
      state: {
        extensions: [],
        extensionCatalog: [createCatalogEntry({ id: 'ext.target', version: '2.0.0' })]
      }
    })
    missingExtension.extensions.updateExtension('ext.target')
    expect(missingExtension.post).not.toHaveBeenCalled()
    expect(missingExtension.state.extensionOperationResult).toMatchObject({
      operation: 'update',
      success: false,
      error: '未找到该扩展，可能已被卸载。'
    })

    const missingCatalog = createHarness({
      state: {
        extensions: [createExtension({ id: 'ext.target', version: '1.0.0' })],
        extensionCatalog: []
      }
    })
    missingCatalog.extensions.updateExtension('ext.target')
    expect(missingCatalog.post).not.toHaveBeenCalled()
    expect(missingCatalog.state.extensionOperationResult).toMatchObject({
      operation: 'update',
      success: false,
      error: '插件索引中未找到该扩展，请刷新索引后重试。'
    })

    const upToDate = createHarness({
      state: {
        extensions: [createExtension({ id: 'ext.target', version: '2.0.0' })],
        extensionCatalog: [createCatalogEntry({ id: 'ext.target', version: '2.0.0' })]
      }
    })
    upToDate.extensions.updateExtension('ext.target')
    expect(upToDate.post).not.toHaveBeenCalled()
    expect(upToDate.state.extensionOperationResult).toMatchObject({
      operation: 'update',
      success: false,
      error: '当前已是最新版本，无需更新。',
      message: '更新扩展失败：当前已是最新版本，无需更新。'
    })
  })

  it('更新结果按 extensionId + operation 匹配并写入成功/失败文案', () => {
    const { state, setMessage, extensions } = createHarness({
      state: {
        extensions: [createExtension({ id: 'ext.target', version: '1.0.0' })],
        extensionCatalog: [createCatalogEntry({ id: 'ext.target', name: '任务栏控制', version: '2.0.0' })]
      }
    })

    extensions.updateExtension('ext.target')

    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'install',
      extensionId: 'ext.target',
      success: true,
      error: null
    })
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'update',
      extensionId: 'ext.other',
      success: true,
      error: null
    })
    expect(state.pendingExtensionOperation).not.toBeNull()
    expect(state.extensionOperationResult).toBeNull()

    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'update',
      extensionId: 'EXT.TARGET',
      success: true,
      error: null
    })
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      extensionId: 'ext.target',
      operation: 'update',
      success: true,
      error: null,
      message: '已更新扩展「任务栏控制」。'
    })
    expect(setMessage).toHaveBeenCalledWith('已更新扩展「任务栏控制」。', 'success')

    extensions.updateExtension('ext.target')
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'update',
      extensionId: 'ext.target',
      success: false,
      error: '下载失败'
    })
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      operation: 'update',
      success: false,
      error: '下载失败',
      message: '更新扩展失败：下载失败'
    })
    expect(setMessage).toHaveBeenCalledWith('更新扩展失败：下载失败', 'error')
  })

  it('更新 60 秒未收到结果时清除等待态并提示未收到宿主响应', () => {
    const { state, setMessage, extensions } = createHarness({
      state: {
        extensions: [createExtension({ id: 'ext.target', version: '1.0.0' })],
        extensionCatalog: [createCatalogEntry({ id: 'ext.target', name: '任务栏控制', version: '2.0.0' })]
      }
    })

    extensions.updateExtension('ext.target')
    vi.advanceTimersByTime(59999)
    expect(state.pendingExtensionOperation).not.toBeNull()

    vi.advanceTimersByTime(1)
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      operation: 'update',
      extensionId: 'ext.target',
      success: false,
      timedOut: true,
      error: '未收到宿主响应。',
      message: '更新扩展失败：未收到宿主响应。'
    })
    expect(setMessage).toHaveBeenCalledWith('更新扩展失败：未收到宿主响应。', 'error')
  })
})
