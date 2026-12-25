<script setup lang="ts">
import { computed } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import type {
  PendingExtensionAction,
  PendingExtensionOperation,
  PendingExtensionToggle
} from '@/gestureEditor/modules/useGestureExtensions'
import {
  findCatalogEntry,
  getExtensionDisplayName,
  getExtensionLibraryBadge,
  getExtensionStatusBadge,
  getExtensionUnavailableReason,
  isExtensionActionAvailable,
  isExtensionUpdateAvailable,
  type ExtensionCatalogEntry,
  type ExtensionSnapshot
} from '@/utils/extensions'
import {
  getInstallButtonState,
  getUninstallButtonState,
  getUpdateButtonState,
  type ExtensionSettingsDetail
} from '../extensionsSettingsModel'

const props = defineProps<{
  detail: ExtensionSettingsDetail | null
  directory: string
  homepage: string | null
  installed: ExtensionSnapshot[]
  catalog: ExtensionCatalogEntry[]
  pendingOperation: PendingExtensionOperation | null
  pendingToggle: PendingExtensionToggle | null
  pendingAction: PendingExtensionAction | null
  requestInstall: (entry: ExtensionCatalogEntry) => void
  requestUpdate: (extensionId: string) => void
}>()

const emit = defineEmits<{
  close: []
  toggle: [extensionId: string, enabled: boolean]
  invoke: [extensionId: string, actionId: string]
  'open-folder': []
  uninstall: [extension: ExtensionSnapshot]
}>()

const detailExtension = computed<ExtensionSnapshot | null>(() =>
  props.detail?.kind === 'installed' ? props.detail.extension : null
)
const detailCatalogEntry = computed<ExtensionCatalogEntry | null>(() =>
  props.detail?.kind === 'catalog' ? props.detail.entry : null
)
const uninstallButton = computed(() => getUninstallButtonState(props.pendingOperation, detailExtension.value?.id ?? ''))

function isAvailable(extension: ExtensionSnapshot) {
  return isExtensionActionAvailable(extension)
}

function statusBadge(extension: ExtensionSnapshot) {
  const entry = findCatalogEntry(props.catalog, extension.id)
  return getExtensionStatusBadge(extension, isExtensionUpdateAvailable(extension, entry))
}

function isExtensionUpdatable(extension: ExtensionSnapshot) {
  return isExtensionUpdateAvailable(extension, findCatalogEntry(props.catalog, extension.id))
}

function versionLabel(item: { version?: string } | null | undefined) {
  const version = String(item?.version ?? '').trim()
  return version ? `v${version}` : '未知版本'
}

function openDetailFolder() {
  if (!props.directory || !detailExtension.value) {
    return
  }

  emit('open-folder')
}

function installDisabled(extensionId: string) {
  return getInstallButtonState(props.pendingOperation, extensionId).disabled
}

function installLabel(extensionId: string) {
  return getInstallButtonState(props.pendingOperation, extensionId).label
}

function updateDisabled(extensionId: string) {
  return getUpdateButtonState(props.pendingOperation, extensionId).disabled
}

function updateLabel(extensionId: string) {
  return getUpdateButtonState(props.pendingOperation, extensionId).label
}

