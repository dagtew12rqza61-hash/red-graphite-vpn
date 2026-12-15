# RED GRAPHITE VPN

Modern multi-protocol VPN client for Windows, built with C# and Avalonia UI.

> **Project status: early development.** This repository contains the initial architecture and application skeleton. VPN engines, system routing, DPI processing, and protocol import are not yet implemented.

## Architecture

- **UI:** C# / Avalonia UI
- **Application core:** independent .NET modules with explicit interfaces
- **VPN engines:** separate managed processes; Xray and sing-box for supported proxy protocols, WireGuard and OpenVPN through their respective engines
- **Storage:** SQLite (profile metadata and application settings)
- **DPI processing:** independent optional module, isolated from the UI and VPN engine lifecycle
- **CI:** GitHub Actions

## Planned capabilities

- VLESS, VMess, Reality, Shadowsocks, Trojan, SOCKS and HTTP
- WireGuard and OpenVPN
- Import from URI links, files, QR codes and subscription URLs
- Multiple profiles, groups, search, duplicate detection and subscription refresh
- Per-profile routing, diagnostics, logs and traffic statistics
- Optional DPI/network compatibility profiles
- Backup, update and recovery workflows

Protocol availability depends on the selected engine and its version. The application will validate configurations before launching an engine and will not silently rewrite user data.

## Development

Requirements:
- .NET 8 SDK
- Windows 10/11 for full system-integration testing
- A recent Visual Studio or Rider (optional)

Build:

```powershell
dotnet restore RedGraphite.sln
dotnet build RedGraphite.sln --configuration Release
```

Run the desktop application:

```powershell
dotnet run --project src/RedGraphite.App
```

## Compatibility

The initial development baseline is .NET 8. The minimum supported Windows release is **not yet declared**. Windows 10 1507/1511 and later legacy releases require a separate compatibility investigation; they must not be considered supported until CI/build and real-machine tests pass.

## Security principles

- Never store credentials or private keys in logs.
- Keep engine processes isolated and validate their input/output.
- Verify downloaded engine binaries and subscription sources.
- Do not claim that DPI profiles or any protocol bypass all network restrictions.
- Make system-wide routing changes explicit and reversible.
- Ship third-party engines only after reviewing their licenses and redistribution terms.

## License

The application code is licensed under MIT. Third-party components retain their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
