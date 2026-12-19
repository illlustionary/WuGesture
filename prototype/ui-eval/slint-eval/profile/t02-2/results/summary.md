# T0.2-2 summary (3 runs, medians; MiB; CPU ms per 5 s static window)


## software

| mode | state | WS | PWS | Commit | threads | handles | static CPU ms/5s | runs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| default-hide | B | 26.95 | 9.22 | 10.08 | 8 | 226 | 0 | 3 |
| until-quit-hide | B | 27.38 | 9.54 | 10.39 | 8 | 226 | 0 | 3 |
| until-quit-hide | H | 27.40 | 9.54 | 10.39 | 8 | 226 | 0 | 3 |
| until-quit-hide | R | 27.49 | 9.61 | 10.46 | 8 | 226 | 0 | 3 |
| until-quit-drop | B | 27.45 | 9.57 | 10.45 | 8 | 226 | 0 | 3 |
| until-quit-drop | D | 21.83 | 3.72 | 4.66 | 8 | 224 | 0 | 3 |
| until-quit-drop | R | 27.84 | 9.71 | 10.58 | 8 | 226 | 0 | 3 |
| tray-hide | B | 28.25 | 9.68 | 10.57 | 8 | 245 | 0 | 3 |
| tray-hide | H | 28.27 | 9.68 | 10.57 | 8 | 245 | 0 | 3 |
| tray-hide | R | 28.38 | 9.75 | 10.64 | 8 | 245 | 0 | 3 |
| tray-drop | B | 27.82 | 9.34 | 10.22 | 8 | 245 | 0 | 3 |
| tray-drop | D | 22.10 | 3.39 | 4.25 | 8 | 243 | 0 | 3 |
| tray-drop | R | 28.12 | 9.42 | 10.31 | 8 | 245 | 0 | 3 |

## femtovg

| mode | state | WS | PWS | Commit | threads | handles | static CPU ms/5s | runs |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| default-hide | B | 82.49 | 55.72 | 144.38 | 7 | 2456 | 0 | 3 |
| until-quit-hide | B | 81.75 | 54.92 | 142.56 | 7 | 2456 | 0 | 3 |
| until-quit-hide | H | 81.68 | 54.83 | 142.40 | 7 | 2456 | 0 | 3 |
| until-quit-hide | R | 81.69 | 54.82 | 142.40 | 7 | 2460 | 0 | 3 |
| until-quit-drop | B | 80.57 | 53.77 | 142.69 | 7 | 2456 | 0 | 3 |
| until-quit-drop | D | 66.27 | 39.18 | 113.62 | 7 | 1379 | 0 | 3 |
| until-quit-drop | R | 77.61 | 50.51 | 139.49 | 7 | 2484 | 0 | 3 |
| tray-hide | B | 82.14 | 55.19 | 143.60 | 7 | 2460 | 0 | 3 |
| tray-hide | H | 82.08 | 55.12 | 143.53 | 7 | 2460 | 0 | 3 |
| tray-hide | R | 82.12 | 55.12 | 143.53 | 7 | 2464 | 0 | 3 |
| tray-drop | B | 81.31 | 54.37 | 142.82 | 7 | 2460 | 0 | 3 |
| tray-drop | D | 67.03 | 39.80 | 107.63 | 7 | 1383 | 0 | 3 |
| tray-drop | R | 78.11 | 50.86 | 138.80 | 7 | 2492 | 0 | 3 |

## Transitions / control

