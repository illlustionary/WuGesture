<script setup lang="ts">
import { computed, useAttrs } from 'vue'
import type { IconButtonSize, IconButtonVariant } from '@/types/ui'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'

defineOptions({
  inheritAttrs: false
})

withDefaults(
  defineProps<{
    icon: string
    label: string
    tone?: string
    color?: string
    showTooltip?: boolean
    variant?: IconButtonVariant
    size?: IconButtonSize
  }>(),
  {
    tone: 'neutral',
    color: '',
    showTooltip: true,
    variant: 'standard',
    size: 'inline'
  }
)

const attrs = useAttrs()

/*
 * 落点约定：class / style / data-* 属于外层触发节点（HoverBubble 根 span，即页面里的 grid / flex item），
 * 保证调用方的布局类（对齐、定位、尺寸、竖向居中等）作用在真正的容器上；
 * 其余属性（@click、disabled、aria-* 等）仍落到内部 <button>，不改变按钮语义与键盘行为。
 */
const rootAttrs = computed(() => {
  const root: Record<string, unknown> = {}
  if (attrs.class !== undefined) {
    root.class = attrs.class
  }
  if (attrs.style !== undefined) {
    root.style = attrs.style
  }
  for (const key of Object.keys(attrs)) {
    if (key.startsWith('data-')) {
      root[key] = attrs[key]
    }
  }
  return root
})

const buttonAttrs = computed(() => {
  const rest: Record<string, unknown> = {}
  for (const [key, value] of Object.entries(attrs)) {
    if (key === 'class' || key === 'style' || key.startsWith('data-')) {
      continue
    }
    rest[key] = value
  }
  return rest
})
</script>

<template>
  <HoverBubble
    v-bind="rootAttrs"
    :text="label"
    :disabled="!showTooltip"
  >
    <button
      v-bind="buttonAttrs"
      type="button"
      class="icon-action-button"
      :aria-label="label"
      :class="[icon]"
      :data-tone="tone"
      :data-variant="variant"
      :data-size="size"
      :style="{ color }"
    >
      <AppIcon
        :name="icon"
        class="icon-action-button__icon"
        aria-hidden="true"
      />
    </button>
  </HoverBubble>
</template>

<style scoped lang="scss">
@use '../../styles/tokens/state' as *;

.icon-action-button {
  @include state-layer(currentColor);

  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: var(--wg-icon-action-button-size);
  height: var(--wg-icon-action-button-size);
  min-width: var(--wg-icon-action-button-size);
  min-height: var(--wg-icon-action-button-size);
  padding: 0;
  overflow: hidden;
  border: 0;
  border-radius: var(--md-sys-shape-corner-full);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  line-height: 0;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:disabled {
    cursor: not-allowed;
    opacity: var(--md-sys-state-disabled-content-opacity);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset);
  }

  /* 图标随按钮档位取 16/20/24 三档：行内 36→20、紧凑 32→16、页面级 40→24 */
  &[data-size='compact'] {
    --wg-icon-action-button-size: var(--wg-icon-action-button-size-compact);
    --wg-icon-action-button-icon-size: var(--wg-icon-action-button-icon-size-compact);
  }

  &[data-size='page'] {
    --wg-icon-action-button-size: var(--wg-icon-action-button-size-page);
    --wg-icon-action-button-icon-size: var(--wg-icon-action-button-icon-size-page);
  }

  /* 图标名兜底色，放在变体之前，变体样式可覆盖。 */
  &.add {
    color: var(--md-sys-color-primary);
  }

  /* 删除类按钮默认与普通图标按钮同色，悬停/聚焦时才变红并显示淡红状态层。 */
  &.delete,
  &[data-tone='danger'] {
    color: var(--md-sys-color-on-surface-variant);

    &:hover,
    &:focus-visible {
      color: var(--md-sys-color-error);
    }
  }

  &.close {
    color: var(--md-sys-color-on-surface);
  }

  &[data-tone='muted'] {
    color: var(--md-sys-color-on-surface-variant);
  }

  &[data-variant='filled'] {
    background: var(--md-sys-color-primary);
    color: var(--md-sys-color-on-primary);
  }

  &[data-variant='tonal'] {
    background: var(--md-sys-color-surface-container-highest);
    color: var(--md-sys-color-on-surface);
  }
}

.icon-action-button__icon {
  display: inline-block;
  width: var(--wg-icon-action-button-icon-size);
  height: var(--wg-icon-action-button-icon-size);
  flex: 0 0 auto;
  color: inherit;

  :deep(svg) {
    display: block;
    width: 100%;
    height: 100%;
  }
}
</style>
