<script setup>
defineProps({
  label: { type: String, required: true },
  note: { type: String, default: '' }
})
</script>

<template>
  <div class="gesture-rule-field">
    <span class="gesture-rule-field__label">{{ label }}</span>
    <slot />
    <span
      v-if="note"
      class="gesture-rule-field__note"
      >{{ note }}</span
    >
  </div>
</template>

<style scoped lang="scss">
.gesture-rule-field {
  display: grid;
  min-width: 0;
  gap: var(--md-sys-spacing-sm);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
}

.gesture-rule-field__note {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  font-weight: var(--md-sys-typescale-body-small-weight);
}
</style>
