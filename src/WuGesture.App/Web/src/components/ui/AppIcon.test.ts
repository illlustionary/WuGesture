import { afterEach, describe, expect, it, vi } from 'vitest'
import { createSSRApp, h } from 'vue'
import { renderToString } from 'vue/server-renderer'
import AppIcon from './AppIcon.vue'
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

interface IconTestProps {
  name: string
  size?: number | string
  variant?: 'default' | 'auto' | 'line' | 'filled'
  selected?: boolean
}

function renderIcon(props: IconTestProps): Promise<string> {
  return renderToString(createSSRApp({ render: () => h(AppIcon, props) }))
}

afterEach(() => {
  vi.unstubAllGlobals()
  setActiveUiStyle(DEFAULT_UI_STYLE)
  setActiveIconVariantPreference(DEFAULT_ICON_VARIANT_PREFERENCE)
})

describe('AppIcon', () => {
  it('渲染 SVG 并保留尺寸与 aria-hidden 行为', async () => {
    installDom()
    applyUiStyle(DEFAULT_UI_STYLE, { cache: false })
    const html = await renderIcon({ name: 'add' })
    expect(html).toContain('<svg')
    expect(html).toContain('width="20"')
    expect(html).toContain('height="20"')
    expect(html).toContain('aria-hidden="true"')
    expect(html).toContain('fill="currentColor"')

    const sized = await renderIcon({ name: 'add', size: 24 })
    expect(sized).toContain('width="24"')
    expect(sized).toContain('height="24"')
  })

  it('默认偏好下未选中为空心线性，selected 时切换为实心填充；显式 variant 仍优先', async () => {
    installDom()
    applyUiStyle('expressive', { cache: false })
    const line = await renderIcon({ name: 'folder' })
    const filled = await renderIcon({ name: 'folder', selected: true })

    expect(filled).not.toBe(line)
    expect(await renderIcon({ name: 'folder', selected: false })).toBe(line)
    expect(await renderIcon({ name: 'folder', selected: true, variant: 'line' })).toBe(line)
    expect(await renderIcon({ name: 'folder', selected: false, variant: 'filled' })).toBe(filled)

    // 切换界面风格不改变默认偏好的空心/选中实心语义。
    applyUiStyle(DEFAULT_UI_STYLE, { cache: false })
    expect(await renderIcon({ name: 'folder' })).toBe(line)
    expect(await renderIcon({ name: 'folder', selected: true })).toBe(filled)
  })

  it('跟随界面风格 auto：MD3 经典线性，Expressive 与 Fluent 填充（忽略 selected）', async () => {
    installDom()
    applyIconVariantPreference('auto', { cache: false })
    applyUiStyle(DEFAULT_UI_STYLE, { cache: false })
    const line = await renderIcon({ name: 'sparkle' })

    applyUiStyle('expressive', { cache: false })
    const expressive = await renderIcon({ name: 'sparkle' })
    expect(await renderIcon({ name: 'sparkle', selected: true })).toBe(expressive)

    applyUiStyle('fluent', { cache: false })
    const fluent = await renderIcon({ name: 'sparkle' })

    expect(expressive).toBe(fluent)
    expect(expressive).not.toBe(line)
  })

  it('显式 variant 覆盖随风格联动的结果', async () => {
    installDom()
    applyIconVariantPreference('auto', { cache: false })
    applyUiStyle(DEFAULT_UI_STYLE, { cache: false })
    const line = await renderIcon({ name: 'folder' })
    const forcedFilled = await renderIcon({ name: 'folder', variant: 'filled' })
    expect(forcedFilled).not.toBe(line)

    applyUiStyle('fluent', { cache: false })
    const filled = await renderIcon({ name: 'folder' })
    const forcedLine = await renderIcon({ name: 'folder', variant: 'line' })
    const auto = await renderIcon({ name: 'folder', variant: 'auto' })

    expect(forcedFilled).toBe(filled)
    expect(forcedLine).toBe(line)
    expect(auto).toBe(filled)
  })

  it('手动图标风格偏好全局覆盖，切换界面风格保持手动选择，显式 variant 仍优先', async () => {
    installDom()
    applyIconVariantPreference('auto', { cache: false })
    applyUiStyle(DEFAULT_UI_STYLE, { cache: false })
    const line = await renderIcon({ name: 'folder' })
    applyUiStyle('fluent', { cache: false })
    const filled = await renderIcon({ name: 'folder' })
    applyUiStyle(DEFAULT_UI_STYLE, { cache: false })

    applyIconVariantPreference('filled', { cache: false })
    expect(await renderIcon({ name: 'folder' })).toBe(filled)
    expect(await renderIcon({ name: 'folder', variant: 'line' })).toBe(line)

    // 手动选择后切换界面风格不改变图标变体。
    applyUiStyle('expressive', { cache: false })
    expect(await renderIcon({ name: 'folder' })).toBe(filled)

    applyIconVariantPreference('line', { cache: false })
    expect(await renderIcon({ name: 'folder', variant: 'auto' })).toBe(line)
    expect(await renderIcon({ name: 'folder', selected: true })).toBe(line)
    expect(await renderIcon({ name: 'folder', variant: 'filled' })).toBe(filled)

    // 切回跟随界面风格后恢复联动。
    applyIconVariantPreference('auto', { cache: false })
    expect(await renderIcon({ name: 'folder' })).toBe(filled)
    applyUiStyle(DEFAULT_UI_STYLE, { cache: false })
    expect(await renderIcon({ name: 'folder' })).toBe(line)

    // 切回默认后恢复未选中空心、选中实心。
    applyIconVariantPreference('default', { cache: false })
    applyUiStyle('expressive', { cache: false })
    expect(await renderIcon({ name: 'folder' })).toBe(line)
    expect(await renderIcon({ name: 'folder', selected: true })).toBe(filled)
  })

  it('未知图标名回退 circle-dashed', async () => {
    installDom()
    applyUiStyle('fluent', { cache: false })
    expect(await renderIcon({ name: 'not-exist' })).toBe(await renderIcon({ name: 'circle-dashed' }))
  })
})
