import { findCatalogEntry, findExtension, type ExtensionCatalogEntry, type ExtensionSnapshot } from '@/utils/extensions'
import type { PendingExtensionOperation } from '@/gestureEditor/modules/useGestureExtensions'

/** 扩展设置页列表页的两个视图：已安装 / 可浏览（插件索引中尚未安装的条目）。 */
export type ExtensionSettingsTab = 'installed' | 'browse'

export type ExtensionSettingsDetail =
  { kind: 'installed'; extension: ExtensionSnapshot } | { kind: 'catalog'; entry: ExtensionCatalogEntry }

export function normalizeExtensionSettingsTab(value: unknown): ExtensionSettingsTab {
  return value === 'browse' ? 'browse' : 'installed'
}

export function sameExtensionId(a: unknown, b: unknown): boolean {
  const left = String(a ?? '')
    .trim()
    .toLowerCase()
  const right = String(b ?? '')
    .trim()
    .toLowerCase()
  return Boolean(left) && left === right
}

/**
 * 详情页解析：已安装列表优先于插件索引（索引里可能有同 id 的条目，此时以已安装数据为准）；
 * 两者都匹配不到返回 null，页面回落到列表。
 */
export function resolveExtensionSettingsDetail(
  selectedId: unknown,
  extensions: readonly ExtensionSnapshot[] | null | undefined,
  catalog: readonly ExtensionCatalogEntry[] | null | undefined
): ExtensionSettingsDetail | null {
  const extension = findExtension(extensions, selectedId)
  if (extension) {
    return { kind: 'installed', extension }
  }

  const entry = findCatalogEntry(catalog, selectedId)
  if (entry) {
    return { kind: 'catalog', entry }
  }

  return null
}

export function isExtensionOperationPending(
  pending: PendingExtensionOperation | null | undefined,
  extensionId: unknown,
  operation: PendingExtensionOperation['operation']
): boolean {
  return Boolean(pending && pending.operation === operation && sameExtensionId(pending.extensionId, extensionId))
}

export interface ExtensionOperationButtonState {
  pending: boolean
  disabled: boolean
  label: string
}

/** 安装按钮状态：任意安装/卸载进行中时全部禁用，仅当前条目安装中显示「安装中…」。 */
export function getInstallButtonState(
  pending: PendingExtensionOperation | null | undefined,
  extensionId: unknown
): ExtensionOperationButtonState {
  const isPending = isExtensionOperationPending(pending, extensionId, 'install')
  return {
    pending: isPending,
    disabled: Boolean(pending),
    label: isPending ? '安装中…' : '安装'
  }
}

/** 卸载按钮状态：任意安装/卸载进行中时全部禁用，仅当前条目卸载中显示「卸载中…」。 */
export function getUninstallButtonState(
  pending: PendingExtensionOperation | null | undefined,
  extensionId: unknown
): ExtensionOperationButtonState {
  const isPending = isExtensionOperationPending(pending, extensionId, 'uninstall')
  return {
    pending: isPending,
    disabled: Boolean(pending),
    label: isPending ? '卸载中…' : '卸载'
  }
}

/** 卸载确认区仅对已安装扩展显示，且确认 id 需与当前扩展匹配（忽略大小写）。 */
export function shouldShowUninstallConfirm(
  confirmId: unknown,
  extension: ExtensionSnapshot | null | undefined
): boolean {
  return Boolean(extension && sameExtensionId(confirmId, extension.id))
}
