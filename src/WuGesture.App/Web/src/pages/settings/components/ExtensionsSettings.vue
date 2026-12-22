<script setup lang="ts">
import { computed } from 'vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import {
  getExtensionDisplayName,
  getExtensionStatusLabel,
  getExtensionStatusTone,
  getExtensionUnavailableReason,
  isExtensionActionAvailable,
  type ExtensionActionResultView,
  type ExtensionSnapshot
} from '@/utils/extensions'

interface PendingExtensionActionProp {
  extensionId: string
  actionId: string
}

interface PendingExtensionToggleProp {
  extensionId: string
  enabled: boolean
}

const props = withDefaults(
  defineProps<{
    extensions?: ExtensionSnapshot[]
    extensionsDirectory?: string
    extensionsLoaded?: boolean
    pendingAction?: PendingExtensionActionProp | null
    pendingToggle?: PendingExtensionToggleProp | null
    actionResult?: ExtensionActionResultView | null
  }>(),
  {
    extensions: () => [],
    extensionsDirectory: '',
    extensionsLoaded: false,
    pendingAction: null,
    pendingToggle: null,
    actionResult: null
  }
)

const emit = defineEmits<{
  reload: []
  'open-folder': []
  toggle: [extensionId: string, enabled: boolean]
  invoke: [extensionId: string, actionId: string]
  'dismiss-result': []
}>()

const emptyDescription = computed(() => {
  const directory = String(props.extensionsDirectory ?? '').trim()
  if (!directory) {
    return '浏览器预览中无法读取扩展目录，请在 WuGesture 桌面应用中管理扩展。'
  }

  return `将扩展文件夹放入 ${directory} 后点击「重载」即可生效。`
})

function isAvailable(extension: ExtensionSnapshot) {
  return isExtensionActionAvailable(extension)
}

function statusLabel(status: string) {
  return getExtensionStatusLabel(status)
}

function statusTone(status: string) {
  return getExtensionStatusTone(status)
}

function versionLabel(extension: ExtensionSnapshot) {
  const version = String(extension.version ?? '').trim()
  return version ? `v${version}` : '未知版本'
}

function togglePending(extension: ExtensionSnapshot) {
  return props.pendingToggle?.extensionId === extension.id
}

function displayEnabled(extension: ExtensionSnapshot) {
  return togglePending(extension) ? Boolean(props.pendingToggle?.enabled) : extension.enabled
}

function handleToggle(extension: ExtensionSnapshot, enabled: boolean) {
  emit('toggle', extension.id, enabled)
}

function isActionPending(extensionId: string, actionId: string) {
  return props.pendingAction?.extensionId === extensionId && props.pendingAction?.actionId === actionId
}

function executeDisabled(extension: ExtensionSnapshot, actionId: string) {
  if (!isAvailable(extension)) {
    return true
  }

  return isActionPending(extension.id, actionId) || Boolean(props.pendingAction)
}

function executeTitle(extension: ExtensionSnapshot, action: { id: string; displayName?: string }) {
  if (!isAvailable(extension)) {
    return getExtensionUnavailableReason(extension)
  }

  if (isActionPending(extension.id, action.id)) {
    return '正在执行扩展动作…'
  }

  if (props.pendingAction) {
    return '有扩展动作正在执行，请稍候。'
  }

  const actionName = String(action.displayName ?? '').trim() || action.id
  return `执行「${getExtensionDisplayName(extension)}」的「${actionName}」`
}

function handleInvoke(extension: ExtensionSnapshot, actionId: string) {
  emit('invoke', extension.id, actionId)
}
</script>

