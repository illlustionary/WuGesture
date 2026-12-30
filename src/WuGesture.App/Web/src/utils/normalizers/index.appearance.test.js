import { describe, expect, it } from 'vitest'
import { normalizeLevelOsdSettings, normalizeMouseTrailSettings } from './index'

describe('界面设置规范化：轨迹与 OSD', () => {
  it('轨迹颜色去掉不透明的 #FF 前缀', () => {
    const trail = normalizeMouseTrailSettings({ inactiveColor: '#ff112233', activeColor: '   ' })

    expect(trail.inactiveColor).toBe('#112233')
    expect(trail.activeColor).toBe('#87CEEB')
  })

  it('OSD 音量/亮度各自拥有独立完整卡片配置，默认值来自同一来源且无旧扁平字段', () => {
    const osd = normalizeLevelOsdSettings({})

    expect(osd.enabled).toBe(true)
    expect(osd.shareConfig).toBe(true)
    expect(osd.volume).toEqual({
      displayDurationMs: 300,
      fadeDurationMs: 240,
      backgroundColor: '#28282C',
      backgroundOpacity: 88,
      textColor: '#DCDCDC',
      trackColor: '#464646',
      accentColor: '#64C8FF',
      width: 210,
      autoWidth: true,
      heightPercent: 100,
      cornerRadiusFollowPreset: true,
      cornerRadius: 20,
      appearanceTheme: 'follow',
      classicRowGap: 24,
      textScale: 100,
      iconScale: 100,
      shadowSpread: 0,
      shadowBlur: 29,
      shadowOpacity: 20,
      shadowOffsetX: 0,
      shadowOffsetY: 7,
      shadowColor: '#64646F',
      hideIcon: false,
      hideText: false,
      offsetX: 0,
      offsetY: 0
    })
    expect(osd.brightness).toEqual({ ...osd.volume, accentColor: '#FFC828' })
    expect(osd).not.toHaveProperty('width')
    expect(osd).not.toHaveProperty('accentColor')
    expect(osd).not.toHaveProperty('volumeOffsetX')
    expect(osd).not.toHaveProperty('brightnessColor')
  })

  it('OSD 卡片字段按契约边界夹紧且音量/亮度互不影响', () => {
    const osd = normalizeLevelOsdSettings({
      enabled: false,
      shareConfig: false,
      volume: {
        displayDurationMs: 9999,
        width: 9999,
        heightPercent: 999,
        cornerRadius: 999,
        classicRowGap: 999,
        textScale: 1,
        iconScale: 9999,
        shadowSpread: 999,
        shadowBlur: 999,
        shadowOpacity: 999,
        shadowOffsetX: -999,
        shadowOffsetY: 999,
        shadowColor: ' #abc ',
        hideIcon: true,
        hideText: 1,
        offsetX: -9999,
        offsetY: 9999,
        appearanceTheme: ' EXPRESSIVE ',
        accentColor: '#112233',
        backgroundOpacity: 150
      },
      brightness: {
        displayDurationMs: -1,
        width: 300,
        heightPercent: 25,
        cornerRadius: 50,
        classicRowGap: -5,
        textScale: 400,
        iconScale: 25,
        shadowSpread: -5,
        shadowBlur: -10,
        shadowOpacity: -10,
        shadowOffsetX: 999,
        shadowOffsetY: -999,
        shadowColor: '#112233',
        hideIcon: false,
        hideText: true,
        offsetX: 5000,
        offsetY: -5000,
        appearanceTheme: ' Fluent ',
        accentColor: '   '
      }
    })

    expect(osd.enabled).toBe(false)
    expect(osd.shareConfig).toBe(false)
    expect(osd.volume).toMatchObject({
      displayDurationMs: 5000,
      width: 480,
      autoWidth: true,
      heightPercent: 200,
      cornerRadiusFollowPreset: false,
      cornerRadius: 210,
      classicRowGap: 48,
      textScale: 25,
      iconScale: 400,
      shadowSpread: 32,
      shadowBlur: 64,
      shadowOpacity: 100,
      shadowOffsetX: -32,
      shadowOffsetY: 32,
      shadowColor: '#AABBCC',
      hideIcon: true,
      hideText: true,
      offsetX: -2000,
      offsetY: 2000,
      appearanceTheme: 'expressive',
      accentColor: '#112233',
      backgroundOpacity: 100
    })
    expect(osd.brightness).toMatchObject({
      displayDurationMs: 0,
      width: 300,
      autoWidth: true,
      heightPercent: 50,
      cornerRadiusFollowPreset: false,
      cornerRadius: 50,
      classicRowGap: 0,
      textScale: 400,
      iconScale: 25,
      shadowSpread: 0,
      shadowBlur: 0,
      shadowOpacity: 0,
      shadowOffsetX: 32,
      shadowOffsetY: -32,
      shadowColor: '#112233',
      hideIcon: false,
      hideText: true,
      offsetX: 2000,
      offsetY: -2000,
      appearanceTheme: 'fluent',
      accentColor: '#FFC828'
    })
    expect(osd.volume.width).not.toBe(osd.brightness.width)
  })

  it('OSD 新 schema 不读取旧扁平字段（不提供迁移兼容分支）', () => {
    const osd = normalizeLevelOsdSettings({
      width: 300,
      height: 240,
      backgroundColor: '#010203',
      volumeColor: '#000000',
      brightnessColor: '#ffffff',
      volumeOffsetX: 120
    })

    expect(osd.volume.width).toBe(210)
    expect(osd.volume.backgroundColor).toBe('#28282C')
    expect(osd.volume.accentColor).toBe('#64C8FF')
    expect(osd.volume.offsetX).toBe(0)
    expect(osd.brightness.accentColor).toBe('#FFC828')
  })

  it('OSD 新 schema：autoWidth 缺省按旧 autoSize 推断，heightPercent 夹紧 50–200 默认 100，旧 height 忽略', () => {
    const defaults = normalizeLevelOsdSettings({})
    expect(defaults.volume).not.toHaveProperty('height')
    expect(defaults.volume).not.toHaveProperty('autoSize')
    expect(defaults.volume.autoWidth).toBe(true)
    expect(defaults.volume.heightPercent).toBe(100)

    const legacyOff = normalizeLevelOsdSettings({
      volume: { autoSize: false, height: 320, width: 300 },
      brightness: { autoSize: false, autoWidth: true }
    })
    expect(legacyOff.volume.autoWidth).toBe(false)
    expect(legacyOff.volume.heightPercent).toBe(100)
    expect(legacyOff.volume).not.toHaveProperty('height')
    expect(legacyOff.volume).not.toHaveProperty('autoSize')
    expect(legacyOff.brightness.autoWidth).toBe(true)

    // PascalCase 兼容与边界：autoWidth 优先于 autoSize；heightPercent 夹紧到 50–200。
    const clamped = normalizeLevelOsdSettings({
      volume: { AutoWidth: false, AutoSize: true, HeightPercent: 10, Height: 400 },
      brightness: { AutoSize: false, HeightPercent: 999 }
    })
    expect(clamped.volume.autoWidth).toBe(false)
    expect(clamped.volume.heightPercent).toBe(50)
    expect(clamped.volume).not.toHaveProperty('height')
    expect(clamped.brightness.autoWidth).toBe(false)
    expect(clamped.brightness.heightPercent).toBe(200)
    expect(normalizeLevelOsdSettings({ volume: { heightPercent: 150 } }).volume.heightPercent).toBe(150)
  })

  it('旧 shadowSize 配置迁移：旧默认转新默认，自定义保留旧值并映射为扩散，0 大小视为关闭', () => {
    const legacyDefault = normalizeLevelOsdSettings({
      volume: { shadowSize: 8, shadowBlur: 8, shadowColor: '#000000' }
    })
    expect(legacyDefault.volume).toMatchObject({
      shadowSpread: 0,
      shadowBlur: 29,
      shadowOpacity: 20,
      shadowOffsetX: 0,
      shadowOffsetY: 7,
      shadowColor: '#64646F'
    })

    const legacyCustom = normalizeLevelOsdSettings({
      volume: {
        shadowSize: 12,
        shadowBlur: 16,
        shadowColor: '#112233',
        shadowSpread: 99 // 显式新字段存在时不迁移旧值
      },
      brightness: { shadowSize: 12, shadowBlur: 16, shadowColor: '#112233' }
    })
    expect(legacyCustom.volume.shadowSpread).toBe(32)
    expect(legacyCustom.brightness).toMatchObject({
      shadowSpread: 12,
      shadowBlur: 16,
      shadowOpacity: 20,
      shadowOffsetX: 0,
      shadowOffsetY: 7,
      shadowColor: '#112233'
    })

    const legacyZero = normalizeLevelOsdSettings({
      volume: { shadowSize: 0, shadowBlur: 8, shadowColor: '#000000' }
    })
    expect(legacyZero.volume).toMatchObject({
      shadowSpread: 0,
      shadowBlur: 8,
      shadowOpacity: 0,
      shadowOffsetX: 0,
      shadowOffsetY: 7,
      shadowColor: '#000000'
    })
  })

  it('OSD 外观主题只接受白名单，未知值回退 follow', () => {
    expect(normalizeLevelOsdSettings({ volume: { appearanceTheme: ' EXPRESSIVE ' } }).volume.appearanceTheme).toBe(
      'expressive'
    )
    expect(normalizeLevelOsdSettings({ volume: { appearanceTheme: 'minimal' } }).volume.appearanceTheme).toBe('minimal')
    expect(normalizeLevelOsdSettings({ volume: { appearanceTheme: ' Fluent ' } }).volume.appearanceTheme).toBe('fluent')
    expect(normalizeLevelOsdSettings({ volume: { appearanceTheme: 'neon' } }).volume.appearanceTheme).toBe('follow')
  })
})
