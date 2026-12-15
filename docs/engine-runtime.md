# Engine runtime

## Engine provisioning

The desktop client installs official stable Windows release assets into:

`%LOCALAPPDATA%\RedGraphite\engines\xray`
`%LOCALAPPDATA%\RedGraphite\engines\sing-box`

Release metadata is read from the official GitHub Releases API for XTLS/Xray-core and SagerNet/sing-box. Pre-releases and drafts are rejected. The installer selects the asset matching the current Windows process architecture, requires the GitHub release asset's SHA-256 digest, downloads with a size cap, verifies the digest before extraction, and rejects archive path traversal and symbolic links. Expanded size and entry count are bounded.

Installation is staged in a temporary directory. The previous engine directory is retained as a rollback backup until the new executable passes its version command. The installer does not overwrite a running engine. It probes write access to the install directory; installing binaries does not itself require administrator rights.

This verifies the archive against the SHA-256 value published in the official release metadata. It is an integrity check, not an independent publisher signature verification. HTTPS and the GitHub release API remain trust dependencies.

## Xray

The Xray adapter generates initial outbound configs for VLESS, VMess, Reality, Trojan, Shadowsocks, SOCKS and HTTP. Xray is validated with `xray run -test -c <config>` before it is launched with `xray run -c <config>`. The generated config exposes a local SOCKS inbound on loopback; system-wide Windows proxy configuration is not included.

## sing-box

The sing-box adapter generates initial outbound configs for VLESS, VMess, Reality, Trojan, Shadowsocks, SOCKS and HTTP. TUN mode uses an inbound with `auto_route`, `strict_route` and DNS hijack, plus proxy-routed DoH. The generated DNS schema targets sing-box 1.14+.

sing-box is validated with `sing-box check -c <config>` before launch. The engine is expected to create and remove its TUN routes/DNS state during lifecycle. Real Windows tests are still required for elevation, route cleanup, sleep/resume and network changes.

## Lifecycle

The process manager captures stdout/stderr, exposes state and terminates the child process tree. Temporary configs are stored under LocalAppData and removed after observed process exit or normal disconnect.

A process being alive is not proof of working VPN traffic; end-to-end connectivity and leak tests are release gates.

## Known limitations

- No Xray system proxy integration.
- No kill switch or firewall lockdown.
- No guaranteed route recovery after forced termination, crash or power loss.
- The SHA-256 digest is taken from GitHub release metadata; independent code-signature verification is not implemented.
- No production claim for protocol compatibility until validated against pinned engine binaries.
