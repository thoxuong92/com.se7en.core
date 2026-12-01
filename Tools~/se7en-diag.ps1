<#
.SYNOPSIS
  Mở một game trên máy Android với chế độ chẩn đoán của các package SE7EN và in các dòng log [SE7EN-DIAG].

.DESCRIPTION
  Tắt app, mở lại với tham số se7en_debug (và các tham số khác nếu có), rồi theo dõi logcat, chỉ giữ các dòng
  chẩn đoán. Bấm Ctrl+C để dừng. Cần adb trong PATH (hoặc truyền -Adb) và máy đã bật USB debugging.

.EXAMPLE
  .\se7en-diag.ps1 com.company.game
  .\se7en-diag.ps1 com.company.game -MaxDebugger
  .\se7en-diag.ps1 com.company.game -Device emulator-5554 -OutFile diag.txt
  .\se7en-diag.ps1 com.company.game -Extra @{ my_arg = "abc" }
#>
param(
    [Parameter(Mandatory = $true)][string]$Package,
    # Activity của Unity 6 (GameActivity). Game dùng Activity kiểu cũ: com.unity3d.player.UnityPlayerActivity
    [string]$Activity = "com.unity3d.player.UnityPlayerGameActivity",
    [string]$Device = "",
    [string]$Adb = "adb",
    # Tự mở Mediation Debugger của AppLovin MAX sau khi MAX khởi tạo xong.
    [switch]$MaxDebugger,
    # Tham số khác truyền cho game, đọc bằng DiagnosticsMode.GetLaunchArg("ten").
    [hashtable]$Extra = @{},
    # Ghi thêm các dòng chẩn đoán ra file.
    [string]$OutFile = "",
    # In mọi dòng log của Unity thay vì chỉ các dòng [SE7EN-DIAG].
    [switch]$All
)

$target = @()
if ($Device) { $target = @("-s", $Device) }

$extras = @("-e", "se7en_debug", "1")
if ($MaxDebugger) { $extras += @("-e", "se7en_max_debugger", "1") }
foreach ($key in $Extra.Keys) { $extras += @("-e", [string]$key, [string]$Extra[$key]) }

[Console]::OutputEncoding = [Text.Encoding]::UTF8
& $Adb @target shell am force-stop $Package
& $Adb @target logcat -c
& $Adb @target shell am start -n "$Package/$Activity" @extras | Out-Host
if ($LASTEXITCODE -ne 0) { Write-Error "Không mở được $Package/$Activity. Kiểm tra tên package và Activity."; exit 1 }

Write-Host "Đang đọc log của $Package (Ctrl+C để dừng)..." -ForegroundColor Cyan
& $Adb @target logcat -s Unity | ForEach-Object {
    if ($All -or $_ -match 'SE7EN-DIAG') {
        # Bỏ phần đầu dòng của logcat (ngày giờ, pid, tag) cho dễ đọc; giữ lại giờ.
        $line = $_ -replace '^\S+\s+(\S+)\s+\d+\s+\d+\s+\w\s+Unity\s*:\s*', '$1  '
        Write-Output $line
        if ($OutFile) { Add-Content -Path $OutFile -Value $line -Encoding UTF8 }
    }
}
