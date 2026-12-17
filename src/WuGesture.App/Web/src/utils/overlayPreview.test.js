import { describe, expect, it } from 'vitest'
import { createDefaultUiSettings } from '@/utils/gestureEditorNormalizers'
import {
  buildGestureHintPreviewStyle,
  buildLevelOsdPreviewStyle,
  computeOverlayPreviewScale,
  resolveOverlayPreviewPalette
} from './overlayPreview'

describe('浮层预览样式与缩放', () => {
  it('OSD 预览样式随所属卡片尺寸、圆角和透明度实时变化', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const baseStyle = buildLevelOsdPreviewStyle(settings.levelOsd.volume, {
      uiStyle: 'default',
      palette,
      kind: 'volume'
    })

    const next = {
      ...settings.levelOsd.volume,
      autoSize: false,
      width: 360,
      height: 160,
      cornerRadius: 16,
      backgroundOpacity: 40,
      appearanceTheme: 'classic',
      backgroundColor: '#112233',
      accentColor: '#445566'
    }
    const customStyle = buildLevelOsdPreviewStyle(next, { uiStyle: 'default', palette, kind: 'volume' })

    expect(customStyle['--osd-width']).not.toBe(baseStyle['--osd-width'])
    expect(customStyle['--osd-radius']).not.toBe(baseStyle['--osd-radius'])
    expect(customStyle['--osd-background']).toBe('rgba(17, 34, 51, 0.4)')
    expect(customStyle['--osd-accent']).toBe('#445566')
  })

  it('classic OSD 预览按行间距调整进度条位置，并输出文字/图标缩放样式', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const build = overrides =>
      buildLevelOsdPreviewStyle(
        { ...settings.levelOsd.volume, appearanceTheme: 'classic', ...overrides },
        { uiStyle: 'default', palette, kind: 'volume' }
      )
    const defaultStyle = build({})
    const tightStyle = build({ classicRowGap: 0 })
    const scaled = build({ textScale: 400, iconScale: 400 })
    const capped = build({ textScale: 150, iconScale: 150 })

    expect(defaultStyle['--osd-track-top']).toBe('79.12px')
    expect(tightStyle['--osd-track-top']).not.toBe(defaultStyle['--osd-track-top'])
    expect(scaled['--osd-number-size']).toBe(capped['--osd-number-size'])
    expect(scaled['--osd-number-size']).not.toBe(defaultStyle['--osd-number-size'])
    expect(scaled['--osd-icon-size']).toBe(capped['--osd-icon-size'])
    expect(scaled['--osd-icon-size']).not.toBe(defaultStyle['--osd-icon-size'])
    expect(build({ textScale: 25 })['--osd-number-size']).not.toBe(defaultStyle['--osd-number-size'])

    // 其它造型不受 classicRowGap 影响（仍输出同一进度条高度）。
    const fluentDefault = buildLevelOsdPreviewStyle(
      { ...settings.levelOsd.volume, appearanceTheme: 'fluent', classicRowGap: 0 },
      { uiStyle: 'default', palette, kind: 'volume' }
    )
    const fluentWide = buildLevelOsdPreviewStyle(
      { ...settings.levelOsd.volume, appearanceTheme: 'fluent', classicRowGap: 48 },
      { uiStyle: 'default', palette, kind: 'volume' }
    )
    expect(fluentDefault['--osd-track-height']).toBe(fluentWide['--osd-track-height'])
  })

  it('音量与亮度预览按各自强调色/色板角色独立生成', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const volumeFollow = buildLevelOsdPreviewStyle(
      { ...settings.levelOsd.volume, appearanceTheme: 'follow' },
      { uiStyle: 'default', palette, kind: 'volume' }
    )
    const brightnessFollow = buildLevelOsdPreviewStyle(
      { ...settings.levelOsd.brightness, appearanceTheme: 'follow' },
      { uiStyle: 'default', palette, kind: 'brightness' }
    )
    const volumeCustom = buildLevelOsdPreviewStyle(
      { ...settings.levelOsd.volume, appearanceTheme: 'classic' },
      { uiStyle: 'default', palette, kind: 'volume' }
    )
    const brightnessCustom = buildLevelOsdPreviewStyle(
      { ...settings.levelOsd.brightness, appearanceTheme: 'classic' },
      { uiStyle: 'default', palette, kind: 'brightness' }
    )

    expect(volumeFollow['--osd-accent']).toBe(palette.primary)
    expect(brightnessFollow['--osd-accent']).toBe(palette.tertiary)
    expect(volumeCustom['--osd-accent']).toBe('#64C8FF')
    expect(brightnessCustom['--osd-accent']).toBe('#FFC828')
  })

  it('手势提示预览样式随字号、圆角与路径显隐配置变化', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: true })
    const style = buildGestureHintPreviewStyle(
      { ...settings.gestureHint, appearanceTheme: 'classic', fontSize: 30, cornerRadius: 12, textColor: '#F0F0F0' },
      { uiStyle: 'default', palette }
    )

    expect(style['--hint-font-size']).toBe('30px')
    expect(style['--hint-radius']).toBe('12px')
    // classic 自定义造型不取主题色板，直接使用文字颜色。
    expect(style['--hint-color']).toBe('#F0F0F0')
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
