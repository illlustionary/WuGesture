<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import ConfirmDialog from '@/components/dialog/ConfirmDialog.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import {
  findCatalogEntry,
  findExtension,
  getExtensionDirectory,
  getExtensionDisplayName,
  getExtensionLibraryBadge,
  getExtensionLibraryEntries,
  getExtensionLibraryListBadge,
  getExtensionLibraryListVersionLabel,
  getExtensionStatusBadge,
  getExtensionUnavailableReason,
  getVisibleExtensionKeywords,
  isExtensionActionAvailable,
  isExtensionInstalled,
  isExtensionUpdateAvailable,
  type ExtensionActionResultView,
  type ExtensionCatalogEntry,
  type ExtensionOperationResultView,
  type ExtensionSnapshot
} from '@/utils/extensions'
import type { PendingExtensionOperation } from '@/gestureEditor/modules/useGestureExtensions'
import {
  createExtensionUninstallConfirm,
  createExtensionRowActions,
  createExtensionsToolbarActions,
  getInstallButtonState,
  getUninstallButtonState,
  getUpdateButtonState,
  normalizeExtensionSettingsTab,
  resolveExtensionSettingsDetail,
  type ExtensionSettingsTab
} from './extensionsSettingsModel'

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

const showLibraryList = computed(() => libraryCount.value > 0)
const showCatalogError = computed(() => !showLibraryList.value && Boolean(props.catalogError))
const showCatalogLoading = computed(
  () => !showLibraryList.value && !showCatalogError.value && (Boolean(props.catalogLoading) || !props.catalogLoaded)
)
const showCatalogEmpty = computed(() => !showLibraryList.value && !showCatalogError.value && !showCatalogLoading.value)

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

const emptyDescription = computed(() => {
  const directory = extensionsDirectory.value
  if (!directory) {
    return '浏览器预览中无法读取扩展目录，请在 WuGesture 桌面应用中管理扩展。'
  }

  return `将扩展文件夹放入 ${directory} 后点击「重载」即可生效。`
})

function isAvailable(extension: ExtensionSnapshot) {
  return isExtensionActionAvailable(extension)
}

function statusBadge(extension: ExtensionSnapshot) {
  const entry = findCatalogEntry(catalogEntries.value, extension.id)
  return getExtensionStatusBadge(extension, isExtensionUpdateAvailable(extension, entry))
}

function isExtensionUpdatable(extension: ExtensionSnapshot) {
  return isExtensionUpdateAvailable(extension, findCatalogEntry(catalogEntries.value, extension.id))
}

function versionLabel(item: { version?: string } | null | undefined) {
  const version = String(item?.version ?? '').trim()
  return version ? `v${version}` : '未知版本'
}

function listKeywords(keywords: readonly string[] | null | undefined) {
  return getVisibleExtensionKeywords(keywords)
}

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

function installDisabled(extensionId: string) {
  return getInstallButtonState(props.pendingOperation, extensionId).disabled
}

function installLabel(extensionId: string) {
  return getInstallButtonState(props.pendingOperation, extensionId).label
}

function isEntryInstalled(entry: ExtensionCatalogEntry) {
  return isExtensionInstalled(installedExtensions.value, entry.id)
}

function libraryBadge(entry: ExtensionCatalogEntry) {
  return getExtensionLibraryBadge(entry, installedExtensions.value)
}

function libraryListBadge(entry: ExtensionCatalogEntry) {
  return getExtensionLibraryListBadge(entry, installedExtensions.value)
}

function libraryVersionLabel(entry: ExtensionCatalogEntry) {
  return getExtensionLibraryListVersionLabel(entry, installedExtensions.value)
}

function isEntryUpdatable(entry: ExtensionCatalogEntry) {
  return libraryBadge(entry)?.tone === 'update'
}

function requestInstall(entry: ExtensionCatalogEntry) {
  if (props.pendingOperation || isEntryInstalled(entry)) {
    return
  }

  emit('install', entry.id)
}

function updateDisabled(extensionId: string) {
  return getUpdateButtonState(props.pendingOperation, extensionId).disabled
}

