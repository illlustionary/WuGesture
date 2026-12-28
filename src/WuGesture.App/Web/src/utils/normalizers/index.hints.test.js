import { describe, expect, it } from 'vitest'
import { normalizeGestureHintSettings, normalizeLevelOsdSettings, createDefaultUiSettings } from './index'

describe('界面设置规范化：手势提示', () => {
  it('旧手势提示底部偏移不再换算位置：偏移回落居中并把旧默认圆角归为跟随预设', () => {
    const hint = normalizeGestureHintSettings({ bottomOffsetPercent: 6, heightPercent: 5, cornerRadius: 28 })

    expect(hint.offsetX).toBe(0)
    expect(hint.offsetY).toBe(0)
    expect(hint.cornerRadiusFollowPreset).toBe(true)
    expect(hint.cornerRadius).toBe(16)
    expect(hint.appearanceTheme).toBe('follow')
    expect(hint).not.toHaveProperty('bottomOffsetPercent')
    expect(hint).not.toHaveProperty('widthPercent')
    expect(hint).not.toHaveProperty('autoWidth')
  })

  it('手势提示默认使用左右内边距、高度百分比与跟随预设圆角，不再包含宽度字段', () => {
    const hint = normalizeGestureHintSettings({})

    expect(hint.horizontalPadding).toBe(20)
    expect(hint.heightPercent).toBe(5)
    expect(hint.cornerRadiusFollowPreset).toBe(true)
    expect(hint.cornerRadius).toBe(16)
    expect(hint).not.toHaveProperty('widthPercent')
    expect(hint).not.toHaveProperty('autoWidth')
  })

  it('手势提示左右内边距夹紧到 0–64、默认 20，高度百分比夹紧到 2–25、默认 5', () => {
    expect(normalizeGestureHintSettings({ horizontalPadding: -8 }).horizontalPadding).toBe(0)
    expect(normalizeGestureHintSettings({ horizontalPadding: 120 }).horizontalPadding).toBe(64)
    expect(normalizeGestureHintSettings({ horizontalPadding: 33 }).horizontalPadding).toBe(33)
    expect(normalizeGestureHintSettings({ heightPercent: 0 }).heightPercent).toBe(2)
    expect(normalizeGestureHintSettings({ heightPercent: 99 }).heightPercent).toBe(25)
    expect(normalizeGestureHintSettings({ heightPercent: 12 }).heightPercent).toBe(12)
  })

  it('手势提示圆角跟随预设：兼容旧 0 哨兵与默认值推断，显式关闭后允许 0 直角', () => {
    expect(normalizeGestureHintSettings({ cornerRadius: 0 })).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 16
    })
    expect(normalizeGestureHintSettings({ cornerRadius: 16 })).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 16
    })
    expect(normalizeGestureHintSettings({ cornerRadius: 30 })).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 30
    })
    expect(normalizeGestureHintSettings({ cornerRadiusFollowPreset: false, cornerRadius: 0 })).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 0
    })
    expect(normalizeGestureHintSettings({ cornerRadiusFollowPreset: true, cornerRadius: 0 })).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 16
    })
    expect(normalizeGestureHintSettings({ CornerRadiusFollowPreset: false, CornerRadius: 999 })).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 80
    })
    expect(normalizeGestureHintSettings({ CornerRadiusFollowPreset: true, CornerRadius: 42 })).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 42
    })
  })

  it('OSD 卡片圆角跟随预设：旧 0 哨兵/默认值视为跟随，其余正值保留自定义，允许显式 0 直角', () => {
    expect(normalizeLevelOsdSettings({}).volume).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 20
    })
    expect(normalizeLevelOsdSettings({ volume: { cornerRadius: 0 } }).volume).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 20
    })
    expect(normalizeLevelOsdSettings({ volume: { cornerRadius: 20 } }).volume).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 20
    })
    expect(normalizeLevelOsdSettings({ volume: { cornerRadius: 50 } }).volume).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 50
    })
    expect(
      normalizeLevelOsdSettings({ volume: { cornerRadiusFollowPreset: false, cornerRadius: 0 } }).volume
    ).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 0
    })
    expect(
      normalizeLevelOsdSettings({ volume: { cornerRadiusFollowPreset: true, cornerRadius: 0 } }).volume
    ).toMatchObject({
      cornerRadiusFollowPreset: true,
      cornerRadius: 20
    })
    expect(
      normalizeLevelOsdSettings({ volume: { CornerRadiusFollowPreset: false, CornerRadius: 999 } }).volume
    ).toMatchObject({
      cornerRadiusFollowPreset: false,
      cornerRadius: 210
    })
  })

  it('手势提示显示手势路径默认开启，并保留用户关闭后的值', () => {
    expect(normalizeGestureHintSettings({}).showGesturePath).toBe(true)
    expect(normalizeGestureHintSettings(undefined).showGesturePath).toBe(true)
    expect(normalizeGestureHintSettings({ ShowGesturePath: false }).showGesturePath).toBe(false)
  })

  it('手势提示彩蛋开关默认开启，并保留用户关闭后的值', () => {
    expect(normalizeGestureHintSettings({}).easterEggEnabled).toBe(true)
    expect(normalizeGestureHintSettings(undefined).easterEggEnabled).toBe(true)
    expect(normalizeGestureHintSettings({ EasterEggEnabled: false }).easterEggEnabled).toBe(false)
    expect(normalizeGestureHintSettings({ easterEggEnabled: true }).easterEggEnabled).toBe(true)
  })

  it('手势提示彩蛋音效默认关闭，保留用户开启后的值并兼容 PascalCase', () => {
    expect(normalizeGestureHintSettings({}).easterEggSoundEnabled).toBe(false)
    expect(normalizeGestureHintSettings(undefined).easterEggSoundEnabled).toBe(false)
    expect(normalizeGestureHintSettings({ easterEggSoundEnabled: false }).easterEggSoundEnabled).toBe(false)
    expect(normalizeGestureHintSettings({ easterEggSoundEnabled: true }).easterEggSoundEnabled).toBe(true)
    expect(normalizeGestureHintSettings({ EasterEggSoundEnabled: true }).easterEggSoundEnabled).toBe(true)
    expect(normalizeGestureHintSettings({ EasterEggEnabled: true }).easterEggSoundEnabled).toBe(false)
    expect(createDefaultUiSettings().gestureHint.easterEggSoundEnabled).toBe(false)
  })

  it('手势提示新偏移字段保留并收敛到契约范围', () => {
    const hint = normalizeGestureHintSettings({
      bottomOffsetPercent: 6,
      offsetX: -12,
      offsetY: 4000,
      appearanceTheme: 'MINIMAL'
    })

    expect(hint.offsetX).toBe(-12)
    expect(hint.offsetY).toBe(2000)
    expect(hint.appearanceTheme).toBe('minimal')
    expect(normalizeGestureHintSettings({ appearanceTheme: ' FLUENT ' }).appearanceTheme).toBe('fluent')
  })
})
