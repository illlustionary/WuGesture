<script setup lang="ts">
import AppButton from '@/components/ui/AppButton.vue'
import ScopePriorityNotice from '@/components/scope/ScopePriorityNotice.vue'
import BaseDialog from './BaseDialog.vue'

withDefaults(
  defineProps<{
    open?: boolean
  }>(),
  {
    open: false
  }
)

const emit = defineEmits<{
  close: []
  replay: []
}>()
</script>

<template>
  <BaseDialog
    :open="open"
    title="帮助"
    description="手势、规则范围和边缘操作的快速说明。"
    title-id="help-dialog-title"
    :show-close="true"
    :show-actions="false"
    panel-class="help-dialog"
    @close="emit('close')"
  >
    <div class="help-dialog__body">
      <section class="help-dialog__section">
        <h4>第一次使用</h4>
        <ol>
          <li>按住右键或中键，在任意窗口上划一道方向，松开即执行；绘制中可点按左键或滚动滚轮加修饰。</li>
          <li>在左侧「全局」页点新增，可以录制手势并选择要执行的命令。</li>
          <li>想让手势只对某个程序生效，先在「程序」页添加程序，再为它新建规则。</li>
          <li>左侧的分类和程序条目支持双击改名；鼠标停在名称上会显示提示。</li>
        </ol>
      </section>

      <section class="help-dialog__section">
        <h4>手势玩法</h4>
        <ul>
          <li>
            <strong>触发</strong
            >：按住右键或中键划动，松开触发键时执行。先按下的那个键就是这一笔的触发键；划得太短会当作一次普通点击。
          </li>
          <li>
            <strong>方向</strong>：支持 ↑ ↓ ← → 与 ↖ ↗ ↙ ↘ 八个方向，可多笔画组合；规则里用到斜向的笔画按 8
            方向精确识别，其余笔画按正交方向宽容识别。
          </li>
          <li>
            <strong>修饰</strong
            >：绘制过程中点一下左键或另一个鼠标键，就会给当前手势加上修饰，本次手势内一直有效；滚动滚轮也可以作为修饰。同一个方向配合不同修饰，可以绑定不同动作。
          </li>
          <li>
            <strong>识别</strong
            >：触发键和修饰键都由录制自动识别，不需要手动选择；左键只能做修饰，不能起手。修饰结果不符合预期时，重新录一遍即可。
          </li>
        </ul>
      </section>

      <section class="help-dialog__section">
        <h4>规则生效顺序</h4>
        <p>同一个手势在多个范围都有规则时，按下面的顺序取第一条命中的规则：</p>
        <ScopePriorityNotice />
      </section>

      <section class="help-dialog__section">
        <h4>边缘操作</h4>
        <ul>
          <li><strong>触发角</strong>：鼠标移入屏幕四角触发，离开再进入可再次触发。</li>
          <li><strong>摩擦边</strong>：贴着屏幕边缘来回摩擦指定次数后触发。</li>
          <li><strong>边缘滚动</strong>：光标停在屏幕边缘滚动滚轮时触发。</li>
        </ul>
      </section>

      <section class="help-dialog__section">
        <h4>常见问题</h4>
        <details>
          <summary>全屏里看不到轨迹，但手势仍然生效</summary>
          <p>独占全屏会绕过桌面合成，任何分层窗口都无法叠加；把游戏改成无边框全屏即可。</p>
        </details>
        <details>
          <summary>某个程序里手势没反应</summary>
          <p>
            先确认它没有出现在「排除项」里，也没有开启「全屏时禁用手势」。像任务管理器这类以管理员权限运行的程序，需要
            WuGesture 也以管理员身份运行，否则系统会拦截跨权限级别的输入；可以在「设置 &gt;
            应用行为」里把启动模式改为「管理员启动」或「跳过 UAC 管理员启动」，重启后生效。
          </p>
        </details>
        <details>
          <summary>怎么备份或换电脑</summary>
          <p>「设置 &gt; 配置」可以导出 / 导入 JSON，窗口位置和大小不会一起导出。</p>
        </details>
      </section>
    </div>

    <template #actions>
      <div class="help-dialog__actions">
        <AppButton
          variant="text"
          @click="emit('replay')"
        >
          重新观看引导
        </AppButton>
        <a
          class="help-dialog__link"
          href="https://github.com/illlustionary/WuGesture#readme"
          target="_blank"
          rel="noreferrer"
          >完整文档</a
        >
        <AppButton @click="emit('close')">知道了</AppButton>
      </div>
    </template>
  </BaseDialog>
</template>

<style scoped lang="scss">
:deep(.help-dialog) {
  width: min(560px, calc(100vw - 36px));
}

.help-dialog__body {
  display: grid;
  gap: var(--wg-dialog-block-gap);
}

/* 分区改用 surface-container 色块 + 16px 圆角分组，不再用 1px 底边分隔。 */
.help-dialog__section {
  display: grid;
  gap: var(--md-sys-spacing-sm);
  padding: var(--wg-dialog-block-padding-block) var(--wg-dialog-block-padding-inline);
  border-radius: var(--wg-dialog-block-radius);
  background: var(--wg-dialog-block-surface);

  h4 {
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-title-small-size);
    line-height: var(--md-sys-typescale-title-small-line-height);
    font-weight: var(--md-sys-typescale-title-small-weight);
  }

  p,
  li {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-medium-size);
    line-height: 1.65;
  }

  ol,
  ul {
    display: grid;
    gap: var(--md-sys-spacing-xs);
    margin: 0;
    padding-left: 18px;
  }

  strong {
    color: var(--md-sys-color-on-surface);
    font-weight: 500;
  }
}

.help-dialog__section details {
  border: 0;
  border-radius: var(--wg-dialog-block-radius);
  background: var(--wg-dialog-block-surface-low);

  summary {
    padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-body-medium-size);
    font-weight: 500;
    cursor: pointer;
  }

  p {
    padding: 0 var(--md-sys-spacing-md) var(--md-sys-spacing-sm);
    font-size: var(--md-sys-typescale-body-small-size);
    line-height: 1.6;
  }
}

.help-dialog__actions {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  width: 100%;
}

.help-dialog__link {
  margin-right: auto;
  color: var(--md-sys-color-primary);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
  text-decoration: none;

  &:hover {
    text-decoration: underline;
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset);
  }
}
</style>
