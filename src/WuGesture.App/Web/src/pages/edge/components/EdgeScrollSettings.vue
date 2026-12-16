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
}
</style>
