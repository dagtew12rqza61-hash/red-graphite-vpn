# Security model

## Secret storage

On Windows, secret values are protected with Windows DPAPI using `DataProtectionScope.CurrentUser`. The vault stores only encrypted blobs under the current user's LocalAppData directory. Profile records should contain only the opaque vault reference, never credentials.

DPAPI CurrentUser data is bound to the Windows user profile. Moving the vault to another Windows account or machine is not a supported migration path. Re-import credentials after migration.

The vault API clears temporary byte arrays after use. Managed strings cannot be reliably zeroed by .NET; keep their lifetime short and never write them to logs, telemetry, exception messages or SQLite metadata.

## Subscriptions

Subscription downloads are limited to 5 MiB and parsed as URI lists or Base64-encoded URI lists. Only HTTP(S) sources are accepted. A successful refresh returns parsed profile metadata; callers must persist profiles and secrets separately. Subscription URLs may contain tokens and must not be written to logs.

## Engine processes

Xray and sing-box are launched as child processes with argument lists (not shell command strings), redirected output and process-tree termination. The current process adapter accepts an already-generated engine configuration file. Profile-to-engine configuration generation, credential injection, DNS/routing integration and kill-switch behavior are not yet implemented.
