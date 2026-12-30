<script setup>
import { computed, ref, watch } from 'vue'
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
const encryptionToggle = ref(Boolean(props.draft.webDav?.passwordEncryptionEnabled))
const encryptionPasswordInput = ref('')
const encryptionMessage = ref('')
const showEncryptionPassword = ref(false)
const busy = computed(() => Boolean(props.operation))
const insecureAddress = computed(() => /^http:\/\//i.test(String(props.draft.webDav?.address ?? '').trim()))
const encryptionEnabled = computed(() => Boolean(props.draft.webDav?.passwordEncryptionEnabled))

watch(
  () => props.draft.webDav?.passwordEncryptionEnabled,
  enabled => {
    encryptionToggle.value = Boolean(enabled)
    if (!enabled) {
      encryptionPasswordInput.value = ''
      encryptionMessage.value = ''
    }
  }
)

function onEncryptionToggle(enabled) {
  encryptionToggle.value = Boolean(enabled)
  encryptionMessage.value = ''
  if (enabled) {
    return
  }

  encryptionPasswordInput.value = ''
  if (props.draft.webDav.passwordEncryptionEnabled || props.draft.webDav.encryptionPassword) {
    props.draft.webDav.passwordEncryptionEnabled = false
    props.draft.webDav.encryptionPassword = ''
    commit()
  }
}

function applyEncryptionPassword() {
  const value = encryptionPasswordInput.value
  if (!value) {
    encryptionMessage.value = '请输入加密密码。'
    return
  }

  props.draft.webDav.passwordEncryptionEnabled = true
  props.draft.webDav.encryptionPassword = value
  commit()
  // 加密密码只提交一次；保存后清空输入，避免明文继续留在页面状态里。
  props.draft.webDav.encryptionPassword = ''
  encryptionPasswordInput.value = ''
  encryptionMessage.value = ''
}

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

    <div class="webdav-encryption">
      <ToggleCheckbox
        :model-value="encryptionToggle"
        label="加密保存密码"
        note="开启后，WebDAV 密码会使用你设置的加密密码加密保存；导出配置时也以加密形式包含，导入时需要输入该加密密码。"
        @change="onEncryptionToggle"
      />
      <template v-if="encryptionToggle">
        <SettingsField
          label="加密密码"
          :note="
            encryptionEnabled
              ? '已设置加密密码；留空保持不变，填写新密码可更新。'
              : '用于加解密 WebDAV 密码，请妥善保管；忘记后需要重新填写 WebDAV 密码。'
          "
        >
          <div class="webdav-password">
            <BaseInput
              v-model="encryptionPasswordInput"
              :type="showEncryptionPassword ? 'text' : 'password'"
              autocomplete="new-password"
              :placeholder="encryptionEnabled ? '已设置；留空保持不变' : ''"
              class="webdav-password__input"
              @keyup.enter="applyEncryptionPassword"
            />
            <button
              type="button"
              class="webdav-password__toggle"
              :aria-label="showEncryptionPassword ? '隐藏加密密码' : '显示加密密码'"
              :aria-pressed="showEncryptionPassword"
              :title="showEncryptionPassword ? '隐藏加密密码' : '显示加密密码'"
              @click="showEncryptionPassword = !showEncryptionPassword"
            >
              <AppIcon
                :name="showEncryptionPassword ? 'eye-off' : 'eye'"
                aria-hidden="true"
              />
            </button>
          </div>
        </SettingsField>
        <p
          v-if="encryptionMessage"
          class="webdav-encryption-error"
          role="alert"
        >
          {{ encryptionMessage }}
        </p>
        <div class="webdav-encryption-actions">
          <AppButton
            variant="filled"
            :disabled="!encryptionPasswordInput || busy"
            @click="applyEncryptionPassword"
          >
            {{ encryptionEnabled ? '更新加密密码' : '启用加密' }}
          </AppButton>
        </div>
      </template>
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

.webdav-auto-backup,
.webdav-encryption {
  display: grid;
  gap: var(--md-sys-spacing-md);
}

.webdav-encryption {
  padding-top: var(--md-sys-spacing-md);
  border-top: 1px solid var(--md-sys-color-outline-variant);
}

.webdav-encryption-actions {
  display: flex;
  justify-content: flex-end;
}

.webdav-encryption-error {
  margin: 0;
  color: var(--md-sys-color-error);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}
</style>
