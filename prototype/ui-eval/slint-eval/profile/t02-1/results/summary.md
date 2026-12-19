# T0.2-1 实测汇总（每后端 3 轮，中位数）

协议：`--scroll-test --scroll-ms 6000 --steps 400 --step-ms 16 --settle-ms 400 --warmup-ms 100`，1000 行 ListView，真实 `WM_MOUSEMOVE`+`WM_MOUSEWHEEL(-120)` 经 `PostMessageW` 投递；窗口 `WS_EX_NOACTIVATE`、`SW_SHOWNOACTIVATE`、非置顶、置于 (445,90) 尺寸 1475x950。

## 汇总指标表

| 指标 | software（3 轮中位） | femtovg（3 轮中位） |
|---|---:|---:|
| steps_posted（实际投递步数） | 362.0 | 359.0 |
| phase_span_ms | 6002.0 | 6007.6 |
| step_interval_ms_p50 | 16.450 | 16.641 |
| step_interval_ms_p95 | 17.040 | 17.426 |
| step_interval_ms_max | 22.368 | 18.895 |
| pulse_timer_hz（8ms 探针实际频率） | 111.54 | 59.83 |
| pulse_interval_ms_p50 | 8.537 | 16.723 |
| pulse_interval_ms_p95 | 13.082 | 19.565 |
| pulse_interval_ms_max | 15.614 | 26.214 |
| content_hz（content-y 属性变化/s） | 321.33 | 195.29 |
| content_bursts（近似渲染批次） | 1025.0 | 396.0 |
| content_burst_hz（近似帧率/s） | 171.39 | 66.39 |
| content_burst_interval_ms_p50 | 5.794 | 16.495 |
| content_burst_interval_ms_p95 | 9.330 | 17.450 |
| content_burst_interval_ms_max | 10.595 | 18.968 |
| response_ms_p50（post→content-y 变化） | 0.025 | 0.059 |
| response_ms_p95 | 0.123 | 0.077 |
| response_ms_max | 2.377 | 18.436 |
| frames_after（RenderingNotifier） | 0.0 | 359.0 |
| render_ms_mean | 0.000 | 2.892 |
| render_ms_p50 | 0.000 | 2.651 |
| render_ms_p95 | 0.000 | 4.412 |
| render_ms_p99 | 0.000 | 4.725 |
| render_ms_max | 0.000 | 5.303 |
| cpu_ms（6 s 内进程 CPU） | 1937.5 | 1687.5 |
| cpu_ms_per_step | 5.352 | 4.701 |
| cpu_ms_per_content_change | 1.018 | 1.478 |
| cpu_ms_per_frame | 0.000 | 4.701 |
| cpu_pct_one_core（占单核 %） | 32.28 | 28.06 |
| content_y_start (px) | 0.00 | 0.00 |
| content_y_end (px) | -21470.31 | -21302.62 |
| content_y_final (px) | -21720.00 | -21540.00 |
| delta_y = final - start (px) | -21720.00 | -21540.00 |
| ws_start_mib | 27.31 | 80.22 |
| ws_end_mib | 27.71 | 80.86 |
| commit_start_mib | 10.43 | 148.37 |
| commit_end_mib | 10.73 | 143.21 |
| ext_pws_ready_mib | 9.84 | - |
| ext_pws_active_start_mib | 9.84 | - |
| ext_pws_mid_mib（滚动中） | 9.86 | - |
| ext_pws_active_end_mib | - | - |
| visible_ms（窗口可见时长） | 6875 | 6887 |

## 每轮明细

### software

| 轮 | steps | step_p50/p95/max ms | pulse_hz | 近似帧率 burst_hz | burst_p50/p95/max ms | frames_after | render mean/p95/max ms | CPU ms | CPU/步 ms | CPU%单核 | delta_y px | visible_ms |
|---|---:|---|---:|---:|---|---:|---|---:|---:|---:|---:|---:|
| run1 | 362 | 16.445/17.022/31.854 | 111.28 | 171.39 | 5.794/9.344/18.685 | 0 | 0.000/0.000/0.000 | 1937.5 | 5.352 | 32.28 | -21720.0 | 6878 |
| run2 | 362 | 16.475/17.040/22.368 | 112.54 | 176.46 | 5.428/9.108/10.595 | 0 | 0.000/0.000/0.000 | 1875.0 | 5.180 | 31.24 | -21720.0 | 6875 |
| run3 | 363 | 16.450/17.058/18.765 | 111.54 | 171.16 | 5.919/9.330/10.390 | 0 | 0.000/0.000/0.000 | 1968.8 | 5.424 | 32.80 | -21780.0 | 6869 |

### femtovg

| 轮 | steps | step_p50/p95/max ms | pulse_hz | 近似帧率 burst_hz | burst_p50/p95/max ms | frames_after | render mean/p95/max ms | CPU ms | CPU/步 ms | CPU%单核 | delta_y px | visible_ms |
|---|---:|---|---:|---:|---|---:|---|---:|---:|---:|---:|---:|
| run1 | 359 | 16.605/17.592/18.895 | 59.94 | 66.90 | 16.484/17.649/18.968 | 359 | 2.915/4.428/5.817 | 1671.9 | 4.657 | 27.86 | -21540.0 | 6887 |
| run2 | 358 | 16.641/17.426/30.936 | 59.83 | 66.39 | 16.495/17.450/31.572 | 358 | 2.892/4.412/5.303 | 1718.8 | 4.801 | 28.61 | -21480.0 | 6885 |
| run3 | 359 | 16.688/17.392/18.366 | 59.80 | 64.86 | 16.623/17.357/17.816 | 359 | 2.830/4.335/5.222 | 1687.5 | 4.701 | 28.06 | -21540.0 | 6889 |

## 控制面检查（每轮）

| 后端 | 轮 | noactivate | topmost | foreground_is_ours | notifier | cbt_hook | exit_code | watchdog |
|---|---|---|---|---|---|---|---|---|
| software | run1 | true | false | false | err:The rendering backend does not support rendering notifiers. | installed | clean | - |
| software | run2 | true | false | false | err:The rendering backend does not support rendering notifiers. | installed | clean | - |
| software | run3 | true | false | false | err:The rendering backend does not support rendering notifiers. | installed | clean | - |
| femtovg | run1 | true | false | false | ok | installed | clean | - |
| femtovg | run2 | true | false | false | ok | installed | clean | - |
| femtovg | run3 | true | false | false | ok | installed | clean | - |
