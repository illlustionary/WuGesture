<script setup lang="ts">
import { computed, ref } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import GestureRuleField from './rule-dialog/fields/GestureRuleField.vue'
import ActionCreateDialog from './ActionCreateDialog.vue'
import ActionPickerDialog, { type ExtensionActionSelection } from './ActionPickerDialog.vue'
import { useGestureExtensionsStore } from '@/gestureEditor/stores/useGestureExtensionsStore'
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
const extensionsStore = useGestureExtensionsStore()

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

  const label = getActionLabel(selectedAction.value, props.keyDisplayNames)
  return label === selectedLabel.value ? '' : label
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

function selectExtensionAction(action: ExtensionActionSelection) {
  pickerOpen.value = false

  props.draft.actionId = ''
  props.draft.actionDetached = false
  copyActionCommand(action, props.draft)
  if (!String(props.draft.actionName ?? '').trim()) {
    props.draft.actionName = String(action.name ?? '').trim()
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
      :extensions="extensionsStore.extensions"
      :key-display-names="keyDisplayNames"
      :selected-id="String(draft.actionId ?? '')"
      @close="closePicker"
      @select="selectAction"
      @select-extension="selectExtensionAction"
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
@use '../../styles/tokens/control' as *;

.action-reference {
  display: grid;
  min-width: 0;
}

.action-reference__trigger {
  @include control-field;

  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
  width: 100%;
  min-height: var(--wg-field-height);
  padding: var(--md-sys-spacing-xs) var(--wg-field-padding-inline);
  text-align: left;
  cursor: pointer;
}

.action-reference__text {
  display: grid;
  min-width: 0;
  gap: 2px;
}

.action-reference__title {
  overflow: hidden;
  color: var(--md-sys-color-on-surface);
  font-size: var(--wg-field-font-size);
  line-height: var(--wg-field-line-height);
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
  width: var(--wg-icon-size-md);
  height: var(--wg-icon-size-md);
  color: var(--md-sys-color-on-surface-variant);
}

.action-reference__hint {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  font-weight: var(--md-sys-typescale-body-small-weight);
}
</style>
