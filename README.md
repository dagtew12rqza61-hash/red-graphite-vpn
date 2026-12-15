# RED GRAPHITE VPN

Modern multi-protocol VPN client for Windows, built with C# and Avalonia UI.

> **Project status: early development / integration preview.** The current branch contains DPAPI-backed profile credentials, persistent subscriptions, automatic refresh/reconciliation, Xray and sing-box config generators, native config validation, process supervision, an official engine installer and desktop connect/disconnect controls. A production-ready VPN release is not yet available: TUN behavior has not been validated on real Windows machines, and kill-switch/failure-recovery tests remain outstanding.

## Architecture

- **UI:** C# / Avalonia UI
- **Application core:** C# domain and orchestration interfaces
- **VPN engines:** Xray and sing-box as isolated child processes
- **Storage:** SQLite for profile/subscription metadata; Windows DPAPI CurrentUser for secrets and subscription URLs
- **TUN:** sing-box TUN inbound with automatic route management and DNS hijack
- **Subscriptions:** HTTP(S), bounded download, URI/Base64 parsing, periodic refresh and reconciliation
- **Engine provisioning:** official GitHub stable releases, SHA-256 verification, safe archive extraction and staged installation
- **DPI processing:** independent optional module, not implemented
- **CI:** GitHub Actions on Windows

## Implemented

- Import URI profiles: VLESS (including Reality parameters), VMess JSON, Shadowsocks, Trojan, SOCKS and HTTP/HTTPS proxy forms.
- Extract credentials into a transient payload and store them in Windows DPAPI. SQLite profile rows retain only a vault reference.
- Persist subscription metadata in SQLite; subscription URLs are DPAPI-protected.
- Refresh subscriptions periodically; reconcile profile additions/changes/removals. Removed profiles are deleted only after a complete parse with no rejected entries.
- Generate initial Xray configs for VLESS, VMess, Reality, Trojan, Shadowsocks, SOCKS and HTTP.
- Generate initial sing-box configs for VLESS, VMess, Reality, Trojan, Shadowsocks, SOCKS and HTTP; TUN mode enables automatic routes and DNS hijacking.
- Validate configs with native engine commands before process launch.
- Install official stable Xray and sing-box Windows release assets; verify the SHA-256 digest published in official GitHub release metadata; reject unsafe archive paths and stage updates with rollback.
- Launch/stop engines as child processes, capture stdout/stderr and clean temporary config files after exit.
- Desktop UI: URI import, subscription add/refresh, profile selection, engine selector, engine installation/update, connect/disconnect, status and log panel.

## Engine installation

Use **УСТАНОВИТЬ / ОБНОВИТЬ ДВИЖКИ** in the application. The installer detects the current Windows process architecture and stores binaries under:

- `%LOCALAPPDATA%\RedGraphite\engines\xray\xray.exe`
- `%LOCALAPPDATA%\RedGraphite\engines\sing-box\sing-box.exe`

The installer uses stable release metadata from the official XTLS/Xray-core and SagerNet/sing-box GitHub repositories. It verifies the asset SHA-256 digest before extraction, bounds download/expanded sizes, rejects path traversal and symbolic links, and checks the executable version after staging. SHA-256 metadata verification is an integrity check, not an independent publisher signature verification.

## Windows integration testing

A manual Windows-only sing-box TUN smoke test is available at `tests/windows/Invoke-VpnTunIntegrationTest.ps1`. It checks TUN route selection, a DNS query, and restoration of the route table and DNS adapter settings after engine shutdown. It requires an elevated PowerShell session, an explicit `-ConfirmNetworkChanges` acknowledgement, and a valid test TUN config containing credentials. Start on a disposable Windows VM. This is not a packet-capture DNS leak audit and does not yet test the Avalonia UI or crash recovery. See [docs/windows-integration-tests.md](docs/windows-integration-tests.md).

## Important limitations

- sing-box TUN behavior, DNS handling and Windows route cleanup still require real Windows integration tests.
- No kill switch, firewall lockdown, watchdog or guaranteed route recovery after forced termination/power loss.
- Xray mode provides a local SOCKS inbound; it does not create a system-wide tunnel or automatically change Windows proxy settings.
- No traffic statistics, per-app routing or complete proxy bypass policy yet.
- Profile URI parsing covers common formats, not every vendor extension or all JSON/YAML formats.
- WireGuard and OpenVPN are not yet integrated.
- The minimum supported Windows release is not yet declared.

## Development

Requirements:
- .NET 8 SDK
- Windows for DPAPI and full system-integration tests
- sing-box 1.14+ for the current generated DNS/TUN configuration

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

## Security principles

- Never store credentials or subscription tokens in SQLite metadata or logs.
- Protect secrets and subscription URLs with Windows DPAPI CurrentUser scope.
- Validate generated engine configurations before process launch.
- Verify engine archives against official release SHA-256 metadata before extraction.
- Keep engine processes isolated and remove temporary configuration files after shutdown.
- Make system routing behavior explicit; do not claim kill-switch protection until implemented and tested.
- Review third-party licenses before redistribution.

## License

The application code is licensed under MIT. Third-party components retain their own licenses; see THIRD-PARTY-NOTICES.md.
