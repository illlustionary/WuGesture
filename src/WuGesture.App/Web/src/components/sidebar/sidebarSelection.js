/**
 * 侧栏导航选中态判断：用路由解析结果与当前路径精确比较，
 * 供 `AppIcon :selected` 在「默认」图标风格下把当前页图标切换为实心。
 */
export function normalizeSidebarPath(path) {
  return String(path ?? '').replace(/\/+$/, '') || '/'
}

export function isSidebarLinkActive(route, router, to) {
  if (!route || !router || typeof router.resolve !== 'function') {
    return false
  }

  return normalizeSidebarPath(router.resolve(to)?.path) === normalizeSidebarPath(route.path)
}
