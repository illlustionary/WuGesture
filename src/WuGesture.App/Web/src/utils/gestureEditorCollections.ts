export interface RuleScopeLike {
  scopeKind?: unknown
  scopeName?: unknown
}

export interface ApplicationCollectionInput {
  name?: unknown
  displayName?: unknown
  icon?: string | null
  categories?: readonly unknown[] | null
}

export interface CollectionItem {
  name: string
  count: number
  displayName: string
  icon: string
}

export function collectCategoryItems(
  rules: readonly RuleScopeLike[],
  applications: readonly ApplicationCollectionInput[],
  categories: readonly unknown[] = []
): CollectionItem[] {
  const counts = new Map<string, number>()

  for (const category of categories) {
    const name = toName(category)
    if (name) {
      counts.set(name, 0)
    }
  }

  for (const rule of rules) {
    const name = toName(rule.scopeName)
    if (name) {
      counts.set(name, (counts.get(name) ?? 0) + 1)
    }
  }

  for (const application of applications) {
    for (const category of application.categories ?? []) {
      const name = toName(category)
      if (name) {
        counts.set(name, counts.get(name) ?? 0)
      }
    }
  }

  return [...counts.entries()]
    .map(([name, count]) => {
      const application = applications.find(item => (item.categories ?? []).some(category => toName(category) === name))
      return {
        name,
        count,
        displayName: toName(application?.displayName) || name,
        icon: application?.icon || ''
      }
    })
    .sort((left, right) => left.name.localeCompare(right.name, 'zh-Hans-CN'))
}

export function collectAppItems(
  rules: readonly RuleScopeLike[],
  applications: readonly ApplicationCollectionInput[]
): CollectionItem[] {
  const counts = new Map<string, number>()

  for (const rule of rules) {
    const name = toName(rule.scopeName)
    if (name) {
      counts.set(name, (counts.get(name) ?? 0) + 1)
    }
  }

  for (const application of applications) {
    const name = toName(application.name)
    if (name) {
      counts.set(name, counts.get(name) ?? 0)
    }
  }

  return [...counts.entries()]
    .map(([name, count]) => {
      const application = applications.find(item => toName(item.name) === name)
      return {
        name,
        count,
        displayName: toName(application?.displayName) || name,
        icon: application?.icon || ''
      }
    })
    .sort((left, right) => left.name.localeCompare(right.name, 'zh-Hans-CN'))
}

export function getApplicationKey(
  application: { path?: unknown; name?: unknown } | null | undefined,
  index = 0
): string {
  return String(application?.path || application?.name || index)
}

function toName(value: unknown): string {
  return String(value ?? '').trim()
}
