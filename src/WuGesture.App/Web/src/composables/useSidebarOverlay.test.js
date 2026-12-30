import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick, reactive } from 'vue'
import { useSidebarOverlay } from './useSidebarOverlay'

function createEditor(sidebar = {}) {
  const uiSettings = reactive({
    sidebar: {
      collapsed: false,
      iconOnly: false,
      width: 256,
      revealDistance: 24,
      ...sidebar
    }
  })
  const saved = []
  const editor = {
    state: { uiSettings },
    getUiSettingsSnapshot() {
      return JSON.parse(JSON.stringify(uiSettings))
    },
    saveUiSettings(next) {
      saved.push(structuredClone(next))
      uiSettings.sidebar.collapsed = next.sidebar.collapsed
      uiSettings.sidebar.iconOnly = next.sidebar.iconOnly
      uiSettings.sidebar.width = next.sidebar.width
    }
  }
  return { editor, saved }
}

function installWindowStub() {
  const listeners = new Map()
  vi.stubGlobal('window', {
    addEventListener: vi.fn((type, listener) => {
      const set = listeners.get(type) ?? new Set()
      set.add(listener)
      listeners.set(type, set)
    }),
    removeEventListener: vi.fn((type, listener) => {
      listeners.get(type)?.delete(listener)
    }),
    setTimeout: vi.fn(),
    clearTimeout: vi.fn(),
    requestAnimationFrame: vi.fn(() => 1),
    cancelAnimationFrame: vi.fn(),
    matchMedia: vi.fn(() => ({ matches: true }))
  })
}

describe('useSidebarOverlay 三态循环', () => {
  beforeEach(() => {
    installWindowStub()
    vi.spyOn(console, 'warn').mockImplementation(() => {})
  })

  afterEach(() => {
    vi.restoreAllMocks()
    vi.unstubAllGlobals()
  })

  it('底部按钮依次切换 完整展开 → 仅图标 → 悬浮展开 → 完整展开，并持久化 collapsed 与 iconOnly', async () => {
    const { editor, saved } = createEditor()
    const sidebar = useSidebarOverlay(editor)

    expect(sidebar.sidebarMode.value).toBe('expanded')
    expect(sidebar.isRail.value).toBe(false)

    sidebar.cycleSidebarMode()
    await nextTick()
    expect(sidebar.sidebarMode.value).toBe('rail')
    expect(sidebar.isRail.value).toBe(true)
    expect(saved.at(-1)?.sidebar).toMatchObject({ collapsed: false, iconOnly: true })

    sidebar.cycleSidebarMode()
    await nextTick()
    expect(sidebar.sidebarMode.value).toBe('collapsed')
    expect(sidebar.isCollapsed.value).toBe(true)
    expect(sidebar.isInLayout.value).toBe(false)
    expect(saved.at(-1)?.sidebar).toMatchObject({ collapsed: true, iconOnly: true })

    sidebar.cycleSidebarMode()
    await nextTick()
    expect(sidebar.sidebarMode.value).toBe('expanded')
    expect(sidebar.isCollapsed.value).toBe(false)
    expect(sidebar.isIconOnly.value).toBe(false)
    expect(sidebar.isInLayout.value).toBe(true)
    expect(saved.at(-1)?.sidebar).toMatchObject({ collapsed: false, iconOnly: false })
  })

  it('从持久化的收起态点击一次回到完整展开', async () => {
    const { editor, saved } = createEditor({ collapsed: true, iconOnly: true })
    const sidebar = useSidebarOverlay(editor)

    expect(sidebar.sidebarMode.value).toBe('collapsed')
    expect(sidebar.isInLayout.value).toBe(false)

    sidebar.cycleSidebarMode()
    await nextTick()
    expect(sidebar.sidebarMode.value).toBe('expanded')
    expect(saved.at(-1)?.sidebar).toMatchObject({ collapsed: false, iconOnly: false })
  })

  it('从设置页切换到仅图标或完整展开时同步本地模式', async () => {
    const { editor } = createEditor()
    const sidebar = useSidebarOverlay(editor)

    editor.state.uiSettings.sidebar.iconOnly = true
    await nextTick()
    expect(sidebar.sidebarMode.value).toBe('rail')

    editor.state.uiSettings.sidebar.iconOnly = false
    await nextTick()
    expect(sidebar.sidebarMode.value).toBe('expanded')
  })
})
