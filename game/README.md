# Rush Hour Kitchen · Unity playable slice G3

Current automated evidence: **184 EditMode + 59 PlayMode = 243 passed**, including the previous 178 cases. Web build, browser evidence and explicitly pending user/VM gates are recorded in `../outputs/G3-QA/REPORT.md`.

Open this directory with Unity **6000.3.24f1**. The parent `docs/TECHNICAL-SPEC.md` and `docs/GDD.md` are the approved product requirements. The HTML reference in `../outputs/ui-prototype` is not embedded in this project.

## Playable scene

Open `Assets/RushHourKitchen/Scenes/G3Kitchen.unity` and enter Play Mode. This is the one-shift playable slice; the G1 scene below remains a separate diagnostic harness. The in-game path is Main Menu → Menu → Shopping → Kitchen → Service → Results. Choose three unlocked dishes and two cooks, forecast or edit the ingredient cart, pay, arrange the kitchen, then start. Forecast quantities use the same seeded schedule as the simulation. The initial forecast costs67 and covers10 requests; the baseline layout has completed7 orders in the headless integration probe, exceeding the goal6. This is evidence for one first-shift scenario, not six-shift campaign balance.

Select/drag stations with LMB, move by arrow keys in0.5m cells and rotate with R/Shift+R; the hatch is fixed. Green/red cells show allowed/rejected anchors, blue whole cells show the working approach. Invalid drops show a reason and preserve confirmed placement. RMB drag pans and wheel zooms only over the visible kitchen. Space controls active pause;1/2 selects the two cooks. UI keyboard focus, windows and drag gestures take priority. Settings is separate from active pause; leaving the browser tab requires explicit resume during service. Main Menu retains the current attempt paused in memory; Continue does not replay elapsed time. Reloading the page currently loses this slice's campaign progress. Retry restores the same post-upgrade checkpoint without accumulating previous revenue.

UI scale and independent music/SFX preferences persist separately from campaign progress. Motion/flashing effects are currently absent. Audio is loaded through the common runtime loading manager and Addressables, with error/retry/cancellation ownership. The soundtrack still requires the user's listening approval.

For full authoring regeneration use `RHK.Editor.G3ProjectSetup.Configure` after the existing content/audio setup. It recreates the playable scene, so opening the checked-in scene is the normal workflow. `RHK.Editor.G3ProjectSetup.ApplyLighting` only opens that scene, applies the authored flat ambient fill and saves it without rebuilding assets or composition. Native imported FBX transforms are preserved under neutral station/chef wrappers; the two existing rigged chef models supply the six logical roster entries.

The playable composition has its own App → Campaign → Shift scopes and leaves G1 diagnostics intact. Campaign/retry replacement prepares a hidden candidate before releasing the old UI/input/world/session; invalid scene assets leave the prior attempt usable. The world interpolates cached read-model poses for display and never completes tasks or changes money. Pure G2 ticks remain authoritative. No six-shift progression, campaign save recovery, final browser/performance acceptance or completed G3 user gate is claimed. Actual results and open checks are in `../outputs/G3-QA`.

## Diagnostic scene

Open the checked-in `Assets/RushHourKitchen/Scenes/G1Foundation.unity` and enter Play Mode. It already includes the native art-import probe. To fully rebuild the scene and its import report, use batch method `RHK.G1Import.Editor.G1ArtImportProbe.ConfigureAndReport`. The lower-level `RHK.Editor.G1ProjectSetup.Configure` recreates only the diagnostic scene and removes the imported-art setup; do not run it as the first step when opening this project.

This is an architectural harness, not a cooking shift. It displays the current shift-scope generation, independent simulation ticks, pause reasons and command count. Buttons exercise typed commands, isolated pause reasons and recreation of the child scope. Its UI is ordinary UI Toolkit UXML/USS. The audio cue is copied from the original procedural audio-v1 pack; artistic approval of the complete soundtrack remains the G3 requirement.

Camera navigation uses one Input System reader and a Cinemachine adapter: right mouse drag pans and wheel zooms over the scene. The diagnostic UI and its settings overlay block camera input. Rotation is unavailable. The harness camera's numeric limits are diagnostic values, not approved final camera tuning. Space toggles/resumes user pause only while UI does not own keyboard focus. Losing focus keeps a Focus pause until explicit resume. Settings close removes only Settings pause.

The persisted Input System settings support Keyboard and Mouse only. Use `RHK.Editor.G1ProjectSetup.ConfigureInputSettings` to repair that profile without recreating the scene. Unity preloads this settings asset before input-device discovery; unrelated connected controllers are outside the MVP input profile.

