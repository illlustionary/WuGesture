import { computed, onBeforeUnmount, ref, watch } from 'vue'
import {
  applyCachedScheme,
  applyScheme,
  isDarkForMode,
  setThemeMode,
  type AppliedAppearance
} from '@/theme/applyScheme'
import { applyCachedUiStyle, applyUiStyle } from '@/theme/applyUiStyle'
import {
  applyCachedIconVariant,
  applyIconVariantPreference,
  normalizeIconVariantPreference,
  type IconVariantPreference
} from '@/theme/iconVariant'
import { normalizeUiStyle } from '@/theme/uiStyles'
import { normalizeHexColor, normalizeThemeMode, type AppearanceInput, type ThemeMode } from '@/theme/scheme'
import type { TitleBarColors } from '@/theme/scheme'
import { cloneOverlayPalette, overlayPaletteEquals } from '@/theme/overlayPalette'

/**
 * 配置界面的“模式 × 配色来源”主题入口。
 *
 * - 模式：`system` / `light` / `dark`，只切换 `data-theme`，浅深两套色板已经同时注入。
 * - 配色来源：预设 / 自定义 / 跟随 Windows 强调色，由 `applyScheme` 生成并写入 `<style id="md-scheme">`。
 * - 界面风格：`uiStyle` 只切换 `data-ui-style`，未知值由前端注册表回落 `default`。
 * - 图标风格：`iconVariant` 是图标风格偏好（`default` 默认空心/选中实心 / `auto` 跟随界面风格 / `line` / `filled`），与界面风格分开同步，
 *   切换界面风格不会覆盖手动偏好。
 * - 生成色板后把标题栏前景/背景色和浮层主题色板回写到配置，宿主据此重绘自绘标题栏、托盘菜单与外部浮层。
 */

interface AppearanceUiSettings extends AppearanceInput {
  [key: string]: unknown
}

interface UiSettingsSnapshot {
  appearance: AppearanceUiSettings
  [key: string]: unknown
}

interface EditorState {
  hostConfigLoaded?: boolean
  rules?: unknown[]
  uiSettings?: {
    appearance?: AppearanceUiSettings
    [key: string]: unknown
  }
}

interface AppearanceEditor {
  state: EditorState
  getUiSettingsSnapshot(): UiSettingsSnapshot
  saveUiSettings(settings: UiSettingsSnapshot): void
}

const systemThemeQuery = window.matchMedia('(prefers-color-scheme: dark)')

const THEME_CYCLE: ThemeMode[] = ['system', 'light', 'dark']

const TITLE_BAR_KEYS: Array<keyof TitleBarColors> = [
  'lightTitleBarColor',
  'lightTitleBarTextColor',
  'darkTitleBarColor',
  'darkTitleBarTextColor'
]

