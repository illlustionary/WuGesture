export const EXTENSION_STATUSES = [
  'loaded',
  'disabled',
  'manifestInvalid',
  'apiUnsupported',
  'hostTooOld',
  'loadFailed',
  'entryNotFound',
  'initFailed'
] as const

export type ExtensionStatus = (typeof EXTENSION_STATUSES)[number]

export type ExtensionStatusTone = 'success' | 'neutral' | 'error'

export const EXTENSION_ACTION_TIMEOUT_MS = 15000
export const EXTENSION_TOGGLE_TIMEOUT_MS = 10000

export const EXTENSION_STATUS_LABELS: Readonly<Record<ExtensionStatus, string>> = Object.freeze({
  loaded: '已加载',
  disabled: '已禁用',
  manifestInvalid: '清单无效',
  apiUnsupported: '接口版本不兼容',
  hostTooOld: '宿主版本过低',
  loadFailed: '加载失败',
  entryNotFound: '未找到入口',
  initFailed: '初始化失败'
})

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
  status: ExtensionStatus
  enabled: boolean
  apiVersion: number
  minHostVersion: string
  error: string | null
  actions: ExtensionActionSummary[]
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

function asRecord(value: unknown): Record<string, unknown> {
  return value && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : {}
}

function readText(value: unknown): string {
  if (typeof value === 'string') {
    return value.trim()
  }

  if (typeof value === 'number' && Number.isFinite(value)) {
    return String(value)
  }

  return ''
}

function readOptionalText(value: unknown): string | null {
  const text = readText(value)
  return text ? text : null
}

export function normalizeExtensionStatus(value: unknown): ExtensionStatus {
  const normalized = readText(value).toLowerCase()
  return EXTENSION_STATUSES.find(status => status.toLowerCase() === normalized) ?? 'loadFailed'
}

export function normalizeExtensionAction(value: unknown): ExtensionActionSummary | null {
  const record = asRecord(value)
  const id = readText(record.id)
  if (!id) {
    return null
  }

  return {
    id,
    displayName: readText(record.displayName) || id,
    description: readOptionalText(record.description)
  }
}

export function normalizeExtensionSnapshot(value: unknown): ExtensionSnapshot | null {
  const record = asRecord(value)
  const id = readText(record.id)
  if (!id) {
    return null
  }

  const seenActions = new Set<string>()
  const actions: ExtensionActionSummary[] = []
  for (const rawAction of Array.isArray(record.actions) ? record.actions : []) {
    const action = normalizeExtensionAction(rawAction)
    if (!action) {
      continue
    }

    const key = action.id.toLowerCase()
    if (seenActions.has(key)) {
      continue
    }

    seenActions.add(key)
    actions.push(action)
  }

  const apiVersion = Number(record.apiVersion)

  return {
    id,
    name: readText(record.name) || id,
    version: readText(record.version),
    author: readText(record.author),
    description: readOptionalText(record.description),
    license: readText(record.license),
    status: normalizeExtensionStatus(record.status),
    enabled: record.enabled === true,
    apiVersion: Number.isFinite(apiVersion) ? apiVersion : 0,
    minHostVersion: readText(record.minHostVersion),
    error: readOptionalText(record.error),
    actions
  }
}

export function normalizeExtensionsPayload(message: unknown): {
  extensions: ExtensionSnapshot[]
  extensionsDirectory: string
} {
  const record = asRecord(message)
  const seen = new Set<string>()
  const extensions: ExtensionSnapshot[] = []
  for (const rawExtension of Array.isArray(record.extensions) ? record.extensions : []) {
    const extension = normalizeExtensionSnapshot(rawExtension)
    if (!extension) {
      continue
    }

    const key = extension.id.toLowerCase()
    if (seen.has(key)) {
      continue
    }

    seen.add(key)
    extensions.push(extension)
  }

  return {
    extensions,
    extensionsDirectory: readText(record.extensionsDirectory)
  }
}

export function findExtension(
  extensions: readonly ExtensionSnapshot[] | null | undefined,
  extensionId: unknown
): ExtensionSnapshot | null {
  const target = readText(extensionId).toLowerCase()
  if (!target) {
    return null
  }

  const list: readonly ExtensionSnapshot[] = extensions ?? []
  return list.find(extension => readText(extension?.id).toLowerCase() === target) ?? null
}

export function getExtensionDisplayName(extension: ExtensionSnapshot | null | undefined): string {
  if (!extension) {
    return ''
  }

  return readText(extension.name) || readText(extension.id)
}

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

export function buildExtensionActionGroups(
  extensions: readonly ExtensionSnapshot[] | null | undefined,
  query = ''
): ExtensionPickerGroupView[] {
  const normalizedQuery = String(query ?? '')
    .trim()
    .toLocaleLowerCase()
  const groups: ExtensionPickerGroupView[] = []
  const list: readonly ExtensionSnapshot[] = extensions ?? []

  for (const extension of list) {
    const actions: ExtensionActionSummary[] = Array.isArray(extension?.actions) ? extension.actions : []
    if (!extension || !extension.id || actions.length === 0) {
      continue
    }

    const extensionName = getExtensionDisplayName(extension)
    const extensionMatches =
      normalizedQuery.length > 0 && `${extensionName} ${extension.id}`.toLocaleLowerCase().includes(normalizedQuery)
    const available = isExtensionActionAvailable(extension)
    const reason = available ? '' : getExtensionUnavailableReason(extension)

    const matchedActions = actions.filter(action => {
      if (!action || !action.id) {
        return false
      }

      if (!normalizedQuery || extensionMatches) {
        return true
      }

      const text = [action.id, action.displayName, action.description ?? ''].join(' ').toLocaleLowerCase()
      return text.includes(normalizedQuery)
    })

    if (matchedActions.length === 0) {
      continue
    }

    const items = matchedActions.map(action => {
      const displayName = readText(action.displayName) || action.id
      const description = readText(action.description)
      return {
        key: `extension:${extension.id}:${action.id}`,
        extensionId: extension.id,
        extensionName,
        actionId: action.id,
        displayName,
        description,
        selectable: available,
        reason,
        searchText: [extensionName, extension.id, displayName, description, action.id].join(' ')
      }
    })

    groups.push({
      extensionId: extension.id,
      name: `扩展动作 · ${extensionName}`,
      extensionName,
      items
    })
  }

  return groups
}
