<script setup>
import AppShell from '@/components/layout/AppShell.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import AboutUpdatePanel from '@/pages/about/components/AboutUpdatePanel.vue'
import UpdateSettings from '@/pages/settings/components/UpdateSettings.vue'
import { useUiSettingsDraft } from '@/pages/settings/composables/useUiSettingsDraft'

const editor = useGestureEditorContext()
const { draft, queuePersistDraft, flushPersistDraft } = useUiSettingsDraft(editor)

function checkForUpdate() {
  editor.checkForUpdate()
}
</script>

<template>
  <AppShell
    title="关于&更新"
    description="版本、更新源与应用信息"
    layout-class="page-shell__grid--single"
  >
    <template #right>
      <section class="page-stack">
        <AboutUpdatePanel
          :app-version="editor.state.appVersion"
          :checking="editor.state.updateChecking"
          :status="editor.state.updateStatus"
          :info="editor.state.updateInfo"
          :error="editor.state.updateError"
          :progress="editor.state.updateProgress"
          :phase="editor.state.updatePhase"
          @check="checkForUpdate"
          @show-details="editor.openUpdateDialog()"
        />
        <UpdateSettings
          :draft="draft"
          @queue-persist="queuePersistDraft"
          @flush-persist="flushPersistDraft"
        />
      </section>
    </template>
  </AppShell>
</template>
