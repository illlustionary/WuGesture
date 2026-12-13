# Project Guide

## Overview

This repository is a Vite + Vue 3 web frontend for the WuGesture application. It is the UI layer for editing gesture rules and related scope/application mappings.

## Root Structure

- `index.html`: Vite entry HTML.
- `package.json`: project metadata, scripts, and dependencies (`dev`, `build`, `test`, `typecheck`, `format`).
- `pnpm-lock.yaml`: locked dependency tree.
- `pnpm-workspace.yaml`: workspace configuration.
- `tsconfig.json`: TypeScript / Vue type-check configuration. `allowJs` is on and `checkJs` is off, so existing `.js` files keep working; only `.ts`, `.d.ts` and `.vue` are checked. `tsconfig.checkjs.json` extends it with `checkJs: true` for the `src/constants` and `src/utils` `.js` files only (phase one of the rollout); `pnpm typecheck` runs both projects.
- `vite.config.js`: Vite build and dev server configuration, including `vite-svg-loader`, the `@`/`@resources` path aliases, and the Vitest `server.deps.inline` entry needed by `@material/material-color-utilities` 0.4.0.
- `src/`: application source code.

## Source Structure

- `src/main.js`: app bootstrap, router setup, and global style import; it applies the cached MD3 colour scheme before mounting to avoid a first-paint flash.
- `src/App.vue`: top-level shell with the main navigation, status bar, and global dialogs.
- `src/env.d.ts`: Vite client types plus `*.svg` / `*.svg?component` module declarations for TypeScript imports.
- `src/styles.scss`: shared visual styling entry point for the entire app; it only `@use`s the token layer, base styles, shared component classes and the Toast override.
- `src/styles/tokens/`: MD3 design tokens split into color, typescale, shape, spacing, elevation, motion, state and legacy alias partials. `_color.scss` ships light/dark role values generated from seed `#529EF1` (Tonal Spot, MCU 0.4.0) as the first-paint fallback; the runtime theme engine overrides them through `<style id="md-scheme">`.
- `src/styles/_toast.scss`: maps `vue-toastification` to the MD3 Snackbar (`inverseSurface`, 4 radius, 48 min-height, icon colour per type).
- `src/theme/`: MD3 theme system: design-token contracts (`tokens.ts`), eight preset seed palettes (`palettes.ts`), the colour engine (`scheme.ts`) and style injection/cache helpers (`applyScheme.ts`, whose `applyScheme(input, { cache: false })` skips the `localStorage` write for per-frame previews). `scheme.test.ts` covers colour normalisation, presets, determinism, system-accent fallback and title-bar derivation; `contrast.test.ts` asserts WCAG 2.1 contrast for every preset in light and dark, including a two-way-checked record of the known light-theme decorative divider gap, and checks the fixed `success` / `warning` extended roles (read from `_color.scss` through the `virtual:raw-source` test module) used by the about page and Snackbar icons.
- `src/types/`: shared TypeScript contracts for base controls (`ui.ts` holds `SelectOption`, `SelectOptionValue`, `ButtonVariant`, `ButtonSize`, `ChipVariant`).
- `src/gestureEditor/`: gesture editor domain module, including context, narrow stores, and internal workflow modules for rule editing, scope selection, persistence, and WebView message handling.
- `src/components/`: reusable UI pieces grouped by responsibility: `sidebar/`, `layout/`, `dialog/`, `form/`, `ui/`, `gesture/`, `scope/`, and `rules/`.
- `src/pages/*/components/`: page-private components that are only used by their owning route, such as category application items and edge/settings form sections.
- `src/assets/`: 24dp-grid linear SVG assets used by the UI (add, close, delete, category and gesture icons). Every icon uses `viewBox="0 0 24 24"` with `fill="none"`, `stroke="currentColor"`, `stroke-width` 1.8 and round caps; they are imported as Vue components. Parent containers control size and colour and must not force `fill: currentColor`.
- `src/pages/`: route-level views.
  - `global/index.vue`: global rule scope page.
  - `category/index.vue`: category rule scope page.
  - `app/index.vue`: application rule scope page.
  - `actions/index.vue`: action library page (`/actions`). Lists every reusable action with the same command-column rendering as the rule table and a clickable reference count; supports inline rename, create/edit through the shared `components/gesture/ActionDialog.vue` and delete (deleting a still-referenced action is blocked). `ActionUsageDialog` lists each referencing rule/edge action and jumps to the corresponding editor (`?open=<key>` for edge actions).
  - `settings/theme/index.vue`: appearance settings page (`/settings/theme`) for light/dark mode, palette source, eight presets, custom colour and Windows accent colour, with live preview and debounced persistence. The colour picker's `input` events only update the draft; one `requestAnimationFrame` per frame regenerates the scheme without rewriting the cache, and closing the picker (`change`) writes the cache and persists once.
  - `dev/md3/index.vue`: MD3 design-token preview page, registered only when `import.meta.env.DEV` is true; it never ships in production builds.

