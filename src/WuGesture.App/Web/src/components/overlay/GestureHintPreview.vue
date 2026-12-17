<script setup>
const props = defineProps({
  styleKey: { type: String, required: true },
  previewStyle: { type: Object, required: true },
  showGesturePath: { type: Boolean, default: true }
})
</script>

<template>
  <div
    class="gesture-hint-preview__bubble"
    :class="`gesture-hint-preview__bubble--${props.styleKey}`"
    :style="props.previewStyle"
  >
    <template v-if="props.styleKey === 'classic'">
      <strong class="gesture-hint-preview__title">触发的规则</strong>
      <span
        v-if="props.showGesturePath"
        class="gesture-hint-preview__path"
        >↗</span
      >
    </template>
    <template v-else-if="props.styleKey === 'expressive'">
      <strong class="gesture-hint-preview__title">触发的规则</strong>
      <span
        v-if="props.showGesturePath"
        class="gesture-hint-preview__badge"
        >↗</span
      >
    </template>
    <template v-else-if="props.styleKey === 'fluent'">
      <strong class="gesture-hint-preview__title">触发的规则</strong>
      <span
        v-if="props.showGesturePath"
        class="gesture-hint-preview__path"
        >↗</span
      >
    </template>
    <template v-else>
      <strong class="gesture-hint-preview__title">触发的规则</strong>
    </template>
  </div>
</template>

<style scoped lang="scss">
.gesture-hint-preview__bubble {
  display: flex;
  align-items: center;
  justify-self: center;
  justify-content: center;
  gap: 10px;
  box-sizing: border-box;
  min-height: var(--hint-min-height);
  max-width: 100%;
  margin: 28px 0 44px;
  padding: 0 20px;
  border-radius: var(--hint-radius);
  color: var(--hint-color);
  background: var(--hint-background);
  box-shadow: var(--md-sys-elevation-level2);
  transform: translate(var(--hint-offset-x, 0), var(--hint-offset-y, 0));
  transition:
    transform var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    border-radius var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    min-height var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);
}

.gesture-hint-preview__bubble--classic {
  padding: 0 22px;
}

.gesture-hint-preview__bubble--expressive {
  gap: 8px;
  padding: 0 20px 0 18px;
}

.gesture-hint-preview__bubble--minimal {
  gap: 8px;
  padding: 0 16px;
}

/* Fluent 轻量：8px 小圆角、紧凑单行、次级色小字路径，无徽章 */
.gesture-hint-preview__bubble--fluent {
  gap: 8px;
  padding: 0 16px;
  box-shadow: 0 1px 2px color-mix(in srgb, var(--md-sys-color-shadow) 10%, transparent);
}

.gesture-hint-preview__title {
  overflow: hidden;
  font-size: var(--hint-font-size);
  font-weight: 700;
  line-height: 1.15;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.gesture-hint-preview__path {
  color: var(--hint-muted);
  font-size: calc(var(--hint-font-size) * 0.68);
  font-weight: 600;
}

.gesture-hint-preview__badge {
  display: grid;
  flex: 0 0 auto;
  place-items: center;
  min-width: 26px;
  height: 24px;
  padding: 0 6px;
  color: var(--hint-badge-fg);
  background: var(--hint-badge-bg);
  border-radius: var(--md-sys-shape-corner-full);
  font-size: 13px;
  font-weight: 700;
}
</style>
