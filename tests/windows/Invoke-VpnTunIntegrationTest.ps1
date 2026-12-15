[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$SingBoxPath,
    [Parameter(Mandatory=$true)][string]$ConfigPath,
    [Parameter(Mandatory=$true)][string]$TunInterfaceAlias,
    [string]$ProbeIp = "1.1.1.1",
    [string]$DnsProbeName = "example.com",
    [int]$StartupTimeoutSeconds = 30,
    [int]$RestoreTimeoutSeconds = 45,
    [switch]$ConfirmNetworkChanges
)
$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Assert-Administrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw "Run this test from an elevated PowerShell session."
    }
}
function Get-RouteSnapshot {
    @(Get-NetRoute -PolicyStore ActiveStore | ForEach-Object {
        "$($_.AddressFamily)|$($_.DestinationPrefix)|$($_.InterfaceIndex)|$($_.NextHop)|$($_.RouteMetric)"
    } | Sort-Object -Unique)
}
function Get-DnsSnapshot {
    @(Get-DnsClientServerAddress | ForEach-Object {
        $servers = @($_.ServerAddresses) -join ","
        "$($_.InterfaceIndex)|$($_.AddressFamily)|$servers"
    } | Sort-Object -Unique)
}
function Test-RouteUsesTun {
    $route = Find-NetRoute -RemoteIPAddress $ProbeIp |
        Where-Object { $_.PSObject.Properties.Name -contains "InterfaceAlias" } |
        Select-Object -First 1
    if ($null -eq $route) { return $false }
    return [string]::Equals([string]$route.InterfaceAlias, $TunInterfaceAlias, [StringComparison]::OrdinalIgnoreCase)
}
function Wait-ForCondition([scriptblock]$Condition, [int]$TimeoutSeconds, [string]$FailureMessage) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        if (& $Condition) { return }
        Start-Sleep -Seconds 1
    } while ((Get-Date) -lt $deadline)
    throw $FailureMessage
}

if (-not $ConfirmNetworkChanges) {
    throw "This test starts a TUN engine and temporarily changes Windows routes. Re-run with -ConfirmNetworkChanges after reviewing the test config."
}
if ($env:OS -ne "Windows_NT") { throw "Windows 10/11 is required." }
Assert-Administrator
$SingBoxPath = [IO.Path]::GetFullPath($SingBoxPath)
$ConfigPath = [IO.Path]::GetFullPath($ConfigPath)
if (-not (Test-Path -LiteralPath $SingBoxPath -PathType Leaf)) { throw "sing-box executable not found." }
if (-not (Test-Path -LiteralPath $ConfigPath -PathType Leaf)) { throw "TUN config file not found." }

$config = Get-Content -LiteralPath $ConfigPath -Raw | ConvertFrom-Json
$tunInbounds = @($config.inbounds | Where-Object { $_.type -eq "tun" -and $_.auto_route -eq $true })
if ($tunInbounds.Count -eq 0) { throw "Config must contain a sing-box TUN inbound with auto_route=true." }
$null = & $SingBoxPath check -c $ConfigPath 2>&1
if ($LASTEXITCODE -ne 0) { throw "sing-box config validation failed. Output is intentionally not printed because config diagnostics may contain sensitive data." }

$baselineRoutes = Get-RouteSnapshot
$baselineDns = Get-DnsSnapshot
$stdoutLog = Join-Path $env:TEMP ("red-graphite-singbox-" + [guid]::NewGuid().ToString("N") + ".out.log")
$stderrLog = Join-Path $env:TEMP ("red-graphite-singbox-" + [guid]::NewGuid().ToString("N") + ".err.log")
$engine = $null
$testFailure = $null
$restoreFailure = $null

Write-Host "[1/5] Baseline captured: $($baselineRoutes.Count) routes; $($baselineDns.Count) DNS adapter entries."
try {
    Write-Host "[2/5] Starting sing-box TUN engine..."
    $engine = Start-Process -FilePath $SingBoxPath -ArgumentList ('run -c "' + $ConfigPath + '"' ) -WorkingDirectory (Split-Path -Parent $SingBoxPath) -PassThru -WindowStyle Hidden -RedirectStandardOutput $stdoutLog -RedirectStandardError $stderrLog
    Wait-ForCondition {
        $engine.Refresh()
        if ($engine.HasExited) { throw "sing-box exited during startup (exit code $($engine.ExitCode))." }
        Test-RouteUsesTun
    } $StartupTimeoutSeconds "Route to $ProbeIp did not switch to TUN interface '$TunInterfaceAlias'."
    Write-Host "[3/5] Route probe is using TUN interface '$TunInterfaceAlias'."

    $resolved = Resolve-DnsName -Name $DnsProbeName -Server $ProbeIp -Type A -DnsOnly -NoHostsFile -ErrorAction Stop | Where-Object { $_.IPAddress } | Select-Object -First 1
    if ($null -eq $resolved) { throw "DNS probe returned no IPv4 address." }
    Write-Host "[4/5] DNS query to $ProbeIp succeeded for $DnsProbeName."
    $engine.Refresh()
    if ($engine.HasExited) { throw "sing-box exited before disconnect test." }
}
catch {
    $testFailure = $_
}
finally {
    if ($null -ne $engine) {
        try {
            $engine.Refresh()
            if (-not $engine.HasExited) {
                Stop-Process -Id $engine.Id -Force
                if (-not $engine.WaitForExit(15000)) { throw "sing-box process did not stop." }
            }
        }
        catch { $restoreFailure = $_ }
    }
    try {
        Wait-ForCondition {
            $routesRestored = @((Compare-Object -ReferenceObject $baselineRoutes -DifferenceObject (Get-RouteSnapshot))).Count -eq 0
            $dnsRestored = @((Compare-Object -ReferenceObject $baselineDns -DifferenceObject (Get-DnsSnapshot))).Count -eq 0
            $routesRestored -and $dnsRestored
        } $RestoreTimeoutSeconds "Windows route table or DNS adapter settings did not return to the captured baseline."
    }
    catch { $restoreFailure = $_ }
    Remove-Item -LiteralPath $stdoutLog,$stderrLog -Force -ErrorAction SilentlyContinue
}
if ($null -ne $restoreFailure) {
    Write-Error "RESTORE CHECK FAILED: $($restoreFailure.Exception.Message)"
    throw "Network state restoration could not be verified. Inspect Windows routes and DNS immediately."
}
Write-Host "[5/5] Disconnect completed; route table and DNS settings match the baseline." -ForegroundColor Green
if ($null -ne $testFailure) { throw $testFailure }

[pscustomobject]@{
    Result = "PASS"
    Engine = "sing-box"
    TunInterface = $TunInterfaceAlias
    RouteProbe = $ProbeIp
    DnsProbe = $DnsProbeName
    RoutesRestored = $true
    DnsSettingsRestored = $true
}
