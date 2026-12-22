# Combat Workbench — Phase 7.3a candidate

## Start on Windows
From the extracted SpireSim2 directory:
```powershell
dotnet build SpireSim2.sln -c Release
dotnet test SpireSim2.Tests -c Release
dotnet run --project SpireSim2.Workbench.Wpf -c Release
```
Alternatively select SpireSim2.Workbench.Wpf as Visual Studio startup project. Windows .NET 8 Desktop targeting/runtime components required; restore as usual. On other platforms the headless tests can be run directly without WPF. 7.1 was validated by the user (465/465 and working GUI). 7.2a validated 508/508 and manual GUI, 7.2b validated 562/562 and manual snapshots by the user. No local SDK/WPF execution for 7.3a; build/test/visual smoke validation must be done on Windows. Expected total: 615 (562 + 53).

## Controls
- Scenario dropdown + seed (unsigned 64-bit integer) + Load scenario create/start a new fight. Reset combat restores the currently loaded *started* snapshot, including RNG, piles and pending choice; changing the input alone does not affect the current fight.
- Starter: 10 cards and one fixed 40 HP enemy. A–D: original 12-card policy deck, same enemy counts/HP and shuffle recipe as historical experiments. D — Burning Pact selection starts with the card already played and an interrupted mandatory exhaust choice. Seed 50 by default, change as desired.
- Left: current player HP, energy, block, strength, dexterity, stars, debuffs and owned effects; enemies show IDs and fixed base attack, not damage after modifiers/block.
- Center: hand with stable entity ID, definition name/upgrade, type, printed cost, legal-play flag. Clicking a hand card selects a matching legal action, if any; it does not play the card. Other zones include Draw, Discard, Exhaust, Play and Outside piles (removed powers etc.). Clicking a pending-choice card also navigates to its exact legal action. Displayed metadata/effect tuples are raw definitions, not dynamic previews; hover the detail text for its full contents.
- Right: full legal action list, including specific targets and selection candidates, exact card instance IDs. Select then Execute selected; End turn is a shortcut for the same legal action. A required suspended selection cannot be bypassed. Victory/defeat disables actions. Recent actions display the newest first (up to 100), not a full replay/trace.
- Draw membership is alphabetical by default; Reveal draw order (debug) shows exact top-to-bottom order for debugging. This is privileged information, not a fair player observation.
- All actions revalidated by engine. If a valid action throws, session does not commit the partial clone. No client-side gameplay, duplicate costs or independent action rules.

## Smoke checklist (please report failures and screenshots if useful)
1. Start the window. Starter at seed 50 loads, player 80 HP, 3 energy, hand five, one 40 HP test enemy. Select playable attack with explicit target; confirm HP/energy/piles change and action list refreshes. Select a skill to confirm target-free action. End turn and check new turn/hand.
2. Load D seed 50; confirm three 40 HP enemies and distinct per-target legal actions. Play a selected target; check the engine-updated state (some cards legitimately affect other targets). Reset; repeat the same sequence and verify equivalent result. Try entering a nonnumeric seed and confirm current fight remains intact.
3. Load DPending seed 50; Burning Pact in Play, End turn disabled, selection list visible. Choose a valid card; verify it enters Exhaust and resolution resumes to a normal decision. Reset; same pending choice returns.
4. Toggle debug draw order; confirm count/membership unchanged, exact order only visible when enabled. Inspect discard, exhaust, Play and outside piles. Select different cards and inspect detail text.
5. Win a Starter fight or repeatedly end turns against D until defeat; confirm terminal label and no legal execution, Reset restores initial encounter. Resize the window and check usability.
6. Send build/test result, any exceptions and qualitative UI feedback. No new benchmark sweep demanded in 7.1 because the engine and search code are unchanged.
 
## Scope
Manual client with editable initial scenarios and separate lossless current combat snapshots (7.2b). 7.3a adds modeless action analysis; 7.3b adds automatic play with fresh searches (batch comparisons deferred); next 7.4 debug/comfort features, 7.5 foundational *descriptive* combat stats before enemy expansion. No source rule changes, no game UI reproduction. Current labels English to match code and card definition identifiers.

