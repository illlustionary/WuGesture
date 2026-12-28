import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { WEBVIEW_MESSAGE_TYPES } from '@/constants/gestureEditorOptions'
import { BROWSER_PREVIEW_CATALOG_ERROR } from './useGestureExtensions'
import { createCatalogEntry } from '@/utils/extensions/testFixtures'
import { createHarness } from './useGestureExtensions.testSupport'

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
      keywords: ['volume', 'wheel', 'audio', 'extra-catalog-keyword']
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
