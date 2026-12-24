import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createSSRApp, h } from 'vue'
import { renderToString } from 'vue/server-renderer'
import AppToastHost from './AppToastHost.vue'
import { useAppToast } from '@/composables/useAppToast'
import { applyUiStyle } from '@/theme/applyUiStyle'
import {
  applyIconVariantPreference,
  DEFAULT_ICON_VARIANT_PREFERENCE,
  setActiveIconVariantPreference,
  setActiveUiStyle
} from '@/theme/iconVariant'
import { DEFAULT_UI_STYLE } from '@/theme/uiStyles'

function installDom() {
  const dataset: Record<string, string | undefined> = {}
  vi.stubGlobal('document', { documentElement: { dataset } })
  vi.stubGlobal('window', {
    localStorage: { getItem: () => null, setItem: () => {}, removeItem: () => {} }
  })
  return dataset
}

function renderHost(): Promise<string> {
  return renderToString(createSSRApp({ render: () => h(AppToastHost) }))
}

beforeEach(() => {
  installDom()
  applyUiStyle(DEFAULT_UI_STYLE, { cache: false })
  applyIconVariantPreference(DEFAULT_ICON_VARIANT_PREFERENCE, { cache: false })
  useAppToast().clear()
})

afterEach(() => {
  useAppToast().clear()
  vi.unstubAllGlobals()
  setActiveUiStyle(DEFAULT_UI_STYLE)
  setActiveIconVariantPreference(DEFAULT_ICON_VARIANT_PREFERENCE)
})

describe('AppToastHost', () => {
  it('没有提示时仅渲染空的宿主容器', async () => {
    const html = await renderHost()
    expect(html).toContain('data-app-toast-host')
    expect(html).not.toContain('data-app-toast=')
  })

  it('按状态渲染图标、角色与关闭按钮', async () => {
    useAppToast().show('已重载扩展。', 'success')
    useAppToast().show('重载扩展失败：目录不可读', 'error')
    useAppToast().show('扩展没有变化。', 'idle')

    const html = await renderHost()

    expect(html).toContain('data-app-toast="success"')
    expect(html).toContain('role="status"')
    expect(html).toContain('已重载扩展。')

    expect(html).toContain('data-app-toast="error"')
    expect(html).toContain('role="alert"')
    expect(html).toContain('重载扩展失败：目录不可读')

    expect(html).toContain('data-app-toast="info"')
    expect(html).toContain('扩展没有变化。')

    expect(html.match(/aria-label="关闭提示"/g)).toHaveLength(3)
    expect(html).toContain('app-toast__icon')
    expect(html).toContain('app-toast__message')
  })
})
