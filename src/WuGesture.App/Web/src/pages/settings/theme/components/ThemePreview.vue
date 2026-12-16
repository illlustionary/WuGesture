<script setup lang="ts">
import { computed } from 'vue'
import type { AppliedAppearance } from '@/theme/applyScheme'

const props = defineProps<{
  appearance: AppliedAppearance
  isDark: boolean
}>()

const palette = computed(() => (props.isDark ? props.appearance.dark : props.appearance.light))

/** 标题栏颜色取宿主实际使用的四个字段，根据当前明暗模式选择对应一套。 */
const titleBarStyle = computed(() => {
  const { titleBar } = props.appearance
  return props.isDark
    ? { background: titleBar.darkTitleBarColor, color: titleBar.darkTitleBarTextColor }
    : { background: titleBar.lightTitleBarColor, color: titleBar.lightTitleBarTextColor }
})

/**
 * 预览色全部来自当前拖动的色板（不依赖全局 --md-sys-color-*），
 * 通过 CSS 变量交给 scoped 样式引用；Expressive 的底色/圆角差异在样式里按 data-ui-style 切换。
 */
const previewStyle = computed(() => ({
  '--preview-tray': palette.value['surface-container'],
  '--preview-surface': palette.value.surface,
  '--preview-on-surface': palette.value['on-surface'],
  '--preview-muted': palette.value['on-surface-variant'],
  '--preview-card-default': palette.value['surface-container'],
  '--preview-card-expressive': palette.value['surface-container-low'],
  '--preview-row-expressive': palette.value['surface-container'],
  '--preview-card-fluent': palette.value['surface-container-lowest'],
  '--preview-row-fluent': palette.value['surface-container']
}))

const pills = computed(() => [
  { label: '← 返回', background: palette.value.secondary, color: palette.value['on-secondary'] },
  { label: '保存', background: palette.value.primary, color: palette.value['on-primary'] },
  {
    label: '滚轮',
    background: palette.value['tertiary-container'],
    color: palette.value['on-tertiary-container']
  },
  {
    label: '删除',
    background: palette.value['error-container'],
    color: palette.value['on-error-container']
  }
])

const swatches = computed(() => [
  { label: 'primary', color: palette.value.primary },
  { label: 'secondary', color: palette.value.secondary },
  { label: 'tertiary', color: palette.value.tertiary },
  { label: 'error', color: palette.value.error },
  { label: 'surfaceContainer', color: palette.value['surface-container'] }
])
</script>

<template>
  <div
    class="theme-preview"
    :style="previewStyle"
  >
    <div class="theme-preview__window">
      <div
        class="theme-preview__titlebar"
        :style="titleBarStyle"
      >
        <span class="theme-preview__brand">
          <span
            class="theme-preview__brand-dot"
            :style="{ background: palette.primary }"
          />
          WuGesture
        </span>
      </div>

      <div class="theme-preview__body">
        <div class="theme-preview__card">
          <span class="theme-preview__card-title">手势规则</span>
          <span class="theme-preview__muted">全局作用域 · 4 条规则</span>
          <div class="theme-preview__pills">
            <span
              v-for="pill in pills"
              :key="pill.label"
              class="theme-preview__pill"
              :style="{ background: pill.background, color: pill.color }"
            >
              {{ pill.label }}
            </span>
          </div>
        </div>

        <div class="theme-preview__roles">
          <span
            v-for="swatch in swatches"
            :key="swatch.label"
            class="theme-preview__role"
          >
            <span
              class="theme-preview__role-dot"
              :style="{ background: swatch.color }"
            />
            {{ swatch.label }}
          </span>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped lang="scss">
.theme-preview {
  display: grid;
  padding: var(--md-sys-spacing-sm);
  border-radius: var(--md-sys-shape-corner-large);
  background: var(--preview-tray);
}

