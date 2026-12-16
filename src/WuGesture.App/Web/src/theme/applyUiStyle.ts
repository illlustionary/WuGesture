import { setActiveUiStyle } from './iconVariant'
import { DEFAULT_UI_STYLE, normalizeUiStyle } from './uiStyles'

/**
 * 把界面风格 id 注入页面：
 * - 写入 `document.documentElement.dataset.uiStyle`，风格令牌包据此覆盖 `--wg-*` 语义变量。
 * - 同步 `theme/iconVariant.ts` 的当前风格状态，`AppIcon` 据此响应式切换线性/填充图标。
 * - `localStorage` 缓存最近一次使用的风格，应用挂载前先套用，避免首屏闪烁。
 *
 * 宿主会在文档创建时先注入配置对应的 `data-ui-style`；那里的值比本地缓存更权威，不覆盖。
 * 任意外部输入都先经过注册表归一化，未知或非法值回落 `default`。
 */

export const UI_STYLE_CACHE_KEY = 'wugesture.ui-style.v1'

export interface ApplyUiStyleOptions {
  /** `false` 时只写 DOM 属性，不更新 localStorage（临时预览用）。 */
  cache?: boolean
}

/** 计算并立即应用风格；默认同时写入缓存。返回最终生效的注册表 id。 */
export function applyUiStyle(value: unknown, options: ApplyUiStyleOptions = {}): string {
  const id = setActiveUiStyle(value)
  if (typeof document !== 'undefined') {
    document.documentElement.dataset.uiStyle = id
  }

  if (options.cache !== false) {
    writeUiStyleCache(id)
  }

  return id
}

/**
 * 应用挂载前调用：优先保留宿主注入的 `data-ui-style`，其次读取本地缓存；
 * 非法缓存值回落 `default` 并清理，避免下次启动重复回退。
 */
export function applyCachedUiStyle(): string {
  if (typeof document === 'undefined') {
    setActiveUiStyle(DEFAULT_UI_STYLE)
    return DEFAULT_UI_STYLE
  }

  const root = document.documentElement
  if (root.dataset.uiStyle) {
    const normalized = setActiveUiStyle(root.dataset.uiStyle)
    root.dataset.uiStyle = normalized
    return normalized
  }

  const cached = readUiStyleCache()
  if (cached === null) {
    setActiveUiStyle(DEFAULT_UI_STYLE)
    root.dataset.uiStyle = DEFAULT_UI_STYLE
    return DEFAULT_UI_STYLE
  }

  const normalized = normalizeUiStyle(cached)
  if (normalized !== cached) {
    clearUiStyleCache()
  }

  setActiveUiStyle(normalized)
  root.dataset.uiStyle = normalized
  return normalized
}

function readUiStyleCache(): string | null {
  try {
    return window.localStorage.getItem(UI_STYLE_CACHE_KEY)
  } catch {
    return null
  }
}

function writeUiStyleCache(id: string): void {
  try {
    window.localStorage.setItem(UI_STYLE_CACHE_KEY, id)
  } catch {
    // 隐私模式或存储空间不足时缓存失败不影响当前页面风格。
  }
}

function clearUiStyleCache(): void {
  try {
    window.localStorage.removeItem(UI_STYLE_CACHE_KEY)
  } catch {
    // 忽略存储清理失败。
  }
}
