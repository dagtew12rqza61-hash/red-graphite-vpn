# Profile import and persistence

The first importer accepts URI entries for VLESS, VMess (base64 JSON), Shadowsocks, Trojan, SOCKS, HTTP and HTTPS. It processes one entry per line and returns per-line failures without aborting the whole batch.

The importer extracts display metadata only. It deliberately does not persist raw connection URIs, passwords, UUIDs, private keys or other credentials. A future secret-vault implementation must store secrets through Windows-protected credential storage and expose only opaque references to SQLite.

WireGuard/OpenVPN file import, QR decoding, YAML/JSON engine-native configuration parsing, subscription fetching, protocol-specific semantic validation and deduplication are planned follow-up work. An accepted URI is not proof that the remote endpoint or complete protocol configuration is valid.