function libraryBadge(entry: ExtensionCatalogEntry) {
  return getExtensionLibraryBadge(entry, props.installed)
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
  <BaseDialog
    :open="Boolean(detail)"
    title="扩展详情"
    title-id="extension-detail-title"
    :show-close="true"
    :show-actions="false"
    panel-class="extension-detail-dialog"
    @close="emit('close')"
  >
    <div
      v-if="detail"
      class="extension-detail"
      :data-extension-detail-view="detail.kind"
    >
      <!-- 已安装扩展详情 -->
      <template v-if="detailExtension">
        <header class="extension-detail__head">
          <div class="extension-card__title">
            <h4>{{ getExtensionDisplayName(detailExtension) }}</h4>
            <span class="extension-card__version">{{ versionLabel(detailExtension) }}</span>
            <span
              class="extension-card__status"
              :class="`extension-card__status--${statusBadge(detailExtension).tone}`"
              data-extension-status-badge
              >{{ statusBadge(detailExtension).label }}</span
            >
          </div>
          <div class="extension-card__toggle">
            <ToggleCheckbox
              :model-value="displayEnabled(detailExtension)"
              label="启用"
              :note="togglePending(detailExtension) ? '正在切换…' : ''"
              :disabled="Boolean(props.pendingToggle)"
              @change="handleToggle(detailExtension, $event)"
            />
          </div>
        </header>

        <ul
          v-if="detailExtension.keywords.length"
          class="extension-keywords"
          data-extension-keywords
        >
          <li
            v-for="keyword in detailExtension.keywords"
            :key="keyword"
            class="extension-keyword"
            data-extension-keyword
          >
            {{ keyword }}
          </li>
        </ul>

        <p class="extension-card__meta">
          <span>作者：{{ detailExtension.author || '未声明' }}</span>
          <span>许可：{{ detailExtension.license || '未声明' }}</span>
          <span>标识：{{ detailExtension.id }}</span>
          <span
            v-if="homepage"
            data-extension-homepage
            >主页：{{ homepage }}</span
          >
        </p>

        <p
          v-if="detailExtension.description"
          class="extension-card__description"
          data-extension-description
        >
          {{ detailExtension.description }}
        </p>

        <p
          v-if="detailExtension.error"
          class="extension-card__error"
          role="alert"
        >
          {{ detailExtension.error }}
        </p>

        <p
          v-if="!isAvailable(detailExtension)"
          class="extension-card__reason"
          data-extension-reason
        >
          {{ getExtensionUnavailableReason(detailExtension) }}
        </p>

        <section class="extension-card__actions">
          <h5 class="extension-card__actions-title">动作</h5>
          <p
            v-if="detailExtension.actions.length === 0"
            class="extension-card__actions-empty"
          >
            该扩展未提供动作。
          </p>
          <div
            v-else
            class="extension-action-list"
          >
            <div
              v-for="action in detailExtension.actions"
              :key="`${detailExtension.id}:${action.id}`"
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
                class="extension-action__button"
                data-extension-execute
                :disabled="executeDisabled(detailExtension, action.id)"
                :title="executeTitle(detailExtension, action)"
                @click="handleInvoke(detailExtension, action.id)"
              >
                {{ isActionPending(detailExtension.id, action.id) ? '执行中…' : '执行' }}
              </AppButton>
            </div>
          </div>
        </section>

        <footer class="extension-detail__footer">
          <div class="extension-detail__directory">
            <span class="extension-detail__directory-label">扩展目录</span>
            <button
              v-if="directory"
              type="button"
              class="extensions-path extension-detail__path"
              :title="directory"
              data-extension-detail-open-folder
              data-extension-open-folder
              @click="openDetailFolder"
            >
              {{ directory }}
            </button>
            <span
              v-else
              class="extension-detail__path extension-detail__path--missing"
            >
              浏览器预览中不可用
            </span>
          </div>
          <div class="extension-detail__footer-actions">
            <AppButton
              v-if="isExtensionUpdatable(detailExtension)"
              variant="tonal"
              data-extension-update
              :disabled="updateDisabled(detailExtension.id)"
              @click="requestUpdate(detailExtension.id)"
            >
              <template #leading>
                <AppIcon name="refresh-cw" />
              </template>
              {{ updateLabel(detailExtension.id) }}
            </AppButton>
            <AppButton
              variant="danger"
              data-extension-uninstall
              :disabled="uninstallButton.disabled"
              @click="emit('uninstall', detailExtension)"
            >
              {{ uninstallButton.label }}
            </AppButton>
          </div>
        </footer>
      </template>

      <!-- 扩展库条目详情（尚未安装） -->
      <template v-else-if="detailCatalogEntry">
        <header class="extension-detail__head">
          <div class="extension-card__title">
            <h4>{{ detailCatalogEntry.name || detailCatalogEntry.id }}</h4>
            <span class="extension-card__version">{{ versionLabel(detailCatalogEntry) }}</span>
          </div>
        </header>

        <ul
          v-if="detailCatalogEntry.keywords.length"
          class="extension-keywords"
          data-extension-keywords
        >
          <li
            v-for="keyword in detailCatalogEntry.keywords"
            :key="keyword"
            class="extension-keyword"
            data-extension-keyword
          >
            {{ keyword }}
          </li>
        </ul>

        <p class="extension-card__meta">
          <span>作者：{{ detailCatalogEntry.author || '未声明' }}</span>
          <span>许可：{{ detailCatalogEntry.license || '未声明' }}</span>
          <span>标识：{{ detailCatalogEntry.id }}</span>
          <span
            v-if="homepage"
            data-extension-homepage
            >主页：{{ homepage }}</span
          >
        </p>

        <p
          v-if="detailCatalogEntry.description"
          class="extension-card__description"
          data-extension-description
        >
          {{ detailCatalogEntry.description }}
        </p>

        <footer class="extension-detail__footer extension-detail__footer--end">
          <template v-if="libraryBadge(detailCatalogEntry)">
            <span
              class="extension-card__installed"
              :class="{ 'extension-card__installed--update': libraryBadge(detailCatalogEntry)?.tone === 'update' }"
              :data-extension-library-badge="libraryBadge(detailCatalogEntry)?.tone"
            >
              <AppIcon
                :name="libraryBadge(detailCatalogEntry)?.tone === 'update' ? 'refresh-cw' : 'check'"
                class="extension-card__installed-icon"
              />
              {{ libraryBadge(detailCatalogEntry)?.label }}
            </span>
            <AppButton
              v-if="libraryBadge(detailCatalogEntry)?.tone === 'update'"
              variant="tonal"
              data-extension-update
              :disabled="updateDisabled(detailCatalogEntry.id)"
              @click="requestUpdate(detailCatalogEntry.id)"
            >
              <template #leading>
                <AppIcon name="refresh-cw" />
              </template>
              {{ updateLabel(detailCatalogEntry.id) }}
            </AppButton>
          </template>
          <AppButton
            v-else
            variant="filled"
            data-extension-install
            :disabled="installDisabled(detailCatalogEntry.id)"
            @click="requestInstall(detailCatalogEntry)"
          >
            <template #leading>
              <AppIcon name="download" />
            </template>
            {{ installLabel(detailCatalogEntry.id) }}
          </AppButton>
        </footer>
      </template>
    </div>
  </BaseDialog>
</template>

<style scoped lang="scss">
@use './extensionCards' as *;

@include extension-card-typography;
@include extension-keywords;
@include extension-installed-badge;
@include extension-action-list;

:deep(.extension-detail-dialog) {
  width: min(680px, calc(100vw - 36px));
}

.extension-detail {
  display: grid;
  min-width: 0;
  gap: var(--md-sys-spacing-sm);
}

.extension-detail__head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
}

