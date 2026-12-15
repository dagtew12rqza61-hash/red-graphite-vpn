# RED GRAPHITE VPN

Modern multi-protocol VPN client for Windows, built with C# and Avalonia UI.

> **Project status: early development / integration preview.** The current branch contains DPAPI-backed profile credentials, persistent subscriptions, automatic refresh/reconciliation, Xray and sing-box config generators, native config validation, process supervision and desktop connect/disconnect controls. A production-ready VPN release is not yet available: engine binaries are not bundled, TUN behavior has not been validated on real Windows machines, and kill-switch/failure-recovery tests remain outstanding.

## Architecture

- **UI:** C# / Avalonia UI
- **Application core:** C# domain and orchestration interfaces
- **VPN engines:** Xray and sing-box as isolated child processes
- **Storage:** SQLite for profile/subscription metadata; Windows DPAPI CurrentUser for secrets and subscription URLs
- **TUN:** sing-box TUN inbound with automatic route management and DNS hijack
- **Subscriptions:** HTTP(S), bounded download, URI/Base64 parsing, periodic refresh and reconciliation
- **DPI processing:** independent optional module, not implemented
- **CI:** GitHub Actions on Windows

## Implemented in this branch

- Import URI profiles: VLESS (including Reality parameters), VMess JSON, Shadowsocks, Trojan, SOCKS and HTTP/HTTPS proxy forms.
- Extract credentials into a transient payload and store it in Windows DPAPI. SQLite profile rows retain only a vault reference.
- Persist subscription metadata in SQLite; subscription URLs are DPAPI-protected.
- Refresh subscriptions periodically; reconcile profile additions/changes/removals. Removed profiles are deleted only after a complete parse with no rejected entries.
- Generate initial Xray configs for VLESS, VMess, Reality, Trojan, Shadowsocks, SOCKS and HTTP.
- Generate initial sing-box configs for VLESS, VMess, Reality, Trojan, Shadowsocks, SOCKS and HTTP; TUN mode enables automatic routes and DNS hijacking.
- Validate configs with native engine commands before process launch (xray run -test, sing-box check).
- Launch/stop engines as child processes, capture stdout/stderr and clean temporary config files after exit.
- Desktop UI: URI import, subscription add/refresh, profile selection, engine path, connect/disconnect, status and log panel.

## Important limitations

- Engine executables must be supplied separately under engines/sing-box/sing-box.exe and engines/xray/xray.exe (or selected by editing the path field). Automatic download, signature verification and update are not implemented.
- Generated sing-box configuration targets the current 1.14+ DNS schema. Validate with the exact engine binary shipped by a future release.
- sing-box TUN uses its own auto_route/DNS behavior. Real Windows route/DNS rollback, elevation behavior, sleep/resume and network-change recovery still require integration tests.
- Xray mode provides a local SOCKS inbound; it does not create a system-wide tunnel or automatically change Windows proxy settings.
- No kill switch, firewall lockdown, traffic statistics, watchdog, per-app routing or complete proxy bypass policy yet.
- Profile URI parsing covers common formats, not every vendor extension or all JSON/YAML formats.
- WireGuard and OpenVPN are not yet integrated.

## Development

Requirements:
- .NET 8 SDK
- Windows for DPAPI and full system-integration tests
- sing-box 1.14+ for the current generated DNS/TUN configuration
- Xray-core for Xray mode

Build:

```powershell
dotnet restore RedGraphite.sln
dotnet build RedGraphite.sln --configuration Release
dotnet test RedGraphite.sln --configuration Release
```

Run:

```powershell
dotnet run --project src/RedGraphite.App
```

## Compatibility

The minimum supported Windows release is **not yet declared**. The first Windows 10 release was 1507, not 1504. Older Windows 10 builds must not be considered supported until build and real-machine tests pass. Current sing-box TUN DNS behavior relies on features documented for sing-box 1.14+.

## Security principles

- Never store credentials or subscription tokens in SQLite metadata or logs.
- Protect secrets and subscription URLs with Windows DPAPI CurrentUser scope.
- Validate generated engine configurations before process launch.
- Keep engine processes isolated and remove temporary configuration files after shutdown.
- Make system routing behavior explicit; do not claim kill-switch protection until implemented and tested.
- Verify downloaded engine binaries and review third-party licenses before redistribution.

## License

The application code is licensed under MIT. Third-party components retain their own licenses; see THIRD-PARTY-NOTICES.md.
