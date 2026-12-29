import { describe, expect, it } from 'vitest'
import { createDefaultUiSettings } from './normalizers'
import { buildGestureHintPreviewStyle, resolveOverlayPreviewPalette } from './overlayPreview'

describe('浮层预览样式与缩放：手势提示', () => {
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
    // 极简分段与环形进度仅用于 OSD，手势提示回退经典单行预设与圆角。
    expect(radius({ appearanceTheme: 'segmented', cornerRadiusFollowPreset: true, cornerRadius: 60 })).toBe('16px')
    expect(radius({ appearanceTheme: 'ring', cornerRadiusFollowPreset: true, cornerRadius: 60 })).toBe('16px')
  })
})
