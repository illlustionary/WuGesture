/**
 * 路由切换过渡的路由侧判定与 key 解析。
 *
 * - 外层 `App.vue` 的 `RouterView` 使用 `resolveAppRouteTransitionKey` 作为过渡 key：
 *   普通路由继续按当前路由名切换（保留原有 `route-slide` 过渡），
 *   标记了嵌套 `fade-forwards` 过渡的路由（如设置子页）改用父级外壳 key，
 *   使外壳 `NestedRouteView` 不随子页切换重建。
 * - `NestedRouteView.vue` 通过 `resolveNestedRouteTransitionName` 决定是否在内部
 *   套用 FadeForwards 过渡。
 */
export const NESTED_TRANSITION_META_KEY = 'nestedTransition'
export const NESTED_TRANSITION_FADE_FORWARDS = 'fade-forwards'
export const SETTINGS_FADE_FORWARDS_TRANSITION = 'settings-fade-forwards'

export interface RouteTransitionIdentity {
  name?: unknown
  path?: string
  meta?: Record<string | number | symbol, unknown>
  matched?: readonly { name?: unknown; path?: string }[]
}

export function usesFadeForwardsTransition(route: Pick<RouteTransitionIdentity, 'meta'> | null | undefined): boolean {
  return route?.meta?.[NESTED_TRANSITION_META_KEY] === NESTED_TRANSITION_FADE_FORWARDS
}

/** 外层 `App.vue` 路由视图的过渡 key；设置子页统一落到父级外壳 key，避免重建 `/settings`。 */
export function resolveAppRouteTransitionKey(route: RouteTransitionIdentity): string {
  if (usesFadeForwardsTransition(route)) {
    const shell = route.matched?.[0]
    if (shell) {
      return String(shell.name ?? shell.path ?? route.path ?? '')
    }
  }

  return String(route.name ?? route.path ?? '')
}

/** `NestedRouteView` 内部过渡名；未启用嵌套过渡时返回空字符串。 */
export function resolveNestedRouteTransitionName(
  route: Pick<RouteTransitionIdentity, 'meta'> | null | undefined
): string {
  return usesFadeForwardsTransition(route) ? SETTINGS_FADE_FORWARDS_TRANSITION : ''
}

/** `NestedRouteView` 内部子路由的 key，按子路由名/路径区分不同页面实例。 */
export function resolveNestedRouteViewKey(route: RouteTransitionIdentity): string {
  return String(route.name ?? route.path ?? '')
}
