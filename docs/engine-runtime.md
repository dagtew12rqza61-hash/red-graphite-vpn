# Engine runtime

## Xray

The Xray adapter generates initial outbound configs for VLESS, VMess, Reality, Trojan, Shadowsocks, SOCKS and HTTP. Xray is validated with xray run -test -c <config> before it is launched with xray run -c <config>. The generated config exposes a local SOCKS inbound on loopback; system-wide Windows proxy configuration is not included.

## sing-box

The sing-box adapter generates initial outbound configs for VLESS, VMess, Reality, Trojan, Shadowsocks, SOCKS and HTTP. TUN mode uses an inbound with auto_route, strict_route and DNS hijack, plus proxy-routed DoH. The generated DNS schema targets sing-box 1.14+.

sing-box is validated with sing-box check -c <config> before launch. The engine is expected to create and remove its TUN routes/DNS state during lifecycle. Real Windows tests are still required for elevation, route cleanup, sleep/resume and network changes.

## Lifecycle

The process manager captures stdout/stderr, exposes state and terminates the child process tree. Temporary configs are stored under LocalAppData and removed after observed process exit or normal disconnect.

The engine executables are not bundled or downloaded automatically. The user must supply valid binaries and compatible versions. A process being alive is not proof of working VPN traffic; end-to-end connectivity and leak tests are release gates.

## Known limitations

- No Xray system proxy integration.
- No kill switch or firewall lockdown.
- No guaranteed route recovery after forced termination, crash or power loss.
- No engine binary signature verification or auto-update.
- No production claim for protocol compatibility until validated against pinned engine binaries.