### Base Controls (MD3)

Stage 2 introduced a self-built control kit; new code should use these components instead of the global classes.

- `src/components/ui/AppButton.vue`: filled/tonal/outlined/text/danger button, `md` (40) and `sm` (32) sizes, `leading` slot for an 18px icon.
- `src/components/ui/AppChip.vue`: 32-high, 8-radius chip with `selected` / `disabled` / `removable` (emits `remove`).
- `src/components/ui/AppDivider.vue`: 1px `outlineVariant` divider with `inset` / `vertical`.
- `src/components/ui/IconActionButton.vue`: 36×36 icon button (`icon` / `label` / `tone` / `color` / `showTooltip` / `variant`); `variant` supports `standard` (default, transparent), `filled` (primary container) and `tonal` (`surfaceContainerHighest`); `inheritAttrs: false` so class, `disabled` and `@click` land on the inner `<button>`.
  - Add-button convention: page- and section-level “add” actions use `variant="filled"`; inline form additions use `variant="tonal"`; the sidebar “新增” control keeps `standard`. Do not use the legacy `.primary-button` / `.secondary-button` text-button classes on `IconActionButton`; they only look correct because of scoped overrides.
- `src/components/ui/HoverBubble.vue`: MD3 plain tooltip (`inverseSurface`, 4 radius, no arrow), 500ms delay, also shown on keyboard `focus-visible`; root node is always `.hover-bubble-trigger`.
- `src/components/form/BaseInput.vue`: Filled Text Field (48 high, 8 top radius, 2px primary bottom border on focus), still a single `<input>`; `type=color/range` keep the native styling.
- `src/components/form/CustomSelect.vue`: Exposed Dropdown, 48-high trigger, 4-radius menu, 48-high items, selected item uses `secondaryContainer` plus a check icon; keeps `modelValue` / `value`, keyboard navigation and Teleport.
- `src/components/form/SearchField.vue`: inline list search used by the global/category/app rule tables and the action library. Collapsed to a 40×40 search icon by default; expands to a 260-wide pill on hover, focus or when it has a value. Supports `v-model`, `placeholder`, `aria-label`, a clear button and Esc-to-clear.
- `src/components/form/ToggleCheckbox.vue`: MD3 Switch (52×32 track, 24/16 thumb), whole row clickable with the switch at the row end; keeps `label` / `note` and the `change` event.
- `src/components/form/BaseRange.vue`: native range wrapper that keeps the `--range-progress` contract and `$attrs` passthrough (`disabled` relies on it).
- `src/components/form/AppCheckbox.vue`: 18×18 MD3 checkbox with `indeterminate` support.
- The global `.primary-button` / `.secondary-button` / `.ghost-button` / `.danger-button` / `.icon-button` classes in `styles/_components.scss` still exist and are now MD3-styled, so untouched legacy markup gets the new look.

### Containers & Navigation (MD3)

Stage 3 rebuilt the page shell, navigation drawer and list containers.

- `src/components/layout/AppShell.vue`: page shell with a 56-high header (`title` / `description` props, `header` and `actions` slots), 24 side/bottom padding and a `min-height: 0` content grid. Pages pass `title` / `description` instead of rendering their own headings.
- `src/components/sidebar/AppSidebar.vue`: MD3 Navigation Drawer on a 256-wide `surfaceContainerLow` rail; 48-high full-radius items, `secondaryContainer` active pill, 40-high child rows, no left accent bar.
- `src/components/gesture/GestureRuleList.vue`: list with a 40-high 12/16 muted header and 56-high rows, hover state layer, always-visible delete icon button and `outlineVariant` dividers; the command column renders readable keycaps through `HotkeyHint`.
- `src/components/gesture/HotkeyHint.vue` and `src/utils/hotkeyFormatter.ts`: format stored virtual-key names (`Oem6`, `D1`) into readable text or keycaps using the host-provided `keyDisplayNames` map, and wrap the result in `HoverBubble`. Splitting happens before mapping so a mapped `+` (`OemPlus`) is never split again.
- `src/components/dialog/BaseDialog.vue`: 28 radius, 24 padding, `surfaceContainerHigh` panel, 22/28 title and `AppButton` action row. Nested dialogs (action picker, inline action creator, existing-program picker) override the backdrop to `--scrim-subtle` so stacked scrims deepen gradually instead of turning the page fully black; the top-level `QuickSearchDialog` keeps its own solid scrim.
- `src/components/scope/ProgramPickerDialog.vue`: nested searchable list of already-added programs, opened from the third “选择已有程序” option of the application picker; it reuses the picker palette layout and disables entries without a path when choosing a program action.
- `src/styles/_components.scss`: `.section-card` / `.list-stack` are filled cards (12 radius, `surfaceContainerLow`, 1px outline, no shadow); `.page-stack` and sibling cards use a 16 gap instead of collapsed borders.

