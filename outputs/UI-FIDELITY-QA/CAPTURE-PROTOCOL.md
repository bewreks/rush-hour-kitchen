# UI fidelity: reproducible capture and acceptance protocol

Status: source prepared; Unity execution and actual visual comparisons are NOT RUN by QA at this checkpoint. Captures are evidence, not visual acceptance merely because their generation test passes. The previously passing 373 functional checks do not prove fidelity to HTML or quality of the 3D render.

## Capture entrypoint

`RHK.UIFidelity.Editor.UiFidelityCapture.RunBatch`, in `game/Assets/UIFidelityTools/Editor/UiFidelityCapture.cs`.
Root alone launches Unity. Use `-batchmode -projectPath ... -executeMethod RHK.UIFidelity.Editor.UiFidelityCapture.RunBatch -logFile ...` **without `-quit`**: the entrypoint runs the PlayMode capture test asynchronously and exits on test completion. A graphics device is required; do not use `-nographics`.

Environment:

- `RHK_UI_FIDELITY_OUTPUT`: absolute output folder, e.g. `outputs/UI-FIDELITY-QA/before`; each stage must use its own folder.
- `RHK_UI_FIDELITY_SIZES`: default `1280x720,1920x1080`.
- `RHK_UI_FIDELITY_QUALITY`: optional actual quality-level index; final comparison uses3, matching the recorded WebGL default. Export and PlayMode capture temporarily select it and restore the prior Editor setting without saving ProjectSettings.
- `RHK_UI_FIDELITY_SCREENS`: default `home,menu,shopping,layout,shift,results,upgrades,campaign,pause,settings,tutorial`.

Eleven states are intentional: the HTML picker has eleven, including active pause. Omitting pause would make “all screens” incomplete.

Before PlayMode, the runner reads the actual `G4Kitchen.unity` camera, every enabled scene directional light, all27 actual ambient-probe coefficients, ambient settings and selected project quality into `scene-authoring.json`; it exports actual production PanelSettings into `panel-settings-source.json`. It does not save or change that scene or PanelSettings. The initial capture must precede UI/render edits. A later capture repeats the same authoring read from the changed scene.

For each state/size the tool writes a composited PNG, separate raw UI/world PNGs and a `.geometry.json`. Geometry records visible named elements, TextElements, images, controls, classes, text, enabled state, pixel bounds/content bounds and intrinsic text measurement. Coordinates are normalized from the actual root to the capture pixel rectangle, not enlarged to hide clipping. The metadata records the actual Screen size separately from RT size so projection or target-scaling issues remain diagnosable.

## Evidence boundaries

The fixture feeds independent controlled presenter DTOs into the actual `GamePanel`, UXML/USS and `PlayableKitchenView`; it does not play or silently fast-forward a campaign. Preparation chefs are explicitly assigned controlled positions. Service contains explicit order/task/chef readmodels. Sound is silent for capture and is not judged by it. No debug page picker is added to runtime. Actual movement, native input, persistence and complete campaign still require existing tests and separate real flows.

The fixture deliberately includes six recipes/crew and full strings. Differences in state-dependent text, selected menu, order counts, wallet and progression must be annotated before comparing against an HTML screenshot. An unaligned state cannot be used to claim pixel fidelity. The tool records the full state-visible text to make this auditable.

Camera/light values come from the actual scene; the capture is not an art rewrite or a synthetic kitchen picture. Raw UI and world layers are preserved to distinguish UI proportion problems from lighting/material/model problems. The CPU composite declares its premultiplied-alpha assumption; if the raw layers expose an alpha/pipeline discrepancy, resolve that capture problem before accepting the merged image.

## Reference workspace

HTML remains unchanged. At 1280 use browser viewport1280x764; at1920 use1920x1124. Remove only the44px prototype toolbar, producing a fixed1280x720 or1920x1080 crop. Do not resize a taller HTML document to fit. `measurements.height` may mean document scrollHeight, not viewport height. Some original HTML pages have vertical overflow and a native15px scrollbar; report that explicitly. Runtime must still fit without scrolling: compacting that overflow is an explained functional adaptation, not permission to redesign all proportions.

