import { computed, ref, type ComputedRef } from 'vue'
import {
  findCatalogEntry,
  findExtension,
  getExtensionDisplayName,
  type ExtensionCatalogEntry,
  type ExtensionSnapshot
} from '@/utils/extensions'
import type { PendingExtensionOperation } from '@/gestureEditor/modules/useGestureExtensions'

/** 扩展设置页列表页的两个视图：已安装 / 扩展库（索引中的全部条目，含已安装项）。 */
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
 * 详情页解析：已安装列表优先于扩展索引（索引里可能有同 id 的条目，此时以已安装数据为准）；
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

/** 安装按钮状态：任意安装/卸载/更新进行中时全部禁用，仅当前条目安装中显示「安装中…」。 */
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

/** 卸载按钮状态：任意安装/卸载/更新进行中时全部禁用，仅当前条目卸载中显示「卸载中…」。 */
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

/** 更新按钮状态：任意操作进行中时全部禁用，仅当前条目更新中显示「更新中…」。 */
export function getUpdateButtonState(
  pending: PendingExtensionOperation | null | undefined,
  extensionId: unknown
): ExtensionOperationButtonState {
  const isPending = isExtensionOperationPending(pending, extensionId, 'update')
  return {
    pending: isPending,
    disabled: Boolean(pending),
    label: isPending ? '更新中…' : '更新'
  }
}

/** 卸载确认弹窗仅对已安装扩展显示，且确认 id 需与当前扩展匹配（忽略大小写）。 */
export function shouldShowUninstallConfirm(
  confirmId: unknown,
  extension: ExtensionSnapshot | null | undefined
): boolean {
  return Boolean(extension && sameExtensionId(confirmId, extension.id))
}

export interface ExtensionRowActionEvent {
  stopPropagation: () => void
}

export interface ExtensionRowKeydownEvent {
  key?: unknown
  target?: unknown
  currentTarget?: unknown
  preventDefault: () => void
}

export interface ExtensionRowActionsOptions {
  openDetail: (extensionId: string) => void
  requestInstall: (entry: ExtensionCatalogEntry) => void
  requestUpdate: (extensionId: string) => void
}

export interface ExtensionRowActions {
  rowClick: (extensionId: string) => void
  /** 仅当焦点在行容器自身且按下 Enter/Space 时激活详情，行内按钮上的按键不误触发行点击。 */
  rowKeydown: (event: ExtensionRowKeydownEvent, extensionId: string) => boolean
  installClick: (event: ExtensionRowActionEvent, entry: ExtensionCatalogEntry) => void
  updateClick: (event: ExtensionRowActionEvent, extensionId: string) => void
}

/**
 * 扩展列表整行与行内操作交互：整行点击/键盘激活打开详情；行内按钮先阻止冒泡，
 * 再只执行自身动作（安装或更新），避免重复触发整行点击。
 */
export function createExtensionRowActions(options: ExtensionRowActionsOptions): ExtensionRowActions {
  function open(extensionId: unknown) {
    const target = String(extensionId ?? '').trim()
    if (!target) {
      return
    }

    options.openDetail(target)
  }

  return {
    rowClick(extensionId) {
      open(extensionId)
    },
    rowKeydown(event, extensionId) {
      if (!event || event.target !== event.currentTarget) {
        return false
      }

      const key = String(event.key ?? '')
      if (key !== 'Enter' && key !== ' ' && key !== 'Spacebar') {
        return false
      }

      event.preventDefault()
      open(extensionId)
      return true
    },
    installClick(event, entry) {
      event.stopPropagation()
      options.requestInstall(entry)
    },
    updateClick(event, extensionId) {
      event.stopPropagation()
      const target = String(extensionId ?? '').trim()
      if (!target) {
        return
      }

      options.requestUpdate(target)
    }
  }
}

export interface ExtensionsToolbarActionOptions {
  hasDirectory: () => boolean
  isReloading: () => boolean
  emitReload: () => void
  emitOpenFolder: () => void
}

export interface ExtensionsToolbarActions {
  reload: () => void
  openFolder: () => void
}

/** 扩展页工具区动作：点击目录路径打开扩展目录，重载进行中忽略重复触发。 */
export function createExtensionsToolbarActions(options: ExtensionsToolbarActionOptions): ExtensionsToolbarActions {
  function reload() {
    if (options.isReloading()) {
      return
    }

    options.emitReload()
  }

  function openFolder() {
    if (!options.hasDirectory()) {
      return
    }

    options.emitOpenFolder()
  }

  return { reload, openFolder }
}

export interface ExtensionUninstallConfirmOptions {
  initialConfirmId?: string | null
  getExtension: () => ExtensionSnapshot | null
  /** 任意安装/卸载操作进行中时禁止再次发起卸载。 */
  isPendingOperation: () => boolean
  /** 当前扩展卸载进行中时，取消/关闭确认弹窗不生效（与原停用取消按钮一致）。 */
  isPendingUninstall: () => boolean
  emitUninstall: (extensionId: string) => void
}

export interface ExtensionUninstallConfirmController {
  open: ComputedRef<boolean>
  message: ComputedRef<string>
  request: (extension: ExtensionSnapshot | null) => void
  cancel: () => void
  confirm: () => void
  reset: () => void
}

/** 卸载确认弹窗的状态机：打开、取消只关闭弹窗不触发卸载，确认后仅在无挂起操作时发出卸载请求。 */
export function createExtensionUninstallConfirm(
  options: ExtensionUninstallConfirmOptions
): ExtensionUninstallConfirmController {
  const confirmId = ref<string | null>(String(options.initialConfirmId ?? '').trim() || null)
  const open = computed(() => shouldShowUninstallConfirm(confirmId.value, options.getExtension()))
  const message = computed(() => {
    const extension = options.getExtension()
    if (!extension) {
      return ''
    }

    return `卸载扩展「${getExtensionDisplayName(extension)}」将删除该插件的目录（标识：${extension.id}），且无法恢复。`
  })

  function request(extension: ExtensionSnapshot | null) {
    if (!extension || options.isPendingOperation()) {
      return
    }

    confirmId.value = extension.id
  }

  function cancel() {
    if (options.isPendingUninstall()) {
      return
    }

    confirmId.value = null
  }

  function confirm() {
    const extension = options.getExtension()
    if (!extension || !open.value || options.isPendingOperation() || options.isPendingUninstall()) {
      return
    }

    options.emitUninstall(extension.id)
  }

  function reset() {
    confirmId.value = null
  }

  return { open, message, request, cancel, confirm, reset }
}