For the manual browser camera smoke check, first press RMB over the kitchen without hovering there beforehand, hold it and drag: the camera must pan without rotating. Release and verify movement stops. Start a new drag, enter the diagnostic UI, then leave while still holding RMB: movement must remain stopped until a fresh press over the kitchen. Repeat with Settings open; the camera must not move. Scroll one detent over the kitchen: zoom must visibly change; scrolling over UI must not zoom. Check native context menus separately: blocked over the kitchen, available over UI and outside the canvas. The user confirmed basic RMB panning and native context-menu behavior on the earlier build on 2 December 2026. Release outside the canvas, held-button UI crossing and regression against this new UI system still require the complete gesture matrix; this is not a full Chrome-and-Edge acceptance claim.

## Boundaries

| Assembly | Responsibility |
|---|---|
| RHK.Core | Engine-independent clock and pause reasons |
| RHK.Application.Contracts | Immutable read model, typed diagnostic commands and adapter ports |
| RHK.Application | Diagnostic session, ownership and disposal |
| RHK.UI | UXML/USS, disposable presenter and UI hit-test |
| RHK.UI.Navigation | Engine-independent screen/window/popup ownership and asynchronous loading lifecycle |
| RHK.Content.Contracts | Pure semantic event profiles, default fallback and owner-bound content-session contracts |
| RHK.Content | Addressables adapter, serialized event profiles and diagnostic content operation |
| RHK.Input | New Input System reader, context policy and Web context-menu bridge |
| RHK.Presentation | Cinemachine navigation, no raw input reader |
| RHK.Audio | Replaceable Unity audio cue sink |
| RHK.Persistence | Preferences adapter only, not campaign saving |
| RHK.Bootstrap | VContainer registrations and App → Campaign → Shift lifecycle |
| RHK.Editor | Reproducible scene/configuration setup |

Core, Application.Contracts and Application use `noEngineReferences`; they do not depend on Unity, VContainer, UI or concrete adapters. Kitchen/Orders/Staff/Economy and their value-contract assemblies contain the pure G2 implementation. PlayableSession coordinates them for G3 without importing concrete adapters. Container resolution is restricted to composition roots. Child scope destruction disposes the old session/input/presenter before replacement; scene objects are parented to their scope.

## Runtime UI lifecycle

`UiNavigationManager` owns one screen, up to eight modal windows, one popup owned by the top window/screen, and one notification/tooltip each. Screens replace atomically after a candidate mounts successfully. Duplicate/reentrant requests are rejected. Screen replacement is rejected while a window, popup or loader is open. A new window is rejected while a popup is open; closing the owner also releases its popup. Escape closes exactly one highest layer: loader, popup, then top window. UI Toolkit adapters capture/restore focus and disable the underlying views. Passive transients do not intercept scene input. UI pointer events retain input ownership for the rest of their frame.

`UiLoadingManager.RunAsync` accepts an operation with `CancellationToken` and `IProgress<LoadProgress>`. Call the manager on its owner thread; the runtime captures Unity's synchronization context and marshals worker progress onto it, checking operation generation after dispatch. Null progress is indeterminate; finite fractions are clamped, never invented or forced monotonic. Concurrent operations and loading during a navigation transaction are rejected. Cancellation stays visible until the actual operation exits. Failures retain an explicit retry/dismiss screen and return their exception. Disposal cancels immediately, removes owned UI and ignores late reports/completion; the pending task still observes worker faults. View lifecycle methods except mounting are nonthrowing adapter contracts. Observer errors are returned as failed load results after cleanup.

The compact harness exercises second-screen/back navigation, Settings with a nested window and owned popup, passive transients, and successful/cancelled/failed/retried async jobs. The successful job commits a screen change only after awaiting successful cleanup; failed/cancelled jobs preserve the screen. The general UI services never decide simulation pause. The Settings caller still owns its existing Settings pause reason and preserves Manual/Focus.

Addressables integrates through the optional `HarnessPanel` content-operation delegate, supplied by Bootstrap. UI knows only cancellation/progress/task completion; Content adapters own asset handles and semantic event-profile fallback. `EventContentDemonstration` is Shift-scoped and retains its current successful lease. A new profile loads before replacing and releasing the previous lease; failure/cancellation preserves the current content, and Shift disposal cancels pending work and releases owned leases. This does not imply automatic holiday scheduling or generated seasonal assets.

Before Unity itself initializes, UI Toolkit cannot draw. The generated Web host's bootstrap fallback remains responsible for that initial engine-load interval; runtime loading screens take over only after the engine and UI document exist.

## Reproducibility and status

## G2 headless simulation

`RHK.Application.ShiftSimulation` runs the new pure C# kernel. It is intentionally not connected to the G1 diagnostic UI or scene. G3 uses its own playable composition and read-model adapters. Kitchen/Staff/Orders/Economy own geometry, movement/skills, product/order state and money respectively. Their public value contracts live in separate `*.Contracts` assemblies. Core gains the integer `Cell` value, while the existing clock API remains intact. Every simulation/domain assembly has `noEngineReferences`; UI, VContainer and Addressables are excluded.

