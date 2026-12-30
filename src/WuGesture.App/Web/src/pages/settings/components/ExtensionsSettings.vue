<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import ConfirmDialog from '@/components/dialog/ConfirmDialog.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import ExtensionDetailDialog from './extensions/ExtensionDetailDialog.vue'
import ExtensionLibraryList from './extensions/ExtensionLibraryList.vue'
import InstalledExtensionsList from './extensions/InstalledExtensionsList.vue'
import {
  findCatalogEntry,
  getExtensionDirectory,
  getExtensionLibraryEntries,
  isExtensionInstalled,
  type ExtensionActionResultView,
  type ExtensionCatalogEntry,
  type ExtensionOperationResultView,
  type ExtensionSnapshot
} from '@/utils/extensions'
import type {
  PendingExtensionAction,
  PendingExtensionOperation,
  PendingExtensionToggle
} from '@/gestureEditor/modules/useGestureExtensions'
import {
  createExtensionUninstallConfirm,
  createExtensionRowActions,
  createExtensionsToolbarActions,
  getUninstallButtonState,
  normalizeExtensionSettingsTab,
  resolveExtensionSettingsDetail,
  type ExtensionSettingsTab
} from './extensionsSettingsModel'

interface ExtensionSettingsDraft {
  extensions: {
    hideTaskbarOnLaunch: boolean
  }
}

const props = withDefaults(
  defineProps<{
    draft?: ExtensionSettingsDraft
    extensions?: ExtensionSnapshot[]
    extensionsDirectory?: string
    extensionsLoaded?: boolean
    pendingAction?: PendingExtensionAction | null
    pendingToggle?: PendingExtensionToggle | null
    actionResult?: ExtensionActionResultView | null
    catalog?: ExtensionCatalogEntry[]
    catalogLoaded?: boolean
    catalogError?: string | null
    catalogLoading?: boolean
    pendingOperation?: PendingExtensionOperation | null
    pendingReload?: boolean
    operationResult?: ExtensionOperationResultView | null
    /** 可选：初始打开的标签页（默认已安装），用于调试与测试渲染扩展库列表。 */
    initialTab?: ExtensionSettingsTab
    /** 可选：初始选中的扩展 id（已安装或扩展库条目），用于调试与测试渲染详情页。 */
    initialSelectedId?: string | null
    /** 可选：初始展开卸载确认区（配合 initialSelectedId），用于测试确认区渲染。 */
    initialUninstallConfirm?: boolean
  }>(),
  {
    draft: () => ({ extensions: { hideTaskbarOnLaunch: false } }),
    extensions: () => [],
    extensionsDirectory: '',
    extensionsLoaded: false,
    pendingAction: null,
    pendingToggle: null,
    actionResult: null,
    catalog: () => [],
    catalogLoaded: false,
    catalogError: null,
    catalogLoading: false,
    pendingOperation: null,
    pendingReload: false,
    operationResult: null,
    initialTab: 'installed',
    initialSelectedId: null,
    initialUninstallConfirm: false
  }
)

const emit = defineEmits<{
  reload: []
  /** 不传 extensionId 时打开整体扩展目录；传入时打开该扩展自己的目录。 */
  'open-folder': [extensionId?: string]
  toggle: [extensionId: string, enabled: boolean]
  invoke: [extensionId: string, actionId: string]
  'dismiss-result': []
  'request-catalog': []
  install: [extensionId: string]
  uninstall: [extensionId: string]
  update: [extensionId: string]
  'dismiss-operation-result': []
  'queue-persist': []
  'flush-persist': []
}>()

// 两级结构：列表页（已安装 / 扩展库）与详情页共用同一份本地视图状态；SSR 初始渲染始终是列表页（除非显式传入 initialSelectedId）。
const activeTab = ref<ExtensionSettingsTab>(normalizeExtensionSettingsTab(props.initialTab))
const initialSelected = String(props.initialSelectedId ?? '').trim()
const selectedId = ref<string | null>(initialSelected || null)

const installedExtensions = computed<ExtensionSnapshot[]>(() => props.extensions ?? [])
const extensionsDirectory = computed(() => String(props.extensionsDirectory ?? '').trim())
const catalogEntries = computed<ExtensionCatalogEntry[]>(() => props.catalog ?? [])
const libraryEntries = computed<ExtensionCatalogEntry[]>(() => getExtensionLibraryEntries(catalogEntries.value))
const installedCount = computed(() => installedExtensions.value.length)
const libraryCount = computed(() => libraryEntries.value.length)
// 重载结果只在全局提示弹窗中展示，不再渲染扩展页内的结果横幅；其它操作保留页内提示。
const visibleOperationResult = computed<ExtensionOperationResultView | null>(() => {
  const result = props.operationResult
  return result && result.operation !== 'reload' ? result : null
})

