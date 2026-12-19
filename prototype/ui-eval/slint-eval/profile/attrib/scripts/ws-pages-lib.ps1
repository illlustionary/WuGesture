#requires -Version 5.1
# W2 working-set page classifier library (dot-source from ws-pages.ps1 / capture-ws-pages.ps1).
# Enumerates the target process address space with VirtualQueryEx, queries every committed
# region page with QueryWorkingSetEx, resolves mapped file names with GetMappedFileNameW and
# returns raw per-region working-set page counts. Classification happens in PowerShell
# (Get-WsClassifiedSnapshot) so the category rules are visible and editable.

if (-not ("AttribNative" -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public class AttribRegion {
    public ulong Base;
    public ulong Size;
    public uint State;
    public uint Protect;
    public uint Type;
    public ulong WsPages;
    public ulong SharedPages;
    public string MappedPath = "";
    public bool QueryFailed;
}

public class AttribSnapshot {
    public uint Pid;
    public bool Opened;
    public long WorkingSetBytes;
    public long PeakWorkingSetBytes;
    public long PagefileUsage;
    public long PrivateUsage;
    public bool QueryWorkingSetFailed;
    public List<AttribRegion> Regions = new List<AttribRegion>();
}

public static class AttribNative {
    [StructLayout(LayoutKind.Sequential)]
    public struct MEMORY_BASIC_INFORMATION {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint AllocationProtect;
        public IntPtr RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PSAPI_WORKING_SET_EX_INFORMATION {
        public IntPtr VirtualAddress;
        public UIntPtr VirtualAttributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_MEMORY_COUNTERS_EX {
        public uint cb;
        public uint PageFaultCount;
        public UIntPtr PeakWorkingSetSize;
        public UIntPtr WorkingSetSize;
        public UIntPtr QuotaPeakPagedPoolUsage;
        public UIntPtr QuotaPagedPoolUsage;
        public UIntPtr QuotaPeakNonPagedPoolUsage;
        public UIntPtr QuotaNonPagedPoolUsage;
        public UIntPtr PagefileUsage;
        public UIntPtr PeakPagefileUsage;
        public UIntPtr PrivateUsage;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr VirtualQueryEx(IntPtr hProcess, IntPtr lpAddress, out MEMORY_BASIC_INFORMATION lpBuffer, IntPtr dwLength);
    [DllImport("psapi.dll", SetLastError = true)]
    static extern bool QueryWorkingSetEx(IntPtr hProcess, [In, Out] PSAPI_WORKING_SET_EX_INFORMATION[] pv, uint cb);
    [DllImport("psapi.dll", SetLastError = true)]
    static extern bool GetProcessMemoryInfo(IntPtr hProcess, out PROCESS_MEMORY_COUNTERS_EX counters, uint cb);
    [DllImport("psapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern uint GetMappedFileNameW(IntPtr hProcess, IntPtr lpv, StringBuilder lpFilename, uint nSize);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern uint QueryDosDeviceW(string lpDeviceName, StringBuilder lpTargetPath, uint ucchMax);

    const uint PROCESS_QUERY_INFORMATION = 0x0400;
    const uint PROCESS_VM_READ = 0x0010;
    const uint MEM_COMMIT = 0x1000;
    const uint MEM_FREE = 0x10000;

    static Dictionary<string, string> dosMap;

    static string NormalizeDevicePath(string p) {
        if (string.IsNullOrEmpty(p)) return "";
        if (dosMap == null) {
            dosMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (char c = 'A'; c <= 'Z'; c++) {
                StringBuilder sb = new StringBuilder(512);
                string dev = c + ":";
                uint n = QueryDosDeviceW(dev, sb, (uint)sb.Capacity);
                if (n > 0) {
                    string target = sb.ToString();
                    if (!string.IsNullOrEmpty(target) && target.StartsWith("\\", StringComparison.Ordinal))
                        dosMap[target] = dev;
                }
            }
        }
        foreach (var kv in dosMap) {
            if (p.StartsWith(kv.Key, StringComparison.OrdinalIgnoreCase) && p.Length > kv.Key.Length && p[kv.Key.Length] == '\\')
                return kv.Value + p.Substring(kv.Key.Length);
        }
        return p;
    }

    public static AttribSnapshot Capture(uint pid) {
        AttribSnapshot snap = new AttribSnapshot();
        snap.Pid = pid;
        IntPtr h = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, false, pid);
        if (h == IntPtr.Zero) {
            h = OpenProcess(PROCESS_QUERY_INFORMATION, false, pid);
        }
        if (h == IntPtr.Zero) { snap.Opened = false; return snap; }
        snap.Opened = true;
        try {
            PROCESS_MEMORY_COUNTERS_EX pmc;
            uint pmcSize = (uint)Marshal.SizeOf(typeof(PROCESS_MEMORY_COUNTERS_EX));
            if (GetProcessMemoryInfo(h, out pmc, pmcSize)) {
                snap.WorkingSetBytes = (long)pmc.WorkingSetSize.ToUInt64();
                snap.PeakWorkingSetBytes = (long)pmc.PeakWorkingSetSize.ToUInt64();
                snap.PagefileUsage = (long)pmc.PagefileUsage.ToUInt64();
                snap.PrivateUsage = (long)pmc.PrivateUsage.ToUInt64();
            }

            ulong addr = 0;
            const ulong maxAddr = 0x7FFFFFFF0000UL;
            int mbiSize = Marshal.SizeOf(typeof(MEMORY_BASIC_INFORMATION));
            StringBuilder pathBuf = new StringBuilder(1024);
            while (addr < maxAddr) {
                MEMORY_BASIC_INFORMATION mbi;
                IntPtr r = VirtualQueryEx(h, (IntPtr)(long)addr, out mbi, (IntPtr)mbiSize);
                if (r == IntPtr.Zero) {
                    addr += 0x10000UL;
                    continue;
                }
                ulong baseAddr = (ulong)mbi.BaseAddress.ToInt64();
                ulong regionSize = (ulong)mbi.RegionSize.ToInt64();
                if (regionSize == 0) break;
                if (mbi.State != MEM_FREE) {
                    AttribRegion reg = new AttribRegion();
                    reg.Base = baseAddr;
                    reg.Size = regionSize;
                    reg.State = mbi.State;
                    reg.Protect = mbi.Protect;
                    reg.Type = mbi.Type;
                    if (mbi.State == MEM_COMMIT && (mbi.Type == 0x1000000 || mbi.Type == 0x40000)) {
                        pathBuf.Length = 0;
                        uint n = GetMappedFileNameW(h, (IntPtr)(long)baseAddr, pathBuf, (uint)pathBuf.Capacity);
                        if (n > 0) reg.MappedPath = NormalizeDevicePath(pathBuf.ToString());
                    }
                    if (mbi.State == MEM_COMMIT) {
                        ulong pages = (regionSize + 4095UL) / 4096UL;
                        const int chunk = 65536;
                        ulong done = 0;
                        while (done < pages) {
                            int cur = (int)Math.Min((ulong)chunk, pages - done);
                            PSAPI_WORKING_SET_EX_INFORMATION[] arr = new PSAPI_WORKING_SET_EX_INFORMATION[cur];
                            for (int j = 0; j < cur; j++) {
                                arr[j].VirtualAddress = (IntPtr)(long)(baseAddr + (done + (ulong)j) * 4096UL);
                                arr[j].VirtualAttributes = UIntPtr.Zero;
                            }
                            bool ok = QueryWorkingSetEx(h, arr, (uint)(cur * 16));
                            if (!ok) { reg.QueryFailed = true; snap.QueryWorkingSetFailed = true; break; }
                            for (int j = 0; j < cur; j++) {
                                ulong flags = (ulong)arr[j].VirtualAttributes.ToUInt64();
                                if ((flags & 1UL) != 0UL) {
                                    reg.WsPages++;
                                    if (((flags >> 15) & 1UL) != 0UL) reg.SharedPages++;
                                }
                            }
                            done += (ulong)cur;
                        }
                    }
                    snap.Regions.Add(reg);
                }
                ulong next = baseAddr + regionSize;
                if (next <= addr) break;
                addr = next;
            }
        } finally {
            CloseHandle(h);
        }
        return snap;
    }
}
'@ -Language CSharp
}

function Get-WsClassifiedSnapshot {
    param(
        [Parameter(Mandatory = $true)][int]$ProcessId,
        [string]$ExeName = "",
        [string[]]$GraphicsPatterns = @(
            '^opengl32\.dll$', '^atio6axx\.dll$', '^atioglxx\.dll$', '^aticfx32\.dll$', '^aticfx64\.dll$',
            '^atidxx32\.dll$', '^atidxx64\.dll$', '^nvoglv32\.dll$', '^nvoglv64\.dll$', '^nvoglshim64\.dll$',
            '^nvapi64\.dll$', '^nvwgf2umx\.dll$', '^nvwgf2um\.dll$', '^ig[dcpdn][^\\]*\.dll$', '^igdumd[^\\]*\.dll$',
            '^libegl\.dll$', '^libglesv2\.dll$', '^vulkan-1\.dll$', '^dxgi\.dll$', '^d3d9\.dll$', '^d3d11\.dll$',
            '^d3d12\.dll$', '^d3dcompiler[^\\]*\.dll$', '^dwrite\.dll$', '^amdxc[^\\]*\.dll$', '^amdvlk[^\\]*\.dll$',
            '^glu32\.dll$', '^gdi32[^\\]*\.dll$'
        ),
        [switch]$IncludeRegions
    )
    $snap = [AttribNative]::Capture([uint32]$ProcessId)
    if (-not $snap.Opened) { throw "OpenProcess failed for PID $ProcessId (same-user GUI process and 64-bit PowerShell required)." }
    $CATS = @('image_exe', 'image_other_dll', 'image_graphics_driver', 'font_mapped', 'mapped_other_file', 'mapped_unnamed', 'private', 'image_unknown')
    $catPages = @{}
    $catShared = @{}
    foreach ($c in $CATS) { $catPages[$c] = [uint64]0; $catShared[$c] = [uint64]0 }
    $byPath = @{}
    $regions = New-Object System.Collections.Generic.List[object]
    $fontRegex = '\.(ttf|ttc|otf|fon|pfb)$'
    foreach ($r in $snap.Regions) {
        $wsBytes = [uint64]$r.WsPages * [uint64]4096
        if ($wsBytes -eq 0) { continue }
        $path = [string]$r.MappedPath
        $leaf = if ($path) { [System.IO.Path]::GetFileName($path) } else { "" }
        $cat = $null
        if ($r.Type -eq 0x1000000) {
            if (-not $path) { $cat = 'image_unknown' }
            elseif ($ExeName -and ($leaf -ieq $ExeName)) { $cat = 'image_exe' }
            else {
                $isGfx = $false
                foreach ($pat in $GraphicsPatterns) { if ($leaf -imatch $pat) { $isGfx = $true; break } }
                if ($isGfx) { $cat = 'image_graphics_driver' } else { $cat = 'image_other_dll' }
            }
        } elseif ($r.Type -eq 0x40000) {
            if (-not $path) { $cat = 'mapped_unnamed' }
            elseif (($path -imatch $fontRegex) -or ($path -imatch '\\fonts\\')) { $cat = 'font_mapped' }
            else { $cat = 'mapped_other_file' }
        } else {
            $cat = 'private'
        }
        $catPages[$cat] += [uint64]$r.WsPages
        $catShared[$cat] += [uint64]$r.SharedPages
        $key = if ($path) { $path } elseif ($r.Type -eq 0x20000) { '<private/anonymous>' } elseif ($r.Type -eq 0x40000) { '<mapped unnamed>' } else { '<unknown>' }
        if (-not $byPath.ContainsKey($key)) {
            $byPath[$key] = [pscustomobject]@{ path = $key; category = $cat; ws_pages = [uint64]0; shared_pages = [uint64]0; regions = 0 }
        }
        $byPath[$key].ws_pages += [uint64]$r.WsPages
        $byPath[$key].shared_pages += [uint64]$r.SharedPages
        $byPath[$key].regions += 1
        $regions.Add([pscustomobject]@{
            base = ('0x{0:X}' -f $r.Base); size = $r.Size; state = ('0x{0:X}' -f $r.State); protect = ('0x{0:X}' -f $r.Protect)
            type = $(if ($r.Type -eq 0x1000000) { 'IMAGE' } elseif ($r.Type -eq 0x40000) { 'MAPPED' } elseif ($r.Type -eq 0x20000) { 'PRIVATE' } else { ('0x{0:X}' -f $r.Type) })
            category = $cat; mapped_path = $path; ws_pages = [uint64]$r.WsPages; shared_pages = [uint64]$r.SharedPages; ws_bytes = $wsBytes; query_failed = [bool]$r.QueryFailed
        })
    }
    $totalPages = [uint64]0
    foreach ($c in $CATS) { $totalPages += $catPages[$c] }
    $totalFromPages = [int64]($totalPages * [uint64]4096)

    $categories = [ordered]@{}
    foreach ($c in $CATS) {
        $bytes = [int64]($catPages[$c] * [uint64]4096)
        $pct = if ($totalFromPages -gt 0) { [math]::Round(100.0 * $bytes / $totalFromPages, 2) } else { 0.0 }
        $categories[$c] = [ordered]@{
            ws_bytes = $bytes
            ws_mib = [math]::Round($bytes / 1MB, 3)
            ws_pages = $catPages[$c]
            shared_pages = $catShared[$c]
            pct_of_ws = $pct
        }
    }
    $byPathList = @($byPath.Values | Sort-Object -Property ws_pages -Descending)
    $fonts = @($byPathList | Where-Object { $_.category -eq 'font_mapped' } | ForEach-Object {
        [ordered]@{ path = $_.path; ws_bytes = [int64]($_.ws_pages * [uint64]4096); ws_mib = [math]::Round(($_.ws_pages * [uint64]4096) / 1MB, 3); ws_pages = $_.ws_pages; regions = $_.regions }
    })
    $gfx = @($byPathList | Where-Object { $_.category -eq 'image_graphics_driver' } | ForEach-Object {
        [ordered]@{ path = $_.path; ws_bytes = [int64]($_.ws_pages * [uint64]4096); ws_mib = [math]::Round(($_.ws_pages * [uint64]4096) / 1MB, 3); ws_pages = $_.ws_pages; regions = $_.regions }
    })
    $modulesByWs = @($byPathList | Where-Object { $_.category -in @('image_exe', 'image_other_dll', 'image_graphics_driver') } | Select-Object -First 25 | ForEach-Object {
        [ordered]@{ module = [System.IO.Path]::GetFileName($_.path); path = $_.path; category = $_.category; ws_bytes = [int64]($_.ws_pages * [uint64]4096); ws_mib = [math]::Round(($_.ws_pages * [uint64]4096) / 1MB, 3); ws_pages = $_.ws_pages; shared_pages = $_.shared_pages }
    })
    $mappedOther = @($byPathList | Where-Object { $_.category -in @('mapped_other_file', 'mapped_unnamed') } | Select-Object -First 25 | ForEach-Object {
        [ordered]@{ path = $_.path; category = $_.category; ws_bytes = [int64]($_.ws_pages * [uint64]4096); ws_mib = [math]::Round(($_.ws_pages * [uint64]4096) / 1MB, 3); ws_pages = $_.ws_pages }
    })

    # Get-Process -Module top 10 by image size (virtual module size, not working set).
    $topModulesByImageSize = @()
    try {
        $proc = Get-Process -Id $ProcessId -ErrorAction Stop
        $mods = @($proc.Modules | Sort-Object -Property ModuleMemorySize -Descending | Select-Object -First 10)
        $topModulesByImageSize = @($mods | ForEach-Object {
            $m = $_
            $hit = $byPathList | Where-Object { $_.path -ieq $m.FileName } | Select-Object -First 1
            [ordered]@{
                module = $m.ModuleName
                path = $m.FileName
                module_memory_size_bytes = [int64]$m.ModuleMemorySize
                module_memory_size_mib = [math]::Round($m.ModuleMemorySize / 1MB, 2)
                measured_ws_bytes = if ($hit) { [int64]($hit.ws_pages * [uint64]4096) } else { $null }
                measured_ws_mib = if ($hit) { [math]::Round(($hit.ws_pages * [uint64]4096) / 1MB, 2) } else { $null }
            }
        })
    } catch {
        Write-Warning "Get-Process -Module failed: $($_.Exception.Message)"
    }

    $result = [ordered]@{
        label = ""
        pid = $ProcessId
        timestamp = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss.fff")
        open_process_ok = [bool]$snap.Opened
        query_working_set_failed = [bool]$snap.QueryWorkingSetFailed
        working_set_bytes = [int64]$snap.WorkingSetBytes
        working_set_mib = [math]::Round($snap.WorkingSetBytes / 1MB, 3)
        page_total_from_pages_bytes = $totalFromPages
        page_total_from_pages_mib = [math]::Round($totalFromPages / 1MB, 3)
        reconciliation_diff_bytes = [int64]($snap.WorkingSetBytes - $totalFromPages)
        pagefile_usage_bytes = [int64]$snap.PagefileUsage
        private_usage_bytes = [int64]$snap.PrivateUsage
        peak_working_set_bytes = [int64]$snap.PeakWorkingSetBytes
        total_pages = $totalPages
        regions_committed = @($snap.Regions | Where-Object { $_.State -eq 0x1000 }).Count
        categories = $categories
        fonts = $fonts
        gfx_modules = $gfx
        modules_by_measured_ws_top25 = $modulesByWs
        mapped_other_top25 = $mappedOther
        get_process_modules_top10_by_image_size = $topModulesByImageSize
        regions_path = $null
    }
    if ($IncludeRegions) { $result.Add("regions", $regions) }
    return $result
}
