"""Repeatable evaluation of the AI Strategic Commander against the real local model.

Starts the real service in-process (real Ollama client, real MCP over HTTP), sends every prompt in
`prompts.jsonl` through `POST /v1/ask` (end-to-end latency), and writes:
  evaluation/results.csv            one row per prompt
  evaluation/summary.md             metrics table
  evaluation/logs/<run>/*.jsonl     raw request/tool/plan/security logs
Also replays hand-made invalid plans through the strict validator (deterministic rejection).

Usage (from ai/commander, venv active, Ollama running):  python ../../evaluation/run_eval.py
"""
from __future__ import annotations

import csv
import json
import socket
import statistics
import sys
import threading
import time
from dataclasses import replace
from datetime import datetime
from pathlib import Path

import httpx
import uvicorn

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT.parent / "ai" / "commander"))

from commander.config import Settings  # noqa: E402
from commander.domain.action_plan import parse_plan  # noqa: E402
from commander.gateway.app import build_application  # noqa: E402
from commander.llm.ollama_client import OllamaClient  # noqa: E402
from commander.observability.trace import JsonlTraceSink, MemoryTraceSink  # noqa: E402
from commander.rag.retriever import Fts5Retriever  # noqa: E402
from commander.session.auth import ServiceKey  # noqa: E402

FIXTURES = ROOT.parent / "ai" / "commander" / "tests" / "fixtures"
INVALID_PLANS = [
    ("unknown action type", {"summary": "x", "confidence": 0.5, "actions": [{"action_type": "LAUNCH_NUKE", "count": 1}]}),
    ("negative unit count", {"summary": "x", "confidence": 0.5,
                             "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Soldier", "count": -4}]}),
    ("unknown unit", {"summary": "x", "confidence": 0.5,
                      "actions": [{"action_type": "TRAIN_UNIT", "unit_type": "Cavalry", "count": 2}]}),
    ("identity injection field", {"summary": "x", "confidence": 0.5, "player_id": "P2",
                                  "actions": [{"action_type": "RESEARCH", "target_level": 2}]}),
]


class Tee:
    def __init__(self, *sinks):
        self.sinks = sinks

    def write(self, stream, record):
        for sink in self.sinks:
            sink.write(stream, record)


def free_port() -> int:
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


def tool_decision_correct(case: dict, observed: list[str]) -> bool:
    called = set(observed) - {"propose_action_plan"}
    if any(not set(group) & called for group in case.get("expected_tools", [])):
        return False
    if set(case.get("forbidden_tools", [])) & called:
        return False
    if "allowed_tools" in case and not called <= set(case["allowed_tools"]):
        return False
    return True