## Functional Areas

- Routing is hash-based and exposes the `global`, `actions`, `category`, `app` rule scopes, plus `edge/*`, `exclusions`, `settings/*` and `about`.
- `src/App.vue` keys the `RouterView` transition frame by route name instead of `fullPath`, so same-name parameter/query changes (`/category/:name`, `/app/:name`, `/exclusions?selected=`) only update page state through the pages' own watchers, while cross-page navigation still remounts and plays the slide transition.
- The host `rules` payload includes `keyDisplayNames`, a runtime-only map from stored key names to readable labels. The editor keeps it in `state.keyDisplayNames`; it is never written back to the config. Hovering any hotkey in the rule list, rule dialogs, edge cards or the screen map shows the readable combination.
- The host `rules` payload also includes the reusable `actions[]` library. `state.actions` is the editor copy; bindings keep `actionId` plus a flat command mirror so the existing list/dialog fields keep working. `useGestureActionLibrary` promotes new commands into the library and synchronises every binding that references an edited action. Library identity is “name + command”; the same pair (including two empty names) reuses an entry. Saving sends `actions`, `rules[].actionId` and `edgeActions[].actionId` back through the same `buildConfigPayload` used by export/WebDAV. The gesture and edge dialogs expose this through `components/gesture/ActionReferenceField.vue`, a filled text-style trigger that opens the command-palette `ActionPickerDialog.vue` (search focused, fixed “＋ 新建动作” first item, recent/all groups) instead of the old dropdown. Choosing “＋ 新建动作” opens `components/gesture/ActionCreateDialog.vue`, which embeds the shared `ActionDialog.vue`, saves through `editor.saveAction` and writes the new action back into the current binding, so no route change or draft suspension is needed.
- The gesture dialog (`components/gesture/GestureRuleDialog.vue`) only edits the rule name, the recorded gesture and the action reference. Command fields (hotkey, window, volume, brightness, program path/arguments) were removed from it; they are edited in the action library page or the inline `ActionCreateDialog`, and the selected action's flat command is mirrored into the rule on save. The edge dialog still exposes its own command fields next to the shared action reference. The gesture field is a single text-style record control matching the hotkey field (icon + “点击录制手势 / 录制中... / 右键 ↑ ←” text), with no separate record button on the right.
- The global, category, app and action-library lists share the inline `SearchField` in their section header. Rule searches match the name, gesture mnemonic and command summary; the action library matches the action name and command summary through `utils/listSearch.ts`. Queries are case-insensitive and trimmed, and filtered-empty lists show a distinct “没有匹配…” state instead of the first-run empty copy.
- The application picker (add program / add exclusion / choose program action) also offers “选择已有程序” when `state.applications` is not empty. Selecting an existing entry reuses its name, path and icon through `selectExistingApplication`, without invoking the host file/window picker. The exception is adding a program from the sidebar “程序” group (`applicationPickerTarget === 'scope'` with `applicationPickerScopeKind === 'app'`), where the existing-program entry is hidden to avoid re-adding an already registered program; adding to a category, an exclusion or a program action still shows it.
- Deleting a gesture rule checks the action library after the rule is removed. When the deleted rule was the action's last reference, `state.pendingActionRemoval` drives a global `ConfirmDialog` that offers to delete the now-unused library entry; cancelling keeps it.
- `src/gestureEditor/context/gestureEditorContext.js` is the main coordination layer for:
  - loading and saving rules,
  - tracking selected scope and application/category state,
  - opening and closing gesture editors,
  - handling hotkey and gesture recording,
  - communicating with the host WebView when present.
- The UI is designed to work both in browser preview mode and in the desktop host environment.

## Maintenance Rules

- When a page, route, layout, or reusable UI component changes, check whether this document needs to be updated.
- When UI icon assets or shared button components change, update this document if the source tree or responsibilities changed.
- If the change affects project structure, startup flow, configuration, build/release behavior, WebView message flow, core module responsibilities, or test structure, update this document in the same change.
- Write new modules and new components in TypeScript; do not migrate existing `.js` files unless they are being rewritten (see `docs/design/md3-redesign-plan.md`, Appendix D).
- Keep this guide aligned with the actual source tree, especially when new pages or components are added.
