import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { BROWSER_PREVIEW_CATALOG_ERROR, useGestureExtensions, type ExtensionsModuleState } from './useGestureExtensions'
import type { ExtensionCatalogEntry, ExtensionSnapshot } from '@/utils/extensions'

function createExtension(overrides: Partial<ExtensionSnapshot> = {}): ExtensionSnapshot {
  return {
    id: 'wugesture.taskbar-control',
    name: '任务栏控制',
    version: '1.0.0',
    author: 'tester',
    description: null,
    license: 'MIT',
    keywords: ['taskbar'],
    status: 'loaded',
    enabled: true,
    apiVersion: 1,
    minHostVersion: '1.18.0',
    error: null,
    directory: '',
    actions: [{ id: 'hide', displayName: '隐藏任务栏', description: null }],
    ...overrides
  }
}

function createCatalogEntry(overrides: Partial<ExtensionCatalogEntry> = {}): ExtensionCatalogEntry {
  return {
    id: 'wugesture.volume-wheel',
    name: '滚轮音量',
    version: '2.1.0',
    author: 'catalog-author',
    description: '通过滚轮调节系统音量',
    license: 'Apache-2.0',
    homepage: 'https://example.com/volume-wheel',
    keywords: ['volume', 'wheel'],
    minHostVersion: '1.18.0',
    apiVersion: 1,
    size: 20480,
    ...overrides
  }
}

function createState(overrides: Partial<ExtensionsModuleState> = {}): ExtensionsModuleState {
  return {
    extensions: [createExtension()],
    extensionsDirectory: 'C:/extensions',
    extensionsLoaded: true,
    pendingExtensionAction: null,
    pendingExtensionToggle: null,
    extensionActionResult: null,
    extensionCatalog: [],
    extensionCatalogLoaded: false,
    extensionCatalogLoading: false,
    extensionCatalogError: null,
    pendingExtensionOperation: null,
    extensionOperationResult: null,
    pendingExtensionReload: false,
    ...overrides
  }
}

function createHarness({
  available = true,
  state: stateOverrides = {}
}: { available?: boolean; state?: Partial<ExtensionsModuleState> } = {}) {
  const state = createState(stateOverrides)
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

describe('useGestureExtensions 插件索引', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('请求插件索引发送 get-extension-catalog 并进入加载态，收到响应后写入索引与错误', () => {
    const { state, postSilent, extensions } = createHarness()

    extensions.requestExtensionCatalog()

    expect(postSilent).toHaveBeenCalledWith({ type: WEBVIEW_MESSAGE_TYPES.getExtensionCatalog })
    expect(state.extensionCatalogLoading).toBe(true)
    expect(state.extensionCatalogError).toBeNull()
    expect(state.extensionCatalogLoaded).toBe(false)

    extensions.handleExtensionCatalogMessage({
      type: WEBVIEW_MESSAGE_TYPES.extensionCatalog,
      entries: [createCatalogEntry(), { id: 'dup', name: '重复' }, { id: '' }],
      error: null
    })

    expect(state.extensionCatalogLoaded).toBe(true)
    expect(state.extensionCatalogLoading).toBe(false)
    expect(state.extensionCatalogError).toBeNull()
    expect(state.extensionCatalog).toHaveLength(2)
    expect(state.extensionCatalog[0]).toMatchObject({
      id: 'wugesture.volume-wheel',
      name: '滚轮音量',
      version: '2.1.0',
      keywords: ['volume', 'wheel']
    })
  })

  it('索引响应携带 error 时写入错误并保留已解析条目', () => {
    const { state, extensions } = createHarness()

    extensions.requestExtensionCatalog()
    extensions.handleExtensionCatalogMessage({
      type: WEBVIEW_MESSAGE_TYPES.extensionCatalog,
      entries: [createCatalogEntry()],
      error: '  部分条目解析失败  '
    })

    expect(state.extensionCatalog).toHaveLength(1)
    expect(state.extensionCatalogError).toBe('部分条目解析失败')
    expect(state.extensionCatalogLoaded).toBe(true)
    expect(state.extensionCatalogLoading).toBe(false)
  })

  it('浏览器预览不发送请求，标记已加载并给出浏览器预览错误文案', () => {
    const { state, postSilent, extensions } = createHarness({ available: false })

    extensions.requestExtensionCatalog()

    expect(postSilent).not.toHaveBeenCalled()
    expect(state.extensionCatalog).toEqual([])
    expect(state.extensionCatalogLoaded).toBe(true)
    expect(state.extensionCatalogLoading).toBe(false)
    expect(state.extensionCatalogError).toBe(BROWSER_PREVIEW_CATALOG_ERROR)
    expect(state.extensionCatalogError).toContain('浏览器预览')
  })

  it('15 秒未收到索引响应时结束加载态并提示超时', () => {
    const { state, extensions } = createHarness()

    extensions.requestExtensionCatalog()
    vi.advanceTimersByTime(14999)
    expect(state.extensionCatalogLoading).toBe(true)
    expect(state.extensionCatalogLoaded).toBe(false)

    vi.advanceTimersByTime(1)
    expect(state.extensionCatalogLoading).toBe(false)
    expect(state.extensionCatalogLoaded).toBe(true)
    expect(state.extensionCatalogError).toContain('超时')
  })

  it('响应先到达后，原请求的超时定时器不会再覆盖索引状态', () => {
    const { state, extensions } = createHarness()

    extensions.requestExtensionCatalog()
    extensions.handleExtensionCatalogMessage({
      type: WEBVIEW_MESSAGE_TYPES.extensionCatalog,
      entries: [createCatalogEntry()],
      error: null
    })
    vi.advanceTimersByTime(60000)

    expect(state.extensionCatalogError).toBeNull()
    expect(state.extensionCatalog).toHaveLength(1)
    expect(state.extensionCatalogLoaded).toBe(true)
  })
})

describe('useGestureExtensions 安装、卸载与更新', () => {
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
