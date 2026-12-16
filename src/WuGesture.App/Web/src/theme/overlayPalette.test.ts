import { describe, expect, it } from 'vitest'
import { createColorScheme } from './scheme'
import {
  createEmptyOverlayPalette,
  deriveOverlayPalette,
  isOverlayPaletteComplete,
  overlayPaletteEquals,
  OVERLAY_PALETTE_KEYS
} from './overlayPalette'
import {
  isFollowOverlayTheme,
  normalizeOverlayAppearanceTheme,
  resolveOverlayCardStyle
} from '@/utils/overlayAppearance'

const SEED = '#529EF1'

describe('overlayPalette', () => {
  it('从浅/深色板派生宿主浮层所需角色', () => {
    const light = createColorScheme(SEED, 'tonalSpot', false)
    const dark = createColorScheme(SEED, 'tonalSpot', true)
    const palette = deriveOverlayPalette(light, dark)

    expect(palette.light.surface).toBe(light.surface)
    expect(palette.light.onSurface).toBe(light['on-surface'])
    expect(palette.light.primaryContainer).toBe(light['primary-container'])
    expect(palette.light.tertiary).toBe(light.tertiary)
    expect(palette.dark.surface).toBe(dark.surface)
    for (const key of OVERLAY_PALETTE_KEYS) {
      expect(palette.light[key], `light.${key}`).toMatch(/^#[0-9A-F]{6}$/)
      expect(palette.dark[key], `dark.${key}`).toMatch(/^#[0-9A-F]{6}$/)
    }
    expect(isOverlayPaletteComplete(palette)).toBe(true)
    expect(overlayPaletteEquals(palette, palette)).toBe(true)
  })

  it('默认空色板不完整，用于旧配置回退到自定义颜色', () => {
    const empty = createEmptyOverlayPalette()
    expect(
      overlayPaletteEquals(
        empty,
        deriveOverlayPalette(createColorScheme(SEED), createColorScheme(SEED, 'tonalSpot', true))
      )
    ).toBe(false)
    expect(isOverlayPaletteComplete(empty)).toBe(false)
    expect(empty.light.surface).toBe('')
  })
})

describe('overlayAppearance', () => {
  it('外观主题白名单与默认跟随', () => {
    expect(normalizeOverlayAppearanceTheme(undefined)).toBe('follow')
    expect(normalizeOverlayAppearanceTheme(' CLASSIC ')).toBe('classic')
    expect(normalizeOverlayAppearanceTheme('minimal')).toBe('minimal')
    expect(normalizeOverlayAppearanceTheme('fluent')).toBe('fluent')
    expect(normalizeOverlayAppearanceTheme(' FLUENT ')).toBe('fluent')
    expect(isFollowOverlayTheme('follow')).toBe(true)
    expect(isFollowOverlayTheme('classic')).toBe(false)
    expect(isFollowOverlayTheme('fluent')).toBe(false)
  })

  it('follow 跟随界面风格映射，手动主题覆盖映射', () => {
    expect(resolveOverlayCardStyle('follow', 'default')).toBe('classic')
    expect(resolveOverlayCardStyle('follow', 'expressive')).toBe('expressive')
    expect(resolveOverlayCardStyle('follow', 'fluent')).toBe('fluent')
    expect(resolveOverlayCardStyle('follow', 'unknown')).toBe('classic')
    expect(resolveOverlayCardStyle('fluent', 'default')).toBe('fluent')
    expect(resolveOverlayCardStyle('minimal', 'expressive')).toBe('minimal')
    expect(resolveOverlayCardStyle('classic', 'expressive')).toBe('classic')
  })
})
