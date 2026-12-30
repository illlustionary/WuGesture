/**
 * 应用图标注册表：每个图标键对应 Fluent UI System Icons（MIT）的线性（regular）与填充（filled）两套 24px 资源。
 *
 * 资源位于 `src/assets/fluent/regular/<键名>.svg` 与 `src/assets/fluent/filled/<键名>.svg`，
 * 由 `vite-svg-loader` 作为 Vue 组件导入；来源、许可与图标对照见 `src/assets/fluent/NOTICE.md`。
 * 图标键名是对外的唯一名称；两套变体随界面风格自动切换（见 `theme/iconVariant.ts`），
 * 也可由 `AppIcon` 的 `variant` prop 显式覆盖。
 */
import AddLine from '@/assets/fluent/regular/add.svg'
import AddFilled from '@/assets/fluent/filled/add.svg'
import CloudDownloadLine from '@/assets/fluent/regular/cloud-download.svg'
import CloudDownloadFilled from '@/assets/fluent/filled/cloud-download.svg'
import CloudUploadLine from '@/assets/fluent/regular/cloud-upload.svg'
import CloudUploadFilled from '@/assets/fluent/filled/cloud-upload.svg'
import CheckLine from '@/assets/fluent/regular/check.svg'
import CheckFilled from '@/assets/fluent/filled/check.svg'
import DeleteLine from '@/assets/fluent/regular/delete.svg'
import DeleteFilled from '@/assets/fluent/filled/delete.svg'
import DownloadLine from '@/assets/fluent/regular/download.svg'
import DownloadFilled from '@/assets/fluent/filled/download.svg'
import EyeLine from '@/assets/fluent/regular/eye.svg'
import EyeFilled from '@/assets/fluent/filled/eye.svg'
import EyeOffLine from '@/assets/fluent/regular/eye-off.svg'
import EyeOffFilled from '@/assets/fluent/filled/eye-off.svg'
import LinkLine from '@/assets/fluent/regular/link.svg'
import LinkFilled from '@/assets/fluent/filled/link.svg'
import ResetLine from '@/assets/fluent/regular/reset.svg'
import ResetFilled from '@/assets/fluent/filled/reset.svg'
import TestLine from '@/assets/fluent/regular/test.svg'
import TestFilled from '@/assets/fluent/filled/test.svg'
import UploadLine from '@/assets/fluent/regular/upload.svg'
import UploadFilled from '@/assets/fluent/filled/upload.svg'
import BrowserLine from '@/assets/fluent/regular/browser.svg'
import BrowserFilled from '@/assets/fluent/filled/browser.svg'
import CodeLine from '@/assets/fluent/regular/code.svg'
import CodeFilled from '@/assets/fluent/filled/code.svg'
import MediaLine from '@/assets/fluent/regular/media.svg'
import MediaFilled from '@/assets/fluent/filled/media.svg'
import SparkleLine from '@/assets/fluent/regular/sparkle.svg'
import SparkleFilled from '@/assets/fluent/filled/sparkle.svg'
import ArrowLine from '@/assets/fluent/regular/arrow.svg'
import ArrowFilled from '@/assets/fluent/filled/arrow.svg'
import CrosshairLine from '@/assets/fluent/regular/crosshair.svg'
import CrosshairFilled from '@/assets/fluent/filled/crosshair.svg'
import KeyboardLine from '@/assets/fluent/regular/keyboard.svg'
import KeyboardFilled from '@/assets/fluent/filled/keyboard.svg'
import RecordLine from '@/assets/fluent/regular/record.svg'
import RecordFilled from '@/assets/fluent/filled/record.svg'
import BriefcaseLine from '@/assets/fluent/regular/briefcase.svg'
import BriefcaseFilled from '@/assets/fluent/filled/briefcase.svg'
import AppWindowLine from '@/assets/fluent/regular/app-window.svg'
import AppWindowFilled from '@/assets/fluent/filled/app-window.svg'
import BanLine from '@/assets/fluent/regular/ban.svg'
import BanFilled from '@/assets/fluent/filled/ban.svg'
import ChevronRightLine from '@/assets/fluent/regular/chevron-right.svg'
import ChevronRightFilled from '@/assets/fluent/filled/chevron-right.svg'
import CircleDashedLine from '@/assets/fluent/regular/circle-dashed.svg'
import CircleDashedFilled from '@/assets/fluent/filled/circle-dashed.svg'
import CloseAltLine from '@/assets/fluent/regular/close-alt.svg'
import CloseAltFilled from '@/assets/fluent/filled/close-alt.svg'
import CloudLine from '@/assets/fluent/regular/cloud.svg'
import CloudFilled from '@/assets/fluent/filled/cloud.svg'
import CornerDownRightLine from '@/assets/fluent/regular/corner-down-right.svg'
import CornerDownRightFilled from '@/assets/fluent/filled/corner-down-right.svg'
import DatabaseLine from '@/assets/fluent/regular/database.svg'
import DatabaseFilled from '@/assets/fluent/filled/database.svg'
import FolderLine from '@/assets/fluent/regular/folder.svg'
import FolderFilled from '@/assets/fluent/filled/folder.svg'
import FrameLine from '@/assets/fluent/regular/frame.svg'
import FrameFilled from '@/assets/fluent/filled/frame.svg'
import GaugeLine from '@/assets/fluent/regular/gauge.svg'
import GaugeFilled from '@/assets/fluent/filled/gauge.svg'
import GlobeLine from '@/assets/fluent/regular/globe.svg'
import GlobeFilled from '@/assets/fluent/filled/globe.svg'
import InfoLine from '@/assets/fluent/regular/info.svg'
import InfoFilled from '@/assets/fluent/filled/info.svg'
import MessageSquareLine from '@/assets/fluent/regular/message-square.svg'
import MessageSquareFilled from '@/assets/fluent/filled/message-square.svg'
import MonitorLine from '@/assets/fluent/regular/monitor.svg'
import MonitorFilled from '@/assets/fluent/filled/monitor.svg'
import MoonLine from '@/assets/fluent/regular/moon.svg'
import MoonFilled from '@/assets/fluent/filled/moon.svg'
import MouseLine from '@/assets/fluent/regular/mouse.svg'
import MouseFilled from '@/assets/fluent/filled/mouse.svg'
import MoveHorizontalLine from '@/assets/fluent/regular/move-horizontal.svg'
import MoveHorizontalFilled from '@/assets/fluent/filled/move-horizontal.svg'
import PanelLeftLine from '@/assets/fluent/regular/panel-left.svg'
import PanelLeftFilled from '@/assets/fluent/filled/panel-left.svg'
import PanelLeftContractLine from '@/assets/fluent/regular/panel-left-contract.svg'
import PanelLeftContractFilled from '@/assets/fluent/filled/panel-left-contract.svg'
import PanelLeftExpandLine from '@/assets/fluent/regular/panel-left-expand.svg'
import PanelLeftExpandFilled from '@/assets/fluent/filled/panel-left-expand.svg'
import RefreshCwLine from '@/assets/fluent/regular/refresh-cw.svg'
import RefreshCwFilled from '@/assets/fluent/filled/refresh-cw.svg'
import SearchLine from '@/assets/fluent/regular/search.svg'
import SearchFilled from '@/assets/fluent/filled/search.svg'
import SettingLine from '@/assets/fluent/regular/setting.svg'
import SettingFilled from '@/assets/fluent/filled/setting.svg'
import SplineLine from '@/assets/fluent/regular/spline.svg'
import SplineFilled from '@/assets/fluent/filled/spline.svg'
import SunLine from '@/assets/fluent/regular/sun.svg'
import SunFilled from '@/assets/fluent/filled/sun.svg'
import ToggleLeftLine from '@/assets/fluent/regular/toggle-left.svg'
import ToggleLeftFilled from '@/assets/fluent/filled/toggle-left.svg'
import CloseLine from '@/assets/fluent/regular/close.svg'
import CloseFilled from '@/assets/fluent/filled/close.svg'

