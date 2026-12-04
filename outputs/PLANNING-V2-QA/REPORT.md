# Planning v2 · QA

Status: full Unity suites passed (EditMode 346/346; PlayMode 105/105). After the subsequent equipment-card CSS fix, strengthened UI004–005 passed a targeted 2/2 run. Complete-screen native inspection remains separate; no browser acceptance is claimed.

## Behavioral coverage

- Actual CampaignController transactions: empty kitchen with 500 money start; four purchasable families; two same-kind purchases with independent stable identities; money/reserve rejection; fixed hatch purchase rejection.
- Ownership and money publish only after durable save acknowledgement; write failure/retry, cancellation before/after durable write, disposal and late completion cannot duplicate ownership or spend.
- Store/deploy/rotation preserve purchase cost; forged IDs, outside-floor and occupied hatch approach rejected; persistent warehouse survives reload.
- Paid food reload/retry restores pre-food budget but retains equipment cost. Purchase after paid food has independent ledger coverage.
- Direct 2→3 and 4→5 confirmation without opening preview preserves ownership/money, stores movable equipment and mounts correct room windows.
- A/A/B/B/C/C layouts: exact integer blocked cells, actual path around island/divider, front passage connects two windows.
- Actual pure simulation: two cold chefs cook cold sandwich without stove; serving tasks go to each requested target; unknown target blocks launch; two prep stations can process concurrently.
- Genuine archived schema 1 canonical wire (not re-encoded by new DTO) migration; ownership, money and idempotence; forged ownership/identity counters rejected.
- Existing G2/G3 baseline reproducibility retained; equipped legacy G4 fixtures explicitly migrated. Old demand burst counts and weighted recipe golden retained where behavior is unchanged.
- Real scope keyboard tests buy/deploy an owned fridge before testing focus persistence across placement saves.
- Native UI Toolkit presenter tests cover shared equipment modal, reserve/wallet, disabled offers, two same-name item dispatch IDs, store/deploy command separation and pagination without ScrollView.

## Evidence boundaries

Unity EditMode: 346/346 passed, 0 failures/skips (editmode.xml, fresh 23:53:35). The first run exposed obsolete fixture assumptions and one real transport-layer regression: canonical unknown-schema payloads were rejected in the codec instead of the Application validator. The codec boundary was restored and the unchanged future-schema regression test passes.

Unity full PlayMode: 105/105 passed, 0 failures/skips (playmode.xml, fresh 23:55:09), including V2_UI001–005, V2_WORLD001–002 and V2_SCOPE001. UI tests verify real Toolkit layout/command wiring; scope test verifies actual instantiated models for independent owned IDs.

Earlier targeted surface-and-arrow run: 6/6 passed, 0 failures/skips (surface-and-arrow.xml). This includes the new approach-pattern GPU readback test and five existing NativeSurfaceApiProbe tests. Keep this historical count separate: the new full PlayMode includes the arrow test; targeted probes overlap existing coverage and are not another complete suite.

The approach test validates CSS normal/selected/blocked fill RGBA, normal dashed-border transparency, source arrow color and nondegenerate filled arrowheads inside their cells across rotations. It does not replace visual comparison of the complete kitchen.

Actual Unity headless campaign walkthrough (`headless-campaign.json`): new empty campaign with 500 money, six completed shifts, file-backed saves, canonical codec, reloadMatches=true. Delivered 10/10/14/14/18/15 against goals 6/9/10/11/12/14. QA independently recomputed all six money equations (start - food + revenue - fixed costs - fines): zero mismatches.

Controlled planning comparisons preserve menu, crew, stock, ownership and budget. In room A an alternate valid arrangement reduced transport by 240 ticks (24 seconds). In room C deploying a second already-owned prep station reduced transport by 951 ticks, station wait by 587 ticks and delivered one extra order. These fixtures demonstrate a real planning effect; they do not prove subjective balance, global optimality or browser behavior.

Native renderer probes: CPU paper surfaces/buttons and approach texture GPU readback passed. Whole-screen native visual comparison of rooms/blue access marker/UI/paper background remains owned by root; do not infer artistic acceptance from these probes.

Browser: explicitly reserved for user by current instruction. No browser validation claimed.

