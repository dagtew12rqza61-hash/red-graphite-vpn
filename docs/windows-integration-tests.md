# Windows TUN integration test

This is a manual, destructive-to-network-state integration test for the sing-box TUN engine. Run it on a disposable Windows 10/11 machine or VM first. It requires an administrator PowerShell session and a valid sing-box TUN configuration for a test profile.

The script:
1. Captures the active Windows route table and DNS server settings.
2. Checks that the supplied config contains a TUN inbound with `auto_route=true`, then runs `sing-box check`.
3. Starts sing-box and waits until the route to the probe IP resolves through the named TUN adapter.
4. Performs an explicit DNS query to the probe IP.
5. Stops the engine and compares the route table and DNS server settings with the original snapshots.

It does not modify Windows DNS adapter settings itself. It does not yet capture packets or prove the absence of all DNS leaks. A successful DNS query plus a TUN route is a functional smoke test, not a packet-level leak audit. It also launches sing-box directly; it does not exercise the Avalonia UI or prove app-level recovery from a crash.

## Prepare

- Install the current Xray/sing-box engines using the application.
- Obtain a valid TUN JSON config for a disposable test profile. The config contains credentials; keep it outside the repository and delete it securely after the test. Do not upload it to GitHub or attach it to bug reports.
- Confirm the TUN interface alias. The current generator sets `interface_name` to `RedGraphite`; Windows may expose a slightly different alias depending on the sing-box/Wintun version. Check with `Get-NetAdapter`.
- Disconnect any existing VPN client before starting.

## Run

Open PowerShell as Administrator:

```powershell
Get-NetAdapter | Format-Table Name, InterfaceDescription, Status, ifIndex
```

Then run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\tests\windows\Invoke-VpnTunIntegrationTest.ps1 -SingBoxPath "$env:LOCALAPPDATA\RedGraphite\engines\sing-box\sing-box.exe" -ConfigPath "C:\SecureTest\sing-box-tun.json" -TunInterfaceAlias "RedGraphite" -ConfirmNetworkChanges
```

The script requires explicit `-ConfirmNetworkChanges` because sing-box temporarily installs routes. It always attempts to stop the child process and verify route/DNS restoration. If the restore check fails, inspect the Windows route table and DNS settings immediately and reboot the test VM before using it for normal work.

## Pass criteria

- sing-box config validation succeeds.
- The route to the probe IP uses the expected TUN adapter.
- The DNS query succeeds.
- After engine shutdown, the active route table and DNS adapter server settings match their pre-test snapshots.

## Not covered yet

- Packet capture / DNS leak proof.
- IPv6 leak checks and IPv6 route restoration.
- Sleep/resume, Wi-Fi to Ethernet transitions and DHCP renewals.
- UI Connect/Disconnect behavior and app crash recovery.
- Firewall kill switch or forced-network-lockdown behavior.
- Xray system proxy mode.
