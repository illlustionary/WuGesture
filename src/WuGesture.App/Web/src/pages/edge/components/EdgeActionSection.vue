<script setup>
import EmptyState from '@/components/ui/EmptyState.vue'
import { actionKey } from '@/pages/edge/composables/useEdgeActionDraft'
import EdgeActionCard from './EdgeActionCard.vue'

defineProps({
  group: { type: Object, required: true },
  title: { type: String, default: '' },
  actions: { type: Array, required: true },
  triggerLabels: { type: Object, required: true },
  locationLabel: { type: Function, required: true },
  detailLabel: { type: Function, required: true },
  actionSummary: { type: Function, required: true },
  displayName: { type: Function, required: true }
})

const emit = defineEmits(['open'])
</script>

<template>
  <section class="edge-section section-card">
    <div class="edge-section__head">
      <div class="section-heading">
        <h3 class="section-title">{{ title || group.title }}</h3>
        <span class="section-summary">{{ actions.length }} 个</span>
      </div>
    </div>

    <div
      v-if="actions.length > 0"
      class="edge-grid"
    >
      <EdgeActionCard
        v-for="action in actions"
        :key="actionKey(action)"
        :action="action"
        :title="locationLabel(action)"
        :subtitle="detailLabel(action) || triggerLabels[action.triggerType]"
        :name="displayName(action)"
        :summary="actionSummary(action)"
        @open="emit('open', $event)"
      />
    </div>

    <EmptyState
      v-else
      class="edge-section__empty"
      variant="compact"
      description="该触发方式暂无动作。默认配置已内置各类边缘动作；如使用自定义配置，可在设置中恢复默认设置或导入包含边缘动作的配置。"
    />
  </section>
</template>

<style scoped lang="scss">
.edge-section {
  display: flex;
  flex-direction: column;
  gap: var(--wg-edge-section-gap);

  &__head {
    display: flex;
    justify-content: space-between;
    gap: var(--wg-edge-section-head-gap);
  }

  &__empty {
    flex: 1;
  }
}

.edge-grid {
  flex: 1;
  display: grid;
  grid-template-columns: var(--wg-edge-grid-columns);
  gap: var(--wg-edge-grid-gap);
  align-content: start;
}

@media (max-width: 920px) {
  .edge-grid {
    grid-template-columns: 1fr;
  }
}
</style>