.theme-preview__window {
  overflow: hidden;
  border-radius: var(--md-sys-shape-corner-medium);
  background: var(--preview-surface);
}

.theme-preview__titlebar {
  display: flex;
  align-items: center;
  height: 40px;
  padding: 0 var(--md-sys-spacing-md);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: 500;
}

.theme-preview__brand {
  display: inline-flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
}

.theme-preview__brand-dot {
  width: 12px;
  height: 12px;
  border-radius: var(--md-sys-shape-corner-full);
}

.theme-preview__body {
  display: grid;
  gap: var(--md-sys-spacing-lg);
  padding: var(--md-sys-spacing-lg);
  background: var(--preview-surface);
  color: var(--preview-on-surface);
}

/* 默认风格：16px 圆角、surface-container 底、无描边的 Filled Card，与 .section-card 一致。 */
.theme-preview__card {
  display: grid;
  gap: var(--md-sys-spacing-xs);
  padding: var(--md-sys-spacing-lg);
  border-radius: var(--md-sys-shape-corner-large);
  background: var(--preview-card-default);
}

.theme-preview__card-title {
  font-size: var(--md-sys-typescale-title-medium-size);
  line-height: var(--md-sys-typescale-title-medium-line-height);
  font-weight: var(--md-sys-typescale-title-medium-weight);
}

.theme-preview__muted {
  color: var(--preview-muted);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

/* 默认风格是卡片内的连续轻量行：无底色、无独立圆角。 */
.theme-preview__pills {
  display: flex;
  flex-wrap: wrap;
  gap: var(--md-sys-spacing-sm);
  padding-top: var(--md-sys-spacing-sm);
}

.theme-preview__pill {
  display: inline-flex;
  align-items: center;
  min-height: 32px;
  padding: 0 var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-full);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: 500;
}

.theme-preview__roles {
  display: flex;
  flex-wrap: wrap;
  gap: var(--md-sys-spacing-md);
  color: var(--preview-muted);
}

.theme-preview__role {
  display: inline-flex;
  align-items: center;
  gap: var(--md-sys-spacing-xs);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
  font-family: var(--md-sys-typescale-font-family);
}

.theme-preview__role-dot {
  width: 14px;
  height: 14px;
  border-radius: var(--md-sys-shape-corner-full);
}

/* Expressive 胶囊：24px 圆角低色阶卡片 + surface-container 圆角磁贴行，只作用于预览内部。
   选择器整体包在 :global 内，类名仅本组件使用，既不依赖也不改写 scoped hash。 */
:global(:root[data-ui-style='expressive'] .theme-preview__window) {
  border-radius: var(--md-sys-shape-corner-large);
}

:global(:root[data-ui-style='expressive'] .theme-preview__card) {
  border-radius: var(--wg-expressive-radius-card, 24px);
  background: var(--preview-card-expressive);
}

:global(:root[data-ui-style='expressive'] .theme-preview__pills) {
  gap: var(--md-sys-spacing-sm);
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border-radius: var(--wg-expressive-radius-tile, var(--md-sys-shape-corner-large));
  background: var(--preview-row-expressive);
}

/* Fluent 轻量：8px 圆角最浅容器卡 + 4px 圆角轻量按钮行，只作用于预览内部。 */
:global(:root[data-ui-style='fluent'] .theme-preview__window) {
  border-radius: 8px;
}

:global(:root[data-ui-style='fluent'] .theme-preview__card) {
  border-radius: 8px;
  background: var(--preview-card-fluent);
}

:global(:root[data-ui-style='fluent'] .theme-preview__pills) {
  gap: var(--md-sys-spacing-xs);
  padding: var(--md-sys-spacing-xs) 0 0;
  border-top: 1px solid color-mix(in srgb, currentColor 12%, transparent);
  border-radius: 0;
  background: transparent;
}

:global(:root[data-ui-style='fluent'] .theme-preview__pill) {
  border-radius: 4px;
}
</style>
