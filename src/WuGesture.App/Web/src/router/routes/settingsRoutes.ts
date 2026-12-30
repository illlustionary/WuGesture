import type { RouteRecordRaw } from 'vue-router'
import { NESTED_TRANSITION_FADE_FORWARDS, NESTED_TRANSITION_META_KEY } from '../routeTransition'

const nestedRouteView = () => import('../../components/layout/NestedRouteView.vue')
const settingsPage = () => import('../../pages/settings/index.vue')
const themeSettingsPage = () => import('../../pages/settings/theme/index.vue')

const settingsRoutes: RouteRecordRaw = {
  path: '/settings',
  component: nestedRouteView,
  meta: { [NESTED_TRANSITION_META_KEY]: NESTED_TRANSITION_FADE_FORWARDS },
  children: [
    { path: '', redirect: 'mouse-trail' },
    {
      path: 'theme',
      name: 'settings-theme',
      component: themeSettingsPage
    },
    {
      path: 'backup',
      name: 'settings-backup',
      component: settingsPage,
      props: { section: 'backup' }
    },
    {
      path: 'mouse-trail',
      name: 'settings-mouse-trail',
      component: settingsPage,
      props: { section: 'mouse-trail' }
    },
    {
      path: 'gesture-hint',
      name: 'settings-gesture-hint',
      component: settingsPage,
      props: { section: 'gesture-hint' }
    },
    {
      path: 'level-osd',
      name: 'settings-level-osd',
      component: settingsPage,
      props: { section: 'level-osd' }
    },
    {
      path: 'app-behavior',
      name: 'settings-app-behavior',
      component: settingsPage,
      props: { section: 'app-behavior' }
    },
    {
      path: 'sidebar',
      name: 'settings-sidebar',
      component: settingsPage,
      props: { section: 'sidebar' }
    },
    {
      path: 'extensions',
      name: 'settings-extensions',
      component: settingsPage,
      props: { section: 'extensions' }
    },
    // 旧链接兼容：配置与 WebDAV 已合并为「备份&恢复」，手势灵敏度已并入「应用行为」，更新设置已迁入「关于&更新」。
    { path: 'config', redirect: '/settings/backup' },
    { path: 'webdav', redirect: '/settings/backup' },
    { path: 'sensitivity', redirect: '/settings/app-behavior' },
    { path: 'update', redirect: '/about' }
  ]
}

export default settingsRoutes
