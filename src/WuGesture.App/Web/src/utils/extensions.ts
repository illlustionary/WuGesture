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

export type ExtensionStatusTone = 'success' | 'neutral' | 'error' | 'update'

export const EXTENSION_ACTION_TIMEOUT_MS = 15000
export const EXTENSION_TOGGLE_TIMEOUT_MS = 10000
export const EXTENSION_CATALOG_TIMEOUT_MS = 15000
export const EXTENSION_RELOAD_TIMEOUT_MS = 15000
export const EXTENSION_OPERATION_TIMEOUT_MS = 60000
/** 与宿主清单规则一致：keywords 去重后最多保留 8 个。 */
export const EXTENSION_KEYWORDS_LIMIT = 8
/** 列表页每项最多展示的关键词标签数量。 */
export const EXTENSION_LIST_KEYWORDS_LIMIT = 3

export const EXTENSION_STATUS_LABELS: Readonly<Record<ExtensionStatus, string>> = Object.freeze({
  loaded: '已安装',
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

export function normalizeExtensionKeywords(value: unknown, limit = EXTENSION_KEYWORDS_LIMIT): string[] {
  const rawItems: unknown[] = Array.isArray(value) ? value : value === null || value === undefined ? [] : [value]
  const max = Number.isFinite(limit) ? Math.max(0, Math.floor(limit)) : EXTENSION_KEYWORDS_LIMIT
  if (max === 0) {
    return []
  }

  const seen = new Set<string>()
  const keywords: string[] = []
  for (const rawItem of rawItems) {
    if (typeof rawItem !== 'string' && typeof rawItem !== 'number') {
      continue
    }

    const keyword = String(rawItem).trim()
    if (!keyword) {
      continue
    }

    const key = keyword.toLowerCase()
    if (seen.has(key)) {
      continue
    }

    seen.add(key)
    keywords.push(keyword)
    if (keywords.length >= max) {
      break
    }
  }

  return keywords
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
    keywords: normalizeExtensionKeywords(record.keywords),
    status: normalizeExtensionStatus(record.status),
    enabled: record.enabled === true,
    apiVersion: Number.isFinite(apiVersion) ? apiVersion : 0,
    minHostVersion: readText(record.minHostVersion),
    error: readOptionalText(record.error),
    directory: readText(record.directory),
    actions
  }
}

export function normalizeExtensionCatalogEntry(value: unknown): ExtensionCatalogEntry | null {
  const record = asRecord(value)
  const id = readText(record.id)
  if (!id) {
    return null
  }

  const apiVersion = Number(record.apiVersion)
  const size = Number(record.size)

  return {
    id,
    name: readText(record.name) || id,
    version: readText(record.version),
    author: readText(record.author),
    description: readOptionalText(record.description),
    license: readText(record.license),
    homepage: readOptionalText(record.homepage),
    keywords: normalizeExtensionKeywords(record.keywords),
    minHostVersion: readText(record.minHostVersion),
    apiVersion: Number.isFinite(apiVersion) ? apiVersion : 0,
    size: Number.isFinite(size) && size > 0 ? size : 0
  }
}

export function normalizeExtensionCatalogPayload(message: unknown): ExtensionCatalogPayload {
  const record = asRecord(message)
  const seen = new Set<string>()
  const entries: ExtensionCatalogEntry[] = []
  const rawEntries = Array.isArray(record.entries) ? record.entries : []
  for (const rawEntry of rawEntries) {
    const entry = normalizeExtensionCatalogEntry(rawEntry)
    if (!entry) {
      continue
    }

    const key = entry.id.toLowerCase()
    if (seen.has(key)) {
      continue
    }

    seen.add(key)
    entries.push(entry)
  }

  return {
    entries,
    error: readOptionalText(record.error)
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

export function findCatalogEntry(
  catalog: readonly ExtensionCatalogEntry[] | null | undefined,
  extensionId: unknown
): ExtensionCatalogEntry | null {
  const target = readText(extensionId).toLowerCase()
  if (!target) {
    return null
  }

  const list: readonly ExtensionCatalogEntry[] = catalog ?? []
  return list.find(entry => readText(entry?.id).toLowerCase() === target) ?? null
}

export function isExtensionInstalled(
  extensions: readonly ExtensionSnapshot[] | null | undefined,
  extensionId: unknown
): boolean {
  return findExtension(extensions, extensionId) !== null
}

/**
 * 版本解析规则与宿主一致：trim；可选前导 v/V；去掉 `+` 之后的构建元数据；
 * 含 `-` 的预发布版本不解析；必须是 `.` 分隔的 2–4 段纯数字。非法返回 null。
 */
export function parseExtensionVersion(value: unknown): number[] | null {
  let text = readText(value)
  if (!text) {
    return null
  }

  if (text.startsWith('v') || text.startsWith('V')) {
    text = text.slice(1)
  }

  const metadataIndex = text.indexOf('+')
  if (metadataIndex >= 0) {
    text = text.slice(0, metadataIndex)
  }

  // 预发布版本（如 1.4.0-beta.1）不作为可更新版本。
  if (!text || text.includes('-')) {
    return null
  }

  const segments = text.split('.')
  if (segments.length < 2 || segments.length > 4) {
    return null
  }

  const parts: number[] = []
  for (const segment of segments) {
    if (!/^\d+$/.test(segment)) {
      return null
    }

    parts.push(Number(segment))
  }

  return parts
}

/** 仅当候选版本严格大于当前版本时返回 true；缺失段按 0 处理，任意一侧无法解析或为预发布时返回 false。 */
export function isExtensionVersionNewer(candidate: unknown, current: unknown): boolean {
  const candidateParts = parseExtensionVersion(candidate)
  const currentParts = parseExtensionVersion(current)
  if (!candidateParts || !currentParts) {
    return false
  }

  const length = Math.max(candidateParts.length, currentParts.length)
  for (let index = 0; index < length; index += 1) {
    const left = candidateParts[index] ?? 0
    const right = currentParts[index] ?? 0
    if (left !== right) {
      return left > right
    }
  }

  return false
}

/** 扩展库条目版本严格高于已安装扩展版本时才视为可更新。 */
export function isExtensionUpdateAvailable(
  extension: ExtensionSnapshot | null | undefined,
  entry: ExtensionCatalogEntry | null | undefined
): boolean {
  if (!extension || !entry) {
    return false
  }

  return isExtensionVersionNewer(entry.version, extension.version)
}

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

export type ExtensionBadgeTone = 'installed' | 'update'

export interface ExtensionBadgeView {
  label: string
  tone: ExtensionBadgeTone
}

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

export interface ExtensionStatusBadgeView {
  label: string
  tone: ExtensionStatusTone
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
