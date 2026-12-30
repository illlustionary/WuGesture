import { describe, expect, it } from 'vitest'
import { createDefaultUiSettings } from './normalizers'
import { buildLevelOsdPreviewStyle, buildOsdShadowCss, resolveOverlayPreviewPalette } from './overlayPreview'

describe('浮层预览样式与缩放：OSD', () => {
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
      autoWidth: false,
      width: 360,
      heightPercent: 150,
      cornerRadiusFollowPreset: false,
      cornerRadius: 16,
      backgroundOpacity: 40,
      appearanceTheme: 'classic',
      backgroundColor: '#112233',
      accentColor: '#445566'
    }
    const customStyle = buildLevelOsdPreviewStyle(next, { uiStyle: 'default', palette, kind: 'volume' })

    expect(customStyle['--osd-width']).not.toBe(baseStyle['--osd-width'])
    expect(customStyle['--osd-height']).not.toBe(baseStyle['--osd-height'])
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

  it('OSD 预览按 CSS box-shadow 语义输出单条阴影，0 不透明度或模糊与扩散均为 0 时关闭', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const build = overrides =>
      buildLevelOsdPreviewStyle(
        { ...settings.levelOsd.volume, appearanceTheme: 'classic', ...overrides },
        { uiStyle: 'default', palette, kind: 'volume' }
      )

    const base = build({
      shadowOffsetX: undefined,
      shadowOffsetY: undefined,
      shadowBlur: undefined,
      shadowSpread: undefined,
      shadowOpacity: undefined,
      shadowColor: undefined
    })
    const zeroOpacity = build({ shadowOpacity: 0 })
    const zeroBlurAndSpread = build({ shadowBlur: 0, shadowSpread: 0 })
    const large = build({
      shadowOffsetX: 4,
      shadowOffsetY: -6,
      shadowBlur: 32,
      shadowSpread: 8,
      shadowOpacity: 50,
      shadowColor: '#FF0000'
    })
    // classic 预览缩放 0.86。
    expect(base['--osd-shadow-offset-x']).toBe('0px')
    expect(base['--osd-shadow-offset-y']).toBe(`${Math.round(7 * 0.86 * 100) / 100}px`)
    expect(base['--osd-shadow-blur']).toBe(`${Math.round(29 * 0.86 * 100) / 100}px`)
    expect(base['--osd-shadow-spread']).toBe('0px')
    expect(base['--osd-shadow']).toBe(
      `rgba(100, 100, 111, 0.2) 0px ${Math.round(7 * 0.86 * 100) / 100}px ${Math.round(29 * 0.86 * 100) / 100}px 0px`
    )
    expect(zeroOpacity['--osd-shadow']).toBe('none')
    expect(zeroBlurAndSpread['--osd-shadow']).toBe('none')
    expect(large['--osd-shadow-offset-x']).toBe(`${Math.round(4 * 0.86 * 100) / 100}px`)
    expect(large['--osd-shadow-offset-y']).toBe(`${Math.round(-6 * 0.86 * 100) / 100}px`)
    expect(large['--osd-shadow-blur']).toBe(`${Math.round(32 * 0.86 * 100) / 100}px`)
    expect(large['--osd-shadow-spread']).toBe(`${Math.round(8 * 0.86 * 100) / 100}px`)
    expect(large['--osd-shadow']).toContain('rgba(255, 0, 0, 0.5)')
    expect(large['--osd-shadow'].match(/rgba\(/g)).toHaveLength(1)

    expect(buildOsdShadowCss(0, 7, 29, 0, '#64646F', 20)).toBe('rgba(100, 100, 111, 0.2) 0px 7px 29px 0px')
    expect(buildOsdShadowCss(-4, 12, 0, 6, '#000000', 80)).toBe('rgba(0, 0, 0, 0.8) -4px 12px 0px 6px')
    expect(buildOsdShadowCss(0, 7, 29, 0, '#64646F', 0)).toBe('none')
    expect(buildOsdShadowCss(0, 7, 0, 0, '#64646F', 20)).toBe('none')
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

  it('OSD 预览宽度：autoWidth 使用造型预设宽度，关闭时使用手动 width，宽高互不影响', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const build = overrides =>
      buildLevelOsdPreviewStyle(
        { ...settings.levelOsd.volume, appearanceTheme: 'classic', ...overrides },
        { uiStyle: 'default', palette, kind: 'volume' }
      )

    const auto = build({ autoWidth: true, width: 460 })
    const manual = build({ autoWidth: false, width: 460 })
    // classic 预设宽 260 高 120，预览上限缩放 0.86。
    expect(auto['--osd-width']).toBe(`${Math.round(260 * 0.86 * 100) / 100}px`)
    expect(auto['--osd-height']).toBe(`${Math.round(120 * 0.86 * 100) / 100}px`)
    // 手动宽度 460 时宽度变为 250px（预览最大宽度约束），高度仍按 120 × 100% 计算。
    expect(manual['--osd-width']).toBe('250px')
    expect(manual['--osd-width']).not.toBe(auto['--osd-width'])

    // 各造型预设尺寸：宽度 × 高度，预览缩放受 250×190 舞台与 0.86 上限约束。
    const presets = {
      classic: [260, 120],
      expressive: [292, 156],
      fluent: [320, 64],
      minimal: [312, 54],
      segmented: [184, 144],
      ring: [168, 168]
    }
    for (const [style, [width, height]] of Object.entries(presets)) {
      const styleVars = build({ appearanceTheme: style, autoWidth: true, width: 120 })
      const expected = width * Math.min(0.86, 250 / width, 190 / height)
      expect(styleVars['--osd-width']).toBe(`${Math.round(expected * 100) / 100}px`)
    }
  })

  it('OSD 预览高度按预设高度 × heightPercent / 100 计算，50/100/150/200% 单调变化且不超出预览舞台', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const build = (style, heightPercent, overrides = {}) =>
      buildLevelOsdPreviewStyle(
        { ...settings.levelOsd.volume, appearanceTheme: style, heightPercent, autoWidth: true, ...overrides },
        { uiStyle: 'default', palette, kind: 'volume' }
      )
    const heightAt = (style, percent) => Number.parseFloat(build(style, percent)['--osd-height'])

    // classic 预设高 120px：50%=60px、100%=120px、150%=180px、200%=240px，预览缩放后依次增高。
    const classicHeights = [50, 100, 150, 200].map(percent => heightAt('classic', percent))
    expect(classicHeights[0]).toBeLessThan(classicHeights[1])
    expect(classicHeights[1]).toBeLessThan(classicHeights[2])
    expect(classicHeights[2]).toBeLessThan(classicHeights[3])
    expect(classicHeights[1]).toBe(103.2)
    expect(build('classic', 100)['--osd-height']).toBe('103.2px')

    // 超出范围的值按 50–200% 夹紧；缺失/非法值回退默认 100%。
    expect(build('classic', 10)['--osd-height']).toBe(build('classic', 50)['--osd-height'])
    expect(build('classic', 999)['--osd-height']).toBe(build('classic', 200)['--osd-height'])
    expect(build('classic', undefined)['--osd-height']).toBe(build('classic', 100)['--osd-height'])
    expect(build('classic', 'abc')['--osd-height']).toBe(build('classic', 100)['--osd-height'])

    // 所有造型在全区间内都不超过固定 560×360 舞台中的预览上限（250×190）。
    for (const style of ['classic', 'expressive', 'fluent', 'minimal', 'segmented', 'ring']) {
      for (const percent of [50, 100, 150, 200]) {
        const styleVars = build(style, percent)
        expect(Number.parseFloat(styleVars['--osd-height'])).toBeLessThanOrEqual(190)
        expect(Number.parseFloat(styleVars['--osd-width'])).toBeLessThanOrEqual(250)
      }
    }
  })
})