/** 图标名称 → { line, filled }：line 为 Fluent Regular 线性图标，filled 为 Fluent Filled 填充图标。 */
export const appIcons = Object.freeze({
  add: Object.freeze({ line: AddLine, filled: AddFilled }),
  'cloud-download': Object.freeze({ line: CloudDownloadLine, filled: CloudDownloadFilled }),
  'cloud-upload': Object.freeze({ line: CloudUploadLine, filled: CloudUploadFilled }),
  check: Object.freeze({ line: CheckLine, filled: CheckFilled }),
  delete: Object.freeze({ line: DeleteLine, filled: DeleteFilled }),
  download: Object.freeze({ line: DownloadLine, filled: DownloadFilled }),
  eye: Object.freeze({ line: EyeLine, filled: EyeFilled }),
  'eye-off': Object.freeze({ line: EyeOffLine, filled: EyeOffFilled }),
  link: Object.freeze({ line: LinkLine, filled: LinkFilled }),
  reset: Object.freeze({ line: ResetLine, filled: ResetFilled }),
  test: Object.freeze({ line: TestLine, filled: TestFilled }),
  upload: Object.freeze({ line: UploadLine, filled: UploadFilled }),
  browser: Object.freeze({ line: BrowserLine, filled: BrowserFilled }),
  code: Object.freeze({ line: CodeLine, filled: CodeFilled }),
  media: Object.freeze({ line: MediaLine, filled: MediaFilled }),
  sparkle: Object.freeze({ line: SparkleLine, filled: SparkleFilled }),
  arrow: Object.freeze({ line: ArrowLine, filled: ArrowFilled }),
  crosshair: Object.freeze({ line: CrosshairLine, filled: CrosshairFilled }),
  keyboard: Object.freeze({ line: KeyboardLine, filled: KeyboardFilled }),
  record: Object.freeze({ line: RecordLine, filled: RecordFilled }),
  briefcase: Object.freeze({ line: BriefcaseLine, filled: BriefcaseFilled }),
  'app-window': Object.freeze({ line: AppWindowLine, filled: AppWindowFilled }),
  ban: Object.freeze({ line: BanLine, filled: BanFilled }),
  'chevron-right': Object.freeze({ line: ChevronRightLine, filled: ChevronRightFilled }),
  'circle-dashed': Object.freeze({ line: CircleDashedLine, filled: CircleDashedFilled }),
  'close-alt': Object.freeze({ line: CloseAltLine, filled: CloseAltFilled }),
  cloud: Object.freeze({ line: CloudLine, filled: CloudFilled }),
  'corner-down-right': Object.freeze({ line: CornerDownRightLine, filled: CornerDownRightFilled }),
  database: Object.freeze({ line: DatabaseLine, filled: DatabaseFilled }),
  folder: Object.freeze({ line: FolderLine, filled: FolderFilled }),
  frame: Object.freeze({ line: FrameLine, filled: FrameFilled }),
  gauge: Object.freeze({ line: GaugeLine, filled: GaugeFilled }),
  globe: Object.freeze({ line: GlobeLine, filled: GlobeFilled }),
  info: Object.freeze({ line: InfoLine, filled: InfoFilled }),
  'message-square': Object.freeze({ line: MessageSquareLine, filled: MessageSquareFilled }),
  monitor: Object.freeze({ line: MonitorLine, filled: MonitorFilled }),
  moon: Object.freeze({ line: MoonLine, filled: MoonFilled }),
  mouse: Object.freeze({ line: MouseLine, filled: MouseFilled }),
  'move-horizontal': Object.freeze({ line: MoveHorizontalLine, filled: MoveHorizontalFilled }),
  'panel-left': Object.freeze({ line: PanelLeftLine, filled: PanelLeftFilled }),
  'panel-left-contract': Object.freeze({ line: PanelLeftContractLine, filled: PanelLeftContractFilled }),
  'panel-left-expand': Object.freeze({ line: PanelLeftExpandLine, filled: PanelLeftExpandFilled }),
  'refresh-cw': Object.freeze({ line: RefreshCwLine, filled: RefreshCwFilled }),
  search: Object.freeze({ line: SearchLine, filled: SearchFilled }),
  setting: Object.freeze({ line: SettingLine, filled: SettingFilled }),
  spline: Object.freeze({ line: SplineLine, filled: SplineFilled }),
  sun: Object.freeze({ line: SunLine, filled: SunFilled }),
  'toggle-left': Object.freeze({ line: ToggleLeftLine, filled: ToggleLeftFilled }),
  close: Object.freeze({ line: CloseLine, filled: CloseFilled })
})

/** 全部图标名称（按注册表定义顺序）。 */
export const APP_ICON_NAMES = Object.freeze(Object.keys(appIcons))

/** 未知图标名统一回退的图标键。 */
export const FALLBACK_APP_ICON = 'circle-dashed'

/** 图标变体：线性 / 填充。 */
export const ICON_VARIANTS = Object.freeze(['line', 'filled'])

/**
 * 按图标名与变体取组件；未知名称回退 `circle-dashed`，未知变体回退线性。
 * @param {string} name 图标键名
 * @param {'line' | 'filled'} [variant] 图标变体
 */
export function getAppIcon(name, variant = 'line') {
  const entry = appIcons[name] ?? appIcons[FALLBACK_APP_ICON]
  return variant === 'filled' ? entry.filled : entry.line
}
