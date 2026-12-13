/**
 * Shared helpers for the inline list searches (global/category/app rules and the action library).
 */
export function normalizeSearchQuery(value: unknown): string {
  return String(value ?? '')
    .trim()
    .toLocaleLowerCase()
}

export function matchesSearchQuery(fields: readonly unknown[], query: string): boolean {
  if (!query) {
    return true
  }

  return fields.some(field =>
    String(field ?? '')
      .toLocaleLowerCase()
      .includes(query)
  )
}
