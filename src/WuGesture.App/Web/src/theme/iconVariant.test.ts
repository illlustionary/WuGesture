import { afterEach, describe, expect, it, vi } from 'vitest'
import { applyCachedUiStyle, applyUiStyle, UI_STYLE_CACHE_KEY } from './applyUiStyle'
import {
  applyCachedIconVariant,
  applyIconVariantPreference,
  currentIconVariant,
  currentIconVariantPreference,
  currentUiStyle,
  DEFAULT_ICON_VARIANT_PREFERENCE,
  ICON_VARIANT_CACHE_KEY,
  normalizeIconVariantPreference,
  resolveCurrentIconVariant,
  resolveIconVariant,
  setActiveIconVariantPreference,
  setActiveUiStyle,
  UI_STYLE_ICON_VARIANTS,
  type IconVariantPreference
} from './iconVariant'
import { DEFAULT_UI_STYLE, UI_STYLES } from './uiStyles'

function installDom(initialDataset: Record<string, string | undefined> = {}) {
  const dataset: Record<string, string | undefined> = { ...initialDataset }
  const store = new Map<string, string>()
  vi.stubGlobal('document', { documentElement: { dataset } })
  vi.stubGlobal('window', {
    localStorage: {
      getItem: (key: string) => store.get(key) ?? null,
      setItem: (key: string, value: string) => {
        store.set(key, value)
      },
      removeItem: (key: string) => {
        store.delete(key)
      }
    }
  })
  return { dataset, store }
}

afterEach(() => {
  vi.unstubAllGlobals()
  setActiveUiStyle(DEFAULT_UI_STYLE)
  setActiveIconVariantPreference(DEFAULT_ICON_VARIANT_PREFERENCE)
})

describe('normalizeIconVariantPreference', () => {
  it('只接受 auto / line / filled，空白与大小写宽松处理', () => {
    expect(normalizeIconVariantPreference('auto')).toBe('auto')
    expect(normalizeIconVariantPreference(' LINE ')).toBe('line')
    expect(normalizeIconVariantPreference('Filled')).toBe('filled')
    expect(normalizeIconVariantPreference('unknown')).toBe('auto')
    expect(normalizeIconVariantPreference('')).toBe('auto')
    expect(normalizeIconVariantPreference(undefined)).toBe('auto')
    expect(normalizeIconVariantPreference(null)).toBe('auto')
    expect(normalizeIconVariantPreference(42)).toBe('auto')
  })
})

describe('resolveIconVariant', () => {
  it('随界面风格联动：MD3 经典线性，Expressive 与 Fluent 填充', () => {
    expect(resolveIconVariant('default')).toBe('line')
    expect(resolveIconVariant('expressive')).toBe('filled')
    expect(resolveIconVariant('fluent')).toBe('filled')
  })

  it('忽略大小写与首尾空白，未知或非法风格回落线性', () => {
    expect(resolveIconVariant(' Fluent ')).toBe('filled')
    expect(resolveIconVariant('EXPRESSIVE')).toBe('filled')
    expect(resolveIconVariant('unknown-style')).toBe('line')
    expect(resolveIconVariant('')).toBe('line')
    expect(resolveIconVariant(undefined)).toBe('line')
    expect(resolveIconVariant(null)).toBe('line')
    expect(resolveIconVariant(42)).toBe('line')
  })

  it('显式 variant 覆盖风格联动结果', () => {
    expect(resolveIconVariant('default', 'filled')).toBe('filled')
    expect(resolveIconVariant('expressive', 'line')).toBe('line')
    expect(resolveIconVariant('fluent', 'line')).toBe('line')
    expect(resolveIconVariant('fluent', 'auto')).toBe('filled')
    expect(resolveIconVariant('default', 'auto')).toBe('line')
    expect(resolveIconVariant('unknown-style', 'filled')).toBe('filled')
  })

  it('手动偏好 line / filled 覆盖界面风格联动结果', () => {
    expect(resolveIconVariant('default', 'auto', 'filled')).toBe('filled')
    expect(resolveIconVariant('expressive', 'auto', 'line')).toBe('line')
    expect(resolveIconVariant('fluent', 'auto', 'line')).toBe('line')
    expect(resolveIconVariant('default', 'auto', 'line')).toBe('line')
    expect(resolveIconVariant('expressive', 'auto', 'filled')).toBe('filled')
    expect(resolveIconVariant('fluent', 'auto', 'filled')).toBe('filled')
    expect(resolveIconVariant('expressive', 'auto', 'unknown' as IconVariantPreference)).toBe('filled')
    expect(resolveIconVariant('default', 'auto', ' FILLED ' as IconVariantPreference)).toBe('filled')
  })

  it('显式 variant 优先级高于手动偏好', () => {
    expect(resolveIconVariant('expressive', 'line', 'filled')).toBe('line')
    expect(resolveIconVariant('default', 'filled', 'line')).toBe('filled')
    expect(resolveIconVariant('fluent', 'auto', 'line')).toBe('line')
  })

  it('每个已注册界面风格都显式登记了图标变体', () => {
    for (const style of UI_STYLES) {
      expect(UI_STYLE_ICON_VARIANTS[style.id], style.id).toBeDefined()
    }
  })
})

