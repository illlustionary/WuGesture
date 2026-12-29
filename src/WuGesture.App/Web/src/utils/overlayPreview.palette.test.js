import { describe, expect, it } from 'vitest'
import { createDefaultUiSettings } from './normalizers'
import {
  buildGestureHintPreviewStyle,
  buildLevelOsdPreviewStyle,
  computeOverlayPreviewScale,
  resolveOverlayPreviewPalette
} from './overlayPreview'

describe('浮层预览样式与缩放：圆角、调色板与缩放', () => {
  it('OSD 预览圆角随跟随预设开关解析：预设/极简胶囊/自定义含 0 直角', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const styleOf = overrides =>
      buildLevelOsdPreviewStyle(
        { ...settings.levelOsd.volume, ...overrides },
        { uiStyle: 'default', palette, kind: 'volume' }
      )

    expect(
      styleOf({ appearanceTheme: 'classic', cornerRadiusFollowPreset: true, cornerRadius: 90 })['--osd-radius']
    ).toBe(`${Math.round(20 * 0.86 * 100) / 100}px`)
    expect(
      styleOf({ appearanceTheme: 'expressive', cornerRadiusFollowPreset: true, cornerRadius: 90 })['--osd-radius']
    ).toBe(`${Math.round(28 * (250 / 292) * 100) / 100}px`)
    expect(styleOf({ appearanceTheme: 'minimal', cornerRadiusFollowPreset: true })['--osd-radius']).toBe(
      `${Math.round(27 * (250 / 312) * 100) / 100}px`
    )
    expect(styleOf({ appearanceTheme: 'segmented', cornerRadiusFollowPreset: true })['--osd-radius']).toBe(
      `${Math.round(28 * 0.86 * 100) / 100}px`
    )
    expect(styleOf({ appearanceTheme: 'ring', cornerRadiusFollowPreset: true })['--osd-radius']).toBe(
      `${Math.round(40 * 0.86 * 100) / 100}px`
    )
    expect(
      styleOf({ appearanceTheme: 'classic', cornerRadiusFollowPreset: false, cornerRadius: 0 })['--osd-radius']
    ).toBe('0px')
    const custom = Number.parseFloat(
      styleOf({ appearanceTheme: 'classic', cornerRadiusFollowPreset: false, cornerRadius: 12 })['--osd-radius']
    )
    expect(custom).toBeGreaterThan(0)
    expect(custom).toBeLessThan(20 * 0.86)
    // 旧对象缺少开关时按旧哨兵推断。
    expect(
      styleOf({ appearanceTheme: 'classic', cornerRadiusFollowPreset: undefined, cornerRadius: 0 })['--osd-radius']
    ).toBe(`${Math.round(20 * 0.86 * 100) / 100}px`)
  })

  it('仅跟随界面风格取用主题色板，显式 Fluent 使用自定义颜色', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const followOsd = buildLevelOsdPreviewStyle(
      { ...settings.levelOsd.volume, appearanceTheme: 'follow', backgroundColor: '#FF0000' },
      { uiStyle: 'fluent', palette, kind: 'volume' }
    )
    const followHint = buildGestureHintPreviewStyle(
      { ...settings.gestureHint, appearanceTheme: 'follow', textColor: '#FF0000' },
      { uiStyle: 'fluent', palette }
    )
    const explicitHint = buildGestureHintPreviewStyle(
      { ...settings.gestureHint, appearanceTheme: 'fluent', textColor: '#FF0000' },
      { uiStyle: 'default', palette }
    )
    const explicitOsd = buildLevelOsdPreviewStyle(
      {
        ...settings.levelOsd.volume,
        appearanceTheme: 'fluent',
        backgroundColor: '#112233',
        backgroundOpacity: 100,
        textColor: '#F0F0F0',
        trackColor: '#445566',
        accentColor: '#AABBCC'
      },
      { uiStyle: 'default', palette, kind: 'volume' }
    )

    expect(followOsd['--osd-text']).toBe(palette.onSurface)
    expect(followHint['--hint-color']).toBe(palette.onSurface)
    expect(explicitHint['--hint-color']).toBe('#FF0000')
    expect(explicitOsd['--osd-background']).toBe('rgba(17, 34, 51, 1)')
    expect(explicitOsd['--osd-track']).toBe('#445566')
    expect(explicitOsd['--osd-accent']).toBe('#AABBCC')
  })

  it('预览缩放仅缩小到视口以内并保持下限', () => {
    expect(
      computeOverlayPreviewScale({ viewportWidth: 600, viewportHeight: 400, contentWidth: 560, contentHeight: 220 })
    ).toBe(1)
    expect(
      computeOverlayPreviewScale({ viewportWidth: 420, viewportHeight: 400, contentWidth: 560, contentHeight: 220 })
    ).toBe(0.75)
    expect(
      computeOverlayPreviewScale({ viewportWidth: 420, viewportHeight: 110, contentWidth: 560, contentHeight: 220 })
    ).toBe(0.5)
    expect(
      computeOverlayPreviewScale({ viewportWidth: 10, viewportHeight: 10, contentWidth: 560, contentHeight: 220 })
    ).toBe(0.3)
    expect(computeOverlayPreviewScale({})).toBe(1)
  })
})
