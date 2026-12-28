<script setup>
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import AppShell from '@/components/layout/AppShell.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import RulesSection from '@/components/rules/RulesSection.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { getApplicationKey } from '@/utils/gestureEditorCollections'
import { isSameApplicationIdentity } from '@/utils/normalizers'
import { formatListCount } from '@/utils/listCount'
import { updateExclusionDisableEdgeActions, updateExclusionDisableGestures } from './exclusionToggles'

const editor = useGestureEditorContext()
const route = useRoute()
const selectedExclusion = computed(() => String(route.query.selected || ''))
const excludedApplications = computed(() => editor.state.uiSettings.appBehavior.excludedApplications)
const exclusionsWithIcons = computed(() =>
  excludedApplications.value.map(application => {
    const matchedApplication = editor.state.applications.find(item => isSameApplicationIdentity(application, item))

    return {
      application,
      icon: application.icon || matchedApplication?.icon || '',
      fallbackGlyph: (application.displayName || application.name || application.path || '?').slice(0, 1).toUpperCase()
    }
  })
)
const hasExclusions = computed(() => excludedApplications.value.length > 0)
// 卡片头不再重复「排除项」：页面标题已是「排除项」，这里只给计数摘要。
const exclusionCountSummary = computed(() => formatListCount({ total: exclusionsWithIcons.value.length, unit: '项' }))

function isSelected(application, index) {
  return getApplicationKey(application, index) === selectedExclusion.value
}

function toggleDisableGestures(application) {
  updateExclusionDisableGestures(editor, application)
}

function toggleDisableEdgeActions(application) {
  updateExclusionDisableEdgeActions(editor, application)
}
</script>

<template>
  <AppShell
    title="排除项"
    description="按需禁用这些程序的手势或边缘操作"
    layout-class="page-shell__grid--single page-shell__grid--editor"
  >
    <template #actions>
      <AppButton
        variant="filled"
        @click="editor.openExcludedApplicationPicker()"
      >
        <template #leading>
          <AppIcon name="add" />
        </template>
        添加排除项
      </AppButton>
    </template>

    <template #right>
      <section class="rules-panel">
        <RulesSection
          title=""
          :summary="exclusionCountSummary"
          flex
        >
          <section
            v-if="hasExclusions"
            class="exclusion-list"
            data-list-stack
          >
            <article
              v-for="({ application, icon, fallbackGlyph }, index) in exclusionsWithIcons"
              :key="application.path || application.name || index"
              class="exclusion-item"
              :class="{ 'exclusion-item--selected': isSelected(application, index) }"
              data-list-row
              :data-row-state="isSelected(application, index) ? 'selected' : undefined"
            >
              <span
                class="exclusion-item__icon"
                aria-hidden="true"
              >
                <img
                  v-if="icon"
                  class="app-icon"
                  :src="icon"
                  alt=""
                />
                <span v-else>{{ fallbackGlyph }}</span>
              </span>
              <div class="exclusion-item__main">
                <strong>{{ application.displayName || application.name || application.path }}</strong>
                <span>{{ application.path || application.name }}</span>
              </div>
              <div class="exclusion-item__toggles">
                <ToggleCheckbox
                  v-model="application.disableGestures"
                  label="禁用手势"
                  data-exclusion-toggle="gestures"
                  @change="toggleDisableGestures(application)"
                />
                <ToggleCheckbox
                  v-model="application.disableEdgeActions"
                  label="禁用边缘操作"
                  data-exclusion-toggle="edge-actions"
                  @change="toggleDisableEdgeActions(application)"
                />
              </div>
              <IconActionButton
                icon="delete"
                label="删除排除项"
                class="exclusion-item__delete"
                tone="danger"
                data-row-action="danger"
                @click="editor.removeExcludedApplication(index)"
              />
            </article>
          </section>

          <EmptyState
            v-else
            variant="inline"
            description="暂无排除项。"
          />
        </RulesSection>
      </section>
    </template>
  </AppShell>
</template>

<style scoped lang="scss">
@use '../../styles/tokens/list' as *;

.exclusion-list {
  display: grid;
  overflow: hidden;
  border: var(--wg-list-border-width) solid var(--wg-list-border-color);
  border-radius: var(--wg-list-radius);
  background: var(--wg-list-surface-lowest);
}

.rules-panel {
  display: flex;
  flex-direction: column;
  gap: 0;
  min-width: 0;
  min-height: 100%;
}

.exclusion-item {
  @include list-row-state-layer();

  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto auto;
  align-items: center;
  gap: var(--wg-row-gap);
  min-height: var(--wg-row-min-height);
  padding: var(--wg-row-padding-block) var(--wg-row-padding-block) var(--wg-row-padding-block)
    var(--wg-row-padding-inline);
  background: var(--wg-row-surface);

  &[data-row-state='selected'] {
    background: var(--wg-row-selected-surface);
  }
}

.exclusion-item + .exclusion-item {
  border-top: var(--wg-row-border-width) solid var(--wg-row-border-color);
}

.exclusion-item__icon {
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
  font-size: var(--wg-row-icon-font-size);
  font-weight: var(--wg-row-icon-font-weight);
}

.exclusion-item__main {
  position: relative;
  z-index: 1;
  display: grid;
  gap: var(--wg-row-content-gap);
  min-width: 0;

  strong,
  span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  strong {
    color: var(--wg-row-title-color);
    font-size: var(--wg-row-title-font-size);
    line-height: var(--wg-row-title-line-height);
    font-weight: var(--wg-row-title-font-weight);
  }

  span {
    color: var(--wg-row-subtitle-color);
    font-size: var(--wg-row-subtitle-font-size);
    line-height: var(--wg-row-subtitle-line-height);
  }
}

.exclusion-item__toggles {
  position: relative;
  z-index: 1;
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: flex-end;
  gap: 0 var(--md-sys-spacing-md);
  min-width: 0;
}

.exclusion-item__toggles :deep(.toggle-checkbox) {
  flex: 0 0 auto;
  gap: var(--md-sys-spacing-sm);
  min-height: 40px;
  padding: 0 var(--md-sys-spacing-sm);
  white-space: nowrap;
}

.exclusion-item :deep(.exclusion-item__delete) {
  position: relative;
  z-index: 1;
}

@media (max-width: 720px) {
  .exclusion-item {
    grid-template-columns: auto minmax(0, 1fr);
  }

  .exclusion-item__toggles,
  .exclusion-item :deep(.exclusion-item__delete) {
    grid-column: 2;
  }

  .exclusion-item__toggles {
    justify-content: flex-start;
  }
}
</style>