function updateLabel(extensionId: string) {
  return getUpdateButtonState(props.pendingOperation, extensionId).label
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

      <!-- 详情弹窗 -->
      <BaseDialog
        :open="Boolean(detail)"
        title="扩展详情"
        title-id="extension-detail-title"
        :show-close="true"
        :show-actions="false"
        panel-class="extension-detail-dialog"
        @close="closeDetail"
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
                v-if="detailHomepage"
                data-extension-homepage
                >主页：{{ detailHomepage }}</span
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
                  v-if="detailDirectory"
                  type="button"
                  class="extensions-path extension-detail__path"
                  :title="detailDirectory"
                  data-extension-detail-open-folder
                  data-extension-open-folder
                  @click="openDetailFolder"
                >
                  {{ detailDirectory }}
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
                  @click="uninstallConfirm.request(detailExtension)"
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
                v-if="detailHomepage"
                data-extension-homepage
                >主页：{{ detailHomepage }}</span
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

      <!-- 已安装列表 -->
      <template v-if="activeTab === 'installed'">
        <EmptyState
          v-if="installedExtensions.length === 0"
          variant="compact"
          class="extensions-empty"
          :title="props.extensionsLoaded ? '尚未安装扩展' : '正在读取扩展…'"
          :description="props.extensionsLoaded ? emptyDescription : ''"
        />

        <div
          v-else
          class="extensions-list"
          data-extension-list="installed"
          aria-label="已安装扩展"
        >
          <article
            v-for="extension in installedExtensions"
            :key="extension.id"
            class="extension-card extension-card--interactive"
            :class="{ 'is-unavailable': !isAvailable(extension) }"
            :data-extension-id="extension.id"
            :data-extension-status="extension.status"
            role="button"
            tabindex="0"
            :aria-label="`查看扩展详情：${getExtensionDisplayName(extension)}`"
            @click="rowActions.rowClick(extension.id)"
            @keydown="rowActions.rowKeydown($event, extension.id)"
          >
            <div class="extension-card__row">
              <div class="extension-card__main">
                <div class="extension-card__title">
                  <h4>{{ getExtensionDisplayName(extension) }}</h4>
                  <span class="extension-card__version">{{ versionLabel(extension) }}</span>
                  <span
                    class="extension-card__status"
                    :class="`extension-card__status--${statusBadge(extension).tone}`"
                    data-extension-status-badge
                    >{{ statusBadge(extension).label }}</span
                  >
                </div>
                <ul
                  v-if="extension.keywords.length"
                  class="extension-keywords"
                >
                  <li
                    v-for="keyword in listKeywords(extension.keywords)"
                    :key="keyword"
                    class="extension-keyword"
                    data-extension-keyword
                  >
                    {{ keyword }}
                  </li>
                </ul>
              </div>
              <div class="extension-card__controls">
                <AppButton
                  v-if="isExtensionUpdatable(extension)"
                  variant="tonal"
                  size="sm"
                  data-extension-update
                  :disabled="updateDisabled(extension.id)"
                  @click.stop="rowActions.updateClick($event, extension.id)"
                >
                  <template #leading>
                    <AppIcon name="refresh-cw" />
                  </template>
                  {{ updateLabel(extension.id) }}
                </AppButton>
              </div>
            </div>
          </article>
        </div>
      </template>

      <!-- 扩展库列表（索引中的全部条目，已安装项显示已安装状态） -->
      <div
        v-else
        class="extensions-library"
      >
        <div class="extensions-library__head">
          <p class="extensions-library__hint">
            {{ props.catalogLoading ? '正在刷新扩展索引…' : '从扩展库安装新扩展；安装前请确认来源可信。' }}
          </p>
          <AppButton
            variant="outlined"
            size="sm"
            data-extension-catalog-refresh
            :disabled="Boolean(props.catalogLoading)"
            @click="requestCatalog"
          >
            <template #leading>
              <AppIcon name="refresh-cw" />
            </template>
            刷新索引
          </AppButton>
        </div>

        <p
          v-if="props.catalogError && showLibraryList"
          class="extensions-library__error"
          role="alert"
          data-extension-catalog-error
        >
          {{ props.catalogError }}
        </p>

        <div
          v-if="showLibraryList"
          class="extensions-list"
          data-extension-list="browse"
          aria-label="扩展库"
        >
          <article
            v-for="entry in libraryEntries"
            :key="entry.id"
            class="extension-card extension-card--catalog extension-card--interactive"
            :class="{ 'is-installed': isEntryInstalled(entry) }"
            :data-extension-id="entry.id"
            :data-extension-library-state="isEntryInstalled(entry) ? 'installed' : undefined"
            data-extension-catalog-entry
            role="button"
            tabindex="0"
            :aria-label="`查看扩展详情：${entry.name || entry.id}`"
            @click="rowActions.rowClick(entry.id)"
            @keydown="rowActions.rowKeydown($event, entry.id)"
          >
            <div class="extension-card__row">
              <div class="extension-card__main">
                <div class="extension-card__title">
                  <h4>{{ entry.name || entry.id }}</h4>
                  <span class="extension-card__version">{{ libraryVersionLabel(entry) }}</span>
                </div>
                <ul
                  v-if="entry.keywords.length"
                  class="extension-keywords"
                >
                  <li
                    v-for="keyword in listKeywords(entry.keywords)"
                    :key="keyword"
                    class="extension-keyword"
                    data-extension-keyword
                  >
                    {{ keyword }}
                  </li>
                </ul>
              </div>
              <div class="extension-card__controls">
                <template v-if="isEntryInstalled(entry)">
                  <span
                    v-if="libraryListBadge(entry)"
                    class="extension-card__installed"
                    :data-extension-library-badge="libraryListBadge(entry)?.tone"
                  >
                    <AppIcon
                      name="check"
                      class="extension-card__installed-icon"
                    />
                    {{ libraryListBadge(entry)?.label }}
                  </span>
                  <AppButton
                    v-if="isEntryUpdatable(entry)"
                    variant="tonal"
                    size="sm"
                    data-extension-update
                    :disabled="updateDisabled(entry.id)"
                    @click.stop="rowActions.updateClick($event, entry.id)"
                  >
                    <template #leading>
                      <AppIcon name="refresh-cw" />
                    </template>
                    {{ updateLabel(entry.id) }}
                  </AppButton>
                </template>
                <AppButton
                  v-else
                  variant="filled"
                  size="sm"
                  data-extension-install
                  :disabled="installDisabled(entry.id)"
                  @click.stop="rowActions.installClick($event, entry)"
                >
                  <template #leading>
                    <AppIcon name="download" />
                  </template>
                  {{ installLabel(entry.id) }}
                </AppButton>
              </div>
            </div>
          </article>
        </div>

        <EmptyState
          v-else-if="showCatalogError"
          variant="compact"
          class="extensions-empty"
          title="无法获取扩展索引"
          :description="String(props.catalogError ?? '')"
        >
          <template #action>
            <AppButton
              variant="outlined"
              size="sm"
              data-extension-catalog-retry
              @click="requestCatalog"
            >
              刷新索引
            </AppButton>
          </template>
        </EmptyState>

        <EmptyState
          v-else-if="showCatalogLoading"
          variant="compact"
          class="extensions-empty"
          title="正在获取扩展索引…"
        />

        <EmptyState
          v-else-if="showCatalogEmpty"
          variant="compact"
          class="extensions-empty"
          title="扩展库暂无条目"
        />
      </div>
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

.extensions-path {
  min-width: 0;
  max-width: 100%;
  overflow: hidden;
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--wg-row-link-color, var(--md-sys-color-primary));
  font: inherit;
  text-align: left;
  text-overflow: ellipsis;
  white-space: nowrap;

  &:where(button) {
    cursor: pointer;

    &:hover {
      text-decoration: underline;
    }

    &:focus-visible {
      outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
      outline-offset: var(--wg-focus-ring-offset);
    }
  }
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

.extensions-list {
  display: grid;
  gap: var(--md-sys-spacing-md);
}

.extension-card {
  display: grid;
  gap: var(--md-sys-spacing-sm);
  padding: var(--md-sys-spacing-md) var(--md-sys-spacing-lg);
  border-radius: var(--md-sys-shape-corner-medium);
  background: var(--md-sys-color-surface-container);
}

.extension-card--interactive {
  cursor: pointer;
  transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: var(--wg-list-row-hover-surface, var(--md-sys-color-surface-container-high));
  }

  &:active {
    background: var(--wg-list-row-focus-surface, var(--md-sys-color-surface-container-high));
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset);
  }
}

