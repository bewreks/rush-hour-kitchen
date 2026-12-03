# G4 render/import review

This audit separates rendering/import defects from limitations of existing generated meshes. No TRELLIS run, new model, replacement character or texture generation was performed. The final authorized geometry repair is isolated below.

## Confirmed causes and corrections

| Delivered issue | Evidence | Bounded correction |
|---|---|---|
| Web quality index 3 had MSAA 0; Editor index 5 had MSAA 2 | QualitySettings.asset; before/diagnostics.json | Existing Web profile requests MSAA 2; camera permits MSAA and uses LDR. Browser/device acceptance remains separate. |
| Web allowed only two skin influences, while the existing rigs use up to four | QualitySettings.asset; preparation reports; importer maximum 4 | Four-bone quality retains authored weighting; topology is unchanged. |
| Key direction illuminated the exterior of the rear wall; real shadows were disabled | Original Euler(50,-30,0), LightShadows.None; material/clay photographs | Key/fill/rim follow calibrated sides of the three Blender source lights. Only the key casts a soft shadow. |
| Immediate capture could retain scene/skybox ambient-probe state | Controlled clay comparison and render setup | Scene-owned KitchenLightingEnvironment applies a deterministic flat ambient SH probe, restoring only a probe it still owns. No asynchronous skybox update is required. |
| Solid Blender material colors were copied as raw linear floats into Unity Gamma color properties | Export reads Principled Base Color; importer used raw values; Cream plaster=(.78,.64,.44) | Importer supplies Gamma-encoded solid colors from the immutable manifest. Reapplication is idempotent. Textured materials stay white with existing sRGB albedo and Non-Color normals. |
| Placement overlay obscured the floor appearance | User screenshot and controlled overlay photograph | Plain-world overlays use explicit straight-alpha blending; green/red alpha=.28/.25. Grid geometry and decisions are unchanged. |

Chosen lighting variant E uses key/fill/rim .40/.18/.07 and ambient(.80,.78,.71). The key alone has a bounded soft shadow. Shadow coverage is 20 m from the actual camera with one unsplit map (Unity cascade setting 1). The earlier 15 m candidate was corrected because the camera is already about 15 m from the kitchen center;15 m clipped the far half of the floor. Gamma color space, texture resolution, UVs, dimensions, station rotations, hatch socket and animation clips remain unchanged.

## Separate, confirmed hatch surface repair

The initial 180-degree exterior photograph exposed a speckled strip above the hatch. A read-only Blender triangle audit confirmed 11 positive-area overlaps, totaling 0.302456 m²: wooden cap versus plaster backing inside the SAME hatch. The room was not involved. A diagnostic ray from(1.5,3,1.425) met both surfaces at BlenderY=2.15. This was real coplanar geometry, not only camera precision.

The authorized repair moves only sixteen rear plaster-backing vertices 1 mm inward, fromY=2.150 to 2.149. The wooden cap, overall bounds, service face, mounting socket and clear opening retain their coordinates. The source kitchen.blend, editable standalone serving-hatch.blend, modular GLB and Unity FBX were staged and validated before replacing the four whole files. The repaired source has zero coplanar overlap. All 72 source rays and 72 assembled room+module GLB rays still pass. The standalone bounds remain 2×.15×1.52 m, and the FBX retains 15876 triangles. All 29 other checked model/texture/room/socket/manifest files retain their byte hashes. Backups, changed vertices and export checks are in work/hatch-surface-review/staged-fix.json. The root reran Unity import and controlled CaptureAfter. The freshly named after/material-180-hatch-repaired.png was viewed: the former speckled strip is now a clean continuous wooden surface, and the opening is visibly clear.

## Geometry/material limits

Imported meshes have normals, MikkTSpace tangents and UVs. Existing props are approximately 24000 triangles; each chef 26000. The eight imported assets total 180913 triangles. Room and wall-mounted hatch remain independent. There is no evidence of an aggressive Unity simplification step or complete loss of the baked normal maps.

Baked 1024 px albedo/normal maps are present. Standard materials retain the prototype uniform smoothness/metallic setup; this is not full Blender Principled parity or an independently baked occlusion/roughness set. Normal maps cannot repair silhouette defects. Uneven handles, approximate faces/fingers, inferred hidden surfaces and voxel-derived character topology remain limitations of these existing generated assets. Source reviews explicitly called them prototype art, not final production art. Clay and side photographs expose those limitations.

Blender references use AgX and three large area lights. Unity remains a Gamma built-in forward renderer without HDR post-processing, path tracing or baked area-light GI. This pass improves edges, contact, light direction and material translation. It does not claim pixel-identical Blender shading or final artistic acceptance.

## Reproduction and evidence

Root alone runs Unity. Editor entries: RHK.VisualDiagnostics.Editor.G4 VisualAudit.CaptureBefore, ApplyCandidate and CaptureAfter. Controlled 1920×1080 photographs contain four material angles, neutral clay and a diagnostic grid overlay, plus mesh/material/import/camera/quality/light data. These are Editor photographs, not browser FPS measurements or a confirmed 4 GB VM performance result.

The original baseline is before/. Variant E and the later corrected shadow coverage are visible in after/. Actual application photographs also live under outputs/UI-FIDELITY-QA. At the end of the lighting-only pass all eight FBX hashes matched baseline. The subsequent 1 mm hatch repair intentionally changes one model hash; seven remain unchanged and the repaired hatch keeps its counts/bounds. final-render-proof.json now records the repaired imported capture: seven unchanged FBX hashes plus one intentionally repaired hatch hash, unchanged triangle counts/dimensions for all eight, and final source/material/image SHA-256 values.

The four render regressions check source-color translation/idempotence/unchanged exports, real quality/camera/shadow coverage, ambient-probe ownership and actual GPU straight-alpha pixels. All four render tests passed in work/ui-fidelity/verified-editmode.xml (299/299 total). The matching verified-playmode.xml passed 81/81; neither run skipped cases. These XML hashes are recorded in the proof. Final browser visual/performance results remain separate; Editor photographs and GPU tests do not establish browser FPS or 4 GB VM performance.

Primary references: [Unity Material.SetColor](https://docs.unity3d.com/ja/current/ScriptReference/Material.SetColor.html), [Blender color values](https://docs.blender.org/manual/en/3.5/interface/controls/templates/color_picker.html), [Unity MSAA](https://docs.unity3d.com/ja/6000.0/ScriptReference/QualitySettings-antiAliasing.html), [Unity shadow distance](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/QualitySettings-shadowDistance.html).
