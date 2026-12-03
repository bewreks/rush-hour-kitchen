# Approved UI reference art

`Resources/UIReference` reuses ten existing project PNGs. No new image or 3D generation was performed for this import. `provenance.json` records each original project path and its SHA-256; the copied PNG bytes are unchanged. Import settings and runtime sprite views are Unity metadata, not modifications to those source PNGs.

The home diorama comes from the current kitchen render with the separate flush-mounted serving hatch and no lamp. The historical equipment PNG of the hatch is deliberately excluded. Six roster entries still reuse the two approved chef models; this artwork does not introduce additional character models.

`ReferenceArtwork` owns only its generated sprite views. Shared textures belong to Unity Resources, and the replaceable `IUiArtwork` boundary remains inside `RHK.UI`. The reference theme is the current default presentation; this import does not claim holiday artwork or an automatic event calendar. Gameplay numbers, text, controls and state remain native UI Toolkit elements connected to the application read model.

Atlas layouts: dishes and ingredients use uniform 3×2 frames. Upgrades are four individually isolated source rectangles from the 2172×724 sheet; status icons are sixteen individually isolated rectangles from the 1263×1246 sheet. Their painted contours cross nominal column/row boundaries, so equal-cell crops include neighbouring artwork. Runtime source-coordinate rectangles preserve transparent margins, scale to imported texture dimensions and use aspect-preserving display; PNG bytes remain unchanged. Source/import verification and visual acceptance evidence are in `outputs/G4-QA` at the repository root.
