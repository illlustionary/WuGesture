import { normalizeObjectKeys, type RawRecord } from './primitives'

export interface NormalizedExcludedApplication {
  name: string
  displayName: string
  path: string
  icon: string
  disableGestures: boolean
  disableEdgeActions: boolean
}

export function normalizeExcludedApplications(applications: unknown): NormalizedExcludedApplication[] {
  const normalized: NormalizedExcludedApplication[] = []
  for (const application of Array.isArray(applications) ? applications : []) {
    const exclusion = normalizeExcludedApplication(application)
    if (!exclusion.name && !exclusion.path) {
      continue
    }

    if (!normalized.some(item => isSameApplicationIdentity(item, exclusion))) {
      normalized.push(exclusion)
    }
  }

  return normalized
}

export function normalizeExcludedApplication(rawApplication: unknown): NormalizedExcludedApplication {
  const application = normalizeObjectKeys(rawApplication)
  const name = toProcessName(application?.name)
  const path = String(application?.path ?? '').trim()
  return {
    name,
    displayName: String(application?.displayName ?? name).trim() || name || path,
    path,
    icon: String(application?.icon ?? '').trim(),
    disableGestures: Boolean(application?.disableGestures ?? true),
    disableEdgeActions: Boolean(application?.disableEdgeActions ?? false)
  }
}

export function isSameApplicationIdentity(
  left: RawRecord | null | undefined,
  right: RawRecord | null | undefined
): boolean {
  const leftPath = String(left?.path ?? '')
    .trim()
    .toLowerCase()
  const rightPath = String(right?.path ?? '')
    .trim()
    .toLowerCase()
  if (leftPath && rightPath) {
    return leftPath === rightPath
  }

  return toProcessName(left?.name).toLowerCase() === toProcessName(right?.name).toLowerCase()
}

// 与宿主 Path.GetFileNameWithoutExtension 对齐：排除项只保存进程名，路径和扩展名不作为身份的一部分。
function toProcessName(value: unknown): string {
  const trimmed = String(value ?? '').trim()
  if (!trimmed) {
    return ''
  }

  const fileName = trimmed.split(/[\\/]/).pop() ?? ''
  const extensionIndex = fileName.lastIndexOf('.')
  const name = extensionIndex > 0 ? fileName.slice(0, extensionIndex) : fileName
  return name || trimmed
}