const detail = computed(() =>
  resolveExtensionSettingsDetail(selectedId.value, installedExtensions.value, catalogEntries.value)
)
const detailExtension = computed<ExtensionSnapshot | null>(() =>
  detail.value?.kind === 'installed' ? detail.value.extension : null
)
const detailCatalogEntry = computed<ExtensionCatalogEntry | null>(() =>
  detail.value?.kind === 'catalog' ? detail.value.entry : null
)
const detailDirectory = computed(() => getExtensionDirectory(detailExtension.value, extensionsDirectory.value))
const detailHomepage = computed<string | null>(() => {
  const raw = detailExtension.value
    ? findCatalogEntry(catalogEntries.value, detailExtension.value.id)?.homepage
    : detailCatalogEntry.value?.homepage
  const text = String(raw ?? '').trim()
  return text || null
})

const uninstallButton = computed(() => getUninstallButtonState(props.pendingOperation, detailExtension.value?.id ?? ''))
const uninstallConfirm = createExtensionUninstallConfirm({
  initialConfirmId: props.initialUninstallConfirm && initialSelected ? initialSelected : null,
  getExtension: () => detailExtension.value,
  isPendingOperation: () => Boolean(props.pendingOperation),
  isPendingUninstall: () => uninstallButton.value.pending,
  emitUninstall: extensionId => emit('uninstall', extensionId)
})
const uninstallConfirmOpen = uninstallConfirm.open
const uninstallConfirmMessage = uninstallConfirm.message
const uninstallConfirmText = computed(() => (uninstallButton.value.pending ? '卸载中…' : '确认卸载'))
const toolbarActions = createExtensionsToolbarActions({
  hasDirectory: () => Boolean(extensionsDirectory.value),
  isReloading: () => Boolean(props.pendingReload),
  emitReload: () => emit('reload'),
  emitOpenFolder: () => emit('open-folder')
})
const rowActions = createExtensionRowActions({
  openDetail: extensionId => openDetail(extensionId),
  requestInstall: entry => requestInstall(entry),
  requestUpdate: extensionId => requestUpdate(extensionId)
})

// 选中项从列表消失（例如卸载成功）时自动回到列表；已安装项被卸载后即使索引里还有同 id 条目也回到列表。
watch(detail, (current, previous) => {
  if (!current || (previous?.kind === 'installed' && current.kind === 'catalog')) {
    closeDetail()
  } else if (previous && current && previous.kind !== current.kind) {
    uninstallConfirm.reset()
  }
})

watch(selectedId, () => {
  uninstallConfirm.reset()
})

function openDetail(extensionId: string) {
  const target = String(extensionId ?? '').trim()
  if (!target) {
    return
  }

  selectedId.value = target
  uninstallConfirm.reset()
}

function closeDetail() {
  selectedId.value = null
  uninstallConfirm.reset()
}

function selectTab(tab: ExtensionSettingsTab) {
  activeTab.value = normalizeExtensionSettingsTab(tab)
  closeDetail()
}

function requestCatalog() {
  emit('request-catalog')
}

function openDetailFolder() {
  if (!detailDirectory.value || !detailExtension.value) {
    return
  }

  emit('open-folder', detailExtension.value.id)
}

function isEntryInstalled(entry: ExtensionCatalogEntry) {
  return isExtensionInstalled(installedExtensions.value, entry.id)
}

function requestInstall(entry: ExtensionCatalogEntry) {
  if (props.pendingOperation || isEntryInstalled(entry)) {
    return
  }

  emit('install', entry.id)
}

function requestUpdate(extensionId: string) {
  if (props.pendingOperation) {
    return
  }

  const target = String(extensionId ?? '').trim()
  if (!target) {
    return
  }

  emit('update', target)
}

function handleToggle(extensionId: string, enabled: boolean) {
  emit('toggle', extensionId, enabled)
}

function handleInvoke(extensionId: string, actionId: string) {
  emit('invoke', extensionId, actionId)
}

