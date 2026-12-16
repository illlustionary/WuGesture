import { describe, expect, it } from 'vitest'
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

  it('注册表与 ui-styles/_index.scss 的 @use 列表保持同步', () => {
    for (const style of UI_STYLES) {
      expect(uiStylesIndex, style.id).toContain(`@use '${style.id}';`)
    }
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
    expect(isUiStyleId(' Default ')).toBe(true)
    expect(isUiStyleId('expressive')).toBe(true)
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
