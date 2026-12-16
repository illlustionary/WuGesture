<script setup>
defineProps({
  title: { type: String, required: true },
  /** 卡片头计数摘要（如「共 8 条手势」「3 个」）；与标题同传时以小号次要色附在标题后，只传摘要时作为卡片头标签 */
  summary: { type: String, default: '' },
  compact: { type: Boolean, default: false },
  flex: { type: Boolean, default: false }
})
</script>

<template>
  <section
    class="rules-section section-card"
    :class="{
      'rules-section--compact': compact,
      'rules-section--flex': flex
    }"
  >
    <div class="rules-section__head">
      <div class="section-heading">
        <h3
          v-if="title"
          class="section-title"
        >
          {{ title }}
        </h3>
        <span
          v-if="summary"
          class="section-summary"
          >{{ summary }}</span
        >
      </div>
      <div
        v-if="$slots.actions"
        class="section-actions"
      >
        <slot name="actions" />
      </div>
    </div>

    <slot />
  </section>
</template>

<style scoped lang="scss">
.rules-section {
  &--compact {
    flex: 0 0 auto;
  }

  &--flex {
    display: flex;
    flex-direction: column;
    gap: var(--md-sys-spacing-lg);
    flex: 1 1 auto;
  }

  &__head {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: var(--md-sys-spacing-md);
  }
}

/* 相邻区块卡片的间距由区块自身负责，不再依赖页面私有的 `.rules-panel` 包裹类。 */
.rules-section + .rules-section {
  margin-top: var(--md-sys-spacing-lg);
}

@media (max-width: 720px) {
  .rules-section {
    padding: var(--md-sys-spacing-lg);
  }
}
</style>
