<script setup lang="ts">
import { computed } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import type { PendingExtensionOperation } from '@/gestureEditor/modules/useGestureExtensions'
import {
  getExtensionLibraryBadge,
  getExtensionLibraryListBadge,
  getExtensionLibraryListVersionLabel,
  getVisibleExtensionKeywords,
  isExtensionInstalled,
  type ExtensionCatalogEntry,
  type ExtensionSnapshot
} from '@/utils/extensions'
import { getInstallButtonState, getUpdateButtonState, type ExtensionRowActions } from '../extensionsSettingsModel'

const props = defineProps<{
  entries: ExtensionCatalogEntry[]
  installedExtensions: ExtensionSnapshot[]
  catalogLoaded: boolean
  catalogError: string | null
  catalogLoading: boolean
  pendingOperation: PendingExtensionOperation | null
  rowActions: ExtensionRowActions
}>()

const emit = defineEmits<{
  'request-catalog': []
}>()

const showLibraryList = computed(() => props.entries.length > 0)
const showCatalogError = computed(() => !showLibraryList.value && Boolean(props.catalogError))
const showCatalogLoading = computed(
  () => !showLibraryList.value && !showCatalogError.value && (Boolean(props.catalogLoading) || !props.catalogLoaded)
)
const showCatalogEmpty = computed(() => !showLibraryList.value && !showCatalogError.value && !showCatalogLoading.value)

function requestCatalog() {
  emit('request-catalog')
}

function listKeywords(keywords: readonly string[] | null | undefined) {
  return getVisibleExtensionKeywords(keywords)
}

function installDisabled(extensionId: string) {
  return getInstallButtonState(props.pendingOperation, extensionId).disabled
}

function installLabel(extensionId: string) {
  return getInstallButtonState(props.pendingOperation, extensionId).label
}

function isEntryInstalled(entry: ExtensionCatalogEntry) {
  return isExtensionInstalled(props.installedExtensions, entry.id)
}

function libraryBadge(entry: ExtensionCatalogEntry) {
  return getExtensionLibraryBadge(entry, props.installedExtensions)
}

function libraryListBadge(entry: ExtensionCatalogEntry) {
  return getExtensionLibraryListBadge(entry, props.installedExtensions)
}

function libraryVersionLabel(entry: ExtensionCatalogEntry) {
  return getExtensionLibraryListVersionLabel(entry, props.installedExtensions)
}

function isEntryUpdatable(entry: ExtensionCatalogEntry) {
  return libraryBadge(entry)?.tone === 'update'
}

function updateDisabled(extensionId: string) {
  return getUpdateButtonState(props.pendingOperation, extensionId).disabled
}

function updateLabel(extensionId: string) {
  return getUpdateButtonState(props.pendingOperation, extensionId).label
}
</script>

<template>
  <div class="extensions-library">
    <div class="extensions-library__head">
      <p class="extensions-library__hint">
        {{ catalogLoading ? '正在刷新扩展索引…' : '从扩展库安装新扩展；安装前请确认来源可信。' }}
      </p>
      <AppButton
        variant="outlined"
        size="sm"
        data-extension-catalog-refresh
        :disabled="Boolean(catalogLoading)"
        @click="requestCatalog"
      >
        <template #leading>
          <AppIcon name="refresh-cw" />
        </template>
        刷新索引
      </AppButton>
    </div>

    <p
      v-if="catalogError && showLibraryList"
      class="extensions-library__error"
      role="alert"
      data-extension-catalog-error
    >
      {{ catalogError }}
    </p>

    <div
      v-if="showLibraryList"
      class="extensions-list"
      data-extension-list="browse"
      aria-label="扩展库"
    >
      <article
        v-for="entry in entries"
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
      :description="String(catalogError ?? '')"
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
</template>

<style scoped lang="scss">
@use './extensionCards' as *;

@include extension-card-list;
@include extension-card-typography;
@include extension-keywords;
@include extension-installed-badge;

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

@media (max-width: 720px) {
  .extension-card__controls {
    width: 100%;
  }
}
</style>
