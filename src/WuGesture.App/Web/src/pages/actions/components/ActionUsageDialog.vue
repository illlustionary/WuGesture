<script setup lang="ts">
import { computed } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import AppIcon from '@/components/ui/AppIcon.vue'

export interface ActionUsageItem {
  key: string
  type: 'rule' | 'edge'
  target: Record<string, unknown>
  title: string
  detail: string
}

const props = withDefaults(
  defineProps<{
    open: boolean
    action?: Record<string, unknown> | null
    displayName?: string
    items?: ActionUsageItem[]
  }>(),
  {
    action: null,
    displayName: '',
    items: () => []
  }
)

const emit = defineEmits<{
  close: []
  select: [item: ActionUsageItem]
}>()

const actionName = computed(() => {
  const name = String(props.displayName ?? '').trim() || String(props.action?.name ?? '').trim()
  return name || '未命名动作'
})
const description = computed(() => `「${actionName.value}」共被 ${props.items.length} 处引用，点击可直接跳转。`)
</script>

<template>
  <BaseDialog
    :open="open"
    title="引用位置"
    :description="description"
    title-id="action-usage-title"
    :show-close="true"
    :show-actions="false"
    panel-class="action-usage-dialog"
    @close="emit('close')"
  >
    <div
      v-if="items.length > 0"
      class="action-usage__list"
    >
      <button
        v-for="item in items"
        :key="item.key"
        type="button"
        class="action-usage__item"
        @click="emit('select', item)"
      >
        <span class="action-usage__text">
          <strong>{{ item.title }}</strong>
          <span>{{ item.detail }}</span>
        </span>
        <AppIcon
          name="chevron-right"
          class="action-usage__chevron"
          aria-hidden="true"
        />
      </button>
    </div>
    <p
      v-else
      class="action-usage__empty"
    >
      当前没有引用。
    </p>
  </BaseDialog>
</template>

<style scoped lang="scss">
:deep(.action-usage-dialog) {
  width: min(560px, calc(100vw - 36px));
}

.action-usage__list {
  display: grid;
  gap: var(--wg-dialog-option-gap);
}

.action-usage__item {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
  width: 100%;
  min-height: var(--wg-dialog-option-min-height);
  padding: var(--wg-dialog-option-padding-block) var(--wg-dialog-option-padding-inline);
  border: 0;
  border-radius: var(--wg-dialog-option-radius);
  background: var(--wg-dialog-option-surface);
  color: var(--md-sys-color-on-surface);
  text-align: left;
  cursor: pointer;
  transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: var(--wg-dialog-option-hover-surface);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset-inset);
  }
}

.action-usage__text {
  display: grid;
  min-width: 0;
  gap: 2px;

  strong,
  span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  strong {
    font-size: var(--md-sys-typescale-body-medium-size);
    line-height: var(--md-sys-typescale-body-medium-line-height);
    font-weight: 500;
  }

  span {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-small-size);
    line-height: var(--md-sys-typescale-body-small-line-height);
  }
}

.action-usage__chevron {
  flex: 0 0 auto;
  width: var(--wg-icon-size-md);
  height: var(--wg-icon-size-md);
  color: var(--md-sys-color-on-surface-variant);
}

.action-usage__empty {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
  text-align: center;
}
</style>