.extension-card.is-unavailable {
  background: var(--md-sys-color-surface-container-low);

  &.extension-card--interactive:hover {
    background: var(--wg-list-row-hover-surface, var(--md-sys-color-surface-container-high));
  }
}

.extension-card__installed {
  display: inline-flex;
  flex: 0 0 auto;
  align-items: center;
  gap: var(--md-sys-spacing-xs);
  min-height: var(--wg-button-height-sm);
  padding: 0 var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-success-container);
  color: var(--md-sys-color-on-success-container);
  font-size: var(--md-sys-typescale-label-medium-size);
  line-height: var(--md-sys-typescale-label-medium-line-height);
  font-weight: var(--md-sys-typescale-label-medium-weight);
  white-space: nowrap;

  &--update {
    background: var(--md-sys-color-tertiary-container);
    color: var(--md-sys-color-on-tertiary-container);
  }
}

.extension-card__installed-icon {
  flex: 0 0 auto;
  width: var(--wg-icon-size-sm);
  height: var(--wg-icon-size-sm);
}

.extension-card__row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
}

.extension-card__main {
  display: grid;
  gap: var(--md-sys-spacing-xs);
  min-width: 0;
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

  &--update {
    background: var(--md-sys-color-tertiary-container);
    color: var(--md-sys-color-on-tertiary-container);
  }
}

.extension-keywords {
  display: flex;
  flex-wrap: wrap;
  gap: var(--md-sys-spacing-xs);
  margin: 0;
  padding: 0;
  list-style: none;
}

.extension-keyword {
  display: inline-flex;
  align-items: center;
  min-height: var(--md-sys-size-chip);
  padding: 0 var(--md-sys-spacing-sm);
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-surface-container-highest);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
}

.extension-card__controls {
  display: flex;
  flex: 0 0 auto;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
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
  flex: 1 1 auto;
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

.extension-action__button {
  flex: 0 0 auto;
  min-width: var(--wg-button-min-width-sm);
}

.extensions-library {
  display: grid;
  gap: var(--md-sys-spacing-md);
}

.extensions-library__head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
}

.extensions-library__hint {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extensions-library__error {
  margin: 0;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-error-container);
  color: var(--md-sys-color-on-error-container);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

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

@media (max-width: 720px) {
  .extension-card__toggle {
    width: 100%;
  }

  .extension-card__controls {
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