describe('界面风格切换驱动图标变体', () => {
  it('applyUiStyle 同步当前风格，auto 偏好下解析结果随风格切换而变化', () => {
    installDom()
    expect(resolveCurrentIconVariant()).toBe('line')

    expect(applyUiStyle('expressive', { cache: false })).toBe('expressive')
    expect(currentUiStyle.value).toBe('expressive')
    expect(resolveCurrentIconVariant()).toBe('filled')
    expect(resolveCurrentIconVariant('line')).toBe('line')

    expect(applyUiStyle('fluent', { cache: false })).toBe('fluent')
    expect(currentUiStyle.value).toBe('fluent')
    expect(resolveCurrentIconVariant()).toBe('filled')

    expect(applyUiStyle('default', { cache: false })).toBe(DEFAULT_UI_STYLE)
    expect(currentUiStyle.value).toBe(DEFAULT_UI_STYLE)
    expect(resolveCurrentIconVariant()).toBe('line')

    expect(applyUiStyle('unknown-style', { cache: false })).toBe(DEFAULT_UI_STYLE)
    expect(currentUiStyle.value).toBe(DEFAULT_UI_STYLE)
    expect(resolveCurrentIconVariant()).toBe('line')
  })

  it('applyUiStyle 未指定 cache: false 时照常写缓存并同步风格', () => {
    const { store } = installDom()
    applyUiStyle('fluent')
    expect(store.get(UI_STYLE_CACHE_KEY)).toBe('fluent')
    expect(currentUiStyle.value).toBe('fluent')
    expect(resolveCurrentIconVariant()).toBe('filled')
  })

  it('applyCachedUiStyle 按宿主注入值同步初始风格', () => {
    installDom({ uiStyle: 'fluent' })
    expect(applyCachedUiStyle()).toBe('fluent')
    expect(currentUiStyle.value).toBe('fluent')
    expect(resolveCurrentIconVariant()).toBe('filled')
  })

  it('applyCachedUiStyle 无宿主注入时回落 default 线性', () => {
    installDom()
    expect(applyCachedUiStyle()).toBe(DEFAULT_UI_STYLE)
    expect(currentUiStyle.value).toBe(DEFAULT_UI_STYLE)
    expect(resolveCurrentIconVariant()).toBe('line')
  })

  it('applyCachedUiStyle 宿主注入非法值时回落 default 线性', () => {
    installDom({ uiStyle: 'Not Valid!' })
    expect(applyCachedUiStyle()).toBe(DEFAULT_UI_STYLE)
    expect(currentUiStyle.value).toBe(DEFAULT_UI_STYLE)
    expect(resolveCurrentIconVariant()).toBe('line')
  })
})

describe('手动图标风格偏好', () => {
  it('切换界面风格不改变手动选择的 line / filled', () => {
    installDom()
    applyIconVariantPreference('filled', { cache: false })
    expect(currentIconVariantPreference.value).toBe('filled')
    expect(currentIconVariant.value).toBe('filled')
    expect(resolveCurrentIconVariant()).toBe('filled')

    applyUiStyle('expressive', { cache: false })
    expect(resolveCurrentIconVariant()).toBe('filled')
    applyUiStyle('fluent', { cache: false })
    expect(resolveCurrentIconVariant()).toBe('filled')
    applyUiStyle('default', { cache: false })
    expect(resolveCurrentIconVariant()).toBe('filled')

    applyIconVariantPreference('line', { cache: false })
    applyUiStyle('fluent', { cache: false })
    expect(resolveCurrentIconVariant()).toBe('line')
    expect(currentIconVariant.value).toBe('line')
    expect(resolveCurrentIconVariant('filled')).toBe('filled')
  })

  it('切回 auto 后恢复随界面风格联动', () => {
    installDom()
    applyUiStyle('expressive', { cache: false })
    applyIconVariantPreference('line', { cache: false })
    expect(resolveCurrentIconVariant()).toBe('line')

    applyIconVariantPreference('auto', { cache: false })
    expect(currentIconVariantPreference.value).toBe('auto')
    expect(resolveCurrentIconVariant()).toBe('filled')

    applyUiStyle('default', { cache: false })
    expect(resolveCurrentIconVariant()).toBe('line')
  })

  it('显式 AppIcon variant 优先于手动偏好与界面风格', () => {
    installDom()
    applyUiStyle('expressive', { cache: false })
    applyIconVariantPreference('filled', { cache: false })
    expect(resolveCurrentIconVariant('line')).toBe('line')
    expect(resolveCurrentIconVariant('filled')).toBe('filled')
    expect(resolveCurrentIconVariant('auto')).toBe('filled')
  })

  it('applyIconVariantPreference 默认写缓存，cache: false 时不写', () => {
    const { store } = installDom()
    applyIconVariantPreference('filled')
    expect(store.get(ICON_VARIANT_CACHE_KEY)).toBe('filled')

    applyIconVariantPreference('line', { cache: false })
    expect(store.get(ICON_VARIANT_CACHE_KEY)).toBe('filled')
    expect(currentIconVariantPreference.value).toBe('line')
  })

  it('applyCachedIconVariant 读取缓存偏好，非法缓存回落 auto 并清理', () => {
    installDom()
    expect(applyCachedIconVariant()).toBe('auto')
    expect(applyCachedIconVariant()).toBe(DEFAULT_ICON_VARIANT_PREFERENCE)

    const cached = installDom()
    cached.store.set(ICON_VARIANT_CACHE_KEY, 'filled')
    expect(applyCachedIconVariant()).toBe('filled')
    expect(currentIconVariant.value).toBe('filled')

    const invalid = installDom()
    invalid.store.set(ICON_VARIANT_CACHE_KEY, 'bogus')
    expect(applyCachedIconVariant()).toBe('auto')
    expect(invalid.store.get(ICON_VARIANT_CACHE_KEY)).toBeUndefined()
  })
})
