# SPIKE-003 Connection bridge via reflection + connection/DB change events
Status: 22.3.3=NOT TESTED; latest=NOT TESTED (22.9.12105.275; metadata done, owner UI run pending)
Tried-summary: Reflection-only metadata + IL callee dump of the SSMS 22.9 connection surface; spike VSIX logging events, focus/execute polls and a 500 ms heartbeat.
Recommendation-summary: DRAFT, pending the owner run. Candidate: ISqlEditorService events + per-window DocView.Connection read, focus/execute poll fallback. UIConnectionInfo by reflection only.
Gate: G-5=<pending owner run> (provisional until 22.3.3)

## Question
1. Which members of `UIConnectionInfo` does Phase 3 need, what are their types, and which assembly declares them on each build (RegSvrEnum 17.100 on 22.3 vs 18.100 on 22.9)?
2. How do we map a window frame/view to a connection key (server, database, auth)?
3. Which signal detects each of these: DB dropdown change, `USE x` executed, Change Connection, Disconnect, reconnect, new query from an Object Explorer node, a window with no connection? What is the latency, and how stale is the poll fallback?
4. What does each read cost, and which reads need the UI thread?

## Tried
1. Reflection-only metadata dump (`spikes/Spike.Connection/tools/Dump-ConnectionMetadata.ps1`, no SSMS launch) of `SqlWorkbench.Interfaces`, `SqlEditors`, `SqlPackageBase`, `Microsoft.SqlServer.RegSvrEnum`, `Microsoft.SqlServer.ConnectionInfo`. Output: member lists with declaring type/assembly, events scan, IL callee lists (tokens resolved, no decompilation) for the read path and the event raise sites -> [latest] done, see Findings. [22.3.3] not run.
2. Spike VSIX `Spike.Connection` (built Release, `Check-VsixContent` exit 0, references only `SqlWorkbench.Interfaces` + VS SDK). What it logs to `%LOCALAPPDATA%\SsmsIntelis\spikes\Spike.Connection.log`:
   - Reads (all on the UI thread, each timed): **A** `ServiceCache.ScriptFactory.CurrentlyActiveWndConnectionInfo.UIConnectionInfo` (ServiceCache by reflection); **B** typed `GetGlobalService(typeof(IScriptFactory)).CurrentlyActiveWndConnectionInfo` (UIConnectionInfo by reflection); **C** active frame `VSFPROPID_DocView` -> `Connection`/`IsConnected`/`Moniker` (reflection); **D** `ISqlEditorService.GetUIConnectionInfoForSpecificQueryEditor(moniker)` (reflection). A full read also logs `Password.Length`, `InMemoryPassword.Length`, `RenewableToken` set/null, `ServerType`, `Id`, `DisplayName`, and all `AdvancedOptions` keys (values of secret-looking keys replaced by their length).
   - Detection classes, tracked per window, change-only `detect` lines: **event** (`ISqlEditorService.ConnectionChanged/ConnectionDisconnected/CaptionChanged`, per-editor `ConnectionChanged/ConnectionDisconnected/NewConnectionForScript`, static `GenericUtilityView.ActiveEditorHandleChanged`; the read is queued, plus re-reads at +250/+1000/+3000 ms; `event-inline` = state at raise time); **poll** (Phase 3 fallback: `IVsSelectionEvents` document/window frame change, DTE `CommandEvents.AfterExecute` + the same re-reads); **heartbeat** (500 ms, ground truth for staleness) and **heartbeat-frames** (all open document frames every 2 s -> per-window map).
   - Thread probe: the reads repeated once from a thread-pool thread (at most every 30 s after a change) -> ok/exception + cost.
   - Owner run -> [latest] pending (`OWNER_STEPS.md`). [22.3.3] NOT TESTED.