Create an immutable `ShiftSetup`, then issue `ShiftCommand` values carrying the attempt ID and monotonic sequence. `Execute` returns a typed result; duplicate identical commands return their original result, and conflicts/stale contexts do not mutate business state. `Start` validates the complete plan and eligible local stock for one serving of every selected recipe (DEC-028), then processes tick-zero demand and dispatch. `Step()` advances exactly one unpaused100ms tick. Read-only snapshots include owned tasks/products, deadlines, stock categories, ledger totals and confirmed events. `ReplayTrace` plus the original setup can be replayed through `ShiftReplay.Run` without a scene.

`FixedStepRunner.AdvanceElapsedMilliseconds` is the pure elapsed-time adapter for partition tests and future presentation integration. It accumulates integer100ms steps, borrows the kernel and owns no subscriptions. A pause/phase timing revision discards the interval straddling that change and the old remainder; stopped time is never replayed on resume. Disposing the runner does not dispose its borrowed simulation.

Historical `ShiftReport` distinguishes cash flow from consumed-ingredient cost. Every active order interval contributes exactly one cause: waiting for station, waiting for chef, transport or work. If both staff and a required station are occupied, station waiting takes priority once. Per-order values use order-ticks, chef activity uses person-ticks, and station reservation/work use separate per-station wall-ticks; these are not summed as interchangeable percentages. Cancelled work still occupies its own chef/station until cleanup while that terminal order no longer accrues delay. Snapshot counters and canonical replay include these histories.

The recipe/price/skill/upgrade base is `gdd-0.14-v1`. Custom recipe fixtures require their own version; fixture timing is explicit in `SimulationRules`. `BaselineKitchen.CreateLayout` matches grid-config v6. Navigation is cardinal deterministic A*, with a technical one-cell chef footprint and no chef-to-chef collision. Route progress accumulates20/100cell per tick, or23/100 with training. The zero-time WIP pickup approved by DEC-027 is a source milestone inside the same route, preserving its remainder. The raw pickup remains10ticks for every chef, creates a physical fridge buffer, and can then be collected by a different qualified chef.

Explicit `DemandRequest[]` represents a final fixture schedule. Start rejects an in-window recipe absent from the chosen menu; it never silently remaps that fixture. Passing null demand instead generates recipe assignment at Start from the validated menu and seed. The generator is labelled `technical-uniform-buckets-v1`, not final campaign burst balance. Tick0 is handled at Start; arrivals on/after2100 are ignored; dispatch continues through2399. At2400, completed servings win, other orders cancel, owned resources release and the fixed50 is charged once. Ordinary earlier timeouts let already-running work finish and discard its output.

`Retry(newAttemptId)` requires a strictly greater ID, restores the immutable post-upgrade financial/stock checkpoint and editable plan with an unpaid cart, then disposes the old attempt. The full retry context is checkpoint plus ShiftSetup seed/version/shift/demand/rules. No persisted mid-shift recovery or full six-shift campaign progression is claimed here. Minimum-resource quotes enumerate feasible recipe-to-zone allocations before subtracting local stock; money or ingredients behind another zone's wall cannot provide a false start. Campaign save recovery, ConfirmAdvance, authored burst tuning and seasonal visuals remain their later-stage responsibilities.

G2 test results must be taken from actual root-run QA reports. A source implementation does not close its gate, and G2 does not close outstanding G1 full-browser/native-gesture/cold-performance checks or the formal VM/audio acceptance.

Historical G2 baseline evidence: EditMode148/148 and existing PlayMode30/30 passed (178 tests, retained in G3). The independent Editor-only one-burger procurement/replay probe also passed: serving at tick370, final money172, revenue24, procurement22, fixed costs50, consumed-ingredient cost10; order intervals were180transport+190work with no overlapping delay categories. Replay and elapsed-time partitions produced the same canonical hash. A metamorphic fixture additionally verifies that free stations in an inaccessible component of the same ZoneId cannot hide a real station wait. These are headless/kernel results, not campaign-balance, renderer/FPS, complete browser or4GB-VM acceptance.

Pinned packages are VContainer 1.19.0, Cinemachine 3.1.8, Input System 1.20.1, Addressables 2.10.3, and the Editor-bundled Test Framework 1.6.0. `packages-lock.json`, actual Editor resolution, test reports and Web build results determine verification, not this list alone. Only the New input backend is selected.

The G1 Web profile starts uncompressed and single-threaded so it does not depend on custom hosting headers. Real GitHub Pages/subpath and browser smoke checks remain required. Unity's generated Web page is an engine host; the game UI is UI Toolkit. The JavaScript context-menu guard is attached only to the engine canvas, asks the live UI Toolkit hit-test synchronously, and leaves UI/outside-canvas context menus alone. Actual browser verification is required; source inspection alone is not a pass.

The formal 4 GB VM performance requirement and full 240-second cooking scenario cannot be verified by this diagnostic scene. G2/G3/G4/G5 rules, campaign persistence, complete input/station workflows and final UI are not claimed implemented by G1 scaffolding. See the parent outputs/G1 reports for actual checks and unresolved gates.
