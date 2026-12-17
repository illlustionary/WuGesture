import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import { createDefaultUiSettings } from '@/utils/gestureEditorNormalizers'

const holder = vi.hoisted(() => ({
  uiSettings: null as null | ReturnType<typeof createDefaultUiSettings>
}))

vi.mock('@/gestureEditor/context/gestureEditorContext', () => ({
  useGestureEditorContext: () => ({
    state: {
      get uiSettings() {
        return holder.uiSettings
      }
    },
    getUiSettingsSnapshot: () => structuredClone(holder.uiSettings),
    saveUiSettings: vi.fn(),
    resetUiSettings: vi.fn()
  })
}))

import ThemeSettingsPage from './index.vue'

function renderPage(): Promise<string> {
  return renderToString(createSSRApp({ render: () => h(ThemeSettingsPage as unknown as Component) }))
}

describe('主题&外观设置页隐藏标题栏开关', () => {
  beforeEach(() => {
    holder.uiSettings = createDefaultUiSettings()
    vi.stubGlobal('window', {
      matchMedia: () => ({ matches: false, addEventListener: () => {}, removeEventListener: () => {} }),
      requestAnimationFrame: () => 0,
      cancelAnimationFrame: () => {}
    })
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('渲染「窗口」区块与「隐藏标题栏」开关，默认关闭', async () => {
    const html = await renderPage()

    expect(html).toContain('窗口')
    expect(html).toContain('隐藏标题栏')
    expect(html).toContain('隐藏自绘标题栏，页面铺满窗口')
    expect(html).toMatch(/role="switch"[^>]*aria-checked="false"/)
    expect(html).not.toMatch(/role="switch"[^>]*aria-checked="true"/)
  })

  it('配置开启后开关反映为选中状态', async () => {
    holder.uiSettings!.appearance.hideTitleBar = true

    const html = await renderPage()

    expect(html).toMatch(/role="switch"[^>]*aria-checked="true"/)
  })
})
