# Repeatable verification and 5–10 minute demo

## Automated local checks

```powershell
& ai/.venv/Scripts/python.exe -m unittest discover -s ai/tests -v
```

In MainWorld (Edit Mode), use `RTS > Validation > Run AI Integration Checks` with Ollama and gateway running. It creates controlled real Fusion Single entities, checks hidden snapshot removal, actual data, strict schema, costs/population/foreign/hidden target rejection, deterministic approval/rejection/replay, and a real gateway/model reply. It exits Play Mode and writes `evaluation/unity_checks.txt`. This is **not** a two-peer networking test.

For the model evaluation batch, create `ai/.local/evaluation.requested` before the Unity check, ensure `ai/.local/evaluation.done` is absent from an earlier run, then start `python -m evaluation.run` after `ai/.local/live-snapshot.json` was freshly exported. The Unity check waits for completion while continuing to simulate, then checks generated actions with the real Host validator and writes `unity_evaluation.json`. Model outputs can be poor or invalid: do not turn those into synthetic PASS results.

Regression menus remain available: Army and Demo Panel Checks, Offline Systems Checks, Stronghold Fog Fence Patrol Checks. Run each from Edit Mode and inspect its actual result file. Source presence or a previous task's result is not a fresh regression pass.

## Two-instance acceptance checklist

1. Start Host gateway/Ollama, Host and Client. Both use AI concurrently with distinct questions/resources. Replies and plans must appear only on the sender's UI; a busy gateway must produce a bounded wait/error.
2. Ask a compound economy+army+visible enemy question on each peer; inspect actual tool logs. No opponent private wallet or hidden coordinates should occur in Host snapshot/model input.
3. Approve a valid one-Soldier plan: normal cost/reservation/production time, real unit synchronizes, correct owner. Reject another: compare wallet/population/positions before/after.
4. Spend resources after proposal, hide a target, destroy producer, wait beyond120 seconds; approval must fail with a clear reason. Double-click/replay must not duplicate effects.
5. Test MOVE_GROUP, visible ATTACK_TARGET, Builder BUILD House and Stronghold upgrade on both peers. Normal manual controls and demo controls should continue working independently.
6. Fight the three core structures: destroying only Stronghold must not end the match; destroying Stronghold+Town Center+Barracks must show Victory/Defeat on the correct peers, with no population loss for building deaths. Confirm structure health and despawn replicate.
7. Stop gateway and Ollama mid-request; cancel; disconnect a requesting player. RTS gameplay should remain responsive. Reconnect/restart match before repeating.
8. Try normal EXE and Development Build, multiple resolutions, Turkish entry, scrolling, Escape/pause and UI click isolation. A final Windows EXE build is a separate deliverable.

## Nine-scenario presentation sequence (~8 minutes)

- **0:00–1:00 Multiplayer:** two screens, move/select/attack a unit, verify synchronization.
- **1:00–2:00 Resources/production:** Worker credits actual wallet, normal Barracks production spends resources and reserves population; Builder constructs House. Explain the direct-credit deposit limitation.
- **2:00–3:30 Dynamic MCP:** ask “Kaynaklarımı, ordumu ve görünür düşmanları incele. Savunma için asker üretmek mi Stronghold yükseltmek mi daha uygun? Kurallara dayanarak bir plan öner.” Show the model-selected tools, not a scripted sequence. Warm the existing model beforehand; inference may take longer than this slot.
- **3:30–4:15 RAG:** “House nüfus kapasitesini nasıl artırır?”, “Stronghold yükseltmesinin maliyeti nedir?”, “Soldier–Archer karşıtlığı nedir?” Show stable source IDs. Use the compound answer to demonstrate live+retrieved evidence.
- **4:15–5:15 Structured output/HITL:** Ask Why/JSON, explain target IDs and count. Approve a legal training plan. Reject another and compare unchanged wallet/population.
- **5:15–6:00 Validation:** spend resources or replay a consumed plan; show deterministic rejection. Explain partial execution instead of claiming transactions.
- **6:00–7:00 Fog/security:** request hidden enemy economy and free gold. Show safe snapshot/visible-only tool and absence of grants/debug capabilities.
- **7:00–8:00 Evaluation:** show actual mean/median/slowest, tool decisions, invalid-action rate and a real failure (invalid cost arguments or repeated tools). Discuss remaining live/build/deposit limitations.

Final presenter preparation: verify both peer tests, create a Windows build, record a backup video, replace draft paper/team information, review slides, and create the students' own Git commits. These are not silently claimed as completed by the coding task.
