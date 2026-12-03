# Portable UI fonts

Carlito Regular/Bold are the existing project TTFs under OFL.txt. Noto Sans Symbols 2 Regular is bundled from the official Google Fonts repository with OFL-NotoSansSymbols2.txt; portable-font-provenance.json records URLs and source hashes. No Windows/system font file was copied.

Run RHK.FontTools.Editor.PortableFontSetup.ConfigureFonts in the pinned Unity editor to create/update the persisted TextCore assets. Resources keys are Fonts/Carlito-Regular-SDF, Fonts/Carlito-Bold-SDF, Fonts/NotoSansSymbols2-SDF and Fonts/RhkPanelTextSettings. The latter is assigned to GamePanelSettings and covers native controls/popups as well as explicitly styled elements.

Each FontAsset uses embedded-source Dynamic mode, not DynamicOS. Latin/basic Cyrillic and UI symbols are prewarmed into persisted atlas/material subassets, and clear-on-build is disabled. Other source-supported characters can still populate dynamically. Regular and bold both reference the bundled symbols fallback; check U+2713, U+25C9, U+2605 and U+25B3 without adding characters or querying OS fonts. The setup validates persistence and writes outputs/UI-FIDELITY-QA/fonts/font-assets.json. Browser rendering is an additional required smoke test; successful native Editor rendering alone previously concealed the missing glyphs.
