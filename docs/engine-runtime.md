# Engine runtime

The engine process manager can launch Xray and sing-box independently, capture stdout/stderr, expose lifecycle state and stop the process tree.

Expected executable names are `xray.exe` and `sing-box.exe`. The caller must provide a validated engine-native configuration file and working directory. Configuration generation from imported profiles is a separate integration layer and is not included yet.

The current adapter does not configure Windows system proxy, TUN interfaces, routes, DNS, firewall rules or a kill switch. Therefore starting an engine process alone must not be presented as a completed system VPN connection.
