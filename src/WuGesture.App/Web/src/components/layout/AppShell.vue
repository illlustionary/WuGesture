<script setup lang="ts">
defineProps<{
  layoutClass?: string
  title?: string
  description?: string
}>()
</script>

<template>
  <section class="page-shell">
    <header
      v-if="title || description || $slots.actions || $slots.header"
      class="page-shell__header"
    >
      <div class="page-shell__heading">
        <slot name="header">
          <h1
            v-if="title"
            class="page-shell__title"
          >
            {{ title }}
          </h1>
          <p
            v-if="description"
            class="page-shell__description"
          >
            {{ description }}
          </p>
        </slot>
      </div>

      <div
        v-if="$slots.actions"
        class="page-shell__actions"
      >
        <slot name="actions" />
      </div>
    </header>

    <div
      class="page-shell__grid"
      :class="layoutClass"
    >
      <slot name="left" />
      <slot name="right" />
    </div>
  </section>
</template>

<style scoped lang="scss">
.page-shell {
  display: flex;
  flex: 1 1 auto;
  flex-direction: column;
  gap: var(--wg-shell-gap);
  width: 100%;
  min-height: 100%;
  /* 四边统一内边距：顶部不再贴窗口上沿，--single / --editor / --edge 与窄屏共用同一组令牌 */
  padding: var(--wg-shell-padding-block-start) var(--wg-shell-padding-inline) var(--wg-shell-padding-block-end);

  &__header {
    display: flex;
    flex: 0 0 auto;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: var(--wg-shell-header-gap);
    min-height: var(--wg-shell-header-min-height);
  }

  &__heading {
    display: grid;
    min-width: 0;
    gap: var(--wg-shell-heading-gap);
  }

  &__title {
    min-width: 0;
    overflow: hidden;
    color: var(--wg-shell-title-color);
    font-size: var(--wg-shell-title-font-size);
    line-height: var(--wg-shell-title-line-height);
    font-weight: var(--wg-shell-title-font-weight);
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  &__description {
    min-width: 0;
    overflow: hidden;
    color: var(--wg-shell-description-color);
    font-size: var(--wg-shell-description-font-size);
    line-height: var(--wg-shell-description-line-height);
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  &__actions {
    display: flex;
    flex: 0 0 auto;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--wg-shell-actions-gap);
    /* 窄屏下页头操作允许换行并保持右对齐，不挤压标题 */
    margin-left: auto;
  }

  &__grid {
    display: grid;
    flex: 1 1 auto;
    align-items: stretch;
    gap: var(--wg-shell-grid-gap);
    min-height: 0;

    &--split {
      grid-template-columns: var(--wg-shell-split-columns);
    }

    &--single {
      grid-template-columns: var(--wg-shell-single-columns);
    }

    &--edge {
      grid-template-columns: var(--wg-shell-edge-columns);
      align-items: start;
    }

    &--editor {
      align-items: stretch;
    }
  }
}

/* 窄窗口 / 侧栏展开时的窄内容区：统一收到 16 内边距，仍走 --wg-shell-* 变量，
   不为 --single / --editor / --edge 分别写特例。 */
@media (max-width: 920px) {
  .page-shell {
    --wg-shell-padding-block-start: var(--wg-shell-padding-compact);
    --wg-shell-padding-block-end: var(--wg-shell-padding-compact);
    --wg-shell-padding-inline: var(--wg-shell-padding-compact);
  }
}

@media (max-width: 1180px) {
  .page-shell__grid--edge {
    grid-template-columns: minmax(0, 1fr);
    align-content: start;
    /* 单列时让页面按内容高度增长并交给内容区滚动；继续撑满视口会把两行压到
       最小内容高度，示意图和动作列表会互相重叠。 */
    flex: 0 0 auto;
  }
}
</style>
