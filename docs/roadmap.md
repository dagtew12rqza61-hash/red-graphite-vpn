# Roadmap

- [x] Record initial architecture and security boundaries
- [x] Add Avalonia desktop application shell
- [x] Add profile domain model and SQLite persistence
- [x] Add URI import for VLESS, VMess, Reality options, Shadowsocks, Trojan, SOCKS and HTTP/HTTPS
- [x] Store imported credentials in per-user Windows DPAPI vault; keep only opaque references in SQLite
- [x] Persist subscription metadata and protect subscription URLs with DPAPI
- [x] Add bounded HTTP(S) subscription refresh and URI/Base64 parsing
- [x] Add periodic subscription refresh scheduler
- [x] Reconcile subscription profile additions, updates and removals after complete successful parsing
- [x] Generate initial Xray configs for VLESS, VMess, Trojan, Shadowsocks, SOCKS and HTTP
- [x] Generate initial sing-box configs including TUN, automatic routing and DNS
- [x] Validate engine-native configs before launch
- [x] Add Xray and sing-box child-process lifecycle adapter
- [x] Add desktop profile import, subscription controls, profile selection and connect/disconnect controls
- [x] Surface engine lifecycle status and stdout/stderr in the desktop UI
- [ ] Verify generated configs against pinned Xray/sing-box release binaries in CI
- [ ] Provision engine binaries with version checks and signature/hash verification
- [ ] Test Windows TUN, DNS, routes, UAC/elevation and automatic cleanup on disconnect
- [ ] Add robust route recovery after crash, power loss, sleep/resume and network changes
- [ ] Add system proxy mode for Xray and reversible Windows proxy changes
- [ ] Add kill-switch and firewall policy with failure-path tests
- [ ] Add profile JSON/YAML, QR, WireGuard and OpenVPN support
- [ ] Add routing policy, per-app rules and traffic statistics
- [ ] Add structured logs with comprehensive secret redaction
- [ ] Add installer, signed updates, backup and rollback
- [ ] Test supported Windows versions on real systems

## Release gates

No feature is production-ready without automated tests, pinned engine versions, documented limitations and a reproducible build. Network/system changes additionally require failure-path, rollback and real-machine tests.
