import type { ColorScheme, HexColor } from './tokens'

/**
 * 宿主自绘浮层（音量/亮度 OSD、手势提示）使用的主题色板。
 *
 * 前端在生成浅/深色 MD3 色板后把这里的角色回写到 `uiSettings.appearance.overlayPalette`，
 * 宿主 C# 渲染器按当前明暗选择 light/dark 一套，作为「跟随界面风格」时的颜色来源。
 * 键名使用 camelCase，与 C# `OverlayPaletteColorsUiSettings` 的属性一一对应。
 */
export const OVERLAY_PALETTE_ROLE_SOURCES = {
  surface: 'surface',
  onSurface: 'on-surface',
  onSurfaceVariant: 'on-surface-variant',
  surfaceContainerHigh: 'surface-container-high',
  primary: 'primary',
  onPrimary: 'on-primary',
  primaryContainer: 'primary-container',
  onPrimaryContainer: 'on-primary-container',
  secondaryContainer: 'secondary-container',
  onSecondaryContainer: 'on-secondary-container',
  tertiary: 'tertiary',
  onTertiary: 'on-tertiary',
  tertiaryContainer: 'tertiary-container',
  onTertiaryContainer: 'on-tertiary-container'
} as const

export type OverlayPaletteRoleKey = keyof typeof OVERLAY_PALETTE_ROLE_SOURCES

export type OverlayPaletteColor = string

export type OverlayPaletteColors = Record<OverlayPaletteRoleKey, OverlayPaletteColor>

export interface OverlayPalette {
  light: OverlayPaletteColors
  dark: OverlayPaletteColors
}

export const OVERLAY_PALETTE_KEYS = Object.keys(OVERLAY_PALETTE_ROLE_SOURCES) as OverlayPaletteRoleKey[]

export function createEmptyOverlayPaletteColors(): OverlayPaletteColors {
  const colors = {} as OverlayPaletteColors
  for (const key of OVERLAY_PALETTE_KEYS) {
    colors[key] = ''
  }
  return colors
}

export function createEmptyOverlayPalette(): OverlayPalette {
  return {
    light: createEmptyOverlayPaletteColors(),
    dark: createEmptyOverlayPaletteColors()
  }
}

export function deriveOverlayPaletteColors(scheme: ColorScheme): OverlayPaletteColors {
  const colors = {} as OverlayPaletteColors
  for (const key of OVERLAY_PALETTE_KEYS) {
    colors[key] = scheme[OVERLAY_PALETTE_ROLE_SOURCES[key]] as HexColor
  }
  return colors
}

export function deriveOverlayPalette(light: ColorScheme, dark: ColorScheme): OverlayPalette {
  return {
    light: deriveOverlayPaletteColors(light),
    dark: deriveOverlayPaletteColors(dark)
  }
}

export function cloneOverlayPalette(palette: OverlayPalette): OverlayPalette {
  return {
    light: { ...palette.light },
    dark: { ...palette.dark }
  }
}

export function overlayPaletteEquals(left: unknown, right: OverlayPalette): boolean {
  if (!left || typeof left !== 'object') {
    return false
  }

  const record = left as Record<string, unknown>
  return (['light', 'dark'] as const).every(side => {
    const source = record[side]
    if (!source || typeof source !== 'object') {
      return false
    }

    const colors = source as Record<string, unknown>
    return OVERLAY_PALETTE_KEYS.every(key => colors[key] === right[side][key])
  })
}

/** 某套色板是否已具备全部角色颜色（旧配置或尚未回写时为 false，宿主会回退到自定义颜色）。 */
export function isOverlayPaletteComplete(palette: unknown): boolean {
  if (!palette || typeof palette !== 'object') {
    return false
  }

  const record = palette as Record<string, unknown>
  return (['light', 'dark'] as const).every(side => {
    const colors = record[side]
    if (!colors || typeof colors !== 'object') {
      return false
    }

    const values = colors as Record<string, unknown>
    return OVERLAY_PALETTE_KEYS.every(key => /^#[0-9A-F]{6}$/i.test(String(values[key] ?? '').trim()))
  })
}
