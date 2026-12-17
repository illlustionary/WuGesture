import { computed, ref, type ComputedRef } from 'vue'
import { DEFAULT_UI_STYLE, normalizeUiStyle } from './uiStyles'

/**
 * 图标变体解析：
 * - 图标资源分为线性（line）与填充（filled）两套；
 * - 默认偏好（default）：普通/未选中图标用线性，带选中态（导航/列表当前项）的图标用填充；
 * - 跟随界面风格（auto）：MD3 经典（default）用线性，Expressive 胶囊与 Fluent 轻量用填充；
 * - 外观设置 `appearance.iconVariant` 可手动选择 `line` / `filled`，切换界面风格不会改变手动选择；
 * - `AppIcon` 的显式 `variant`（`line` / `filled`）优先级最高，用于个别场景覆盖。
 */

export type IconVariant = 'line' | 'filled'
export type IconVariantPreference = 'default' | 'auto' | IconVariant

export const DEFAULT_ICON_VARIANT: IconVariant = 'line'
export const DEFAULT_ICON_VARIANT_PREFERENCE: IconVariantPreference = 'default'

/** 首屏缓存键：最近一次使用的图标风格偏好，宿主配置到达后由 `useAppearanceTheme` 校正。 */
export const ICON_VARIANT_CACHE_KEY = 'wugesture.icon-variant.v1'

/** 界面风格 id → 跟随界面风格（auto）时的默认图标变体；新增风格时在这里登记（未登记或未知风格回落线性）。 */
export const UI_STYLE_ICON_VARIANTS: Readonly<Record<string, IconVariant>> = Object.freeze({
  [DEFAULT_UI_STYLE]: 'line',
  expressive: 'filled',
  fluent: 'filled'
})

/** 把任意输入归一化为图标风格偏好：`default` / `auto` / `line` / `filled` 保留（去空白、忽略大小写），其余回落 `default`。 */
export function normalizeIconVariantPreference(value: unknown): IconVariantPreference {
  const normalized = String(value ?? '')
    .trim()
    .toLowerCase()
  return normalized === 'default' || normalized === 'auto' || normalized === 'line' || normalized === 'filled'
    ? normalized
    : DEFAULT_ICON_VARIANT_PREFERENCE
}

/**
 * 解析实际使用的图标变体。
 * 优先级：显式覆盖（`AppIcon` 的 `variant`）> 手动偏好（`line` / `filled`）
 * > 默认偏好（`default`：选中态填充，否则线性）> 按界面风格映射（`auto`）。
 * @param uiStyle 界面风格 id（任意输入都先按注册表归一化，未知值回落 `default`）
 * @param explicitVariant 显式覆盖；`auto` / `default` 或缺省时不覆盖
 * @param preference 图标风格偏好；缺省按 `default`（默认空心、选中实心）
 * @param selected 是否处于选中/激活态；仅在偏好为 `default` 时影响解析结果
 */
export function resolveIconVariant(
  uiStyle: unknown,
  explicitVariant: IconVariantPreference = DEFAULT_ICON_VARIANT_PREFERENCE,
  preference: IconVariantPreference = DEFAULT_ICON_VARIANT_PREFERENCE,
  selected = false
): IconVariant {
  if (explicitVariant === 'line' || explicitVariant === 'filled') {
    return explicitVariant
  }

  const preferred = normalizeIconVariantPreference(preference)
  if (preferred === 'line' || preferred === 'filled') {
    return preferred
  }

  if (preferred === 'default') {
    return selected ? 'filled' : 'line'
  }

  return UI_STYLE_ICON_VARIANTS[normalizeUiStyle(uiStyle)] ?? DEFAULT_ICON_VARIANT
}

const activeUiStyle = ref<string>(DEFAULT_UI_STYLE)
const activeIconVariantPreference = ref<IconVariantPreference>(DEFAULT_ICON_VARIANT_PREFERENCE)

