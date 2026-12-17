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

    // 各预设的默认宽度：classic 260 / expressive 240 / fluent 300 / minimal 300。
    const presetWidths = { classic: 260, expressive: 240, fluent: 300, minimal: 300 }
    for (const [style, width] of Object.entries(presetWidths)) {
      const styleVars = build({ appearanceTheme: style, autoWidth: true, width: 120 })
      const expected = width * Math.min(0.86, 250 / width, 190 / 120)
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
    for (const style of ['classic', 'expressive', 'fluent', 'minimal']) {
      for (const percent of [50, 100, 150, 200]) {
        const styleVars = build(style, percent)
        expect(Number.parseFloat(styleVars['--osd-height'])).toBeLessThanOrEqual(190)
        expect(Number.parseFloat(styleVars['--osd-width'])).toBeLessThanOrEqual(250)
      }
    }
  })

  it('手势提示预览样式随字号、圆角与路径显隐配置变化', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: true })
    const style = buildGestureHintPreviewStyle(
      {
        ...settings.gestureHint,
        appearanceTheme: 'classic',
        fontSize: 30,
        cornerRadiusFollowPreset: false,
        cornerRadius: 12,
        textColor: '#F0F0F0'
      },
      { uiStyle: 'default', palette }
    )

    expect(style['--hint-font-size']).toBe('30px')
    expect(style['--hint-radius']).toBe('12px')
    // classic 自定义造型不取主题色板，直接使用文字颜色。
    expect(style['--hint-color']).toBe('#F0F0F0')
  })

  it('手势提示预览高度按 2–25% 全区间单调映射到 32–180px，字号/内边距/透明度/圆角都会反映到样式', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const build = overrides =>
      buildGestureHintPreviewStyle(
        { ...settings.gestureHint, appearanceTheme: 'classic', ...overrides },
        { uiStyle: 'default', palette }
      )
    const heightAt = percent => Number.parseFloat(build({ heightPercent: percent })['--hint-min-height'])

    expect(heightAt(2)).toBe(32)
    expect(heightAt(25)).toBe(180)
    expect(heightAt(5)).toBeGreaterThan(45)
    expect(heightAt(5)).toBeLessThan(60)
    const heights = [2, 5, 10, 15, 20, 25].map(heightAt)
    for (let index = 1; index < heights.length; index += 1) {
      expect(heights[index]).toBeGreaterThan(heights[index - 1])
    }

    const base = build({})
    expect(base.width).toBe('fit-content')
    expect(base['--hint-padding-x']).toBe('20px')
    expect(base['--hint-font-size']).toBe('22px')
    expect(base['--hint-background']).toBe('rgba(18, 24, 31, 0.9)')
    expect(base['--hint-radius']).toBe('16px')

    const adjusted = build({
      fontSize: 34,
      horizontalPadding: 54,
      backgroundOpacity: 35,
      heightPercent: 20
    })
    expect(adjusted['--hint-font-size']).toBe('34px')
    expect(adjusted['--hint-padding-x']).toBe('54px')
    expect(adjusted['--hint-background']).toBe('rgba(18, 24, 31, 0.35)')
    expect(adjusted['--hint-min-height']).not.toBe(base['--hint-min-height'])
  })

  it('手势提示圆角随跟随预设开关解析：预设/极简胶囊/自定义含 0 直角', () => {
    const settings = createDefaultUiSettings()
    const palette = resolveOverlayPreviewPalette(settings.appearance, { dark: false })
    const radius = (overrides, uiStyle = 'default') =>
      buildGestureHintPreviewStyle({ ...settings.gestureHint, ...overrides }, { uiStyle, palette })['--hint-radius']

    // 默认跟随预设：classic 16px，minimal 取高度一半（默认 5% 时预览高 51.3px）。
    expect(radius({ appearanceTheme: 'classic', cornerRadiusFollowPreset: true, cornerRadius: 60 })).toBe('16px')
    const minimalFollow = Number.parseFloat(
      buildGestureHintPreviewStyle(
        { ...settings.gestureHint, appearanceTheme: 'minimal', cornerRadiusFollowPreset: true, heightPercent: 20 },
        { uiStyle: 'default', palette }
      )['--hint-min-height']
    )
    expect(radius({ appearanceTheme: 'minimal', cornerRadiusFollowPreset: true, heightPercent: 20 })).toBe(
      `${Math.round((minimalFollow / 2) * 100) / 100}px`
    )
    // 关闭跟随后使用数值（允许 0 直角），并夹到高度一半以内。
    expect(radius({ appearanceTheme: 'classic', cornerRadiusFollowPreset: false, cornerRadius: 0 })).toBe('0px')
    expect(radius({ appearanceTheme: 'classic', cornerRadiusFollowPreset: false, cornerRadius: 12 })).toBe('12px')
    expect(radius({ appearanceTheme: 'classic', cornerRadiusFollowPreset: false, cornerRadius: 80 })).toBe(
      `${Math.round((51.3 / 2) * 100) / 100}px`
    )
    // 旧对象缺少开关时按旧哨兵推断：0 跟随预设，正值自定义。
    expect(radius({ appearanceTheme: 'classic', cornerRadiusFollowPreset: undefined, cornerRadius: 0 })).toBe('16px')
    expect(radius({ appearanceTheme: 'classic', cornerRadiusFollowPreset: undefined, cornerRadius: 12 })).toBe('12px')
  })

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
    ).toBe(`${Math.round(32 * 0.86 * 100) / 100}px`)
    expect(styleOf({ appearanceTheme: 'minimal', cornerRadiusFollowPreset: true })['--osd-radius']).toBe(
      `${Math.round(32 * (250 / 300) * 100) / 100}px`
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
