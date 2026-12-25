import type { ExtensionStatus, ExtensionStatusTone } from './constants'

export interface ExtensionActionSummary {
  id: string
  displayName: string
  description: string | null
}

export interface ExtensionSnapshot {
  id: string
  name: string
  version: string
  author: string
  description: string | null
  license: string
  keywords: string[]
  status: ExtensionStatus
  enabled: boolean
  apiVersion: number
  minHostVersion: string
  error: string | null
  /** 该扩展自己的目录；旧版宿主缺失时为空串，由展示层回退到扩展根目录 + id 拼接。 */
  directory: string
  actions: ExtensionActionSummary[]
}

export interface ExtensionCatalogEntry {
  id: string
  name: string
  version: string
  author: string
  description: string | null
  license: string
  homepage: string | null
  keywords: string[]
  minHostVersion: string
  apiVersion: number
  size: number
}

export interface ExtensionCatalogPayload {
  entries: ExtensionCatalogEntry[]
  error: string | null
}

/** 安装/卸载/更新操作；重载没有目标扩展，单独作为结果类型处理。 */
export type ExtensionOperation = 'install' | 'uninstall' | 'update'

export type ExtensionOperationResultKind = ExtensionOperation | 'reload'

export interface ExtensionOperationResult {
  extensionId: string
  operation: ExtensionOperationResultKind
  success: boolean
  error: string | null
  /** 仅重载结果使用：是否检测到扩展目录变化。 */
  changed?: boolean
  timedOut?: boolean
}

export interface ExtensionOperationResultView extends ExtensionOperationResult {
  message: string
}

export interface ExtensionActionResult {
  extensionId: string
  actionId: string
  success: boolean
  error: string | null
  timedOut?: boolean
}

export interface ExtensionActionResultView extends ExtensionActionResult {
  message: string
}

export interface ExtensionPickerActionView {
  key: string
  extensionId: string
  extensionName: string
  actionId: string
  displayName: string
  description: string
  selectable: boolean
  reason: string
  searchText: string
}

export interface ExtensionPickerGroupView {
  extensionId: string
  name: string
  extensionName: string
  items: ExtensionPickerActionView[]
}

export type ExtensionBadgeTone = 'installed' | 'update'

export interface ExtensionBadgeView {
  label: string
  tone: ExtensionBadgeTone
}

export interface ExtensionStatusBadgeView {
  label: string
  tone: ExtensionStatusTone
}
