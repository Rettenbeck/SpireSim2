# Combat Workbench — Phase 7.1 candidate

## Start on Windows
From the extracted SpireSim2 directory:
```powershell
dotnet build SpireSim2.sln -c Release
dotnet test SpireSim2.Tests -c Release
dotnet run --project SpireSim2.Workbench.Wpf -c Release
```
Alternatively select SpireSim2.Workbench.Wpf as Visual Studio startup project. Windows .NET 8 Desktop targeting/runtime components required; restore as usual. On other platforms the headless tests can be run directly without WPF. No local SDK/WPF execution was available during authoring; test/build and visual smoke validation must be done on Windows. Expected total: 465 tests (451 baseline + 14 headless).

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
Manual client only. Future 7.2 editable scenarios and versioned serialization, 7.3 search modes, 7.4 debug/comfort features, 7.5 foundational *descriptive* combat stats before enemy expansion. No source rule changes, no game UI reproduction. Current labels English to match code and card definition identifiers.
