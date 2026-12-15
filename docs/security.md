# Security model

## Secret storage

On Windows, profile credentials and subscription URLs are protected with Windows DPAPI using DataProtectionScope.CurrentUser. Encrypted blobs are stored under the current user's LocalAppData directory. SQLite profile rows contain only opaque secret references; subscription rows contain only a DPAPI reference to the source URL.

DPAPI CurrentUser data is bound to the Windows user profile. Moving the vault to another Windows account or machine is not a supported migration path. Re-import credentials after migration.

Temporary byte arrays are cleared after use. Managed strings cannot be reliably zeroed by .NET; keep their lifetime short and never write them to logs, telemetry, exception messages or SQLite metadata.

## Import and subscription handling

The importer returns credentials as transient payloads. The profile catalog stores these payloads in DPAPI before writing metadata. Subscription source URLs are also DPAPI-protected because they may contain bearer tokens.

Subscription responses are limited to 5 MiB. Only HTTP(S) sources are accepted. Profile removal during reconciliation is allowed only after a complete response parse with zero rejected entries; partial or invalid feeds never trigger destructive cleanup.

## Engine configuration files

Xray and sing-box require a plaintext engine configuration file. The application writes temporary configs under the current user's LocalAppData directory and removes them after normal stop or observed process exit. This is a residual exposure window: local processes running as the same Windows user may be able to read the config while the engine is active. A future release must apply explicit restrictive ACLs and validate crash cleanup.

## Engine processes and system networking

Engines are launched as child processes with argument lists (not shell command strings), redirected output and process-tree termination. Native validation runs before launch. sing-box owns TUN route and DNS setup through its TUN inbound auto_route and DNS mode. Xray mode currently exposes a local SOCKS inbound only.

A kill switch, firewall lockdown, explicit Windows proxy restoration, and crash/power-loss route recovery are not implemented. Do not treat this development build as leak-proof.
