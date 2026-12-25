import { getExtensionDisplayName } from './formatters'
import { readText } from './primitives'
import { getExtensionUnavailableReason, isExtensionActionAvailable } from './status'
import type { ExtensionActionSummary, ExtensionPickerGroupView, ExtensionSnapshot } from './types'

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