/** 当前生效的界面风格，由 `applyUiStyle` / `applyCachedUiStyle` 同步；`AppIcon` 读取它实现响应式切换。 */
export const currentUiStyle: ComputedRef<string> = computed(() => activeUiStyle.value)

/** 当前图标风格偏好（`default` / `auto` / `line` / `filled`），不随界面风格切换而改变。 */
export const currentIconVariantPreference: ComputedRef<IconVariantPreference> = computed(
  () => activeIconVariantPreference.value
)

/** 当前实际生效的默认图标变体（未选中态，不含单个 `AppIcon` 的显式覆盖）。 */
export const currentIconVariant: ComputedRef<IconVariant> = computed(() =>
  resolveIconVariant(activeUiStyle.value, DEFAULT_ICON_VARIANT_PREFERENCE, activeIconVariantPreference.value)
)

/** 同步当前生效的界面风格（归一化后写入响应式状态并返回）；不会改动图标风格偏好。 */
export function setActiveUiStyle(value: unknown): string {
  const id = normalizeUiStyle(value)
  activeUiStyle.value = id
  return id
}

/** 同步图标风格偏好（归一化后写入响应式状态并返回）；不会改动当前界面风格。 */
export function setActiveIconVariantPreference(value: unknown): IconVariantPreference {
  const preference = normalizeIconVariantPreference(value)
  activeIconVariantPreference.value = preference
  return preference
}

export interface ApplyIconVariantPreferenceOptions {
  /** `false` 时不写 localStorage（仅同步内存状态）。 */
  cache?: boolean
}

/** 应用图标风格偏好；默认同时写入首屏缓存。返回最终生效的归一化偏好。 */
export function applyIconVariantPreference(
  value: unknown,
  options: ApplyIconVariantPreferenceOptions = {}
): IconVariantPreference {
  const preference = setActiveIconVariantPreference(value)
  if (options.cache !== false) {
    writeIconVariantCache(preference)
  }
  return preference
}

/** 应用挂载前调用：读取上次缓存的图标风格偏好，无缓存或非法缓存回落 `default`。 */
export function applyCachedIconVariant(): IconVariantPreference {
  if (typeof window === 'undefined') {
    return setActiveIconVariantPreference(DEFAULT_ICON_VARIANT_PREFERENCE)
  }

  const cached = readIconVariantCache()
  if (cached === null) {
    return setActiveIconVariantPreference(DEFAULT_ICON_VARIANT_PREFERENCE)
  }

  const normalized = normalizeIconVariantPreference(cached)
  if (normalized !== cached) {
    clearIconVariantCache()
  }
  return setActiveIconVariantPreference(normalized)
}

/**
 * 按当前界面风格、图标风格偏好与选中态解析图标变体；显式传入 `line` / `filled` 时优先覆盖。
 * @param explicitVariant 显式覆盖；`auto` / `default` 不覆盖
 * @param selected 是否处于选中/激活态；仅在偏好为 `default` 时影响结果
 */
export function resolveCurrentIconVariant(
  explicitVariant: IconVariantPreference = 'auto',
  selected = false
): IconVariant {
  return resolveIconVariant(activeUiStyle.value, explicitVariant, activeIconVariantPreference.value, selected)
}

function readIconVariantCache(): string | null {
  try {
    return window.localStorage.getItem(ICON_VARIANT_CACHE_KEY)
  } catch {
    return null
  }
}

function writeIconVariantCache(preference: IconVariantPreference): void {
  try {
    window.localStorage.setItem(ICON_VARIANT_CACHE_KEY, preference)
  } catch {
    // 隐私模式或存储空间不足时缓存失败不影响当前图标风格。
  }
}

function clearIconVariantCache(): void {
  try {
    window.localStorage.removeItem(ICON_VARIANT_CACHE_KEY)
  } catch {
    // 忽略存储清理失败。
  }
}