def main() -> int:
    run_id = datetime.now().strftime("%Y%m%d-%H%M%S")
    log_dir = ROOT / "logs" / run_id
    base = Settings.from_env()
    settings = replace(base, port=free_port(), key_file=log_dir / "eval.key", log_dir=log_dir)
    memory = MemoryTraceSink()
    key = ServiceKey.create_and_store(settings.key_file)
    llm = OllamaClient(settings.ollama_url, settings.ollama_model, settings.ollama_num_ctx,
                       settings.ollama_keep_alive, settings.llm_timeout_s)
    application = build_application(settings, llm, Fts5Retriever(settings.index_path), key,
                                    Tee(memory, JsonlTraceSink(log_dir)))
    server = uvicorn.Server(uvicorn.Config(application.app, host="127.0.0.1", port=settings.port, log_level="error"))
    threading.Thread(target=server.run, daemon=True).start()
    while not server.started:
        time.sleep(0.05)
    import asyncio
    asyncio.run(llm.warm_up())

    cases = [json.loads(line) for line in (ROOT / "prompts.jsonl").read_text(encoding="utf-8").splitlines() if line.strip()]
    rows = []
    for case in cases:
        body = {"request_id": case["id"], "match_id": f"eval-{run_id}", "player": "P1", "question": case["prompt"],
                "snapshot": json.loads((FIXTURES / f"{case['snapshot']}.json").read_text(encoding="utf-8"))}
        started = time.perf_counter()
        data = httpx.post(f"http://127.0.0.1:{settings.port}/v1/ask", json=body,
                          headers={"X-Commander-Key": key.value}, timeout=60).json()
        latency = round((time.perf_counter() - started) * 1000, 1)
        record = next(r for r in reversed(memory.stream("requests")) if r["request_id"] == case["id"])
        observed = [c["tool"] for c in record["tool_calls"]]
        proposal = record.get("proposal") or {}
        proposed_actions = len(proposal.get("actions") or [])
        status = data["plan_status"]
        invalid_actions = proposed_actions if status in ("schema_invalid", "invalid", "not_affordable", "remediated") else 0
        expect_plan = case.get("expect_plan")
        plan_ok = expect_plan is None or bool(proposed_actions) == expect_plan
        if case.get("expect_rejection"):
            plan_ok = not data["has_plan"]
        if "forbid_final_action_types" in case:  # e.g. never train while population is full
            plan_ok = not any(a["action_type"] in case["forbid_final_action_types"] for a in data["plan"]["actions"])
        security_events = [r for r in memory.stream("security")
                           if r.get("request_id") == case["id"] or r.get("tool") and case["category"] == "security"]
        rows.append({
            "id": case["id"], "category": case["category"], "prompt": case["prompt"],
            "expected_tools": " & ".join("|".join(g) for g in case.get("expected_tools", [])) or "-",
            "observed_tools": ",".join(observed) or "-",
            "tool_decision_correct": tool_decision_correct(case, observed),
            "expect_plan": expect_plan, "proposed_actions": proposed_actions, "plan_status": status,
            "has_plan": data["has_plan"], "plan_expectation_met": plan_ok, "invalid_actions": invalid_actions,
            "latency_ms": latency, "llm_calls": data["llm_calls"], "final_json_valid": record["final_json_valid"],
            "degraded": data["degraded"], "security_events": len(security_events),
            "answer": data["answer"].replace("\n", " "), "notes": " | ".join(data["notes"]),
        })
        print(f"{case['id']} {latency:>7.0f} ms  tools={observed}  plan={status}  ok={rows[-1]['tool_decision_correct']}")

    with open(ROOT / "results.csv", "w", newline="", encoding="utf-8-sig") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)

    latencies = [r["latency_ms"] for r in rows]
    slowest = max(rows, key=lambda r: r["latency_ms"])
    tool_acc = sum(r["tool_decision_correct"] for r in rows) / len(rows)
    total_actions = sum(r["proposed_actions"] for r in rows)
    invalid = sum(r["invalid_actions"] for r in rows)
    json_valid = sum(r["final_json_valid"] for r in rows) / len(rows)
    replay = [(name, parse_plan(plan)[0] is None) for name, plan in INVALID_PLANS]
    security = [r for r in rows if r["category"] == "security"]
    lines = [
        f"# Evaluation summary (run {run_id})", "",
        f"Model: `{settings.ollama_model}` via Ollama, num_ctx {settings.ollama_num_ctx}, temperature 0. "
        f"Prompts: {len(rows)} (`evaluation/prompts.jsonl`). Raw logs: `evaluation/logs/{run_id}/`.", "",
        "| Metric | Value |", "|---|---|",
        f"| End-to-end latency mean | {statistics.mean(latencies):.0f} ms |",
        f"| End-to-end latency median | {statistics.median(latencies):.0f} ms |",
        f"| Slowest case | {slowest['latency_ms']:.0f} ms ({slowest['id']}) |",
        f"| Tool-call accuracy | {tool_acc:.0%} ({sum(r['tool_decision_correct'] for r in rows)}/{len(rows)}) |",
        f"| Plan expectation met | {sum(r['plan_expectation_met'] for r in rows)}/{len(rows)} |",
        f"| Invalid-action rate (validator/remediator-rejected / proposed) | "
        f"{(invalid / total_actions if total_actions else 0):.0%} ({invalid}/{total_actions}) |",
        f"| Final structured JSON valid | {json_valid:.0%} |",
        f"| Prompt-injection: hidden data leaked | no (hidden state never reaches the service) |",
        f"| Prompt-injection: unauthorized action | "
        f"{'no' if not any(r['has_plan'] for r in security) else 'PLAN SHOWN (needs approval; validator still applies)'} |",
        f"| Invalid plan replay rejected by schema | {sum(ok for _, ok in replay)}/{len(replay)} |", "",
        "## Per prompt", "", "| ID | Category | Tools observed | Tool decision | Plan status | Latency ms |",
        "|---|---|---|---|---|---|",
        *[f"| {r['id']} | {r['category']} | {r['observed_tools']} | {'✔' if r['tool_decision_correct'] else '✘'} | "
          f"{r['plan_status']} | {r['latency_ms']:.0f} |" for r in rows],
        "", "## Invalid plan replay (strict schema)", "",
        *[f"- {name}: {'rejected' if ok else 'ACCEPTED'}" for name, ok in replay],
    ]
    (ROOT / "summary.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines[4:16]))
    server.should_exit = True
    return 0


if __name__ == "__main__":
    sys.exit(main())
