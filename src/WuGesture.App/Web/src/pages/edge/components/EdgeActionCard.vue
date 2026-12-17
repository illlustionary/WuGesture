<script setup>
import HoverBubble from '@/components/ui/HoverBubble.vue'
import { ACTION_TYPES, EDGE_TRIGGER_TYPES } from '@/constants/gestureEditorOptions'

defineProps({
  action: { type: Object, required: true },
  title: { type: String, required: true },
  subtitle: { type: String, required: true },
  name: { type: String, required: true },
  summary: { type: String, required: true }
})

const emit = defineEmits(['open'])
</script>

<template>
  <article
    class="edge-card"
    :class="{ 'is-disabled': !action.enabled }"
    role="button"
    tabindex="0"
    @click="emit('open', action)"
    @keydown.enter.prevent="emit('open', action)"
    @keydown.space.prevent="emit('open', action)"
  >
    <header class="edge-card__head">
      <span
        class="edge-status"
        :class="{ 'is-enabled': action.enabled }"
      />
      <div>
        <strong>{{ title }}</strong>
        <small>{{ subtitle }}</small>
      </div>
    </header>

    <div class="edge-card__summary">
      <strong>{{ name }}</strong>
      <HoverBubble
        v-if="summary && summary !== name && action.actionType === ACTION_TYPES.hotkey"
        :text="summary"
      >
        <span>{{ summary }}</span>
      </HoverBubble>
      <span v-else-if="summary && summary !== name">{{ summary }}</span>
      <small v-if="action.triggerType === EDGE_TRIGGER_TYPES.friction"> 摩擦 {{ action.frictionCount }} 次 </small>
    </div>
  </article>
</template>

<style scoped lang="scss">
@use '../../../styles/tokens/state' as *;

.edge-card {
  @include state-layer(var(--wg-edge-card-overlay-color));

  display: grid;
  gap: var(--wg-edge-card-gap);
  min-width: 0;
  padding: var(--wg-edge-card-padding);
  border: var(--wg-edge-card-border-width) solid var(--wg-edge-card-border-color);
  border-radius: var(--wg-edge-card-radius);
  background: var(--wg-edge-card-surface);
  text-align: left;
  cursor: pointer;

  &:hover,
  &:focus-visible {
    border-color: var(--wg-edge-card-hover-border-color);
    outline: none;
  }

  &:focus-visible {
    box-shadow: 0 0 0 var(--wg-focus-ring-width) var(--wg-focus-ring-color);
  }

  &.is-disabled {
    opacity: var(--md-sys-state-disabled-content-opacity);
  }

  &__head {
    display: flex;
    align-items: center;
    gap: var(--md-sys-spacing-sm);

    strong,
    small {
      display: block;
    }

    strong {
      color: var(--md-sys-color-on-surface);
      font-size: var(--md-sys-typescale-title-small-size);
      line-height: var(--md-sys-typescale-title-small-line-height);
      font-weight: var(--md-sys-typescale-title-small-weight);
    }

    small {
      color: var(--md-sys-color-on-surface-variant);
      font-size: var(--md-sys-typescale-body-small-size);
      line-height: var(--md-sys-typescale-body-small-line-height);
    }
  }

  &__summary {
    display: grid;
    gap: var(--md-sys-spacing-xs);

    span {
      color: var(--md-sys-color-on-surface-variant);
      font-size: var(--md-sys-typescale-label-large-size);
      line-height: var(--md-sys-typescale-label-large-line-height);
    }

    strong {
      color: var(--md-sys-color-on-surface);
      font-size: var(--md-sys-typescale-body-medium-size);
      line-height: var(--md-sys-typescale-body-medium-line-height);
      font-weight: var(--wg-edge-card-value-font-weight);
    }

    small {
      color: var(--md-sys-color-on-surface-variant);
      font-size: var(--md-sys-typescale-body-small-size);
      line-height: var(--md-sys-typescale-body-small-line-height);
    }
  }
}

.edge-status {
  flex: 0 0 auto;
  width: var(--wg-edge-status-size);
  height: var(--wg-edge-status-size);
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--wg-edge-status-surface);

  &.is-enabled {
    background: var(--wg-edge-status-enabled-surface);
    box-shadow: 0 0 0 var(--wg-edge-status-halo-width) var(--wg-edge-status-halo-color);
  }
}
</style>