## Findings
### Metadata (static, local 22.9)
- [latest] `ServiceCache` is declared in **`SqlPackageBase, Version=22.200.0.0`**, not in `SqlWorkbench.Interfaces` (PLAN §5.7 assumes Interfaces). `ServiceCache.ScriptFactory` is `GetService<IScriptFactory>()`, which calls `Package.GetGlobalService(typeof(IScriptFactory))`. `IScriptFactory` and `CurrentlyActiveWndConnectionInfo` **are** in `SqlWorkbench.Interfaces` 22.200. So Phase 3 can get the factory with only the Interfaces reference. The runtime check is `init-scriptfactory sameInstance=1`.
- [latest] `ScriptFactory.get_CurrentlyActiveWndConnectionInfo` -> `ServiceCache.VSMonitorSelection` (throws `InvalidOperationException` if null) -> `GetCurrentlyActiveFrameDocView` -> `TryGettingCurrentlyActiveWndConnection(docView, frame)`: `docView as ISqlToolsWindowWithConnectionState` -> `ConnectionInfoList`/`Connection`/`IsConnected`. If there is no document, it falls back to the Object Explorer tool window (`IVsUIShell.FindToolWindow`). This means the "active window" read goes through COM shell services: **expected UI thread**, to be confirmed by the thread probe. The Object Explorer fallback also means a non-query window can return the OE connection. Phase 3 must key by frame, not trust A alone.
- [latest] `CurrentlyActiveWndConnectionInfo.UIConnectionInfo` returns `uiConnectionGroupInfo[0]`. An empty group throws `ArgumentOutOfRangeException`. The spike checks `UIConnectionGroupInfo.Count` first. A null factory, null info, or empty group all mean "no connection".
- [latest] `ISqlToolsWindowWithConnectionState` (SqlWorkbench.Interfaces) exposes `Connection : UIConnectionInfo`, `ConnectionInfoList : UIConnectionGroupInfo`, `IsConnected : bool`. `ISqlScriptWindowWithConnection` adds event `NewConnectionForScript`. This is the per-window path: frame -> `VSFPROPID_DocView` -> `Connection`.
- [latest] **`ISqlEditorService`** (SqlWorkbench.Interfaces, `[Guid("070A0A06-F552-4FAB-B998-958B24567B1B")]`, service type `SSqlEditorService` `[Guid("72BB0B14-2D2B-454A-B0AC-1890C2994A22")]`, created by `SqlEditors` `EditorFactoryPackage.OnCreateService`, also used by `SqlEditorBrokeredService`). It has events `ConnectionChanged`, `ConnectionDisconnected` (`EventHandler<SqlEditorConnectionEventArgs>`, `EditorMoniker : string`) and `CaptionChanged`. It has methods `GetActiveEditorMoniker()`, `GetActiveEditorDetails()` (Moniker, Caption), `GetUIConnectionInfoForSpecificQueryEditor(string moniker)`, `ListOpenedQueryEditorCaptionsWithMonikers(bool)`, and `GetCurrentConnection()`/`GetConnectionForSpecificQueryEditor()`. **Don't use these two in Phase 3: they build a new SqlClient `SqlConnection`.** Presence on 22.3 is unverified. Bind by reflection so a missing type only degrades.
- [latest] Where `ISqlEditorService.ConnectionChanged` is raised (IL):
  - (a) `UpdateActiveEditor`, called from `GenericUtilityView.ActiveEditorHandleChanged`, so it **also fires on tab switches**;
  - (b) per-editor `ScriptAndResultsEditorControl.ConnectionChanged`, raised only in `SqlScriptEditorControl.UpdateUIForNewCurrentDatabase`. Callers: `set_CurrentDB` (dropdown) and `DoExecutionCompletedProcessing` (after execute, which covers `USE`).

  `ConnectionDisconnected` comes from `ScriptAndResultsEditorControl.Disconnect`. Change Connection / reconnect has no static raise site for the service event apart from a possible `set_CurrentDB`. The runtime run decides.
- [latest] The per-editor control events are declared on `SqlEditors` internal types. `ConnectionChangeEventArgs.NewConnection` is a `Microsoft.Data.SqlClient.SqlConnection`. The spike never reads it.

### UIConnectionInfo member list
Declaring type `Microsoft.SqlServer.Management.Smo.RegSvrEnum.UIConnectionInfo` (class, public, `IComparable<UIConnectionInfo>`).

