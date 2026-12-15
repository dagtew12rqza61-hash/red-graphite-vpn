# Roadmap

- [x] Record initial architecture and security boundaries
- [x] Add Avalonia desktop application shell
- [x] Add profile domain model and basic URI validation
- [x] Add initial SQLite schema and migration version
- [x] Implement initial URI import (VLESS, VMess, Shadowsocks, Trojan, SOCKS, HTTP/HTTPS)
- [x] Add per-user Windows DPAPI secret vault API
- [x] Add bounded HTTP(S) subscription refresh and URI-list parsing
- [x] Add Xray and sing-box child-process lifecycle adapter
- [x] Surface engine lifecycle status and stdout/stderr in the desktop UI
- [ ] Integrate secret vault references with profile import and persistence
- [ ] Add subscription persistence, scheduling, ETag/Last-Modified and safe profile reconciliation
- [ ] Generate validated Xray/sing-box configurations from full protocol profiles
- [ ] Add engine binary provisioning, version checks and signature/hash verification
- [ ] Implement real connect/disconnect with TUN, DNS, routes and reversible Windows integration
- [ ] Add failure cleanup, connection watchdog and kill-switch policy
- [ ] Add JSON/YAML engine-native configuration and QR import
- [ ] Add WireGuard and OpenVPN adapters
- [ ] Add routing policy and reversible system integration
- [ ] Design optional DPI module and compatibility test matrix
- [ ] Add traffic statistics, diagnostics and structured logs with secret redaction
- [ ] Add installer, signed updates, backup and rollback
- [ ] Test Windows 10/11 compatibility on real systems

## Release gates

No feature is marked complete without automated tests, documented limitations and a reproducible build. Network/system changes additionally require failure-path and rollback tests.
