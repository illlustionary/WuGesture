<script setup lang="ts">
import { computed, useSlots } from 'vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'

interface ApplicationItem {
  name?: string
  displayName?: string
  path?: string
  pathMissing?: boolean
  icon?: string
}

const props = withDefaults(
  defineProps<{
    app: ApplicationItem
    removable?: boolean
    removeLabel?: string
    missingPathText?: string
  }>(),
  {
    removable: false,
    removeLabel: '移除',
    missingPathText: '未设置路径'
  }
)

const emit = defineEmits<{
  remove: [app: ApplicationItem]
  'open-path': [path: string]
}>()

const slots = useSlots()

const displayName = computed(() => props.app.displayName || props.app.name || '')
const pathText = computed(() => props.app.path || props.missingPathText)
const fallbackGlyph = computed(() => (displayName.value || '?').slice(0, 1).toUpperCase())
const missingPath = computed(() => !String(props.app.path ?? '').trim())
const pathMissing = computed(() => Boolean(props.app.pathMissing))
const hasActions = computed(() => props.removable || Boolean(slots.actions))
</script>

<template>
  <div
    class="app-list__item"
    :class="{ 'app-list__item--with-actions': hasActions }"
    data-list-row
  >
    <span
      class="app-list__icon"
      :class="{ 'app-list__icon--missing': missingPath || pathMissing }"
      aria-hidden="true"
    >
      <img
        v-if="app.icon"
        class="app-icon app-icon--small"
        :src="app.icon"
        alt=""
      />
      <span
        v-else
        class="app-list__fallback"
      >
        {{ fallbackGlyph }}
      </span>
    </span>
    <span class="app-list__content">
      <span class="app-list__name">{{ displayName }}</span>
      <button
        v-if="!missingPath"
        type="button"
        class="app-list__path"
        :title="app.path"
        @click.stop="emit('open-path', app.path ?? '')"
      >
        {{ pathText }}
      </button>
      <span
        v-else
        class="app-list__path app-list__path--missing"
      >
        {{ pathText }}
      </span>
      <span
        v-if="pathMissing"
        class="app-list__missing-state"
      >
        程序不存在
      </span>
    </span>
    <span
      v-if="hasActions"
      class="app-list__status"
    >
      <slot name="actions">
        <IconActionButton
          v-if="removable"
          icon="delete"
          :label="removeLabel"
          class="app-list__delete"
          data-row-action
          @click.stop="emit('remove', app)"
        />
      </slot>
    </span>
  </div>
</template>

<style scoped lang="scss">
@use '../../styles/tokens/list' as *;

.app-list__item {
  @include list-row-state-layer();

  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  gap: var(--wg-row-gap);
  min-height: var(--wg-row-min-height);
  padding: var(--wg-row-padding-block) var(--wg-row-padding-inline);
  align-items: center;
  background: var(--wg-row-surface);

  &--with-actions {
    grid-template-columns: auto minmax(0, 1fr) auto;
  }
}

.app-list__icon {
  position: relative;
  z-index: 1;
  display: grid;
  place-items: center;
  width: var(--wg-row-icon-size);
  height: var(--wg-row-icon-size);
  overflow: hidden;
  border-radius: var(--wg-row-icon-radius);
  background: var(--wg-row-icon-surface);
  color: var(--wg-row-icon-color);

  &--missing::after {
    content: '!';
    position: absolute;
    top: var(--wg-row-badge-offset);
    right: var(--wg-row-badge-offset);
    display: grid;
    place-items: center;
    width: var(--wg-row-badge-size);
    height: var(--wg-row-badge-size);
    border: var(--wg-row-badge-border-width) solid var(--wg-row-badge-border-color);
    border-radius: var(--wg-row-badge-radius);
    background: var(--wg-row-badge-surface);
    color: var(--wg-row-badge-color);
    font-size: var(--wg-row-badge-font-size);
    font-weight: var(--wg-row-badge-font-weight);
  }
}

.app-list__fallback {
  font-size: var(--wg-row-icon-font-size);
  font-weight: var(--wg-row-icon-font-weight);
}

.app-list__content {
  position: relative;
  z-index: 1;
  display: grid;
  min-width: 0;
  gap: var(--wg-row-content-gap);
}

.app-list__name {
  min-width: 0;
  overflow: hidden;
  color: var(--wg-row-title-color);
  font-size: var(--wg-row-title-font-size);
  line-height: var(--wg-row-title-line-height);
  font-weight: var(--wg-row-title-font-weight);
  white-space: nowrap;
  text-overflow: ellipsis;
}

.app-list__path {
  min-width: 0;
  overflow: hidden;
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--wg-row-link-color);
  font: inherit;
  font-size: var(--wg-row-subtitle-font-size);
  line-height: var(--wg-row-subtitle-line-height);
  text-align: left;
  text-overflow: ellipsis;
  white-space: nowrap;

  &:where(button) {
    cursor: pointer;
  }

  &:where(button):focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset);
  }
}

.app-list__path--missing {
  color: var(--wg-row-subtitle-color);
}

.app-list__missing-state {
  color: var(--wg-row-warning-color);
  font-size: var(--wg-row-subtitle-font-size);
  line-height: var(--wg-row-subtitle-line-height);
}

.app-list__status {
  position: relative;
  z-index: 1;
  display: inline-flex;
  flex: 0 0 auto;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
}

@media (max-width: 720px) {
  .app-list__item,
  .app-list__item--with-actions {
    grid-template-columns: 1fr;
  }

  .app-list__status {
    margin-left: auto;
    justify-content: flex-end;
  }
}
</style>
