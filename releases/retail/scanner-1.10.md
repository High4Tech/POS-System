# POS Scannar 1.10

Update for scanner 1.9: install this APK over the installed app and accept Android's update prompt. Do not uninstall. Same package ID and signing certificate; version code increased from 11 to 12.

- Same phone cannot stack duplicate pairings; shows already paired with a warning beep.
- Saved credentials can reconnect to a newly scanned address/transport for the same trusted receiver.
- Keeps Single Scan as the default, independent multiple phones, unpair notification and transient-failure reconnection.

Verification: 11 JVM tests passed; lint 0 errors and 16 warnings; APK signature pinned to the 1.9 certificate. Physical phone upgrade was not exercised. APKs signed with the old 1.8 certificate cannot be updated in place by this key.