## 7.2a — editor and scenario files
- **Scenario editor…** opens a detached draft of the currently loaded *initial* scenario, not the current hand/HP. Choose card(s) by filter and picker, quantity and upgrade checkbox; Add card(s), select a row to toggle upgrade/remove/reorder. Clear deck replaces the draft deck. Identical cards are distinct rows. Last row drawn first if shuffle unchecked (Innate/effects still apply).
- Player tab: HP/max HP, Strength/Dexterity, weak/vulnerable, stars; leave optional opening block/energy blank for normal engine results. These overrides affect only the initial resolved decision.
- Enemies tab: select or enter row fields then **Add** or **Update selected** to apply them; reorder/remove. All enemies still definition0 six-base-attack dummies. Starting buffs tab: choose buff/amount, Add/replace, remove/reorder. These exist before combat; the real engine may trigger/expire them at turn start. Unique buffs amount1.
- Save scenario JSON in editor saves the draft only; Cancel never applies draft to active combat. Start combat validates and starts new fight. Open scenario JSON from main window opens the loaded recipe in editor for review, then start. Save initial scenario exports currently loaded recipe (even after playing); not the current state. Example `examples/ironclad-lab.scenario.json` can be opened as a test.
- Custom active scenario appears in the main dropdown; change seed + Load scenario to regenerate the same recipe; Reset always restores exact started state. Loading a built-in replaces the active custom recipe, so save it first if desired. DPending cannot be exported as a recipe; its editor opens D before the scripted action, with explicit notice.
- Read [Scenario file contract](ScenarioFiles.md) for schema and bounds.

### 7.2a smoke checklist
1. Run the existing 7.1 smoke tests and report regressions. Load Starter, open editor, clear deck and add a few copies of different cards, toggle one upgrade, reorder. Search for Break and Corruption. Cancel after changing something; verify active fight unchanged.
2. Build custom fight with six or more cards and shuffle disabled; change player HP and enemy count/HP/strength, apply enemy edits with Update selected. Add Pyre to Starting buffs. Leave opening energy blank: Pyre modifies normal turn-start energy. Set opening energy 1 and block 12 in another test: these override only the initial resolved decision. Verify enemy stats and draw order (bottom→top, last listed first, subject to Innate).
3. Save draft with distinct name and seed in JSON, Start combat, take actions, save initial scenario. Open original JSON, inspect fields, Start; compare initial state. Reset same custom; change seed + Load scenario; check opening shuffle changes when appropriate. Open included example JSON.
4. Attempt invalid HP, empty deck/enemy list, duplicate/invalid buff or malformed/version-incompatible file (validation errors, no active state mutation). In DPending, check original selection, disabled Save initial scenario and editor notice that ordinary D is used.
5. Manual smoke and 508/508 tests done by user. No benchmark sweep required.



## 7.2b — exact current combat saves
**Save combat snapshot…** creates a .combat.json file at any decision or terminal screen, including DPending; it saves the exact visible *and hidden* world and original Reset checkpoint (not the recent action display). **Open combat snapshot…** loads directly without Scenario Editor or new combat start. The scenario and seed picker sync to saved metadata. Invalid/incompatible snapshot files leave the current fight and reset state untouched. Reset restores the saved session's original started state (for DPending, the original suspended choice). Save initial scenario continues to export only the recipe, not progress; disabled for DPending. The recent action list is cleared on open; debug draw-order toggle remains a UI setting. See [CombatSnapshots.md](CombatSnapshots.md).

### 7.2b smoke checklist
1. Load a custom scenario, play several cards and End turn. Save initial scenario and combat snapshot under distinct names. Note HP, resources, hand, zones and legal actions; optionally reveal debug draw order. Take more actions, open the combat snapshot; check every noted value and action. Repeat those same actions; compare their outcomes. Reset: original opening returns, not the saved mid-combat state.
2. Load DPending (seed 50), save combat snapshot without answering the pending choice. Select a card; note resulting hand, exhaust, Play and energy. Reopen; the exact same legal selection and queued effects should be displayed. Repeat selection; identical result. Reset returns the initial suspended choice. Save initial scenario stays disabled, but combat snapshot available.
3. Save a custom scenario with a random attack/generation card or reshuffle. Open and repeat the same action(s); verify random targets/generated cards/draw order match. Open a terminal victory/defeat snapshot; no actions available, Reset works.
4. Cancel Open/Save dialogs and attempt to open a .scenario.json as a snapshot or a corrupted/incompatible copy of a snapshot; current state remains intact. Confirm custom recipe metadata still editable/exportable after a valid load.
5. User confirmed 562/562 and successful GUI checks. No benchmark sweep required because no normal simulation/search method is changed.


