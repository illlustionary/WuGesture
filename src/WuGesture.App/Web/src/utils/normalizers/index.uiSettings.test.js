import { describe, expect, it } from 'vitest'
import {
  isSameApplicationIdentity,
  normalizeAppBehaviorSettings,
  normalizeAppearanceSettings,
  normalizeExcludedApplications,
  normalizeOnboardingSettings,
  normalizeUpdateSettings,
  normalizeWebDavSettings,
  createDefaultUiSettings
} from './index'

describe('界面设置规范化：主题、启动与排除项', () => {
  it('外观色板的浮层颜色只接受合法 hex，缺失或非法值保留空字符串', () => {
    const appearance = normalizeAppearanceSettings({
      overlayPalette: {
        light: { surface: '#abc', primary: 'zzz', onSurface: '#112233' },
        dark: { surface: '#445566' }
      }
    })

    expect(appearance.overlayPalette.light.surface).toBe('#AABBCC')
    expect(appearance.overlayPalette.light.onSurface).toBe('#112233')
    expect(appearance.overlayPalette.light.primary).toBe('')
    expect(appearance.overlayPalette.dark.surface).toBe('#445566')
    expect(appearance.overlayPalette.dark.onSurface).toBe('')
  })

  it('更新源大小写不敏感，未知值回退到 gitee', () => {
    expect(normalizeUpdateSettings({ source: 'GITHUB' }).source).toBe('github')
    expect(normalizeUpdateSettings({}).source).toBe('gitee')
  })

  it('新版本系统通知开关默认开启，保留显式关闭并按布尔值归一化', () => {
    expect(normalizeUpdateSettings({}).notifyOnUpdateAvailable).toBe(true)
    expect(normalizeUpdateSettings({ notifyOnUpdateAvailable: false }).notifyOnUpdateAvailable).toBe(false)
    expect(normalizeUpdateSettings({ notifyOnUpdateAvailable: 0 }).notifyOnUpdateAvailable).toBe(false)
    expect(normalizeUpdateSettings({ notifyOnUpdateAvailable: '' }).notifyOnUpdateAvailable).toBe(false)
    expect(normalizeUpdateSettings({ NotifyOnUpdateAvailable: false }).notifyOnUpdateAvailable).toBe(false)
  })

  it('主题大小写不敏感，未知值回退到默认主题', () => {
    expect(normalizeAppearanceSettings({ theme: 'DARK' }).theme).toBe('dark')
    expect(normalizeAppearanceSettings({ theme: 'neon' }).theme).toBe('system')
  })

  it('配色来源与变体只接受白名单，未知值回退默认', () => {
    expect(normalizeAppearanceSettings({ colorSource: 'SYSTEM' }).colorSource).toBe('system')
    expect(normalizeAppearanceSettings({ colorSource: 'wallpaper' }).colorSource).toBe('preset')
    expect(normalizeAppearanceSettings({ schemeVariant: 'vibrant' }).schemeVariant).toBe('vibrant')
    expect(normalizeAppearanceSettings({ schemeVariant: 'unknown' }).schemeVariant).toBe('tonalSpot')
  })

  it('界面风格只接受已注册 id，空白和大小写归一化，未知值回退 default', () => {
    expect(normalizeAppearanceSettings({}).uiStyle).toBe('default')
    expect(normalizeAppearanceSettings({ uiStyle: ' DEFAULT ' }).uiStyle).toBe('default')
    expect(normalizeAppearanceSettings({ uiStyle: ' EXPRESSIVE ' }).uiStyle).toBe('expressive')
    expect(normalizeAppearanceSettings({ uiStyle: 'unknown-style' }).uiStyle).toBe('default')
    expect(normalizeAppearanceSettings({ uiStyle: 42 }).uiStyle).toBe('default')
  })

  it('图标风格只接受 default/auto/line/filled 白名单，空白和大小写归一化，未知值回退 default', () => {
    expect(normalizeAppearanceSettings({}).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: ' DEFAULT ' }).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: ' FILLED ' }).iconVariant).toBe('filled')
    expect(normalizeAppearanceSettings({ iconVariant: 'Line' }).iconVariant).toBe('line')
    expect(normalizeAppearanceSettings({ iconVariant: ' AUTO ' }).iconVariant).toBe('auto')
    expect(normalizeAppearanceSettings({ iconVariant: 'outline' }).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: '' }).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: null }).iconVariant).toBe('default')
    expect(normalizeAppearanceSettings({ iconVariant: 42 }).iconVariant).toBe('default')
  })

  it('隐藏标题栏默认关闭，保留用户开启后的值并兼容 PascalCase', () => {
    expect(normalizeAppearanceSettings({}).hideTitleBar).toBe(false)
    expect(normalizeAppearanceSettings(undefined).hideTitleBar).toBe(false)
    expect(normalizeAppearanceSettings({ hideTitleBar: false }).hideTitleBar).toBe(false)
    expect(normalizeAppearanceSettings({ hideTitleBar: true }).hideTitleBar).toBe(true)
    expect(normalizeAppearanceSettings({ HideTitleBar: true }).hideTitleBar).toBe(true)
    expect(createDefaultUiSettings().appearance.hideTitleBar).toBe(false)
  })

  it('种子色接受三位或六位十六进制并统一为六位大写', () => {
    expect(normalizeAppearanceSettings({ seedColor: '#529ef1' }).seedColor).toBe('#529EF1')
    expect(normalizeAppearanceSettings({ seedColor: '5af' }).seedColor).toBe('#55AAFF')
    expect(normalizeAppearanceSettings({ seedColor: '#12345' }).seedColor).toBe('#529EF1')
    expect(normalizeAppearanceSettings({ seedColor: '#GGGGGG' }).seedColor).toBe('#529EF1')
  })

  it('启动模式只接受白名单，旧布尔字段迁移为管理员启动', () => {
    expect(normalizeAppBehaviorSettings({ startMode: 'skip-uac' }).startMode).toBe('skip-uac')
    expect(normalizeAppBehaviorSettings({ startMode: 'ujustu' }).startMode).toBe('normal')
    expect(normalizeAppBehaviorSettings({}).startMode).toBe('normal')
    expect(normalizeAppBehaviorSettings({ runAsAdministrator: true }).startMode).toBe('admin')
  })

  it('托盘隐藏后的配置界面释放策略只接受白名单并收敛自定义分钟数', () => {
    expect(normalizeAppBehaviorSettings({}).webViewRelease).toBe('immediate')
    expect(normalizeAppBehaviorSettings({ webViewRelease: 'never' }).webViewRelease).toBe('never')
    expect(normalizeAppBehaviorSettings({ webViewRelease: 'custom' }).webViewRelease).toBe('custom')
    expect(normalizeAppBehaviorSettings({ webViewRelease: 'tomorrow' }).webViewRelease).toBe('immediate')
    expect(normalizeAppBehaviorSettings({}).webViewReleaseMinutes).toBe(5)
    expect(normalizeAppBehaviorSettings({ webViewReleaseMinutes: 0 }).webViewReleaseMinutes).toBe(1)
    expect(normalizeAppBehaviorSettings({ webViewReleaseMinutes: 120 }).webViewReleaseMinutes).toBe(120)
    expect(normalizeAppBehaviorSettings({ webViewReleaseMinutes: 9999 }).webViewReleaseMinutes).toBe(1440)
  })

  it('排除项去除空白、忽略空项并按路径去重', () => {
    const result = normalizeExcludedApplications([
      { name: 'code.exe', path: ' C:\\Code\\Code.exe ' },
      { name: 'code.exe', path: 'c:\\code\\code.exe' },
      { name: '', path: '' }
    ])

    expect(result).toHaveLength(1)
    expect(result[0]).toMatchObject({ name: 'code', displayName: 'code', path: 'C:\\Code\\Code.exe' })
  })

  it('排除项按进程名归一化，扩展名和目录不参与身份比较', () => {
    const names = entries => normalizeExcludedApplications(entries).map(item => item.name)

    expect(names([{ name: 'C:\\Tools\\notepad.exe' }])).toEqual(['notepad'])
    expect(names([{ name: 'notepad.exe' }, { name: 'notepad' }])).toEqual(['notepad'])
    expect(isSameApplicationIdentity({ name: 'Code.EXE' }, { name: 'C:\\Code\\code' })).toBe(true)
    expect(isSameApplicationIdentity({ name: 'code.exe' }, { name: 'other.exe' })).toBe(false)
  })

  it('排除项缺少显示名时回退到名称', () => {
    expect(normalizeExcludedApplications([{ name: 'notepad' }])[0].displayName).toBe('notepad')
  })

  it('排除项两个开关缺省为禁用手势且不禁用边缘操作，显式 false 原样保留', () => {
    const defaults = normalizeExcludedApplications([{ name: 'notepad' }])[0]
    expect(defaults.disableGestures).toBe(true)
    expect(defaults.disableEdgeActions).toBe(false)

    const edgeOnly = normalizeExcludedApplications([
      { name: 'code', disableGestures: false, disableEdgeActions: true }
    ])[0]
    expect(edgeOnly.disableGestures).toBe(false)
    expect(edgeOnly.disableEdgeActions).toBe(true)

    const neither = normalizeExcludedApplications([
      { name: 'calc', disableGestures: false, disableEdgeActions: false }
    ])[0]
    expect(neither.disableGestures).toBe(false)
    expect(neither.disableEdgeActions).toBe(false)

    const both = normalizeExcludedApplications([{ name: 'term', disableGestures: true, disableEdgeActions: true }])[0]
    expect(both.disableGestures).toBe(true)
    expect(both.disableEdgeActions).toBe(true)
  })

  it('引导完成标记缺省为 false，并按布尔值归一化', () => {
    expect(normalizeOnboardingSettings(undefined)).toEqual({ welcomeCompleted: false })
    expect(normalizeOnboardingSettings({})).toEqual({ welcomeCompleted: false })
    expect(normalizeOnboardingSettings({ welcomeCompleted: true })).toEqual({ welcomeCompleted: true })
    expect(normalizeOnboardingSettings({ WelcomeCompleted: 1 })).toEqual({ welcomeCompleted: true })
  })

  it('WebDAV 密码加密默认关闭，保留开关和一次性加密密码字段', () => {
    expect(normalizeWebDavSettings(undefined)).toMatchObject({
      passwordEncryptionEnabled: false,
      encryptionPassword: ''
    })
    expect(
      normalizeWebDavSettings({
        address: ' https://dav.example.com ',
        passwordEncryptionEnabled: true,
        encryptionPassword: 'enc-secret'
      })
    ).toMatchObject({
      address: 'https://dav.example.com',
      passwordEncryptionEnabled: true,
      encryptionPassword: 'enc-secret'
    })
    expect(
      normalizeWebDavSettings({
        PasswordEncryptionEnabled: true,
        EncryptionPassword: 'enc-secret'
      })
    ).toMatchObject({
      passwordEncryptionEnabled: true,
      encryptionPassword: 'enc-secret'
    })
  })
})