.extension-detail__footer {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
  padding-top: var(--md-sys-spacing-md);
  border-top: 1px solid var(--md-sys-color-outline-variant);
}

.extension-detail__footer--end {
  justify-content: flex-end;
}

.extension-detail__directory {
  display: grid;
  flex: 1 1 240px;
  min-width: 0;
  gap: 2px;
}

.extension-detail__directory-label {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-medium-size);
  line-height: var(--md-sys-typescale-label-medium-line-height);
}

.extension-detail__path {
  overflow: visible;
  overflow-wrap: anywhere;
  color: var(--wg-row-link-color, var(--md-sys-color-primary));
  font-family: 'Cascadia Mono', Consolas, monospace;
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  text-overflow: clip;
  white-space: normal;
}

.extension-detail__path--missing {
  color: var(--md-sys-color-on-surface-variant);
}

.extension-detail__footer-actions {
  display: flex;
  flex: 0 0 auto;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
}

.extension-card__toggle {
  min-width: 172px;
}

@media (max-width: 720px) {
  .extension-card__toggle {
    width: 100%;
  }

  .extension-action {
    flex-direction: column;
    align-items: stretch;
  }

  .extension-action__button {
    align-self: flex-end;
  }

  .extension-detail__footer,
  .extension-detail__footer--end {
    justify-content: stretch;
  }

  .extension-detail__footer-actions {
    justify-content: flex-end;
  }
}
</style>
