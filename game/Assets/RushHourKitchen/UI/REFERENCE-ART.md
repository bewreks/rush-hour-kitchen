# Approved UI reference art

`Resources/UIReference` reuses ten existing project PNGs. No new image or 3D generation was performed for this import. `provenance.json` records each original project path and its SHA-256; the copied PNG bytes are unchanged. Import settings and runtime sprite views are Unity metadata, not modifications to those source PNGs.

The home diorama comes from the current kitchen render with the separate flush-mounted serving hatch and no lamp. The historical equipment PNG of the hatch is deliberately excluded. Six roster entries still reuse the two approved chef models; this artwork does not introduce additional character models.

`ReferenceArtwork` owns only its generated sprite views. Shared textures belong to Unity Resources, and the replaceable `IUiArtwork` boundary remains inside `RHK.UI`. The reference theme is the current default presentation; this import does not claim holiday artwork or an automatic event calendar. Gameplay numbers, text, controls and state remain native UI Toolkit elements connected to the application read model.

Atlas layouts: dishes and ingredients use uniform 3×2 frames. Upgrades are four individually isolated source rectangles from the 2172×724 sheet; status icons are sixteen individually isolated rectangles from the 1263×1246 sheet. Their painted contours cross nominal column/row boundaries, so equal-cell crops include neighbouring artwork. Runtime source-coordinate rectangles preserve transparent margins, scale to imported texture dimensions and use aspect-preserving display; PNG bytes remain unchanged. Source/import verification and visual acceptance evidence are in `outputs/G4-QA` at the repository root.

## UI fidelity correction · 3 December 2026

The current interface uses 23 monochrome icons from `UIReference/LineIcons`, deterministically rasterized at 96×96 from the original HTML's 24×24 SVG paths, with the same 1.8-unit strokes and round joins. The per-icon provenance file records this source. Runtime tint supplies the semantic colour. The old painted Status atlas remains a fallback, rather than the visual reference for these controls.

Carlito Regular/Bold are bundled under SIL OFL in `Resources/Fonts`; the licence is included. This is a redistributable font substitution, not a claim that its metrics or glyphs are identical to the HTML's Trebuchet/Segoe stack. UI uses pixel scaling and a centred 1510 px shell, with local compact adaptations to keep required controls visible. Equal-area comparisons, actual bounds, controls and documented differences are in `outputs/UI-FIDELITY-QA`.
