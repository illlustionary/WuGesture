<script setup lang="ts">
import type { ButtonSize, ButtonVariant } from '@/types/ui'

withDefaults(
  defineProps<{
    variant?: ButtonVariant
    size?: ButtonSize
    type?: 'button' | 'submit' | 'reset'
    disabled?: boolean
  }>(),
  {
    variant: 'filled',
    size: 'md',
    type: 'button',
    disabled: false
  }
)
</script>

<template>
  <button
    :type="type"
    class="app-button"
    :class="[`app-button--${variant}`, `app-button--${size}`]"
    :disabled="disabled"
  >
    <span
      v-if="$slots.leading"
      class="app-button__icon"
    >
      <slot name="leading" />
    </span>
    <span class="app-button__label"><slot /></span>
  </button>
</template>

<style scoped lang="scss">
@use '../../styles/tokens/state' as *;

.app-button {
  @include state-layer(currentColor);

  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: var(--wg-button-gap);
  min-width: var(--wg-button-min-width);
  padding: 0 var(--wg-button-padding-inline-md);
  overflow: hidden;
  border: 0;
  border-radius: var(--md-sys-shape-corner-full);
  background: transparent;
  color: var(--md-sys-color-primary);
  font-family: inherit;
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
  white-space: nowrap;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    box-shadow var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset);
  }

  &:disabled {
    cursor: not-allowed;
    opacity: var(--md-sys-state-disabled-content-opacity);

    &::after {
      opacity: 0;
    }
  }
}

.app-button--sm {
  min-width: var(--wg-button-min-width-sm);
  height: var(--wg-button-height-sm);
  padding: 0 var(--wg-button-padding-inline-sm);
  font-size: var(--md-sys-typescale-label-medium-size);
  line-height: var(--md-sys-typescale-label-medium-line-height);
}

.app-button--md {
  height: var(--wg-button-height-md);
}

.app-button--filled {
  background: var(--md-sys-color-primary);
  color: var(--md-sys-color-on-primary);
}

.app-button--tonal {
  background: var(--md-sys-color-secondary-container);
  color: var(--md-sys-color-on-secondary-container);
}

/* 保留 outlined 变体名兼容调用方；按钮统一去描边，仅保留主色文字与 hover 状态层淡色。 */
.app-button--outlined {
  color: var(--md-sys-color-primary);
}

.app-button--text {
  min-width: var(--wg-button-min-width-sm);
  padding: 0 var(--wg-button-padding-inline-text);
}

.app-button--danger {
  background: var(--md-sys-color-error);
  color: var(--md-sys-color-on-error);
}

.app-button__icon {
  display: inline-flex;
  flex: 0 0 auto;
  align-items: center;
  justify-content: center;
  width: var(--wg-button-icon-size);
  height: var(--wg-button-icon-size);

  :deep(svg) {
    width: 100%;
    height: 100%;
  }
}

.app-button__label {
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
}
</style>