## Historical fixture

`game/Assets/Tests/G4/Fixtures/legacy-v1-complete.json`: real old complete-campaign save wire; SHA256 c060af87c7f09e9ef6796f8dc88ca719e285bee27c1754350b385b9baf457b35.

## Open acceptance

Subjective balance of new 500 start/prices/three briefs is a new balance baseline, not proven enjoyable by deterministic tests. Audio hearing approval and formal 4 GB VM performance remain separate outstanding gates from prior stage.

## Findings from native captures and campaign walkthrough

- Equipment modal inherited display:none. Earlier UI command tests could invoke hidden buttons, and the geometry containment assertion admitted zero-size rectangles. The new oracle requires visible ancestors, nonzero opacity, attached panel and positive geometry for every mandatory action/info element. It additionally fault-injects display:none and requires the oracle to reject it.
- Product spheres absent from a newer snapshot could remain visible into preparation/another room. V2_WORLD002 checks immediate retirement and a new attempt/room.
- Reading equipment view with 0–2 draft recipes threw the economy quote three-recipe invariant. V2_016 checks every 2→1→0→1→2→3 step through actual current and future-plan controllers, including the cold-only fifth-shift menu. Purchases remain disabled until a complete selection.

Fresh 346/346 EditMode and 105/105 PlayMode runs cover these strengthened checks and production fixes. The hidden-window negative fault injection passed, and both actual-controller partial-menu cases passed.

Native captures later found that equipment cards extended outside their grid and over the message/pager/close region. Existing tests checked action bounds against the whole modal, so they missed oversized decorative card rectangles. A stricter per-card oracle is now added to V2_UI004: each card inside its grid, each mandatory label/image/button inside its own card, cards mutually disjoint, and grid/cards disjoint from message/pager/close. The CSS fix and strengthened checks passed equipment-geometry.xml on 2026-12-05 at 00:03:44: 2/2 passed, 0 failures/skips. Actual warehouse grid→message gap is −0.00003051758 logical pixels, an edge-touch rounding artifact. Intersection checks tolerate at most 0.1 logical pixel; positive geometry, own-card/grid containment and all substantial overlap checks remain enforced. Pager begins 18.095 logical pixels after the grid; close begins 72.381 pixels after it. Root owns fresh complete-screen image inspection; the former 105-test pass never approved the old overflowing layout.


## Final native review · 5 December

After the final UI changes, all 25 CampaignPanelTests passed in `final-panel.xml`, including strengthened per-card bounds/overlap checks. This overlaps the earlier 105-test full PlayMode run; do not sum them as unique tests. Core EditMode remains 346/346. The five native surface probes also passed; the arrow test is already included in the full PlayMode suite.

Root inspected 20 fresh controlled native screenshots at 1280×720 and 1920×1080, with individual review of the equipment windows, actual empty-room warnings and campaign map. The final equipment cards are fixed-size rows inside the grid, with complete messages/pager/close. Irrelevant rotation is hidden for fixed hatches; repeated preparation causes are grouped while retaining the affected names. Campaign previews now use stylesheet height classes, preventing an early inline size from clipping the second row at 720p. Actual A/B/C previews replace the old generic room thumbnails. Evidence hashes and scope: `native-review.json`.

The shared background no longer uses SavedVectorImage. Its native raster texture tests and captures are warm and correctly cut out around the camera. The latest user screenshot established that the previous Web fix had failed, so new browser verification remains explicitly open for the user. Delivery hashes will be recorded separately after publication. No audio, weak-hardware or complete visual acceptance is implied.


## Published release

Source `f3eab68c718d5d2056a767c5c1cb9940b625349b` is pushed to main. Pages `b07e9ee11bc507d1114a256c0f89e098c4595ce6` is built at https://bewreks.github.io/rush-hour-kitchen/. All 11 public files match the local normal-game build by SHA-256; HTTP/MIME checks passed. Build: 139,934,926 bytes, 0 errors/warnings. See `web-build-report.json`, `pages-publication.json`, `pages-status.json`, `public-delivery.json`.

This confirms delivery, not a browser playthrough. Existing saves are migrated with ownership preserved; use New Game to examine the empty 500-money start. The user performs the browser check.
