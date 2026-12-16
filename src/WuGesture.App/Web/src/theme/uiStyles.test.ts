import { describe, expect, it } from 'vitest'
import fluentStyles from 'virtual:raw-source?path=./src/styles/ui-styles/_fluent.scss&raw'
import uiStylesIndex from 'virtual:raw-source?path=./src/styles/ui-styles/_index.scss&raw'
import {
  canonicalUiStyleId,
  DEFAULT_UI_STYLE,
  isUiStyleId,
  normalizeUiStyle,
  UI_STYLES,
  UI_STYLE_ID_MAX_LENGTH,
  UI_STYLE_ID_PATTERN
} from './uiStyles'

describe('UI_STYLES 注册表', () => {
  it('包含 default 且 id 唯一', () => {
    expect(UI_STYLES.length).toBeGreaterThan(0)
    const ids = UI_STYLES.map(style => style.id)
    expect(ids).toContain(DEFAULT_UI_STYLE)
    expect(new Set(ids).size).toBe(ids.length)
  })

  it('每个风格的 id 符合小写 kebab-case，并带有元数据', () => {
    for (const style of UI_STYLES) {
      expect(style.id, style.id).toMatch(UI_STYLE_ID_PATTERN)
      expect(style.id.length, style.id).toBeLessThanOrEqual(UI_STYLE_ID_MAX_LENGTH)
      expect(style.label.trim().length, style.id).toBeGreaterThan(0)
      expect(style.description.trim().length, style.id).toBeGreaterThan(0)
      expect(style.stylesheet, style.id).toBe(`_${style.id}.scss`)
    }
  })

  it('基线 default 标记为 base', () => {
    const baseline = UI_STYLES.find(style => style.id === DEFAULT_UI_STYLE)
    expect(baseline?.base).toBe(true)
  })

  it('注册 expressive 风格且不标记为 base', () => {
    const expressive = UI_STYLES.find(style => style.id === 'expressive')
    expect(expressive).toBeDefined()
    expect(expressive?.base).toBeFalsy()
    expect(expressive?.stylesheet).toBe('_expressive.scss')
    expect(expressive?.label.trim().length).toBeGreaterThan(0)
    expect(expressive?.description.trim().length).toBeGreaterThan(0)
  })

  it('注册 fluent 风格且不标记为 base', () => {
    const fluent = UI_STYLES.find(style => style.id === 'fluent')
    expect(fluent).toBeDefined()
    expect(fluent?.base).toBeFalsy()
    expect(fluent?.stylesheet).toBe('_fluent.scss')
    expect(fluent?.label.trim().length).toBeGreaterThan(0)
    expect(fluent?.description.trim().length).toBeGreaterThan(0)
  })

  it('注册表与 ui-styles/_index.scss 的 @use 列表保持同步', () => {
    for (const style of UI_STYLES) {
      expect(uiStylesIndex, style.id).toContain(`@use '${style.id}';`)
    }
    expect(uiStylesIndex).toContain("@use 'fluent';")
  })
})

describe('normalizeUiStyle', () => {
  it('未知、空值或非法格式回退 default', () => {
    expect(normalizeUiStyle('unknown-style')).toBe(DEFAULT_UI_STYLE)
    expect(normalizeUiStyle('')).toBe(DEFAULT_UI_STYLE)
    expect(normalizeUiStyle('   ')).toBe(DEFAULT_UI_STYLE)
    expect(normalizeUiStyle(undefined)).toBe(DEFAULT_UI_STYLE)
    expect(normalizeUiStyle(null)).toBe(DEFAULT_UI_STYLE)
    expect(normalizeUiStyle('bad style')).toBe(DEFAULT_UI_STYLE)
    expect(normalizeUiStyle('bad_style')).toBe(DEFAULT_UI_STYLE)
    expect(normalizeUiStyle(42)).toBe(DEFAULT_UI_STYLE)
  })

  it('去除首尾空白并忽略大小写', () => {
    expect(normalizeUiStyle(' default ')).toBe(DEFAULT_UI_STYLE)
    expect(normalizeUiStyle('DEFAULT')).toBe(DEFAULT_UI_STYLE)
    expect(normalizeUiStyle(' Expressive ')).toBe('expressive')
    expect(normalizeUiStyle(' Fluent ')).toBe('fluent')
    expect(isUiStyleId(' Default ')).toBe(true)
    expect(isUiStyleId('expressive')).toBe(true)
    expect(isUiStyleId('fluent')).toBe(true)
    expect(isUiStyleId('unknown-style')).toBe(false)
  })
})

