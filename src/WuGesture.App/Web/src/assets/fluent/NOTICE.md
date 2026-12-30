# 第三方图标资源说明

`src/assets/fluent/` 下的界面图标来自 **Fluent UI System Icons**：

- 仓库：<https://github.com/microsoft/fluentui-system-icons>
- 许可：MIT License，完整许可文本见同目录 [`LICENSE.md`](./LICENSE.md)（Copyright (c) 2020 Microsoft Corporation）
- 资源路径：`assets/<Family>/SVG/ic_fluent_<name>_24_regular.svg` 与 `..._24_filled.svg`（24px 网格，Regular 线性与 Filled 填充成对）
- 获取方式：2026-12-16 从仓库 `main` 分支逐个下载并整理

## 本地改动

- 原样保留 24×24 `viewBox` 与路径数据，仅把 `fill="#212121"` 等固定色替换为 `fill="currentColor"`，使颜色继续由父容器 `color` 控制（与旧图标一致）。
- 文件按应用图标键名重命名，并统一放在两套目录中：
  - `regular/<键名>.svg`：Fluent Regular（线性），用于 MD3 经典等未指定填充的风格；
  - `filled/<键名>.svg`：Fluent Filled（填充），用于 Expressive 胶囊与 Fluent 轻量风格。
- 映射由 `src/icons/appIcons.js` 维护，组件入口为 `src/components/ui/AppIcon.vue`，切换规则见 `src/theme/iconVariant.ts`。

## 图标对照

| 图标键 | Fluent 图标（Family / 文件名） | 备注 |
| --- | --- | --- |
| `add` | Add / `add` | 直接对应 |
| `cloud-download` | Cloud Arrow Down / `cloud_arrow_down` | 直接对应 |
| `cloud-upload` | Cloud Arrow Up / `cloud_arrow_up` | 直接对应 |
| `check` | Checkmark / `checkmark` | 直接对应 |
| `delete` | Delete / `delete` | 直接对应 |
| `download` | Arrow Download / `arrow_download` | 直接对应 |
| `eye` | Eye / `eye` | 直接对应 |
| `eye-off` | Eye Off / `eye_off` | 直接对应 |
| `link` | Link / `link` | 直接对应（原资源为实心链环） |
| `reset` | Arrow Counterclockwise / `arrow_counterclockwise` | 语义近似：逆时针环形箭头 |
| `test` | Play Circle / `play_circle` | 语义近似：圆形播放徽标（原为圆形播放按钮） |
| `upload` | Arrow Upload / `arrow_upload` | 直接对应 |
| `browser` | Window / `window` | 语义近似：Fluent 无浏览器图标，取带标题栏的窗口 |
| `code` | Code / `code` | 直接对应 |
| `media` | Video / `video` | 语义近似：原为窗口+播放三角，取视频摄像机 |
| `sparkle` | Sparkle / `sparkle` | 直接对应 |
| `arrow` | Arrow Up / `arrow_up` | 直接对应（手势方向旋转基准，向上） |
| `crosshair` | Target / `target` | 语义近似：Fluent 无 crosshair，取靶心 |
| `keyboard` | Keyboard / `keyboard` | 直接对应 |
| `record` | Record / `record` | 直接对应 |
| `briefcase` | Briefcase / `briefcase` | 直接对应 |
| `app-window` | Apps / `apps` | 语义近似：应用/程序入口，取 2×2 应用方块 |
| `ban` | Prohibited / `prohibited` | 直接对应（圆形斜线禁止） |
| `chevron-right` | Chevron Right / `chevron_right` | 直接对应 |
| `circle-dashed` | Circle Hint / `circle_hint` | 语义近似：Fluent 无 `circle-dashed`，取分段虚线圆；同时作为未知图标回退 |
| `close-alt` | Dismiss / `dismiss` | 直接对应（与 `close` 同用 Dismiss；原资源两者均为 X） |
| `cloud` | Cloud / `cloud` | 直接对应 |
| `corner-down-right` | Arrow Turn Right / `arrow_turn_right` | 语义近似：Fluent 无 `corner-down-right`，取折弯向右箭头 |
| `database` | Database / `database` | 直接对应 |
| `folder` | Folder / `folder` | 直接对应 |
| `frame` | Frame / `frame` | 直接对应（井字形画框） |
| `gauge` | Gauge / `gauge` | 直接对应 |
| `globe` | Globe / `globe` | 直接对应 |
| `info` | Info / `info` | 直接对应 |
| `message-square` | Comment / `comment` | 语义近似：取圆角评论气泡（原为方形气泡） |
| `monitor` | Desktop / `desktop` | 语义近似：显示器 |
| `moon` | Weather Moon / `weather_moon` | 直接对应（月亮） |
| `mouse` | Cursor / `cursor` | 语义替代：Fluent 24px 无 Mouse 图标，取鼠标指针箭头 |
| `move-horizontal` | Arrow Bidirectional Left Right / `arrow_bidirectional_left_right` | 直接对应（水平双向箭头） |
| `panel-left` | Panel Left / `panel_left` | 直接对应：左侧面板（侧栏仅图标态） |
| `panel-left-contract` | Panel Left Contract / `panel_left_contract` | 直接对应：左侧面板 + 向左箭头（侧栏完整展开态） |
| `panel-left-expand` | Panel Left Expand / `panel_left_expand` | 直接对应：左侧面板 + 向右箭头（侧栏悬浮展开态） |
| `refresh-cw` | Arrow Clockwise / `arrow_clockwise` | 语义近似：顺时针环形刷新箭头 |
| `search` | Search / `search` | 直接对应 |
| `setting` | Settings / `settings` | 直接对应 |
| `spline` | Flow / `flow` | 语义替代：Fluent 无 spline，取两端节点 + 曲线连接，贴合鼠标轨迹语义 |
| `sun` | Weather Sunny / `weather_sunny` | 直接对应（太阳） |
| `toggle-left` | Toggle Left / `toggle_left` | 直接对应 |
| `close` | Dismiss / `dismiss` | 直接对应 |
