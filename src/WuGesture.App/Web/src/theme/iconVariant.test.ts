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
  it('只接受 default / auto / line / filled，空白与大小写宽松处理，非法值回落 default', () => {
    expect(normalizeIconVariantPreference('default')).toBe('default')
    expect(normalizeIconVariantPreference(' DEFAULT ')).toBe('default')
    expect(normalizeIconVariantPreference('auto')).toBe('auto')
    expect(normalizeIconVariantPreference(' LINE ')).toBe('line')
    expect(normalizeIconVariantPreference('Filled')).toBe('filled')
    expect(normalizeIconVariantPreference('unknown')).toBe('default')
    expect(normalizeIconVariantPreference('')).toBe('default')
    expect(normalizeIconVariantPreference(undefined)).toBe('default')
    expect(normalizeIconVariantPreference(null)).toBe('default')
    expect(normalizeIconVariantPreference(42)).toBe('default')
  })

  it('默认偏好为 default', () => {
    expect(DEFAULT_ICON_VARIANT_PREFERENCE).toBe('default')
  })
})

describe('resolveIconVariant', () => {
  it('默认偏好 default：未选中线性，选中/激活态填充，与界面风格无关', () => {
    expect(resolveIconVariant('default')).toBe('line')
    expect(resolveIconVariant('expressive')).toBe('line')
    expect(resolveIconVariant('fluent')).toBe('line')
    expect(resolveIconVariant('default', 'auto', 'default', true)).toBe('filled')
    expect(resolveIconVariant('expressive', 'auto', 'default', true)).toBe('filled')
    expect(resolveIconVariant('fluent', 'auto', 'default', true)).toBe('filled')
    expect(resolveIconVariant('fluent', 'auto', 'default', false)).toBe('line')
    expect(resolveIconVariant('default', 'default', 'default', true)).toBe('filled')
  })

  it('auto 偏好随界面风格联动：MD3 经典线性，Expressive 与 Fluent 填充（忽略选中态）', () => {
    expect(resolveIconVariant('default', 'auto', 'auto')).toBe('line')
    expect(resolveIconVariant('expressive', 'auto', 'auto')).toBe('filled')
    expect(resolveIconVariant('fluent', 'auto', 'auto')).toBe('filled')
    expect(resolveIconVariant('default', 'auto', 'auto', true)).toBe('line')
    expect(resolveIconVariant('expressive', 'auto', 'auto', false)).toBe('filled')
  })

  it('忽略大小写与首尾空白，未知或非法风格回落线性', () => {
    expect(resolveIconVariant(' Fluent ', 'auto', 'auto')).toBe('filled')
    expect(resolveIconVariant('EXPRESSIVE', 'auto', 'auto')).toBe('filled')
    expect(resolveIconVariant('unknown-style', 'auto', 'auto')).toBe('line')
    expect(resolveIconVariant('', 'auto', 'auto')).toBe('line')
    expect(resolveIconVariant(undefined, 'auto', 'auto')).toBe('line')
    expect(resolveIconVariant(null, 'auto', 'auto')).toBe('line')
    expect(resolveIconVariant(42, 'auto', 'auto')).toBe('line')
  })

  it('显式 variant 覆盖风格联动、手动偏好与选中态', () => {
    expect(resolveIconVariant('default', 'filled')).toBe('filled')
    expect(resolveIconVariant('expressive', 'line')).toBe('line')
    expect(resolveIconVariant('fluent', 'line')).toBe('line')
    expect(resolveIconVariant('fluent', 'line', 'default', true)).toBe('line')
    expect(resolveIconVariant('default', 'filled', 'default', false)).toBe('filled')
    expect(resolveIconVariant('fluent', 'auto', 'auto')).toBe('filled')
    expect(resolveIconVariant('default', 'auto', 'auto')).toBe('line')
    expect(resolveIconVariant('unknown-style', 'filled')).toBe('filled')
  })

  it('手动偏好 line / filled 全局覆盖界面风格与选中态', () => {
    expect(resolveIconVariant('default', 'auto', 'filled', false)).toBe('filled')
    expect(resolveIconVariant('default', 'auto', 'filled', true)).toBe('filled')
    expect(resolveIconVariant('expressive', 'auto', 'line', false)).toBe('line')
    expect(resolveIconVariant('fluent', 'auto', 'line', true)).toBe('line')
    expect(resolveIconVariant('expressive', 'auto', 'line', true)).toBe('line')
    expect(resolveIconVariant('default', 'auto', 'line', false)).toBe('line')
    expect(resolveIconVariant('expressive', 'auto', 'filled', false)).toBe('filled')
    expect(resolveIconVariant('fluent', 'auto', 'filled', false)).toBe('filled')
    expect(resolveIconVariant('default', 'auto', 'unknown' as IconVariantPreference)).toBe('line')
    expect(resolveIconVariant('expressive', 'auto', 'unknown' as IconVariantPreference, true)).toBe('filled')
    expect(resolveIconVariant('default', 'auto', ' FILLED ' as IconVariantPreference)).toBe('filled')
  })

  it('显式 variant 优先级高于手动偏好与选中态', () => {
    expect(resolveIconVariant('expressive', 'line', 'filled')).toBe('line')
    expect(resolveIconVariant('default', 'filled', 'line')).toBe('filled')
    expect(resolveIconVariant('fluent', 'auto', 'line')).toBe('line')
    expect(resolveIconVariant('expressive', 'line', 'default', true)).toBe('line')
    expect(resolveIconVariant('default', 'filled', 'default', false)).toBe('filled')
  })

  it('每个已注册界面风格都显式登记了图标变体', () => {
    for (const style of UI_STYLES) {
      expect(UI_STYLE_ICON_VARIANTS[style.id], style.id).toBeDefined()
    }
  })
})

