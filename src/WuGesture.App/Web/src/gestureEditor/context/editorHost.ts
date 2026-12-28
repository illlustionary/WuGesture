import type { RouteLocationRaw, Router } from 'vue-router'

let hostRouter: Router | null = null

/**
 * 绑定 Web 宿主路由。导航统一经此入口驱动 vue-router，避免编辑器模块反向持有或另建事件总线。
 */
export function bindGestureEditorRouter(router: Router): void {
  hostRouter = router
}

export function navigateGestureEditor(
  route: RouteLocationRaw,
  { replace = false }: { replace?: boolean } = {}
): Promise<unknown> {
  if (!hostRouter) {
    return Promise.resolve()
  }

  return Promise.resolve(replace ? hostRouter.replace(route) : hostRouter.push(route))
}
