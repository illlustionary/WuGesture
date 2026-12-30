/**
 * 路由切换过渡的 key 解析。
 *
 * 外层 `App.vue` 的 `RouterView` 使用 `resolveAppRouteTransitionKey` 作为过渡 key：
 * 所有页面（含嵌套子页与动态参数路由）统一按实际路径区分，query/hash 变化不触发页面过渡。
 */
export interface RouteTransitionIdentity {
  path?: string
  name?: unknown
}

export function resolveAppRouteTransitionKey(route: RouteTransitionIdentity): string {
  return String(route.path ?? route.name ?? '')
}