describe('界面风格切换驱动图标变体', () => {
  it('auto 偏好下 applyUiStyle 同步当前风格，解析结果随风格切换而变化', () => {
    installDom()
    expect(resolveCurrentIconVariant()).toBe('line')

    applyIconVariantPreference('auto', { cache: false })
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

  it('默认偏好 default 下界面风格切换不改变空心/选中实心语义', () => {
    installDom()
    expect(applyCachedIconVariant()).toBe('default')
    expect(applyUiStyle('fluent', { cache: false })).toBe('fluent')
    expect(resolveCurrentIconVariant()).toBe('line')
    expect(resolveCurrentIconVariant('auto', true)).toBe('filled')
    expect(resolveCurrentIconVariant('line', true)).toBe('line')
  })

  it('applyUiStyle 未指定 cache: false 时照常写缓存并同步风格', () => {
    const { store } = installDom()
    applyIconVariantPreference('auto', { cache: false })
    applyUiStyle('fluent')
    expect(store.get(UI_STYLE_CACHE_KEY)).toBe('fluent')
    expect(currentUiStyle.value).toBe('fluent')
    expect(resolveCurrentIconVariant()).toBe('filled')
  })

  it('applyCachedUiStyle 按宿主注入值同步初始风格', () => {
    installDom({ uiStyle: 'fluent' })
    applyIconVariantPreference('auto', { cache: false })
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

describe('图标风格偏好', () => {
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

  it('切回 default 恢复空心/选中实心，切到 auto 恢复随界面风格联动', () => {
    installDom()
    applyUiStyle('expressive', { cache: false })
    applyIconVariantPreference('line', { cache: false })
    expect(resolveCurrentIconVariant()).toBe('line')

    applyIconVariantPreference('auto', { cache: false })
    expect(currentIconVariantPreference.value).toBe('auto')
    expect(resolveCurrentIconVariant()).toBe('filled')
    expect(resolveCurrentIconVariant('auto', true)).toBe('filled')

    applyUiStyle('default', { cache: false })
    expect(resolveCurrentIconVariant()).toBe('line')

    applyIconVariantPreference('default', { cache: false })
    expect(resolveCurrentIconVariant()).toBe('line')
    expect(resolveCurrentIconVariant('auto', true)).toBe('filled')
  })

  it('显式 AppIcon variant 优先于手动偏好、界面风格与选中态', () => {
    installDom()
    applyUiStyle('expressive', { cache: false })
    applyIconVariantPreference('filled', { cache: false })
    expect(resolveCurrentIconVariant('line')).toBe('line')
    expect(resolveCurrentIconVariant('filled')).toBe('filled')
    expect(resolveCurrentIconVariant('auto')).toBe('filled')

    applyIconVariantPreference('default', { cache: false })
    expect(resolveCurrentIconVariant('line', true)).toBe('line')
    expect(resolveCurrentIconVariant('filled', false)).toBe('filled')
    expect(resolveCurrentIconVariant('auto', true)).toBe('filled')
    expect(resolveCurrentIconVariant('auto', false)).toBe('line')
  })

  it('applyIconVariantPreference 默认写缓存，cache: false 时不写', () => {
    const { store } = installDom()
    applyIconVariantPreference('filled')
    expect(store.get(ICON_VARIANT_CACHE_KEY)).toBe('filled')

    applyIconVariantPreference('default')
    expect(store.get(ICON_VARIANT_CACHE_KEY)).toBe('default')

    applyIconVariantPreference('line', { cache: false })
    expect(store.get(ICON_VARIANT_CACHE_KEY)).toBe('default')
    expect(currentIconVariantPreference.value).toBe('line')
  })

  it('applyCachedIconVariant 读取缓存偏好，非法缓存回落 default 并清理', () => {
    installDom()
    expect(applyCachedIconVariant()).toBe('default')
    expect(applyCachedIconVariant()).toBe(DEFAULT_ICON_VARIANT_PREFERENCE)

    const cachedDefault = installDom()
    cachedDefault.store.set(ICON_VARIANT_CACHE_KEY, 'default')
    expect(applyCachedIconVariant()).toBe('default')
    expect(cachedDefault.store.get(ICON_VARIANT_CACHE_KEY)).toBe('default')

    const cachedFilled = installDom()
    cachedFilled.store.set(ICON_VARIANT_CACHE_KEY, 'filled')
    expect(applyCachedIconVariant()).toBe('filled')
    expect(currentIconVariant.value).toBe('filled')

    const cachedAuto = installDom()
    cachedAuto.store.set(ICON_VARIANT_CACHE_KEY, 'auto')
    expect(applyCachedIconVariant()).toBe('auto')

    const invalid = installDom()
    invalid.store.set(ICON_VARIANT_CACHE_KEY, 'bogus')
    expect(applyCachedIconVariant()).toBe('default')
    expect(invalid.store.get(ICON_VARIANT_CACHE_KEY)).toBeUndefined()
  })
})
