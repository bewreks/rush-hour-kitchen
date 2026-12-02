# Rush Hour Kitchen · Unity foundation G1

Open this directory with Unity **6000.3.24f1**. The parent `docs/TECHNICAL-SPEC.md` and `docs/GDD.md` are the approved product requirements. The HTML reference in `../outputs/ui-prototype` is not embedded in this project.

## Diagnostic scene

Open the checked-in `Assets/RushHourKitchen/Scenes/G1Foundation.unity` and enter Play Mode. It already includes the native art-import probe. To fully rebuild the scene and its import report, use batch method `RHK.G1Import.Editor.G1ArtImportProbe.ConfigureAndReport`. The lower-level `RHK.Editor.G1ProjectSetup.Configure` recreates only the diagnostic scene and removes the imported-art setup; do not run it as the first step when opening this project.

This is an architectural harness, not a cooking shift. It displays the current shift-scope generation, independent simulation ticks, pause reasons and command count. Buttons exercise typed commands, isolated pause reasons and recreation of the child scope. Its UI is ordinary UI Toolkit UXML/USS. The audio cue is copied from the original procedural audio-v1 pack; artistic approval of the complete soundtrack remains the G3 requirement.

Camera navigation uses one Input System reader and a Cinemachine adapter: right mouse drag pans and wheel zooms over the scene. The diagnostic UI and its settings overlay block camera input. Rotation is unavailable. The harness camera's numeric limits are diagnostic values, not approved final camera tuning. Space toggles/resumes user pause only while UI does not own keyboard focus. Losing focus keeps a Focus pause until explicit resume. Settings close removes only Settings pause.

The persisted Input System settings support Keyboard and Mouse only. Use `RHK.Editor.G1ProjectSetup.ConfigureInputSettings` to repair that profile without recreating the scene. Unity preloads this settings asset before input-device discovery; unrelated connected controllers are outside the MVP input profile.

For the manual browser camera smoke check, first press RMB over the kitchen without hovering there beforehand, hold it and drag: the camera must pan without rotating. Release and verify movement stops. Start a new drag, enter the diagnostic UI, then leave while still holding RMB: movement must remain stopped until a fresh press over the kitchen. Repeat with Settings open; the camera must not move. Scroll one detent over the kitchen: zoom must visibly change; scrolling over UI must not zoom. Check native context menus separately: blocked over the kitchen, available over UI and outside the canvas. Real RMB drag remains a pending manual check until performed with an input tool that supports held right-button movement or by a person; a right click alone does not establish this result.

## Boundaries

| Assembly | Responsibility |
|---|---|
| RHK.Core | Engine-independent clock and pause reasons |
| RHK.Application.Contracts | Immutable read model, typed diagnostic commands and adapter ports |
| RHK.Application | Diagnostic session, ownership and disposal |
| RHK.UI | UXML/USS, disposable presenter and UI hit-test |
| RHK.Input | New Input System reader, context policy and Web context-menu bridge |
| RHK.Presentation | Cinemachine navigation, no raw input reader |
| RHK.Audio | Replaceable Unity audio cue sink |
| RHK.Persistence | Preferences adapter only, not campaign saving |
| RHK.Bootstrap | VContainer registrations and App → Campaign → Shift lifecycle |
| RHK.Editor | Reproducible scene/configuration setup |

Core, Application.Contracts and Application use `noEngineReferences`; they do not depend on Unity, VContainer, UI or concrete adapters. Feature-domain modules such as Kitchen/Orders/Economy will be introduced with their actual G2 implementations, not empty assemblies. Container resolution is restricted to composition roots. Child scope destruction disposes the old session/input/presenter before replacement; scene objects are parented to their scope.

## Reproducibility and status

Pinned manifest candidates are VContainer 1.19.0, Cinemachine 3.1.8, Input System 1.20.1, and the Editor-bundled Test Framework 1.6.0. `packages-lock.json`, actual Editor resolution, test reports and Web build results determine verification, not this list alone. Only the New input backend is selected.

The G1 Web profile starts uncompressed and single-threaded so it does not depend on custom hosting headers. Real GitHub Pages/subpath and browser smoke checks remain required. Unity's generated Web page is an engine host; the game UI is UI Toolkit. The JavaScript context-menu guard is attached only to the engine canvas, asks the live UI Toolkit hit-test synchronously, and leaves UI/outside-canvas context menus alone. Actual browser verification is required; source inspection alone is not a pass.

The formal 4 GB VM performance requirement and full 240-second cooking scenario cannot be verified by this diagnostic scene. G2/G3/G4/G5 rules, campaign persistence, complete input/station workflows and final UI are not claimed implemented by G1 scaffolding. See the parent outputs/G1 reports for actual checks and unresolved gates.