function handleHideTaskbarOnLaunchChange() {
  emit('queue-persist')
  emit('flush-persist')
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
      <div class="extensions-toolbar__settings">
        <ToggleCheckbox
          v-model="props.draft.extensions.hideTaskbarOnLaunch"
          label="启动时隐藏任务栏"
          note="需要安装并启用任务栏控制扩展；未安装或被禁用时跳过并记录日志。仅在应用启动时执行一次，下次启动生效。"
          data-extension-hide-taskbar-on-launch
          @change="handleHideTaskbarOnLaunchChange"
        />
      </div>

      <div class="extensions-toolbar">
        <div class="extensions-toolbar__directory">
          <span class="extensions-toolbar__directory-label">扩展目录</span>
          <button
            v-if="extensionsDirectory"
            type="button"
            class="extensions-toolbar__path extensions-path"
            :title="extensionsDirectory"
            data-extension-open-folder
            @click="toolbarActions.openFolder"
          >
            {{ extensionsDirectory }}
          </button>
          <span
            v-else
            class="extensions-toolbar__path extensions-toolbar__path--missing"
          >
            浏览器预览中不可用
          </span>
        </div>
        <div class="extensions-toolbar__actions">
          <AppButton
            variant="outlined"
            data-extension-reload
            :disabled="Boolean(props.pendingReload)"
            :aria-busy="props.pendingReload ? 'true' : undefined"
            @click="toolbarActions.reload"
          >
            <template #leading>
              <AppIcon name="refresh-cw" />
            </template>
            {{ props.pendingReload ? '重载中…' : '重载' }}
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

      <div
        v-if="visibleOperationResult"
        class="extensions-result"
        :class="visibleOperationResult.success ? 'extensions-result--success' : 'extensions-result--error'"
        :role="visibleOperationResult.success ? 'status' : 'alert'"
        :data-extension-operation-result="visibleOperationResult.success ? 'success' : 'error'"
      >
        <span class="extensions-result__text">{{ visibleOperationResult.message }}</span>
        <AppButton
          variant="text"
          size="sm"
          data-extension-operation-result-dismiss
          @click="emit('dismiss-operation-result')"
        >
          关闭
        </AppButton>
      </div>

      <ExtensionDetailDialog
        :detail="detail"
        :directory="detailDirectory"
        :homepage="detailHomepage"
        :installed="installedExtensions"
        :catalog="catalogEntries"
        :pending-operation="props.pendingOperation"
        :pending-toggle="props.pendingToggle"
        :pending-action="props.pendingAction"
        :request-install="requestInstall"
        :request-update="requestUpdate"
        @close="closeDetail"
        @toggle="handleToggle"
        @invoke="handleInvoke"
        @open-folder="openDetailFolder"
        @uninstall="uninstallConfirm.request"
      />

      <!-- 列表页 -->
      <div
        class="extensions-tabs"
        role="tablist"
        aria-label="已安装与扩展库"
      >
        <button
          type="button"
          role="tab"
          class="extensions-tab"
          :class="{ 'is-active': activeTab === 'installed' }"
          :aria-selected="activeTab === 'installed'"
          data-extension-tab="installed"
          @click="selectTab('installed')"
        >
          已安装 ({{ installedCount }})
        </button>
        <button
          type="button"
          role="tab"
          class="extensions-tab"
          :class="{ 'is-active': activeTab === 'browse' }"
          :aria-selected="activeTab === 'browse'"
          data-extension-tab="browse"
          @click="selectTab('browse')"
        >
          扩展库 ({{ libraryCount }})
        </button>
      </div>

      <InstalledExtensionsList
        v-if="activeTab === 'installed'"
        :extensions="installedExtensions"
        :extensions-loaded="props.extensionsLoaded"
        :extensions-directory="extensionsDirectory"
        :catalog="catalogEntries"
        :pending-operation="props.pendingOperation"
        :row-actions="rowActions"
      />

      <ExtensionLibraryList
        v-else
        :entries="libraryEntries"
        :installed-extensions="installedExtensions"
        :catalog-loaded="props.catalogLoaded"
        :catalog-error="props.catalogError"
        :catalog-loading="props.catalogLoading"
        :pending-operation="props.pendingOperation"
        :row-actions="rowActions"
        @request-catalog="requestCatalog"
      />
    </SettingsSectionCard>

    <ConfirmDialog
      :open="uninstallConfirmOpen"
      title="卸载扩展"
      :message="uninstallConfirmMessage"
      :confirm-text="uninstallConfirmText"
      cancel-text="取消"
      tone="danger"
      :confirm-disabled="uninstallButton.disabled"
      data-extension-uninstall-confirm
      @close="uninstallConfirm.cancel"
      @confirm="uninstallConfirm.confirm"
    />
  </div>
</template>

<style scoped lang="scss">
@use './extensions/extensionCards' as *;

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

.extensions-toolbar__settings {
  padding-bottom: var(--md-sys-spacing-sm);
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

.extensions-path {
  @include extension-path;
}

.extensions-toolbar__path {
  overflow: visible;
  overflow-wrap: anywhere;
  color: var(--md-sys-color-on-surface);
  font-family: 'Cascadia Mono', Consolas, monospace;
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  text-overflow: clip;
  white-space: normal;

  &.extensions-path {
    color: var(--wg-row-link-color, var(--md-sys-color-primary));
  }
}

.extensions-toolbar__path--missing {
  color: var(--md-sys-color-on-surface-variant);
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

.extensions-tabs {
  display: inline-flex;
  align-self: flex-start;
  padding: 2px;
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-surface-container-highest);
}

.extensions-tab {
  min-height: var(--wg-control-height-sm);
  padding: 0 var(--md-sys-spacing-lg);
  border: 0;
  border-radius: var(--md-sys-shape-corner-full);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  font-family: inherit;
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &.is-active {
    background: var(--md-sys-color-secondary-container);
    color: var(--md-sys-color-on-secondary-container);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset);
  }
}
</style>