## Acceptance matrix

For every state at both sizes record reference image, runtime image, normalized region geometry, observed differences, correction and residual limitation. A reused palette, logo or atlas is only asset provenance; it is not evidence that layout matches.

| State | Required matched structure and proportions |
|---|---|
| home | Logo size and placement, text/call-to-action column, kitchen illustration column, whitespace and action hierarchy |
| menu | Header and preparation tabs, recipe grid columns/card sizes, artwork-to-text ratio, three operation cells, selected/locked states, forecast sidebar and footer |
| shopping | Ingredient table row heights, artwork/name/price/quantity/total alignment, stepper sizes, forecast/payment sidebar and paid wording |
| layout | Kitchen viewport, inspector width, title/artwork/controls inside inspector, grid/access visibility, six-person roster and bottom actions |
| shift | Kitchen-to-order-panel split, ticket sizes, patience bars inside tickets, priorities, station status/crew/footer proportions |
| results | Headline/stars, finance pairs, bottleneck analysis/bar scale, retry/previous-attempt notice and bottom actions |
| upgrades | Explicit one-or-none choice, two-by-two illustrated cards, prices/owned/selection states, resource remainder/warning and confirm action |
| campaign | Six shift cards, thumbnail/number/text/status composition, unlock and replay affordances |
| pause | Service remains visible and inspectable, active-pause messaging/resume affordance; no unsolicited settings popup |
| settings | Modal placement/size, backdrop, heading, slider rows/value labels, toggles, close button and focus ownership |
| tutorial | Modal heading/artwork/body/progression/actions and visible kitchen context; no hidden pause after dismissal |

Cross-screen checks: overall shell max width and centering, outer padding, header/footer height, typography scale/weight/wrapping, panel/card/control border radii and spacing, illustrations/aspect ratios, button hierarchy and target sizes. Use equal workspace screenshots plus measured geometry; report absolute pixel/relative size deltas rather than inventing an approved numerical tolerance. Substantial different columns, missing regions, oversized controls or shifted hierarchy are defects even when nothing clips.

Retain current meaningful no-scroll/no-clip/intrinsic-text/interaction tests, including all135 layouts, nine-order pressure, replay notices and native fallback ownership. Changes to implementation may justify selectors or state setup updates; they do not justify weakening the semantic, bounds or once-only command expectations.

3D acceptance separately examines silhouette and model completeness, calibrated footprint/scale, material texture/color, normals/highlights, shadows, contact and depth clarity, chef skinning/poses, camera projection/composition, render aliasing, floor/grid z-order and the wall-mounted separate hatch. Before/after must use identical camera/readmodel except an explicitly reviewed camera correction. Scene/quality candidate changes need actual screenshots and final Web performance; an Editor capture cannot confirm the4GB VM target.


## Initial tooling corrections

The first BEFORE run generated22 composites but lost its completion callback at PlayMode domain reload; it was stopped by Root. Its station-label Y origin used native Screen640x480 with larger RTs, and its camera aspect used the full RT instead of the world viewport. These are capture defects, not evidence that the game model or production labels have those distortions. Preserve those files as history with `before-capture-validation.json`. Later captures register completion after reload, explicitly translate the offscreen Y origin and derive camera aspect from the actual viewport. Do not compare old distorted world pixels as an objective mesh-quality delta.

Screenshots overwritten at an identical path may be cached by the image-viewing tool. Final visual review must use immutable final paths or copies named by SHA; compare on-disk hashes before reporting a stale image as a new defect. Final reference captures are under `final/reference-1280x720` and `final/reference-1920x1080`; their toolbar is excluded and both sizes show the complete reference scene. Earlier intermediate missing-image observations were superseded, not retained as final reference defects.
