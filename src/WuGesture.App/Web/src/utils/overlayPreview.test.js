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

  it('OSD 预览输出阴影大小/模糊与多层外阴影，0 大小关闭阴影', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const build = overrides =>
      buildLevelOsdPreviewStyle(
        { ...settings.levelOsd.volume, appearanceTheme: 'classic', ...overrides },
        { uiStyle: 'default', palette, kind: 'volume' }
      )

    const base = build({ shadowSize: undefined, shadowBlur: undefined })
    const zero = build({ shadowSize: 0 })
    const large = build({ shadowSize: 24, shadowBlur: 32, shadowColor: '#FF0000' })
    // classic 预览缩放 0.86。
    expect(base['--osd-shadow-size']).toBe(`${Math.round(8 * 0.86 * 100) / 100}px`)
    expect(base['--osd-shadow-blur']).toBe(`${Math.round(8 * 0.86 * 100) / 100}px`)
    expect(zero['--osd-shadow-size']).toBe('0px')
    expect(zero['--osd-shadow']).toBe('none')
    expect(large['--osd-shadow-size']).toBe(`${Math.round(24 * 0.86 * 100) / 100}px`)
    expect(large['--osd-shadow-blur']).toBe(`${Math.round(32 * 0.86 * 100) / 100}px`)
    expect(large['--osd-shadow']).toContain('rgba(255, 0, 0, 0.0275)')
    expect(large['--osd-shadow'].match(/rgba\(/g)).toHaveLength(12)

    // 12 层同色低透明度投影：最外层 spread = 大小 + 模糊半径，偏移固定为大小的 25%。
    const hard = buildOsdShadowCss(8, 0, '#000000')
    const soft = buildOsdShadowCss(8, 24, '#000000')
    expect(hard.match(/rgba\(/g)).toHaveLength(12)
    expect(hard.startsWith('0 2px 0 8px rgba(0, 0, 0, 0.0275)')).toBe(true)
    expect(soft.startsWith('0 2px 0 32px rgba(0, 0, 0, 0.0275)')).toBe(true)
    expect(soft.endsWith('0 2px 0 10px rgba(0, 0, 0, 0.0275)')).toBe(true)
    expect(buildOsdShadowCss(0, 24, '#000000')).toBe('none')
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
