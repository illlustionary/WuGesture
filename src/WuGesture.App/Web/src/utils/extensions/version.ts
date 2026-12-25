import { readText } from './primitives'
import type { ExtensionCatalogEntry, ExtensionSnapshot } from './types'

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
