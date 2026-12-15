# Roadmap

- [x] Record initial architecture and security boundaries
- [x] Add Avalonia desktop application shell
- [x] Add engine lifecycle contract
- [ ] Add profile domain model and validation
- [ ] Add SQLite schema and migrations
- [ ] Implement import parsers (URI, JSON, YAML, QR)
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