| Member | Kind | Type | Declaring assembly local-22.9 | Declaring assembly 22.3.3 |
|---|---|---|---|---|
| ServerName | property get/set | System.String | Microsoft.SqlServer.RegSvrEnum, Version=18.100.0.0, PKT 89845dcd8080cc91 (file 18.100.11.36) | expected 17.100.0.0, **unverified** |
| ServerNameNoDot | property get | System.String | same | unverified |
| UserName | property get/set | System.String | same | unverified |
| AuthenticationType | property get/set | System.Int32 | same | unverified |
| AdvancedOptions | property get | System.Collections.Specialized.NameValueCollection | same | unverified |
| Password | property get/set | System.String | same | unverified |
| InMemoryPassword | property get/set | System.Security.SecureString | same | unverified |
| EncryptedPassword | property get/set | System.String | same | unverified |
| PersistPassword | property get/set | System.Boolean | same | unverified |
| RenewableToken | property get/set | Microsoft.SqlServer.Management.Common.IRenewableToken (ConnectionInfo 18.100) | same | unverified |
| DisplayName | property get/set | System.String | same | unverified |
| ServerType | property get/set | System.Guid | same | unverified |
| ServerVersion | property get/set | Microsoft.SqlServer.Management.Common.ServerVersion (ConnectionInfo 18.100) | same | unverified |
| ApplicationName | property get/set | System.String | same | unverified |
| OtherParams | property get/set | System.String | same | unverified |
| Id | property get | System.Int64 | same | unverified |
| Copy(), CompareTo(), SaveToStream(), LoadFromStream() (static) | methods | - | same | unverified |

Full dump: `artifacts/spikes/SPIKE-003/local-22.9/metadata/members-Microsoft.SqlServer.Management.Smo.RegSvrEnum.UIConnectionInfo.txt`.

**Minimal Phase 3 member set (draft):** `ServerName`, `UserName`, `AuthenticationType`, `AdvancedOptions` (`DATABASE` + encrypt/trust keys, names to be confirmed by the run), `Password` (SQL auth only, never logged), `RenewableToken` (hand-off to SPIKE-004). Access path: `IScriptFactory.CurrentlyActiveWndConnectionInfo` (compile-time, Interfaces) and frame DocView `Connection` (reflection). Build differences: none known on 22.9. 22.3.3 is NOT TESTED.

### AuthenticationType values (fill from run)
| Value | Seen in step | Meaning (from status bar) |
|---|---|---|
| | | |

### AdvancedOptions keys (fill from run)
| Key | Example value (non-secret) | Seen in step |
|---|---|---|
| DATABASE | | |

### Scenario results
Latency = time from the `marks.log` entry to the first `detect` line with the expected key. "Detected by" = the first class/source. Poll staleness = poll-class detect time minus heartbeat-class detect time for the same window and key.

| Step | Build | Server | DB | Auth | Detected by (event name / poll) | Latency | Poll staleness |
|---|---|---|---|---|---|---|---|
| S1 new query from OE DB node, Windows auth, IntelisA | local-22.9 | | | | | | |
| S1 | 22.3.3 | NOT TESTED | | | | | |
| S2 dropdown -> IntelisB | local-22.9 | | | | | | |
| S2 | 22.3.3 | NOT TESTED | | | | | |
| S3 `USE IntelisA;` F5 | local-22.9 | | | | | | |
| S3 | 22.3.3 | NOT TESTED | | | | | |
| S4 Change Connection -> SQL auth intelis_sql | local-22.9 | | | | | | |
| S4 | 22.3.3 | NOT TESTED | | | | | |
| S5 second window, other instance (OE server node) | local-22.9 | | | | | | |
| S5 | 22.3.3 | NOT TESTED | | | | | |
| S6 tab switch S1 <-> S5 (per-window map) | local-22.9 | | | | | | |
| S6 | 22.3.3 | NOT TESTED | | | | | |
| S7 Disconnect | local-22.9 | | | | | | |
| S7 | 22.3.3 | NOT TESTED | | | | | |
| S8 Connect again | local-22.9 | | | | | | |
| S8 | 22.3.3 | NOT TESTED | | | | | |
| S9 window with no connection | local-22.9 | | | | | | |
| S9 | 22.3.3 | NOT TESTED | | | | | |
| S10 back to intelis_sql tab | local-22.9 | | | | | | |
| S10 | 22.3.3 | NOT TESTED | | | | | |

