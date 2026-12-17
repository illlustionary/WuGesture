import { defineConfig, presetUno } from 'unocss'

export default defineConfig({
  presets: [presetUno()],
  theme: {
    colors: {
      // 语义别名（存量类名用）
      text: 'var(--md-sys-color-on-surface)',
      muted: 'var(--md-sys-color-on-surface-variant)',
      accent: 'var(--md-sys-color-primary)',
      accentStrong: 'var(--md-sys-color-primary)',
      danger: 'var(--md-sys-color-error)',
      border: 'var(--md-sys-color-outline-variant)',

      // MD3 颜色角色
      primary: 'var(--md-sys-color-primary)',
      'on-primary': 'var(--md-sys-color-on-primary)',
      'primary-container': 'var(--md-sys-color-primary-container)',
      'on-primary-container': 'var(--md-sys-color-on-primary-container)',
      secondary: 'var(--md-sys-color-secondary)',
      'on-secondary': 'var(--md-sys-color-on-secondary)',
      'secondary-container': 'var(--md-sys-color-secondary-container)',
      'on-secondary-container': 'var(--md-sys-color-on-secondary-container)',
      tertiary: 'var(--md-sys-color-tertiary)',
      'on-tertiary': 'var(--md-sys-color-on-tertiary)',
      'tertiary-container': 'var(--md-sys-color-tertiary-container)',
      'on-tertiary-container': 'var(--md-sys-color-on-tertiary-container)',
      error: 'var(--md-sys-color-error)',
      'on-error': 'var(--md-sys-color-on-error)',
      'error-container': 'var(--md-sys-color-error-container)',
      'on-error-container': 'var(--md-sys-color-on-error-container)',
      surface: 'var(--md-sys-color-surface)',
      'on-surface': 'var(--md-sys-color-on-surface)',
      'on-surface-variant': 'var(--md-sys-color-on-surface-variant)',
      'surface-container-lowest': 'var(--md-sys-color-surface-container-lowest)',
      'surface-container-low': 'var(--md-sys-color-surface-container-low)',
      'surface-container': 'var(--md-sys-color-surface-container)',
      'surface-container-high': 'var(--md-sys-color-surface-container-high)',
      'surface-container-highest': 'var(--md-sys-color-surface-container-highest)',
      outline: 'var(--md-sys-color-outline)',
      'outline-variant': 'var(--md-sys-color-outline-variant)',
      'inverse-surface': 'var(--md-sys-color-inverse-surface)',
      'inverse-on-surface': 'var(--md-sys-color-inverse-on-surface)'
    }
  },
  // page-stack / section-title / section-actions 由 styles/_components.scss 统一提供权威定义，
  // 这里不再生成同名 shortcut，避免与 SCSS 规则重名竞争级联顺序；section-head 仍由 Uno 提供。
  shortcuts: {
    'section-head': 'flex items-start justify-between gap-10px mb-16px'
  }
})
