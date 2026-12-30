import { describe, expect, it } from 'vitest'
import { SIDEBAR_SETTINGS_GROUPS, SIDEBAR_SETTINGS_LINKS } from '../../components/sidebar/settingsNavigation'
import settingsRoutes from './settingsRoutes'

const children = Object.fromEntries(settingsRoutes.children.map(route => [route.path, route]))

describe('设置子路由', () => {
  it('顶层路由标记嵌套 FadeForwards 过渡', () => {
    expect(settingsRoutes.meta).toMatchObject({ nestedTransition: 'fade-forwards' })
  })

  it('默认子路由仍重定向到轨迹线', () => {
    expect(children[''].redirect).toBe('mouse-trail')
  })

  it('每个侧栏设置分组子项和备份入口都有对应页面路由', () => {
    const paths = new Set(settingsRoutes.children.filter(route => !route.redirect).map(route => route.path))
    const linkedPaths = [
      ...SIDEBAR_SETTINGS_GROUPS.flatMap(group => group.items.map(item => item.to)),
      ...SIDEBAR_SETTINGS_LINKS.map(link => link.to)
    ]

    for (const linkedPath of linkedPaths) {
      expect(paths.has(linkedPath.replace('/settings/', '')), `${linkedPath} 缺少对应路由`).toBe(true)
    }
  })

  it('备份&恢复合并为 /settings/backup，旧配置与 WebDAV 链接重定向到该页', () => {
    expect(children.backup).toMatchObject({ name: 'settings-backup', props: { section: 'backup' } })
    expect(children.config.redirect).toBe('/settings/backup')
    expect(children.webdav.redirect).toBe('/settings/backup')
  })

  it('更新设置已迁入关于&更新页，旧 /settings/update 重定向到 /about', () => {
    expect(children.update).toMatchObject({ redirect: '/about' })
    expect(children.update.component).toBeUndefined()
  })

  it('手势灵敏度已并入应用行为页，旧 /settings/sensitivity 重定向到 /settings/app-behavior', () => {
    expect(children.sensitivity).toMatchObject({ redirect: '/settings/app-behavior' })
    expect(children.sensitivity.component).toBeUndefined()
    expect(children['app-behavior']).toMatchObject({
      name: 'settings-app-behavior',
      props: { section: 'app-behavior' }
    })
    const pageSections = settingsRoutes.children.filter(route => route.props?.section).map(route => route.props.section)
    expect(pageSections).not.toContain('sensitivity')
  })

  it('已移除侧栏设置里的更新、配置与 WebDAV 独立页面', () => {
    const pageSections = settingsRoutes.children.filter(route => route.props?.section).map(route => route.props.section)
    expect(pageSections).not.toContain('update')
    expect(pageSections).not.toContain('config')
    expect(pageSections).not.toContain('webdav')
    expect(pageSections).toContain('backup')
  })
})
