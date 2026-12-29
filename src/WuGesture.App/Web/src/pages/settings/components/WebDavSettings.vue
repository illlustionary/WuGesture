<script setup>
import { computed, ref } from 'vue'
import BaseInput from '@/components/form/BaseInput.vue'
import CustomSelect from '@/components/form/CustomSelect.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import SettingsField from './SettingsField.vue'
import SettingsFormGrid from './SettingsFormGrid.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'

const AUTO_BACKUP_INTERVAL_OPTIONS = [
  { value: 6, label: '每 6 小时' },
  { value: 12, label: '每 12 小时' },
  { value: 24, label: '每天一次' }
]

const props = defineProps({
  draft: { type: Object, required: true },
  ready: { type: Boolean, required: true },
  testState: { type: String, required: true },
  operation: { type: String, default: '' }
})

const emit = defineEmits(['queue-persist', 'flush-persist', 'test', 'restore', 'save'])

function commit() {
  emit('queue-persist')
  emit('flush-persist')
}

const showPassword = ref(false)
const busy = computed(() => Boolean(props.operation))
const insecureAddress = computed(() => /^http:\/\//i.test(String(props.draft.webDav?.address ?? '').trim()))

const hasAddress = computed(() => Boolean(String(props.draft.webDav?.address ?? '').trim()))
const webDavTestState = computed(() => {
  if (props.ready && props.testState === 'success') {
    return 'success'
  }
  if (props.testState === 'error') {
    return 'error'
  }
  return 'idle'
})
</script>

<template>
  <SettingsSectionCard
    title="WebDAV"
    :note="
      ready
        ? '当前 WebDAV 配置已测试通过，可直接备份或恢复；也可再次测试连接。'
        : '填写地址后即可备份或恢复；建议先测试连接，测试时可能会创建尚不存在的远程目录。'
    "
  >
    <SettingsFormGrid>
      <SettingsField label="地址">
        <BaseInput
          v-model.trim="draft.webDav.address"
          type="url"
          placeholder="https://example.com/dav/"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsField
        label="路径"
        note="可填写备份文件名或目录；目录末尾加 /。留空时使用 wugesture.settings.json。"
      >
        <BaseInput
          v-model.trim="draft.webDav.remotePath"
          type="text"
          placeholder="wugesture/"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsField label="账号">
        <BaseInput
          v-model.trim="draft.webDav.userName"
          type="text"
          autocomplete="username"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsField label="密码">
        <div class="webdav-password">
          <BaseInput
            v-model="draft.webDav.password"
            :type="showPassword ? 'text' : 'password'"
            autocomplete="current-password"
            class="webdav-password__input"
            @input="emit('queue-persist')"
            @change="emit('flush-persist')"
          />
          <button
            type="button"
            class="webdav-password__toggle"
            :aria-label="showPassword ? '隐藏密码' : '显示密码'"
            :aria-pressed="showPassword"
            :title="showPassword ? '隐藏密码' : '显示密码'"
            @click="showPassword = !showPassword"
          >
            <AppIcon
              :name="showPassword ? 'eye-off' : 'eye'"
              aria-hidden="true"
            />
          </button>
        </div>
      </SettingsField>
    </SettingsFormGrid>

    <div class="webdav-auto-backup">
      <ToggleCheckbox
        v-model="draft.webDav.autoBackupEnabled"
        label="定时自动备份"
        note="启用后按间隔自动将当前配置备份到 WebDAV。"
        :disabled="!hasAddress"
        @change="commit"
      />
      <SettingsField label="备份间隔">
        <CustomSelect
          v-model.number="draft.webDav.autoBackupIntervalHours"
          :options="AUTO_BACKUP_INTERVAL_OPTIONS"
          :disabled="!draft.webDav.autoBackupEnabled || !hasAddress"
          @change="commit"
        />
      </SettingsField>
    </div>

    <p
      v-if="insecureAddress"
      class="webdav-insecure"
      role="status"
    >
      当前地址使用明文 http，账号和密码可能在网络中被截获。建议改用 https。
    </p>

    <template #footer>
      <AppButton
        variant="outlined"
        class="webdav-test-button"
        :class="`webdav-test-button--${webDavTestState}`"
        :disabled="!hasAddress || busy"
        @click="emit('test')"
      >
        <template #leading>
          <AppIcon name="link" />
        </template>
        {{ operation === 'test' ? '测试中…' : '测试连接' }}
      </AppButton>
      <AppButton
        variant="filled"
        :disabled="!hasAddress || busy"
        @click="emit('save')"
      >
        <template #leading>
          <AppIcon name="cloud-upload" />
        </template>
        {{ operation === 'save' ? '备份中…' : '备份' }}
      </AppButton>
      <AppButton
        variant="outlined"
        :disabled="!hasAddress || busy"
        @click="emit('restore')"
      >
        <template #leading>
          <AppIcon name="cloud-download" />
        </template>
        {{ operation === 'restore' ? '恢复中…' : '恢复' }}
      </AppButton>
    </template>
  </SettingsSectionCard>
</template>

<style scoped lang="scss">
.webdav-password {
  position: relative;
  display: flex;
  align-items: center;
}

.webdav-password__input {
  padding-right: calc(var(--wg-icon-button-size-compact) + var(--md-sys-spacing-md));
}

.webdav-password__toggle {
  position: absolute;
  right: var(--md-sys-spacing-xs);
  display: inline-grid;
  place-items: center;
  width: var(--wg-icon-button-size-compact);
  height: var(--wg-icon-button-size-compact);
  padding: 0;
  border: none;
  border-radius: var(--md-sys-shape-corner-full);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  cursor: pointer;
  transition:
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    color: var(--md-sys-color-on-surface);
    background: var(--wg-control-hover-surface);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset-inset);
  }

  :deep(svg) {
    width: var(--wg-icon-size-md);
    height: var(--wg-icon-size-md);
    display: block;
  }
}

/* 按钮已统一去描边，测试结果改用文字色表达；hover 状态层自动跟随 currentColor 显示同色淡底。 */
.webdav-test-button.webdav-test-button--success {
  color: var(--md-sys-color-success);
}

.webdav-test-button.webdav-test-button--error {
  color: var(--md-sys-color-error);
}

.webdav-insecure {
  margin: 0;
  padding: 10px 12px;
  border-radius: var(--md-sys-shape-corner-small);
  background: color-mix(in srgb, var(--md-sys-color-error) 10%, transparent);
  color: var(--md-sys-color-error);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.webdav-auto-backup {
  display: grid;
  gap: var(--md-sys-spacing-md);
}
</style>