<template>
  <div class="extensions-settings page-stack">
    <p
      class="extensions-settings__warning"
      role="note"
      data-extension-safety
    >
      <AppIcon
        name="info"
        class="extensions-settings__warning-icon"
      />
      <span>扩展以完全信任方式在宿主进程内运行，仅安装可信来源。</span>
    </p>

    <SettingsSectionCard title="扩展">
      <div class="extensions-toolbar">
        <div class="extensions-toolbar__directory">
          <span class="extensions-toolbar__directory-label">扩展目录</span>
          <code class="extensions-toolbar__path">{{ extensionsDirectory || '浏览器预览中不可用' }}</code>
        </div>
        <div class="extensions-toolbar__actions">
          <AppButton
            variant="outlined"
            data-extension-reload
            @click="emit('reload')"
          >
            <template #leading>
              <AppIcon name="refresh-cw" />
            </template>
            重载
          </AppButton>
          <AppButton
            variant="outlined"
            data-extension-open-folder
            :disabled="!props.extensionsDirectory"
            @click="emit('open-folder')"
          >
            <template #leading>
              <AppIcon name="folder" />
            </template>
            打开扩展目录
          </AppButton>
        </div>
      </div>

      <div
        v-if="props.actionResult"
        class="extensions-result"
        :class="props.actionResult.success ? 'extensions-result--success' : 'extensions-result--error'"
        :role="props.actionResult.success ? 'status' : 'alert'"
        :data-extension-result="props.actionResult.success ? 'success' : 'error'"
      >
        <span class="extensions-result__text">{{ props.actionResult.message }}</span>
        <AppButton
          variant="text"
          size="sm"
          @click="emit('dismiss-result')"
        >
          关闭
        </AppButton>
      </div>

      <EmptyState
        v-if="props.extensions.length === 0"
        variant="compact"
        class="extensions-empty"
        :title="props.extensionsLoaded ? '尚未安装扩展' : '正在读取扩展…'"
        :description="props.extensionsLoaded ? emptyDescription : ''"
      />

      <div
        v-else
        class="extensions-list"
      >
        <article
          v-for="extension in props.extensions"
          :key="extension.id"
          class="extension-card"
          :class="{ 'is-unavailable': !isAvailable(extension) }"
          :data-extension-id="extension.id"
          :data-extension-status="extension.status"
        >
          <header class="extension-card__head">
            <div class="extension-card__title">
              <h4>{{ getExtensionDisplayName(extension) }}</h4>
              <span class="extension-card__version">{{ versionLabel(extension) }}</span>
              <span
                class="extension-card__status"
                :class="`extension-card__status--${statusTone(extension.status)}`"
                data-extension-status-badge
                >{{ statusLabel(extension.status) }}</span
              >
            </div>
            <div class="extension-card__toggle">
              <ToggleCheckbox
                :model-value="displayEnabled(extension)"
                label="启用"
                :note="togglePending(extension) ? '正在切换…' : ''"
                :disabled="Boolean(props.pendingToggle)"
                @change="handleToggle(extension, $event)"
              />
            </div>
          </header>

          <p class="extension-card__meta">
            <span>作者：{{ extension.author || '未声明' }}</span>
            <span>许可：{{ extension.license || '未声明' }}</span>
            <span>标识：{{ extension.id }}</span>
          </p>

          <p
            v-if="extension.description"
            class="extension-card__description"
          >
            {{ extension.description }}
          </p>

          <p
            v-if="extension.error"
            class="extension-card__error"
            role="alert"
          >
            {{ extension.error }}
          </p>

          <p
            v-if="!isAvailable(extension)"
            class="extension-card__reason"
            data-extension-reason
          >
            {{ getExtensionUnavailableReason(extension) }}
          </p>

          <section class="extension-card__actions">
            <h5 class="extension-card__actions-title">动作</h5>
            <p
              v-if="extension.actions.length === 0"
              class="extension-card__actions-empty"
            >
              该扩展未提供动作。
            </p>
            <div
              v-else
              class="extension-action-list"
            >
              <div
                v-for="action in extension.actions"
                :key="`${extension.id}:${action.id}`"
                class="extension-action"
                :data-extension-action="action.id"
              >
                <div class="extension-action__copy">
                  <strong>{{ action.displayName || action.id }}</strong>
                  <span v-if="action.description">{{ action.description }}</span>
                </div>
                <AppButton
                  variant="tonal"
                  size="sm"
                  data-extension-execute
                  :disabled="executeDisabled(extension, action.id)"
                  :title="executeTitle(extension, action)"
                  @click="handleInvoke(extension, action.id)"
                >
                  {{ isActionPending(extension.id, action.id) ? '执行中…' : '执行' }}
                </AppButton>
              </div>
            </div>
          </section>
        </article>
      </div>
    </SettingsSectionCard>
  </div>
</template>

