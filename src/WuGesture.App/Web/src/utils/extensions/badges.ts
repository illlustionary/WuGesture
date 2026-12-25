import { readText } from './primitives'
import { findExtension } from './normalize'
import { getExtensionStatusLabel, getExtensionStatusTone } from './status'
import { isExtensionUpdateAvailable } from './version'
import type {
  ExtensionBadgeTone,
  ExtensionBadgeView,
  ExtensionCatalogEntry,
  ExtensionSnapshot,
  ExtensionStatusBadgeView
} from './types'

const EXTENSION_INSTALLED_BADGE: Readonly<ExtensionBadgeView> = Object.freeze({
  label: '已安装',
  tone: 'installed'
})

const EXTENSION_UPDATE_BADGE: Readonly<ExtensionBadgeView> = Object.freeze({
  label: '可更新',
  tone: 'update'
})

/** 扩展库已安装徽标：可更新时显示「可更新」，否则显示「已安装」。 */
export function getExtensionInstalledBadge(updateAvailable: boolean): ExtensionBadgeView {
  return updateAvailable ? EXTENSION_UPDATE_BADGE : EXTENSION_INSTALLED_BADGE
}

/** 扩展库条目徽标：未安装返回 null；已安装时按版本给出「已安装」/「可更新」及色调。 */
export function getExtensionLibraryBadge(
  entry: ExtensionCatalogEntry | null | undefined,
  installed: readonly ExtensionSnapshot[] | null | undefined
): ExtensionBadgeView | null {
  const extension = findExtension(installed, entry?.id)
  if (!extension) {
    return null
  }

  return getExtensionInstalledBadge(isExtensionUpdateAvailable(extension, entry))
}

/**
 * 扩展库列表行内徽标：仅已安装且不可更新时显示「已安装」；
 * 未安装返回 null（显示安装按钮），已安装且可更新返回 null（由右侧「更新」按钮表达）。
 */
export function getExtensionLibraryListBadge(
  entry: ExtensionCatalogEntry | null | undefined,
  installed: readonly ExtensionSnapshot[] | null | undefined
): ExtensionBadgeView | null {
  const badge = getExtensionLibraryBadge(entry, installed)
  return badge?.tone === 'update' ? null : badge
}

function formatExtensionVersionLabel(version: unknown): string {
  const text = readText(version)
  return text ? `v${text}` : '未知版本'
}

/**
 * 扩展库列表行内版本：已安装且可更新时显示 `v旧版本 -> v新版本`；
 * 未安装或不可更新时保持 `v索引版本`（版本缺失回退「未知版本」）。
 */
export function getExtensionLibraryListVersionLabel(
  entry: ExtensionCatalogEntry | null | undefined,
  installed: readonly ExtensionSnapshot[] | null | undefined
): string {
  const extension = findExtension(installed, entry?.id)
  if (extension && isExtensionUpdateAvailable(extension, entry)) {
    return `${formatExtensionVersionLabel(extension.version)} -> ${formatExtensionVersionLabel(entry?.version)}`
  }

  return formatExtensionVersionLabel(entry?.version)
}

/** 已安装扩展的状态徽标：仅 loaded 且可更新时显示「可更新」；禁用/失败等保持原状态与色调。 */
export function getExtensionStatusBadge(
  extension: ExtensionSnapshot | null | undefined,
  updateAvailable: boolean
): ExtensionStatusBadgeView {
  if (extension?.status === 'loaded' && updateAvailable) {
    return { label: EXTENSION_UPDATE_BADGE.label, tone: 'update' }
  }

  return {
    label: getExtensionStatusLabel(extension?.status),
    tone: getExtensionStatusTone(extension?.status)
  }
}

/** 扩展库条目：保留索引中的全部条目（含已安装项），仅对空 id 与重复 id 去重。 */
export function getExtensionLibraryEntries(
  catalog: readonly ExtensionCatalogEntry[] | null | undefined
): ExtensionCatalogEntry[] {
  const seen = new Set<string>()
  const result: ExtensionCatalogEntry[] = []
  for (const entry of catalog ?? []) {
    const id = readText(entry?.id)
    const key = id.toLowerCase()
    if (!id || seen.has(key)) {
      continue
    }

    seen.add(key)
    result.push(entry)
  }

  return result
}

export type { ExtensionBadgeTone }