### Cost and thread affinity (fill from run)
| Read | Expected thread | p50 / max ms (local-22.9) | Off-UI probe result | 22.3.3 |
|---|---|---|---|---|
| A ServiceCache chain (active window) | UI (IVsMonitorSelection, IVsUIShell) | | | NOT TESTED |
| B typed IScriptFactory chain | UI | | | NOT TESTED |
| UIConnectionInfo getters (ServerName, AuthenticationType, AdvancedOptions, Password.Length) | any (managed fields) | | | NOT TESTED |
| C frame DocView -> Connection | UI for frame.GetProperty, getter itself managed | | | NOT TESTED |
| D ISqlEditorService.GetUIConnectionInfoForSpecificQueryEditor | UI (walks OpenedEditors list) | | | NOT TESTED |
| frame enumeration (all document frames) | UI | | n/a | NOT TESTED |

## Recommendation
Draft, decided after the owner run:
- Key the connection by window frame. Read frame DocView `Connection` by reflection with cached delegates, and cross-check it against `IScriptFactory.CurrentlyActiveWndConnectionInfo`.
- Trigger re-reads from `ISqlEditorService.ConnectionChanged/ConnectionDisconnected` if they cover S2, S3, S4, S7 and S8. Otherwise use the per-editor control events or the poll (focus + after execute) → `GO-DEGRADED (poll)`.
- Get the script factory through `GetGlobalService(typeof(IScriptFactory))`, not `ServiceCache` (SqlPackageBase). Needs a PLAN §5.7 wording fix.

## Evidence
- `artifacts/spikes/SPIKE-003/local-22.9/metadata/identities.txt`:
```
SqlWorkbench.Interfaces, Version=22.200.0.0, ... FileVersion=22.9.136.47165
Microsoft.SqlServer.RegSvrEnum, Version=18.100.0.0, Culture=neutral, PublicKeyToken=89845dcd8080cc91 ... FileVersion=18.100.11.36
Microsoft.SqlServer.ConnectionInfo, Version=18.100.0.0, ... FileVersion=18.100.11.36
SqlEditors, Version=22.200.0.0, ... FileVersion=22.9.136.47165
SqlPackageBase, Version=22.200.0.0, ... FileVersion=22.9.136.47165
```
- `.../metadata/il-callees.txt` (ServiceCache.get_ScriptFactory, ScriptFactory.get_CurrentlyActiveWndConnectionInfo, SqlEditorService), `.../metadata/il-references.txt` and `il-references-editor.txt` (raise sites), `events-scan.txt`, `members-*.txt`.
- Pending owner run: `scenarios/Spike.Connection.log`, `scenarios/marks.log`, `scenarios/ActivityLog.xml`, `observed.md`, `smoke-install/`, `smoke-uninstall/`.

## Open risks
- PLAN §5.7 names the wrong assembly for `ServiceCache`. It is declared in `SqlPackageBase` 22.200, not `SqlWorkbench.Interfaces`. A compile-time use would break the §5.1 reference policy. Use `GetGlobalService(typeof(IScriptFactory))` or reflection. PLAN wording fix pending.
- It is unknown whether `ISqlEditorService`/`SSqlEditorService` exist on 22.3 (they look tied to the Copilot brokered service). The spike binds by reflection, but it runs on local-22.9 only. Phase 3 needs the poll fallback until 22.3.3 is verified.
- The thread probe runs with `guard=bypassed`: the reads skip our `ThrowIfNotOnUIThread`, so any exception it records comes from SSMS/COM. Off-UI COM calls may marshal to the UI thread and still succeed. A success there is not permission to call off-UI in Phase 3.
- The Object Explorer fallback in `CurrentlyActiveWndConnectionInfo` can report the OE connection while a non-query window is active. That would be wrong for Phase 3 if it used the active-window read alone.
- The service `ConnectionChanged` also fires on tab switches, so Phase 3 must compare keys and not treat every event as a change.
- The per-editor events live on internal `SqlEditors` types and can change in any 22.x update. Their args carry a SqlClient type, so never touch it.
- Change Connection may only surface through focus/execute polls. That depends on the run.