## 7.3a — action analysis
Open **Analyze actions…** to show the modeless analysis window. Choose a policy, total iteration cap, time limit (0 = no time cap; still iteration/action bounded), rollout weight, independent search seed; PIMC also chooses world count. Click Analyze actions. See legal root actions with visits, mean terminal fitness, sampled-world counts (PIMC only), recommended action and aggregate counters/stop reason. Apply recommendation explicitly commits one original legal action through the same session path as manual play; no action is taken automatically. Change settings to invalidate previous results. Manual action/load/reset during a running search cooperatively cancels and invalidates it, including identical reset states. Cancel search discards any result. Close window cancels. See [InteractiveSearch.md](InteractiveSearch.md) for mode semantics, restrictions and fallback.

### 7.3a smoke checklist
1. Open Starter seed 50, open analysis, run default restricted ISMCTS Visits. Verify root rows match main legal actions (including target IDs), visits/fraction of budget and mean fitness appear, one recommendation marked. No HP/energy/hand change until Apply recommendation; then normal action history/turn/piles update and old recommendation clears.
2. On D (seed50), compare ISMCTS Visits/Mean and PIMC Visits/WorldMean with 6000 iterations, 15 worlds and time 0 (bounded by iterations/actions), weight16. Try a tiny budget (e.g. 15 total iterations with 15 worlds) for strict PIMC WorldMean: expect explicit no recommendation if any root/world coverage is missing. Enable optional Visits fallback and reanalyze; only if every action sampled may a fallback appear, explicitly marked. Do not treat incomparable means as equal-coverage. Try both privileged modes; warning must remain visible.
3. DPending seed50: Analyze restricted and apply a selected exhaust choice; verify exact ID and continuation. Try a nested selection during Cascade on a custom deck; restricted unsupported case should report an error rather than switch policies or mutate the world.
4. Start large bounded search (e.g. 100000 iterations, time 0), Cancel; verify responsive main UI and no applicable recommendation after cancellation. Repeat, manually End turn or Reset/load snapshot while running; verify cancellation/stale result discard even if loaded world is identical. Reanalyze after worker ends. Close/reopen analysis during search; terminal fights cannot start analysis.
5. Check scenario editor picker/deck, hand and action labels for Expect A Fight. JSON retains ExpectAFight identifier. Invalid inputs should not change fight. User confirmed 615/615 tests and successful manual smoke. No benchmark sweep required.

## 7.3b — automatic play
In **Analyze actions…**, choose the strategy and per-decision limits as before. Under Automatic play choose **One action**, **Next turn**, or **Combat end**. Set real-action cap, whole-run time cap and optional pause between actions; click **Start automatic play**. The mode default is One action so starting the automation cannot silently commit a full fight. Current combat updates after every actual action, including pending selections, and the last executed action's root-analysis table is historical, not applicable again. Progress shows real actions, searches started, completed samples, simulated actions, elapsed time, applied Visits fallbacks and stop reason. Use **Stop / Cancel** at any time. Manual play/reset/load during a run cancels it, keeping earlier committed decisions. See [AutomaticPlay.md](AutomaticPlay.md).

### 7.3b smoke checklist
1. Starter (seed 50), default ISMCTS Visits and One action: Start automatic play. Verify exactly one real action appears in recent actions, and resources/hand reflect it (or a turn/terminal change if that action dictates it). Old recommendation cannot be applied again. Manual Analyze and Apply still work.
2. Reset Starter, Next turn: verify the loop stops as soon as the actual turn changes or combat ends. Then Combat end with 6000 iterations, weight16, 1000ms search cap, 200 real actions, total 60000ms; verify no action after terminal state. Repeat D or a custom scenario; watch actions, pending choices, aggregate counters. No claim that every fight can be won.
3. DPending seed50, One action: a legal actual selection resolves Burning Pact, only one new history row. Continue Next turn or Combat end; selection and card play count independently. Try unsupported nested Cascade with restricted mode; explicit DecisionUnavailable stop, no privileged switch.
4. Combat end, Max real actions=1; check count stops at one even if fight ongoing. Set total limit very low (e.g. 1ms) and a large search budget; expect TimeLimit or earlier explicit stop, no late action. Re-run with total time 0 and a nonzero action cap. Test step delay=0 and 1000ms.
5. Start Combat end with a large search budget; click Stop / Cancel during search and between actions. Verify no late commit. Repeat with manual End turn, Reset, open snapshot/load scenario and close analysis window; previously committed actions remain except when intentionally replacing/resetting combat. Reopen and search from the live state.
6. Strict WorldMean with very small per-world budget: if root/world coverage incomplete, NoRecommendation and no guessed action. Explicitly enable Visits fallback and observe only if all actions sampled; applied fallback counter and labels remain explicit. Privileged modes keep warning. Invalid limits should not mutate combat.
7. Report full test result (666 expected), manual smoke findings, and approximate responsiveness. No new benchmark sweep requested.
