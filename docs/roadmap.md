# Roadmap

- [x] Record initial architecture and security boundaries
- [x] Add Avalonia desktop application shell
- [x] Add engine lifecycle contract
- [x] Add profile domain model and basic URI validation
- [x] Add initial SQLite schema and migration version
- [x] Implement initial URI import (VLESS, VMess, Shadowsocks, Trojan, SOCKS, HTTP/HTTPS)\n- [ ] Add JSON/YAML engine-native configuration and QR import
- [ ] Implement subscription refresh and duplicate detection
- [ ] Add Xray and sing-box process adapters
- [ ] Add WireGuard and OpenVPN adapters
- [ ] Add routing policy and reversible system integration
- [ ] Design optional DPI module and compatibility test matrix
- [ ] Add diagnostics, traffic statistics and structured logs
- [ ] Add installer, signed updates, backup and rollback
- [ ] Test Windows 10/11 compatibility on real systems

## Release gates

No feature is marked complete without automated tests, documented limitations and a reproducible build. Network/system changes additionally require failure-path and rollback tests.
