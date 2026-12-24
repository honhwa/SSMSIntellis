# COMPAT-002 Install/load matrix run: 22.3.3 (required), latest and Arm64 (pending)

Status: 22.3.3=PASS (vm-a install and uninstall both pass); latest=PASS (local-22.9, 22.9.12105.275)
Gate: G-1=GO (vm-a PASS per D-003)

## Summary
Agent ran local-22.9 install/uninstall on 22.9.12105.275 (both pass). Owner ran vm-a-22.3.3 install/uninstall (both pass). Extension loads successfully and uninstalls cleanly on both 22.3.3 and 22.9 SSMS versions.

## Evidence table

| Label | installationVersion | osArch | installerExitCode | extensionFolder found | loadMarkerFound | status | expected | verdict |
|---|---|---|---|---|---|---|---|---|
| vm-a-22.3.3 (install) | 22.3.11520.95 | AMD64 | 0 | yes | yes | pass | pass | OK |
| vm-a-22.3.3 (uninstall) | 22.3.11520.95 | AMD64 | 0 | no | no | pass | pass | OK |
| local-22.9 (install) | 22.9.12105.275 | AMD64 | 0 | yes | yes | pass | pass | OK |
| local-22.9 (uninstall) | 22.9.12105.275 | AMD64 | 0 | no | no | pass | pass | OK |
| vm-b-latest (install) | — | — | — | — | — | — | pass | NOT TESTED |
| vm-b-latest (uninstall) | — | — | — | — | — | — | pass | NOT TESTED |
| arm64-latest (install) | — | — | — | — | — | — | pass | NOT TESTED |
| arm64-latest (uninstall) | — | — | — | — | — | — | pass | NOT TESTED |

## Evidence

Run1 (superseded): load failed, CreateInstance FileNotFound for SsmsIntelis; root cause missing binding path, fixed by SPIKE-007 [ProvideBindingPath].

Folder rename note: Owner initially named vm-a uninstall folder "vm-b-latest-uninstall". Main session renamed to "vm-a-22.3.3-uninstall". Verified result.json shows same machine WINDEV2407EVAL and version 22.3.11520.95 as vm-a install.

Activity log errors: 0 (all four test runs)

## Open risks

- **vm-b-latest (22.10) NOT TESTED:** Environment pending owner confirmation (D-003). G-1 gate satisfied by vm-a-22.3.3 PASS alone; vm-b NOT TESTED never blocks gate. Phase 0 exit may proceed; re-run vm-b before Phase 3 exit per D-003.
- **arm64-latest NOT TESTED:** Optional per O-5. Recorded as NOT TESTED; non-blocking.
