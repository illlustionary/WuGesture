<script setup lang="ts">
import { computed, ref } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import GestureRuleField from './rule-dialog/fields/GestureRuleField.vue'
import ActionCreateDialog from './ActionCreateDialog.vue'
import ActionPickerDialog from './ActionPickerDialog.vue'
import { copyActionCommand } from '@/utils/gestureActionLibrary'
import { getActionLabel } from '@/utils/gestureEditorFormatters'

interface ActionReferenceDraft {
  actionId?: string
  actionName?: string
  actionDetached?: boolean
  [key: string]: unknown
}

interface ActionLibraryEntry {
  id: string
  name?: string
  [key: string]: unknown
}

const props = withDefaults(
  defineProps<{
    draft: ActionReferenceDraft
    actions?: ActionLibraryEntry[]
    usageCount?: number
    keyDisplayNames?: Record<string, string>
    label?: string
  }>(),
  {
    actions: () => [],
    usageCount: 0,
    keyDisplayNames: () => ({}),
    label: '执行动作'
  }
)

const pickerOpen = ref(false)
const createOpen = ref(false)

const selectedAction = computed(
  () => props.actions.find(action => action.id === String(props.draft.actionId ?? '')) ?? null
)
const selectedLabel = computed(() => {
  if (!selectedAction.value) {
    return '添加动作'
  }

  return String(selectedAction.value.name ?? '').trim() || getActionLabel(selectedAction.value, props.keyDisplayNames)
})
const selectedDetail = computed(() => {
  if (!selectedAction.value || !String(selectedAction.value.name ?? '').trim()) {
    return ''
  }

  return getActionLabel(selectedAction.value, props.keyDisplayNames)
})

function openPicker() {
  pickerOpen.value = true
}

function closePicker() {
  pickerOpen.value = false
}

function openCreateDialog() {
  pickerOpen.value = false
  createOpen.value = true
}

function closeCreateDialog() {
  createOpen.value = false
}

function selectAction(action: ActionLibraryEntry) {
  pickerOpen.value = false

  props.draft.actionId = action.id
  props.draft.actionDetached = false
  copyActionCommand(action, props.draft)
  if (!String(props.draft.actionName ?? '').trim()) {
    props.draft.actionName = String(action.name ?? '')
  }
}
</script>

<template>
  <div class="action-reference">
    <GestureRuleField :label="label">
      <button
        type="button"
        class="action-reference__trigger"
        @click="openPicker"
      >
        <span class="action-reference__text">
          <span
            class="action-reference__title"
            :class="{ 'action-reference__title--empty': !selectedAction }"
          >
            {{ selectedLabel }}
          </span>
          <span
            v-if="selectedDetail"
            class="action-reference__detail"
          >
            {{ selectedDetail }}
          </span>
        </span>
        <AppIcon
          name="chevron-right"
          class="action-reference__chevron"
          aria-hidden="true"
        />
      </button>

      <div
        v-if="selectedAction"
        class="action-reference__hint"
      >
        <span>
          当前引用「{{ selectedLabel }}」<template v-if="usageCount > 1">，被 {{ usageCount }} 处引用</template
          >；修改命令会同步到全部引用。
        </span>
      </div>
      <span
        v-else
        class="action-reference__hint"
        >选择已有动作可直接复用；点「＋ 新建动作」会打开新增动作弹窗，保存后自动选中。</span
      >
    </GestureRuleField>

    <ActionPickerDialog
      :open="pickerOpen"
      :actions="actions"
      :key-display-names="keyDisplayNames"
      :selected-id="String(draft.actionId ?? '')"
      @close="closePicker"
      @select="selectAction"
      @create="openCreateDialog"
    />

    <ActionCreateDialog
      :open="createOpen"
      :draft="draft"
      @close="closeCreateDialog"
    />
  </div>
</template>

<style scoped lang="scss">
.action-reference {
  display: grid;
  min-width: 0;
}

.action-reference__trigger {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
  width: 100%;
  min-height: var(--md-sys-size-field-height);
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border: 0;
  border-bottom: 1px solid var(--md-sys-color-on-surface-variant);
  border-radius: var(--md-sys-shape-corner-extra-small) var(--md-sys-shape-corner-extra-small) 0 0;
  background: var(--md-sys-color-surface-container-highest);
  color: var(--md-sys-color-on-surface);
  text-align: left;
  cursor: pointer;
  transition:
    border-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    box-shadow var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: color-mix(in srgb, var(--md-sys-color-on-surface) 6%, var(--md-sys-color-surface-container-highest));
  }

  &:focus-visible {
    outline: none;
    border-bottom-color: var(--md-sys-color-primary);
    box-shadow: inset 0 -2px 0 0 var(--md-sys-color-primary);
  }
}

.action-reference__text {
  display: grid;
  min-width: 0;
  gap: 2px;
}

.action-reference__title {
  overflow: hidden;
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-body-large-size);
  line-height: var(--md-sys-typescale-body-large-line-height);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.action-reference__title--empty {
  color: var(--md-sys-color-on-surface-variant);
}

.action-reference__detail {
  overflow: hidden;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.action-reference__chevron {
  flex: 0 0 auto;
  width: 20px;
  height: 20px;
  color: var(--md-sys-color-on-surface-variant);
}

.action-reference__hint {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  font-weight: var(--md-sys-typescale-body-small-weight);
}
</style>