| backend | mode | run | exit | hide→loop return ms | visible B ms | visible R ms | frames H | frames R | heartbeats | reshow source | tray msg visible@350ms | noactivate=false tags | topmost/fg events | leftover |
|---|---|---:|---|---:|---:|---:|---:|---:|---:|---|---|---|---|---:|
| software | default-hide | 1 | clean | 3 | 7293 |  |  |  | 7 |  |  | JUST_HIDDEN | 0 |  |
| software | default-hide | 2 | clean | 6 | 7299 |  |  |  | 7 |  |  | JUST_HIDDEN | 0 |  |
| software | default-hide | 3 | clean | 8 | 7284 |  |  |  | 7 |  |  | JUST_HIDDEN | 0 |  |
| software | until-quit-hide | 1 | clean |  | 7291 | 7681 | 0 | 0 | 22 |  |  | HIDDEN|RESHOWN_AT_CALL | 0 |  |
| software | until-quit-hide | 2 | clean |  | 7289 | 7679 | 0 | 0 | 22 |  |  | HIDDEN|RESHOWN_AT_CALL | 0 |  |
| software | until-quit-hide | 3 | clean |  | 7279 | 7703 | 0 | 0 | 22 |  |  | HIDDEN|RESHOWN_AT_CALL | 0 |  |
| software | until-quit-drop | 1 | clean |  | 7286 | 7663 |  | 0 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| software | until-quit-drop | 2 | clean |  | 7290 | 7668 |  | 0 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| software | until-quit-drop | 3 | clean |  | 7293 | 7662 |  | 0 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| software | tray-hide | 1 | clean |  | 7428 | 7675 | 0 | 0 | 22 | tray_wndproc_message | true | HIDDEN | 0 |  |
| software | tray-hide | 2 | clean |  | 7405 | 7755 | 0 | 0 | 22 | tray_wndproc_message | true | HIDDEN | 0 |  |
| software | tray-hide | 3 | clean |  | 7404 | 7670 | 0 | 0 | 22 | tray_wndproc_message | true | HIDDEN | 0 |  |
| software | tray-drop | 1 | clean |  | 7398 | 7653 |  | 0 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| software | tray-drop | 2 | clean |  | 7414 | 7671 |  | 0 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| software | tray-drop | 3 | clean |  | 7409 | 7657 |  | 0 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| femtovg | default-hide | 1 | clean | 34 | 7528 |  |  |  | 7 |  |  | JUST_HIDDEN | 0 |  |
| femtovg | default-hide | 2 | clean | 40 | 7550 |  |  |  | 6 |  |  | JUST_HIDDEN | 0 |  |
| femtovg | default-hide | 3 | clean | 41 | 7557 |  |  |  | 7 |  |  | JUST_HIDDEN | 0 |  |
| femtovg | until-quit-hide | 1 | clean |  | 7515 | 7701 | 0 | 0 | 22 |  |  | HIDDEN|RESHOWN_AT_CALL | 0 |  |
| femtovg | until-quit-hide | 2 | clean |  | 7519 | 7692 | 0 | 0 | 22 |  |  | HIDDEN|RESHOWN_AT_CALL | 0 |  |
| femtovg | until-quit-hide | 3 | clean |  | 7499 | 7713 | 0 | 0 | 22 |  |  | HIDDEN|RESHOWN_AT_CALL | 0 |  |
| femtovg | until-quit-drop | 1 | clean |  | 7501 | 7672 |  | 11 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| femtovg | until-quit-drop | 2 | clean |  | 7515 | 7664 |  | 10 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| femtovg | until-quit-drop | 3 | clean |  | 7564 | 7701 |  | 10 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| femtovg | tray-hide | 1 | clean |  | 7665 | 7668 | 0 | 0 | 22 | tray_wndproc_message | true | HIDDEN | 0 |  |
| femtovg | tray-hide | 2 | clean |  | 7658 | 7682 | 0 | 0 | 22 | tray_wndproc_message | true | HIDDEN | 0 |  |
| femtovg | tray-hide | 3 | clean |  | 7628 | 7672 | 0 | 0 | 22 | tray_wndproc_message | true | HIDDEN | 0 |  |
| femtovg | tray-drop | 1 | clean |  | 7690 | 7666 |  | 11 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| femtovg | tray-drop | 2 | clean |  | 7650 | 7662 |  | 11 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
| femtovg | tray-drop | 3 | clean |  | 7651 | 7697 |  | 11 | 22 |  |  | HIDDEN_BEFORE_DROP | 0 |  |
