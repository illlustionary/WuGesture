<script setup lang="ts">
export type EmptyStateVariant = 'panel' | 'compact' | 'inline'

withDefaults(
  defineProps<{
    variant?: EmptyStateVariant
    title?: string
    description?: string
  }>(),
  {
    variant: 'compact',
    title: '',
    description: ''
  }
)
</script>

<template>
  <div
    class="empty-state"
    :class="[`empty-state--${variant}`, { 'empty-state--titled': Boolean(title) }]"
    :data-empty-state="variant"
  >
    <slot>
      <strong
        v-if="title"
        class="empty-state__title"
        >{{ title }}</strong
      >
      <p
        v-if="description"
        class="empty-state__description"
      >
        {{ description }}
      </p>
    </slot>
    <div
      v-if="$slots.action"
      class="empty-state__action"
    >
      <slot name="action" />
    </div>
  </div>
</template>

<style scoped lang="scss">
.empty-state {
  display: grid;
  gap: var(--wg-list-empty-gap);
  border: var(--wg-list-empty-border-width) solid var(--wg-list-empty-border-color);
  border-radius: var(--wg-list-empty-radius);
  background: var(--wg-list-empty-background);
  color: var(--wg-list-empty-color);
}

/* 表格/列表内嵌的大面板空态：无描边纯色块、居中标题与说明。 */
.empty-state--panel {
  align-content: center;
  justify-items: center;
  min-height: var(--wg-list-empty-min-height);
  margin: var(--wg-list-empty-margin);
  padding: var(--wg-list-empty-padding-block) var(--wg-list-empty-padding-inline);
  text-align: center;
}

/* 卡片内的紧凑空态：浅容器底色、无描边，内容居中；只有单行说明时保持较矮的上下内边距。 */
.empty-state--compact {
  place-items: center;
  min-height: var(--wg-list-empty-compact-min-height);
  padding: var(--wg-list-empty-compact-padding-block-plain) var(--wg-list-empty-compact-padding-inline);
  border-color: var(--wg-list-empty-compact-border-color);
  background: var(--wg-list-empty-compact-background);
}

.empty-state--compact.empty-state--titled {
  padding-block: var(--wg-list-empty-compact-padding-block);
}

/* 行内文本式空态：左对齐小号说明文本，无最小高度。 */
.empty-state--inline {
  display: block;
  padding: var(--wg-list-empty-inline-padding);
  border-color: var(--wg-list-empty-inline-border-color);
  background: var(--wg-list-empty-inline-background);
  font-size: var(--wg-list-empty-inline-font-size);
  line-height: var(--wg-list-empty-inline-line-height);
}

.empty-state__title {
  color: var(--wg-list-empty-title-color);
  font-size: var(--wg-list-empty-title-font-size);
  line-height: var(--wg-list-empty-title-line-height);
  font-weight: var(--wg-list-empty-title-font-weight);
}

.empty-state__description {
  margin: 0;
  font-size: var(--wg-list-empty-description-font-size);
  line-height: var(--wg-list-empty-description-line-height);
}

.empty-state--panel .empty-state__description {
  max-width: var(--wg-list-empty-description-max-width);
}

.empty-state--inline .empty-state__description {
  max-width: none;
  font-size: inherit;
  line-height: inherit;
}

.empty-state__action {
  display: flex;
  justify-content: center;
  margin-top: var(--wg-list-empty-gap);
}
</style>
