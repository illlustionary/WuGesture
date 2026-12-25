import { EXTENSION_STATUS_LABELS, type ExtensionStatus, type ExtensionStatusTone } from './constants'
import { readText } from './primitives'
import type { ExtensionSnapshot } from './types'

export function getExtensionStatusLabel(status: unknown): string {
  const normalized = readText(status) as ExtensionStatus
  return EXTENSION_STATUS_LABELS[normalized] ?? '未知状态'
}

export function getExtensionStatusTone(status: unknown): ExtensionStatusTone {
  const normalized = readText(status)
  if (normalized === 'loaded') {
    return 'success'
  }

  if (normalized === 'disabled') {
    return 'neutral'
  }

  return 'error'
}

export function isExtensionActionAvailable(extension: ExtensionSnapshot | null | undefined): boolean {
  return Boolean(extension && extension.enabled && extension.status === 'loaded')
}

export function getExtensionUnavailableReason(extension: ExtensionSnapshot | null | undefined): string {
  if (!extension) {
    return '未找到扩展。'
  }

  if (isExtensionActionAvailable(extension)) {
    return ''
  }

  if (!extension.enabled || extension.status === 'disabled') {
    return '扩展已禁用。'
  }

  switch (extension.status) {
    case 'manifestInvalid':
      return '扩展清单无效，无法加载。'
    case 'apiUnsupported':
      return '扩展接口版本与当前宿主不兼容。'
    case 'hostTooOld':
      return '当前宿主版本低于扩展要求的最低版本。'
    case 'loadFailed':
      return '扩展加载失败。'
    case 'entryNotFound':
      return '未找到扩展入口。'
    case 'initFailed':
      return '扩展初始化失败。'
    default:
      return '扩展当前不可用。'
  }
}
