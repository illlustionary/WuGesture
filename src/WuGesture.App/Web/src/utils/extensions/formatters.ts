import { EXTENSION_LIST_KEYWORDS_LIMIT } from './constants'
import { readText } from './primitives'
import { findCatalogEntry, findExtension, normalizeExtensionKeywords } from './normalize'
import type { ExtensionActionResult, ExtensionCatalogEntry, ExtensionOperationResult, ExtensionSnapshot } from './types'

/**
 * 扩展自己的目录：优先使用扩展快照里的 `directory`，旧版宿主缺失时回退为
 * `extensionsDirectory` 与扩展 id 的 Windows 风格拼接（基目录末尾已有 `\` 或 `/` 时不重复分隔符）。
 */
export function getExtensionDirectory(
  extension: Pick<ExtensionSnapshot, 'id' | 'directory'> | null | undefined,
  extensionsDirectory?: unknown
): string {
  const ownDirectory = readText(extension?.directory)
  if (ownDirectory) {
    return ownDirectory
  }

  const base = readText(extensionsDirectory)
  const id = readText(extension?.id)
  if (!base || !id) {
    return ''
  }

  const separator = /[\\/]$/.test(base) ? '' : '\\'
  return `${base}${separator}${id}`
}

export function getVisibleExtensionKeywords(
  keywords: readonly string[] | null | undefined,
  limit = EXTENSION_LIST_KEYWORDS_LIMIT
): string[] {
  const list = Array.isArray(keywords) ? keywords : []
  const max = Number.isFinite(limit) && limit >= 0 ? Math.floor(limit) : EXTENSION_LIST_KEYWORDS_LIMIT
  return normalizeExtensionKeywords(list, max)
}

export function getExtensionKeywordsLabel(
  keywords: readonly string[] | null | undefined,
  limit = EXTENSION_LIST_KEYWORDS_LIMIT
): string {
  return getVisibleExtensionKeywords(keywords, limit).join(' / ')
}

export function getExtensionDisplayName(extension: ExtensionSnapshot | null | undefined): string {
  if (!extension) {
    return ''
  }

  return readText(extension.name) || readText(extension.id)
}

export function formatExtensionActionLabel(extensionId: unknown, extensionActionId: unknown): string {
  const ext = readText(extensionId)
  const action = readText(extensionActionId)
  if (!ext && !action) {
    return '扩展动作'
  }

  return `扩展: ${ext}/${action}`
}

export function formatExtensionActionResultMessage(
  result: ExtensionActionResult,
  extensions: readonly ExtensionSnapshot[] | null | undefined
): string {
  const extension = findExtension(extensions, result.extensionId)
  const action = extension?.actions?.find(item => item.id === result.actionId) ?? null
  const actionLabel = action?.displayName || readText(result.actionId) || '扩展动作'

  if (result.success) {
    return `已执行扩展动作「${actionLabel}」。`
  }

  if (result.timedOut) {
    return `扩展动作「${actionLabel}」执行超时，请稍后重试。`
  }

  const reason = readText(result.error) || '未知错误'
  return `扩展动作「${actionLabel}」执行失败：${reason}`
}

export function formatExtensionOperationResultMessage(
  result: ExtensionOperationResult,
  extensions?: readonly ExtensionSnapshot[] | null,
  catalog?: readonly ExtensionCatalogEntry[] | null
): string {
  if (result.operation === 'reload') {
    if (result.success) {
      return result.changed === false ? '扩展没有变化。' : '扩展已重载。'
    }

    return readText(result.error) || '重载扩展失败。'
  }

  const fallbackId = readText(result.extensionId) || '扩展'
  const extension = findExtension(extensions, fallbackId)
  const catalogEntry = extension ? null : findCatalogEntry(catalog, fallbackId)
  const name = extension
    ? getExtensionDisplayName(extension)
    : readText(catalogEntry?.name) || readText(catalogEntry?.id) || fallbackId
  if (result.success) {
    if (result.operation === 'install') {
      return `已安装扩展「${name}」。`
    }

    if (result.operation === 'update') {
      return `已更新扩展「${name}」。`
    }

    return `已卸载扩展「${name}」。`
  }

  const reason = readText(result.error) || '未知错误'
  if (result.operation === 'install') {
    return `安装扩展失败：${reason}`
  }

  if (result.operation === 'update') {
    return `更新扩展失败：${reason}`
  }

  return `卸载扩展失败：${reason}`
}
