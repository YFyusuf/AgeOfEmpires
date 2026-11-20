# Manual Unity checks

Everything below was written and compile-checked with `dotnet` (`tools/compile_check.ps1`), but **Unity was
open during the autonomous run, so nothing was play-tested in the Editor.** Prefabs/scene were edited as
YAML. Please check these in Unity. If the Editor shows "scene/prefab changed on disk", reload; do **not**
save an older in-memory version of `MainWorld.unity` over the file (it would drop the Gold/Food wiring).

## 0. Import
- [ ] Unity reimports without compile errors (Console clear). New folders: `Assets/Scripts/AI`.
- [ ] No "missing script" warnings on `NetworkPlayerEconomy`, `NetworkStronghold/TownCenter/Barracks/House`,
      `NetworkGoldResource`, `NetworkFoodResource`.
- [ ] Fusion: no "prefab not baked / not registered" errors. If any: select
      `Assets/Photon/Fusion/Resources/NetworkProjectConfig.fusion` → Reimport (or Fusion → Rebuild Prefab Table).
- [ ] `NetworkPlayerEconomy` prefab has `NetworkMatchOutcome` and `AiCommanderBridge`; its NetworkObject
      lists 3 NetworkedBehaviours.

## 1. Two-instance basics (regression)
- [ ] Host (F9) + Join (F10): both bases, 7 units each, population 7/10.
- [ ] Move, formation, attack, gather, House build, production, Stronghold upgrade still work on both sides.
- [ ] Right-clicking your **own** building with units selected moves them (no attack).

## 2. P1/P2 unit changes
- [ ] HP: Worker 60, Builder 70, Soldier 140, Archer 80 (health bars). Speeds: Soldier visibly slower than Archer.
- [ ] **Archer health bar:** let an Archer be auto-attacked by a Soldier — the bar must go down and the Archer
      must die at 0 (the duplicate `UnitHealth` was removed). Worker bar also works.
- [ ] Soldier hitting an Archer deals 25 damage (Console: "kılıçla saldırdı! Hasar: 25"), 20 vs others.

## 3. P3/P4 economy
- [ ] Map has golden rocks (Gold) and reddish trees (Food); Workers gather them; HUD Gold/Food increase.
- [ ] Production panel shows Archer cost "75 Gold"; training an Archer spends Gold.
- [ ] Stronghold 1→2: population capacity +5 (HUD "Toplam Nüfus"), 2→3: +5 again.
- [ ] Completed House still gives +5.

## 4. P5/P6 buildings and match end
- [ ] Select Soldiers/Archers → right-click an **enemy** building: units walk to its edge and attack;
      a health bar appears above the building and decreases on both instances.
- [ ] Archers shoot buildings from range (10); Soldiers hit from the wall.
- [ ] Destroying an enemy House reduces that player's capacity by 5.
- [ ] Destroy enemy Stronghold + Town Center + Barracks → that player sees **YENİLGİ**, the other **ZAFER**.
- [ ] Idle units do **not** auto-attack buildings (only on order) — by design.

## 5. AI commander (service running: `ai\commander\start_commander.bat`)
- [ ] F1 / "AI KOMUTAN (F1)" toggles the panel; typing in it does not trigger hotkeys (B, WASD).
- [ ] Host asks "Kaç askerim var?" → short answer, tool line shows one tool, **no buttons**.
- [ ] **Client** asks the same → works through the Host (answer arrives on the Client only).
- [ ] "Nasıl gelişmeliyim? Plan öner." → plan card with cost/confidence/evidence; [Neden?] toggles details.
- [ ] Approve → units queued / Stronghold upgraded / House started near Stronghold by an idle Builder.
- [ ] Reject → "Plan reddedildi; oyun durumu değişmedi", resources unchanged.
- [ ] Stale plan: get a plan, spend the resources (DEMO panel or manual training), then approve →
      "GameActionValidator reddetti: …", nothing executed.
- [ ] After a decision both buttons are disabled; the Host would also reject a second decision for the same
      plan id ("Plan not found or already decided") — single use.
- [ ] Service stopped → panel shows "AI servisine ulaşılamadı…" (no freeze). If Unity refuses plain HTTP to
      127.0.0.1, set Player Settings → *Allow downloads over HTTP* → *Always allowed*.
- [ ] Long Turkish answer arrives complete on the Client (RPC chunking).
- [ ] `ai/commander/logs/` gets `requests/tools/plans/decisions.jsonl` records during play.
- [ ] With both instances running, `ollama ps` shows the model on GPU; note the answer times.

## 6. Editor menu
- [ ] Tools → AI Commander → Export Game Catalog prints "AI catalog exported".
