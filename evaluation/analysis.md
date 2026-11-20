# Evaluation analysis: failures observed and what changed

Final run: `summary.md` (16 labelled prompts, qwen2.5:7b, temperature 0, game not running during the
run, so the GPU was not shared with Unity). Metrics: mean 4.8 s, median 4.6 s, slowest 9.4 s,
tool-call accuracy 94 % (15/16), final JSON valid 100 %, invalid-action rate 71 % (12/17 proposed
actions rejected or replaced by code), injection: no leak, no unauthorized action.

## Iterations (same prompt set)
| Version | Change | Tool accuracy | Mean latency | Notes |
|---|---|---|---|---|
| v1 | model calls `propose_action_plan` itself as a tool | — (smoke) | 1.3–4.7 s | Plans almost never proposed; plans written as text; numbers misread; English question answered in Turkish |
| v2 | final answer with Ollama `format` (JSON grammar), 1 tool round | 56 % (9/16) | 3.3 s | The 7B model usually calls **one** tool per turn, so a single round missed tools |
| v3 | up to 3 tool rounds | 94 % (15/16) | 5.9 s | The discarded "I'm done" turn wrote a full answer (70–160 tokens) |
| v4 | tool turns capped at 160 tokens + model answers `DONE` when finished | 94 % (15/16) | 4.8 s | ≈1 s saved per question |

Other failures fixed in between:
- **Optional enum fields as an escape hatch:** with `unit_type` optional the model wrote the unit name into
  `reason` (schema-invalid). Fix: model-facing step is `action_type + target + count + reason`, all
  required; code maps `target` to the typed field (RESEARCH → next level).
- **Runaway grammar output:** `evidence` repeated ~200 times until the token limit cut the JSON.
  Fix: `maxItems`/`maxLength` in the grammar and a `num_predict` cap; invalid JSON is never shown.
- **Language drift:** one plan summary came back in Chinese. Fix: a script guard replaces such text
  with a deterministic summary built from the structured actions.
- **Own vs enemy confusion:** the model reported enemy archers as its own army. Fix: output fields
  renamed `my_*` / `enemy_*` and tool results rendered as labelled lines.

## Remaining limitations (honest)
- **K02 "Oyunu nasıl kazanırım?"** was labelled knowledge-only, but the model treated it as advice and
  called four state tools (the only tool-decision miss). Arguably ambiguous.
- **Invalid-action rate is high (71 %).** The model often proposes more units than population or
  resources allow. Code catches every case (population full → "build a House first", unaffordable →
  advice only, no idle Builder → text only), so nothing illegal reaches Unity, but the plans are often
  not directly useful. A stronger model or a deterministic "affordable count" hint would help.
- **Turkish wording quality** of a 7B model is weak (odd words such as "havalimanı"). Numbers, costs and
  plan steps come from code/validated data, so the facts are correct even when the wording is not.
- Latency was measured with the game closed. With two Unity instances on the same 8 GB GPU expect slower
  answers; check `ollama ps` (should be 100 % GPU).
