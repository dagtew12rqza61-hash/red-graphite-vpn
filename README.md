# RED GRAPHITE VPN

Modern multi-protocol VPN client for Windows, built with C# and Avalonia UI.

> **Project status: active early development.** The repository now includes a per-user Windows DPAPI vault, bounded subscription refresh, Xray/sing-box process supervision and live engine status/log display. Full profile-to-engine configuration generation and Windows network routing are still in development; a running engine process is not yet a complete VPN connection.

## Architecture

- **UI:** C# / Avalonia UI
- **Application core:** independent .NET modules with explicit interfaces
- **VPN engines:** Xray and sing-box as separate child processes
- **Storage:** SQLite profile metadata; Windows DPAPI for secret values
- **Subscriptions:** HTTP(S), bounded download and URI-list/Base64 parsing
- **DPI processing:** independent optional module, not implemented
- **CI:** GitHub Actions

## Current implementation

- Initial URI metadata import: VLESS, VMess, Shadowsocks, Trojan, SOCKS and HTTP/HTTPS
- Windows DPAPI vault using CurrentUser scope
- Subscription refresh with a 5 MiB response limit
- Xray and sing-box process start/stop supervision, stdout/stderr capture
- UI engine lifecycle status and bounded in-memory log display

## Not yet implemented

- Full protocol credential extraction and secure secret-vault integration during import
- Subscription persistence, scheduling and safe profile reconciliation
- Generating validated Xray/sing-box JSON from imported profiles
- Downloading/verifying engine binaries
- Windows TUN, routes, DNS, system proxy, firewall and kill-switch integration
- End-to-end real VPN connect/disconnect

Protocol availability depends on the selected engine and its version. The application must validate configurations before launching an engine and must not silently rewrite user data.

## Development

Requirements:
- .NET 8 SDK
- Windows 10/11 for full system-integration testing
- A recent Visual Studio or Rider (optional)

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

The initial development baseline is .NET 8. The minimum supported Windows release is **not yet declared**. Windows 10 1507/1511 and later legacy releases require a separate compatibility investigation; they must not be considered supported until CI/build and real-machine tests pass.

## Security principles

- Never store credentials or private keys in logs.
- Protect secrets with Windows DPAPI CurrentUser scope.
- Keep engine processes isolated and validate their input/output.
- Verify downloaded engine binaries and subscription sources.
- Do not claim that DPI profiles or any protocol bypass all network restrictions.
- Make system-wide routing changes explicit and reversible.
- Ship third-party engines only after reviewing their licenses and redistribution terms.

## License

The application code is licensed under MIT. Third-party components retain their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