<style scoped lang="scss">
.extensions-settings__warning {
  display: flex;
  align-items: flex-start;
  gap: var(--md-sys-spacing-sm);
  margin: 0;
  padding: var(--md-sys-spacing-md) var(--md-sys-spacing-lg);
  border-radius: var(--md-sys-shape-corner-medium);
  background: var(--md-sys-color-warning-container);
  color: var(--md-sys-color-on-warning-container);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
}

.extensions-settings__warning-icon {
  flex: 0 0 auto;
  width: var(--wg-icon-size-md);
  height: var(--wg-icon-size-md);
  margin-top: 2px;
}

.extensions-toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
}

.extensions-toolbar__directory {
  display: grid;
  min-width: 0;
  gap: 2px;
}

.extensions-toolbar__directory-label {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-medium-size);
  line-height: var(--md-sys-typescale-label-medium-line-height);
}

.extensions-toolbar__path {
  overflow-wrap: anywhere;
  color: var(--md-sys-color-on-surface);
  font-family: 'Cascadia Mono', Consolas, monospace;
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extensions-toolbar__actions {
  display: flex;
  flex-wrap: wrap;
  gap: var(--md-sys-spacing-sm);
}

.extensions-result {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);

  &--success {
    background: var(--md-sys-color-success-container);
    color: var(--md-sys-color-on-success-container);
  }

  &--error {
    background: var(--md-sys-color-error-container);
    color: var(--md-sys-color-on-error-container);
  }
}

.extensions-result__text {
  min-width: 0;
  overflow-wrap: anywhere;
}

.extensions-list {
  display: grid;
  gap: var(--md-sys-spacing-md);
}

.extension-card {
  display: grid;
  gap: var(--md-sys-spacing-sm);
  padding: var(--md-sys-spacing-lg);
  border-radius: var(--md-sys-shape-corner-medium);
  background: var(--md-sys-color-surface-container);
}

.extension-card.is-unavailable {
  background: var(--md-sys-color-surface-container-low);
}

.extension-card__head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
}

.extension-card__title {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-width: 0;

  h4 {
    margin: 0;
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-title-medium-size);
    line-height: var(--md-sys-typescale-title-medium-line-height);
    font-weight: var(--md-sys-typescale-title-medium-weight);
  }
}

.extension-card__version {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-medium-size);
  line-height: var(--md-sys-typescale-label-medium-line-height);
}

.extension-card__status {
  display: inline-flex;
  align-items: center;
  min-height: var(--md-sys-size-chip);
  padding: 0 var(--md-sys-spacing-sm);
  border-radius: var(--md-sys-shape-corner-small);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
  font-weight: var(--md-sys-typescale-label-medium-weight);

  &--success {
    background: var(--md-sys-color-success-container);
    color: var(--md-sys-color-on-success-container);
  }

  &--neutral {
    background: var(--md-sys-color-surface-container-highest);
    color: var(--md-sys-color-on-surface-variant);
  }

  &--error {
    background: var(--md-sys-color-error-container);
    color: var(--md-sys-color-on-error-container);
  }
}

.extension-card__toggle {
  min-width: 172px;
}

.extension-card__meta {
  display: flex;
  flex-wrap: wrap;
  gap: var(--md-sys-spacing-xs) var(--md-sys-spacing-lg);
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extension-card__description {
  margin: 0;
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
}

.extension-card__error {
  margin: 0;
  color: var(--md-sys-color-error);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extension-card__reason {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extension-card__actions {
  display: grid;
  gap: var(--md-sys-spacing-xs);
  padding-top: var(--md-sys-spacing-sm);
  border-top: 1px solid var(--md-sys-color-outline-variant);
}

.extension-card__actions-title {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
}

.extension-card__actions-empty {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extension-action-list {
  display: grid;
  gap: var(--md-sys-spacing-xs);
}

.extension-action {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container-high);
}

.extension-action__copy {
  display: grid;
  min-width: 0;
  gap: 2px;

  strong {
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-body-medium-size);
    line-height: var(--md-sys-typescale-body-medium-line-height);
    font-weight: var(--md-sys-typescale-label-large-weight);
  }

  span {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-small-size);
    line-height: var(--md-sys-typescale-body-small-line-height);
  }
}

@media (max-width: 720px) {
  .extension-card__toggle {
    width: 100%;
  }

  .extension-action {
    flex-direction: column;
    align-items: stretch;
  }
}
</style>
