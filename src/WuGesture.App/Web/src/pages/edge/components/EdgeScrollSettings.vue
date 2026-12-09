<script setup>
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'

defineProps({
  hintEnabled: { type: Boolean, required: true }
})

const emit = defineEmits(['update:hintEnabled'])
</script>

<template>
  <section class="edge-scroll-settings section-card">
    <header class="edge-scroll-settings__head">
      <h3 class="section-title">滚动提示</h3>
    </header>

    <p class="edge-scroll-settings__note">
      在屏幕边缘滚动滚轮命中动作时显示动作名称气泡；连续滚动只在名称变化时重绘，停止滚动后自动淡出。
      音量、亮度动作在对应提示窗开启时不显示气泡，避免遮挡。
    </p>

    <ToggleCheckbox
      :model-value="hintEnabled"
      label="显示滚动提示"
      note="关闭后，跟随全局的动作不再显示气泡；设为「始终显示」的动作仍会显示。"
      @update:model-value="emit('update:hintEnabled', $event)"
    />
  </section>
</template>

<style scoped lang="scss">
.edge-scroll-settings {
  display: grid;
  gap: var(--md-sys-spacing-md);

  &__head {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: var(--md-sys-spacing-md);
  }

  &__note {
    margin: 0;
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-small-size);
    line-height: var(--md-sys-typescale-body-small-line-height);
  }
}
</style>