export function useAppearanceTheme(editor: AppearanceEditor) {
  const systemPrefersDark = ref(systemThemeQuery.matches)
  const appearance = computed<AppearanceUiSettings>(() => editor.state.uiSettings?.appearance ?? {})
  const themeMode = computed<ThemeMode>(() => normalizeThemeMode(appearance.value.theme))
  const isDarkTheme = computed(
    () => themeMode.value === 'dark' || (themeMode.value === 'system' && systemPrefersDark.value)
  )
  const appliedScheme = ref<AppliedAppearance | null>(applyCachedScheme())
  // 宿主配置到达前，草稿仍是默认值；此时不要用默认色板覆盖首屏缓存。
  const initialAppearanceSignature = appearanceSignature(appearance.value)
  // 首屏已由 main.js 套用宿主注入值或本地缓存，这里记录当前生效的风格和草稿初始值。
  const appliedUiStyle = ref<string>(applyCachedUiStyle())
  const initialUiStyle = normalizeUiStyle(appearance.value.uiStyle)
  const appliedIconVariant = ref<IconVariantPreference>(applyCachedIconVariant())
  const initialIconVariant = normalizeIconVariantPreference(appearance.value.iconVariant)

  function appearanceSignature(value: AppearanceInput): string {
    return [value.colorSource, value.seedColor, value.schemeVariant, value.systemAccent]
      .map(item => String(item ?? ''))
      .join('|')
  }

  function refreshUiStyle(force = false) {
    if (!force && !editor.state.hostConfigLoaded && normalizeUiStyle(appearance.value.uiStyle) === initialUiStyle) {
      return
    }

    appliedUiStyle.value = applyUiStyle(appearance.value.uiStyle)
  }

  function refreshIconVariant(force = false) {
    if (
      !force &&
      !editor.state.hostConfigLoaded &&
      normalizeIconVariantPreference(appearance.value.iconVariant) === initialIconVariant
    ) {
      return
    }

    appliedIconVariant.value = applyIconVariantPreference(appearance.value.iconVariant)
  }

  function updateSystemTheme(event: MediaQueryListEvent) {
    systemPrefersDark.value = event.matches
  }

  function refreshScheme(force = false) {
    if (
      !force &&
      appliedScheme.value &&
      !editor.state.hostConfigLoaded &&
      appearanceSignature(appearance.value) === initialAppearanceSignature
    ) {
      return
    }

    const next = applyScheme(appearance.value)
    appliedScheme.value = next
    persistHostAppearanceColors(next)
  }

  function persistHostAppearanceColors(applied: AppliedAppearance) {
    // 宿主配置到达前 state 里只是默认值，rules 为空时保存会被拒绝，也会弹出误报。
    if (!editor.state.hostConfigLoaded || !editor.state.rules?.length) {
      return
    }

    const settings = editor.getUiSettingsSnapshot()
    const target = settings.appearance
    if (!target) {
      return
    }

    const titleBarChanged = TITLE_BAR_KEYS.some(
      key => normalizeHexColor(target[key], '#000000') !== normalizeHexColor(applied.titleBar[key], '#000000')
    )
    const overlayPaletteChanged = !overlayPaletteEquals(target.overlayPalette, applied.overlayPalette)
    if (!titleBarChanged && !overlayPaletteChanged) {
      return
    }

    if (titleBarChanged) {
      Object.assign(target, applied.titleBar)
    }
    if (overlayPaletteChanged) {
      target.overlayPalette = cloneOverlayPalette(applied.overlayPalette)
    }
    editor.saveUiSettings(settings)
  }

  function cycleTheme() {
    const settings = editor.getUiSettingsSnapshot()
    const current = normalizeThemeMode(settings.appearance.theme)
    const next = THEME_CYCLE[(THEME_CYCLE.indexOf(current) + 1) % THEME_CYCLE.length]
    settings.appearance.theme = next
    editor.saveUiSettings(settings)
    setThemeMode(isDarkForMode(next))
  }

  watch(
    () => [
      appearance.value.colorSource,
      appearance.value.seedColor,
      appearance.value.schemeVariant,
      appearance.value.systemAccent
    ],
    () => refreshScheme(),
    { immediate: true }
  )

  watch(
    () => appearance.value.uiStyle,
    () => refreshUiStyle(),
    { immediate: true }
  )

  watch(
    () => appearance.value.iconVariant,
    () => refreshIconVariant(),
    { immediate: true }
  )

  // 宿主配置到达后强制重算一次，避免缓存色板、界面风格和图标风格偏好与当前配置不一致。
  watch(
    () => editor.state.hostConfigLoaded,
    loaded => {
      if (loaded) {
        refreshScheme(true)
        refreshUiStyle(true)
        refreshIconVariant(true)
      }
    }
  )

  // 宿主配置到达前 state 里只是默认值；此时写 `data-theme` 会把「深色默认值」画到浅色配置上。
  watch(
    () => [isDarkTheme.value, editor.state.hostConfigLoaded] as const,
    ([isDark, configLoaded]) => {
      if (!configLoaded) {
        return
      }

      setThemeMode(isDark)
    },
    { immediate: true }
  )

  systemThemeQuery.addEventListener('change', updateSystemTheme)

  onBeforeUnmount(() => {
    systemThemeQuery.removeEventListener('change', updateSystemTheme)
  })

  return { appliedScheme, appliedUiStyle, appliedIconVariant, isDarkTheme, themeMode, cycleTheme }
}
