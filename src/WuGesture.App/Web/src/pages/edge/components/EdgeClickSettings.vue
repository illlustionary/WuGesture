<script setup>
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'

defineProps({
  modelValue: { type: Number, required: true }
})

const emit = defineEmits(['update:modelValue'])
const range = GESTURE_EDITOR_LIMITS.edgeClickThickness

function commit(event) {
  const value = Number.parseInt(event.target.value, 10)
  emit('update:modelValue', Number.isFinite(value) ? value : range.fallback)
}
</script>

<template>
  <section class="edge-click-settings section-card">
    <header class="edge-click-settings__head">
      <h3 class="section-title">感应宽度</h3>
      <span class="edge-click-settings__unit">物理像素</span>
    </header>

    <div class="edge-click-settings__row">
      <input
        class="scope-input edge-click-settings__input"
        type="number"
        :min="range.min"
        :max="range.max"
        :value="modelValue"
        @change="commit"
      />
      <span class="edge-click-settings__hint">距离屏幕边缘 {{ modelValue }}px 内按下并松开同一位置即可触发。</span>
    </div>

    <p class="edge-click-settings__note">宽度越大越容易误触；调整后立即生效，无需重启。</p>
  </section>
</template>

<style scoped lang="scss">
.edge-click-settings {
  display: grid;
  gap: var(--md-sys-spacing-md);

  &__head {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: var(--md-sys-spacing-md);
  }

  &__unit {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-label-small-size);
    line-height: var(--md-sys-typescale-label-small-line-height);
  }

  &__row {
    display: flex;
    align-items: center;
    gap: var(--md-sys-spacing-md);
  }

  &__input {
    width: 88px;
    flex: 0 0 auto;
  }

  &__hint,
  &__note {
    margin: 0;
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-small-size);
    line-height: var(--md-sys-typescale-body-small-line-height);
  }
}
</style>
