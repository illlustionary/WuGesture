import { EXTENSION_KEYWORDS_LIMIT, EXTENSION_STATUSES, type ExtensionStatus } from './constants'
import { asRecord, readOptionalText, readText } from './primitives'
import type { ExtensionActionSummary, ExtensionCatalogEntry, ExtensionCatalogPayload, ExtensionSnapshot } from './types'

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
