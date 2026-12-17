import { describe, expect, it, vi } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'

const store = vi.hoisted(() => ({
  exclusionsWithIcons: [] as Array<{
    application: Record<string, unknown>
    icon: string
    fallbackGlyph: string
  }>,
  hasExclusions: false,
  openExcludedApplicationPicker: vi.fn(),
  removeExcludedApplication: vi.fn(),
  updateExcludedApplication: vi.fn()
}))

vi.mock('vue-router', () => ({
  useRoute: () => ({ query: {} })
}))
vi.mock('@/gestureEditor/stores/useGestureExclusionsStore', () => ({
  useGestureExclusionsStore: () => store
}))
vi.mock('@/gestureEditor/stores/useGestureQuickSearchStore', () => ({
  getApplicationKey: (application: Record<string, unknown>, index = 0) =>
    String(application.path || application.name || index)
}))

import ExclusionsPage from './index.vue'
import { updateExclusionDisableEdgeActions, updateExclusionDisableGestures } from './exclusionToggles'

function renderPage(): Promise<string> {
  return renderToString(createSSRApp({ render: () => h(ExclusionsPage as unknown as Component) }))
}

describe('排除项页面双开关', () => {
  it('空态文案与页面描述说明可按需禁用手势或边缘操作', async () => {
    store.exclusionsWithIcons = []
    store.hasExclusions = false

    const html = await renderPage()

    expect(html).toContain('按需禁用这些程序的手势或边缘操作')
    expect(html).toContain('暂无排除项。')
    expect(html).not.toContain('同时禁用边缘操作')
  })

  it('每行渲染「禁用手势」与「禁用边缘操作」两个独立开关并反映各自状态', async () => {
    store.exclusionsWithIcons = [
      {
        application: {
          name: 'notepad',
          displayName: '记事本',
          path: 'C:\\Windows\\notepad.exe',
          disableGestures: true,
          disableEdgeActions: false
        },
        icon: '',
        fallbackGlyph: '记'
      },
      {
        application: {
          name: 'code',
          displayName: 'Code',
          path: 'C:\\Tools\\code.exe',
          disableGestures: false,
          disableEdgeActions: true
        },
        icon: '',
        fallbackGlyph: 'C'
      }
    ]
    store.hasExclusions = true

    const html = await renderPage()

    expect(html).toContain('按需禁用这些程序的手势或边缘操作')
    expect(html).toContain('data-exclusion-toggle="gestures"')
    expect(html).toContain('data-exclusion-toggle="edge-actions"')
    expect(html).toContain('禁用手势')
    expect(html).toContain('禁用边缘操作')
    expect(html).not.toContain('同时禁用边缘操作')

    const gestureStates = [
      ...html.matchAll(/data-exclusion-toggle="gestures"[\s\S]*?aria-checked="(true|false)"/g)
    ].map(match => match[1])
    const edgeStates = [
      ...html.matchAll(/data-exclusion-toggle="edge-actions"[\s\S]*?aria-checked="(true|false)"/g)
    ].map(match => match[1])

    expect(gestureStates).toEqual(['true', 'false'])
    expect(edgeStates).toEqual(['false', 'true'])
  })

  it('开关变更处理函数各自提交独立的保存补丁', () => {
    const updateExcludedApplication = vi.fn()
    const fakeStore = { updateExcludedApplication }
    const application = { disableGestures: false, disableEdgeActions: true }

    updateExclusionDisableGestures(fakeStore, application)
    expect(updateExcludedApplication).toHaveBeenLastCalledWith(application, { disableGestures: false })

    updateExclusionDisableEdgeActions(fakeStore, application)
    expect(updateExcludedApplication).toHaveBeenLastCalledWith(application, { disableEdgeActions: true })

    application.disableGestures = true
    application.disableEdgeActions = false
    updateExclusionDisableGestures(fakeStore, application)
    updateExclusionDisableEdgeActions(fakeStore, application)
    expect(updateExcludedApplication).toHaveBeenNthCalledWith(3, application, { disableGestures: true })
    expect(updateExcludedApplication).toHaveBeenNthCalledWith(4, application, { disableEdgeActions: false })
    expect(updateExcludedApplication).toHaveBeenCalledTimes(4)
  })
})
