import { computed, proxyRefs } from 'vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import type {
  ExtensionActionResultView,
  ExtensionCatalogEntry,
  ExtensionOperationResultView,
  ExtensionSnapshot
} from '@/utils/extensions'
import type {
  PendingExtensionAction,
  PendingExtensionOperation,
  PendingExtensionToggle
} from '@/gestureEditor/modules/useGestureExtensions'

/**
 * 扩展页与动作选择器共享的窄 store：读取 editorState 中的扩展列表/索引/执行状态，
 * 复用 context 暴露的扩展消息发送方法。
 */
export function useGestureExtensionsStore() {
  const editor = useGestureEditorContext() as any

  return proxyRefs({
    extensions: computed<ExtensionSnapshot[]>(() => editor.state.extensions ?? []),
    extensionsDirectory: computed<string>(() => String(editor.state.extensionsDirectory ?? '')),
    extensionsLoaded: computed<boolean>(() => Boolean(editor.state.extensionsLoaded)),
    pendingAction: computed<PendingExtensionAction | null>(() => editor.state.pendingExtensionAction ?? null),
    pendingToggle: computed<PendingExtensionToggle | null>(() => editor.state.pendingExtensionToggle ?? null),
    actionResult: computed<ExtensionActionResultView | null>(() => editor.state.extensionActionResult ?? null),
    extensionCatalog: computed<ExtensionCatalogEntry[]>(() => editor.state.extensionCatalog ?? []),
    extensionCatalogLoaded: computed<boolean>(() => Boolean(editor.state.extensionCatalogLoaded)),
    extensionCatalogLoading: computed<boolean>(() => Boolean(editor.state.extensionCatalogLoading)),
    extensionCatalogError: computed<string | null>(() => editor.state.extensionCatalogError ?? null),
    pendingOperation: computed<PendingExtensionOperation | null>(() => editor.state.pendingExtensionOperation ?? null),
    operationResult: computed<ExtensionOperationResultView | null>(() => editor.state.extensionOperationResult ?? null),
    pendingReload: computed<boolean>(() => Boolean(editor.state.pendingExtensionReload)),
    requestExtensions: editor.requestExtensions,
    reloadExtensions: editor.reloadExtensions,
    openExtensionsFolder: editor.openExtensionsFolder,
    setExtensionEnabled: editor.setExtensionEnabled,
    invokeExtensionAction: editor.invokeExtensionAction,
    clearExtensionActionResult: editor.clearExtensionActionResult,
    requestExtensionCatalog: editor.requestExtensionCatalog,
    installExtension: editor.installExtension,
    uninstallExtension: editor.uninstallExtension,
    updateExtension: editor.updateExtension,
    clearExtensionOperationResult: editor.clearExtensionOperationResult
  })
}
