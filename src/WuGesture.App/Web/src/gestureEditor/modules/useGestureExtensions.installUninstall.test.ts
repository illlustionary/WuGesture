import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { createCatalogEntry, createExtension } from '@/utils/extensions/testFixtures'
import { createHarness } from './useGestureExtensions.testSupport'

describe('useGestureExtensions 安装与卸载', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('安装发送 install-extension 并记录等待态；忽略空 id 与进行中的重复触发', () => {
    const { state, post, extensions } = createHarness({
      state: { extensionCatalog: [createCatalogEntry(), createCatalogEntry({ id: 'ext.other', name: '其他插件' })] }
    })

    extensions.installExtension('  ')
    expect(post).not.toHaveBeenCalled()

    extensions.installExtension('wugesture.volume-wheel')
    expect(post).toHaveBeenCalledWith({
      type: WEBVIEW_MESSAGE_TYPES.installExtension,
      extensionId: 'wugesture.volume-wheel'
    })
    expect(state.pendingExtensionOperation).toEqual({
      extensionId: 'wugesture.volume-wheel',
      operation: 'install'
    })
    expect(state.extensionOperationResult).toBeNull()

    extensions.installExtension('ext.other')
    expect(post).toHaveBeenCalledTimes(1)
  })

  it('卸载发送带 confirmed: true 的 uninstall-extension 并记录等待态', () => {
    const { state, post, extensions } = createHarness()

    extensions.uninstallExtension('wugesture.taskbar-control')

    expect(post).toHaveBeenCalledWith({
      type: WEBVIEW_MESSAGE_TYPES.uninstallExtension,
      extensionId: 'wugesture.taskbar-control',
      confirmed: true
    })
    expect(state.pendingExtensionOperation).toEqual({
      extensionId: 'wugesture.taskbar-control',
      operation: 'uninstall'
    })
  })

  it('浏览器预览或不在索引中的安装请求直接给出失败结果，不发送消息', () => {
    const preview = createHarness({ available: false })
    preview.extensions.installExtension('wugesture.volume-wheel')
    expect(preview.post).not.toHaveBeenCalled()
    expect(preview.state.pendingExtensionOperation).toBeNull()
    expect(preview.state.extensionOperationResult).toMatchObject({
      operation: 'install',
      extensionId: 'wugesture.volume-wheel',
      success: false,
      message: expect.stringContaining('浏览器预览')
    })
    expect(preview.setMessage).toHaveBeenCalledWith(expect.stringContaining('浏览器预览'), 'error')

    const desktop = createHarness()
    desktop.extensions.installExtension('missing.ext')
    expect(desktop.post).not.toHaveBeenCalled()
    expect(desktop.state.pendingExtensionOperation).toBeNull()
    expect(desktop.state.extensionOperationResult).toMatchObject({
      operation: 'install',
      success: false,
      message: expect.stringContaining('安装扩展失败')
    })
  })

  it('已安装扩展再次安装直接失败；未安装扩展卸载直接失败', () => {
    const { state, post, extensions } = createHarness({
      state: { extensionCatalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', name: '任务栏控制' })] }
    })

    extensions.installExtension('wugesture.taskbar-control')
    expect(post).not.toHaveBeenCalled()
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      operation: 'install',
      success: false,
      error: '该扩展已安装。'
    })

    extensions.uninstallExtension('missing.ext')
    expect(post).not.toHaveBeenCalled()
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      operation: 'uninstall',
      success: false
    })
    expect(state.extensionOperationResult?.message).toContain('卸载扩展失败')
  })

  it('卸载在浏览器预览中直接失败并提示', () => {
    const { state, post, setMessage, extensions } = createHarness({ available: false })

    extensions.uninstallExtension('wugesture.taskbar-control')

    expect(post).not.toHaveBeenCalled()
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({ operation: 'uninstall', success: false })
    expect(setMessage).toHaveBeenCalledWith(expect.stringContaining('浏览器预览'), 'error')
  })

  it('安装成功结果按 extensionId + operation 匹配，使用索引名称写入结果并提示', () => {
    const { state, setMessage, extensions } = createHarness({
      state: { extensionCatalog: [createCatalogEntry()] }
    })

    extensions.installExtension('wugesture.volume-wheel')

    // 不匹配的 operation 或 extensionId 不会清除等待态
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'uninstall',
      extensionId: 'wugesture.volume-wheel',
      success: true,
      error: null
    })
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'install',
      extensionId: 'ext.other',
      success: true,
      error: null
    })
    expect(state.pendingExtensionOperation).not.toBeNull()
    expect(state.extensionOperationResult).toBeNull()

    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'install',
      extensionId: 'WUGESTURE.VOLUME-WHEEL',
      success: true,
      error: null
    })

    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      extensionId: 'wugesture.volume-wheel',
      operation: 'install',
      success: true,
      error: null,
      message: '已安装扩展「滚轮音量」。'
    })
    expect(setMessage).toHaveBeenCalledWith('已安装扩展「滚轮音量」。', 'success')
  })

  it('卸载成功与失败结果写入对应文案并提示', () => {
    const { state, setMessage, extensions } = createHarness()

    extensions.uninstallExtension('wugesture.taskbar-control')
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'uninstall',
      extensionId: 'wugesture.taskbar-control',
      success: true,
      error: null
    })
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      success: true,
      message: '已卸载扩展「任务栏控制」。'
    })
    expect(setMessage).toHaveBeenCalledWith('已卸载扩展「任务栏控制」。', 'success')

    extensions.uninstallExtension('wugesture.taskbar-control')
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'uninstall',
      extensionId: 'wugesture.taskbar-control',
      success: false,
      error: '目录被占用'
    })
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      success: false,
      error: '目录被占用',
      message: '卸载扩展失败：目录被占用'
    })
    expect(setMessage).toHaveBeenCalledWith('卸载扩展失败：目录被占用', 'error')
  })

  it('60 秒未收到操作结果时清除等待态并提示未收到宿主响应', () => {
    const { state, setMessage, extensions } = createHarness({
      state: { extensionCatalog: [createCatalogEntry()] }
    })

    extensions.installExtension('wugesture.volume-wheel')
    vi.advanceTimersByTime(59999)
    expect(state.pendingExtensionOperation).not.toBeNull()

    vi.advanceTimersByTime(1)
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult).toMatchObject({
      operation: 'install',
      extensionId: 'wugesture.volume-wheel',
      success: false,
      timedOut: true,
      error: '未收到宿主响应。'
    })
    expect(state.extensionOperationResult?.message).toBe('安装扩展失败：未收到宿主响应。')
    expect(setMessage).toHaveBeenCalledWith('安装扩展失败：未收到宿主响应。', 'error')
  })

  it('收到 extensions 列表不强行清除挂起的安装/卸载操作', () => {
    const { state, extensions } = createHarness({
      state: { extensionCatalog: [createCatalogEntry()] }
    })

    extensions.installExtension('wugesture.volume-wheel')
    extensions.handleExtensionsMessage({
      type: WEBVIEW_MESSAGE_TYPES.extensions,
      extensions: [createExtension(), createExtension({ id: 'wugesture.volume-wheel', name: '滚轮音量' })],
      extensionsDirectory: 'C:/extensions'
    })

    expect(state.extensions).toHaveLength(2)
    expect(state.pendingExtensionOperation).toEqual({
      extensionId: 'wugesture.volume-wheel',
      operation: 'install'
    })

    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'install',
      extensionId: 'wugesture.volume-wheel',
      success: true,
      error: null
    })
    expect(state.pendingExtensionOperation).toBeNull()
    expect(state.extensionOperationResult?.message).toBe('已安装扩展「滚轮音量」。')
  })

  it('clearExtensionOperationResult 只清空结果提示', () => {
    const { state, extensions } = createHarness({
      state: { extensionCatalog: [createCatalogEntry()] }
    })

    extensions.installExtension('wugesture.volume-wheel')
    extensions.handleExtensionOperationResult({
      type: WEBVIEW_MESSAGE_TYPES.extensionOperationResult,
      operation: 'install',
      extensionId: 'wugesture.volume-wheel',
      success: true,
      error: null
    })
    expect(state.extensionOperationResult).not.toBeNull()

    extensions.clearExtensionOperationResult()
    expect(state.extensionOperationResult).toBeNull()
    expect(state.extensions).toHaveLength(1)
  })
})
