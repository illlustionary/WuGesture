<script setup>
import GestureRuleField from './GestureRuleField.vue'

defineProps({
  draft: { type: Object, required: true }
})
</script>

<template>
  <GestureRuleField
    label="名称"
    note="留空则跟随动作库名称或动作默认名。"
  >
    <input
      v-model.trim="draft.actionName"
      class="scope-input"
      placeholder="留空跟随动作库名称或默认名"
    />
  </GestureRuleField>
</template>