describe('canonicalUiStyleId', () => {
  it('只规范格式，不检查注册表', () => {
    expect(canonicalUiStyleId('  Expressive-2 ')).toBe('expressive-2')
    expect(canonicalUiStyleId('fluent')).toBe('fluent')
  })

  it('拒绝违反 kebab-case 或长度上限的值', () => {
    expect(canonicalUiStyleId('')).toBe('')
    expect(canonicalUiStyleId('-leading')).toBe('')
    expect(canonicalUiStyleId('trailing-')).toBe('')
    expect(canonicalUiStyleId('double--dash')).toBe('')
    expect(canonicalUiStyleId('under_score')).toBe('')
    expect(canonicalUiStyleId('a'.repeat(UI_STYLE_ID_MAX_LENGTH + 1))).toBe('')
  })
})

type Rgb = readonly [number, number, number]

function parseHex(color: string): Rgb {
  const hex = color.trim().replace(/^#/, '')
  if (!/^[0-9a-f]{6}$/i.test(hex)) {
    throw new Error(`不是合法的 #RRGGBB 颜色：${color}`)
  }
  return [
    Number.parseInt(hex.slice(0, 2), 16),
    Number.parseInt(hex.slice(2, 4), 16),
    Number.parseInt(hex.slice(4, 6), 16)
  ]
}

function relativeLuminance(color: string): number {
  const channels = parseHex(color).map(channel => {
    const srgb = channel / 255
    return srgb <= 0.03928 ? srgb / 12.92 : ((srgb + 0.055) / 1.055) ** 2.4
  })
  return 0.2126 * channels[0] + 0.7152 * channels[1] + 0.0722 * channels[2]
}

function contrastRatio(foreground: string, background: string): number {
  const lighter = Math.max(relativeLuminance(foreground), relativeLuminance(background))
  const darker = Math.min(relativeLuminance(foreground), relativeLuminance(background))
  return (lighter + 0.05) / (darker + 0.05)
}

/** 取 Fluent 令牌块内所有 `--md-sys-color-*: #RRGGBB` 十六进制色值（忽略 color-mix 派生容器）。 */
function fluentHexTokens(selector: string): Record<string, string> {
  const start = fluentStyles.indexOf(selector)
  expect(start, selector).toBeGreaterThanOrEqual(0)
  const block = fluentStyles.slice(start, fluentStyles.indexOf('}', start))
  const tokens: Record<string, string> = {}
  for (const match of block.matchAll(/--md-sys-color-([a-z-]+):\s*(#[0-9a-f]{6})\s*;/gi)) {
    tokens[match[1]] = match[2]
  }
  return tokens
}

describe('Fluent 冷中性灰阶令牌', () => {
  const cases = [
    { name: '浅色', selector: ":root[data-ui-style='fluent']" },
    { name: '深色', selector: ":root[data-theme='dark'][data-ui-style='fluent']" }
  ] as const
  const surfaces = [
    'surface',
    'surface-dim',
    'surface-bright',
    'surface-container-lowest',
    'surface-container-low',
    'surface-container',
    'surface-container-high',
    'surface-container-highest'
  ] as const

  for (const { name, selector } of cases) {
    it(`${name}：正文与次要文字在所有中性表面上达到对比度目标`, () => {
      const tokens = fluentHexTokens(selector)
      const onSurface = tokens['on-surface']
      const onSurfaceVariant = tokens['on-surface-variant']
      expect(onSurface, 'on-surface').toBeDefined()
      expect(onSurfaceVariant, 'on-surface-variant').toBeDefined()

      for (const surface of surfaces) {
        const background = tokens[surface]
        expect(background, surface).toBeDefined()
        expect(contrastRatio(onSurface, background), `${surface} 正文对比度`).toBeGreaterThanOrEqual(7)
        expect(contrastRatio(onSurfaceVariant, background), `${surface} 次要文字对比度`).toBeGreaterThanOrEqual(4.5)
      }

      expect(
        contrastRatio(tokens['inverse-on-surface'], tokens['inverse-surface']),
        '反色对对比度'
      ).toBeGreaterThanOrEqual(7)
    })

    it(`${name}：中性灰阶与文字为偏冷色（蓝通道不低于红通道）`, () => {
      const tokens = fluentHexTokens(selector)
      const neutralTokens = [...surfaces, 'on-surface', 'on-surface-variant', 'outline', 'inverse-surface']
      for (const token of neutralTokens) {
        const value = tokens[token]
        expect(value, token).toBeDefined()
        const [red, , blue] = parseHex(value)
        expect(blue, `${token}=${value} 应偏冷`).toBeGreaterThanOrEqual(red)
      }
    })
  }
})
