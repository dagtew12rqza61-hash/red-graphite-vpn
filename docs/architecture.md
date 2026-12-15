# Architecture

## Process boundaries

The Avalonia desktop process owns presentation, user interaction and orchestration. VPN engines run as child processes behind adapters implementing `IVpnEngine`. The UI must not embed engine internals or invoke privileged network operations directly.

## Modules

| Module | Responsibility |
|---|---|
| App | Desktop entry point and composition root |
| Core | Domain contracts, profile model, engine abstractions |
| Protocols | URI/config parsing and validation |
| Storage | SQLite persistence and migrations |
| Network | Process supervision and system integration |
| Routing | Explicit routing policy and rollback |
| DPI | Optional isolated network-compatibility component |
| Installer | Packaging, update and recovery |

Modules will be introduced incrementally; no placeholder module is considered implemented until it has tests and documented behavior.

## Engine adapters

- Xray and sing-box: VLESS, VMess, Reality and other supported proxy transports.
- WireGuard: dedicated WireGuard engine.
- OpenVPN: dedicated OpenVPN engine.

Each adapter must expose version detection, capability metadata, configuration validation, process lifecycle, structured diagnostics and graceful shutdown. Engine binaries are not bundled until their licenses, checksums, update source and redistribution model are documented.

## Storage

SQLite stores profile metadata, groups, subscription metadata and non-secret settings. Secrets/private keys should use Windows-protected credential storage rather than plaintext SQLite fields. Database schema changes use versioned migrations.

## DPI component

DPI processing is optional and independently switchable. Its interface must define supported operating modes, platform requirements, diagnostics and failure behavior. It must not silently alter global networking state. No universal bypass guarantee is made.

## Windows integration

System routing and filtering require a dedicated privileged boundary, explicit user consent, least privilege and rollback on failure. The first UI process runs without elevation. A future narrowly scoped service may own privileged operations.
