"""Runtime settings, read once from environment variables (see .env.example)."""
from __future__ import annotations

import os
from dataclasses import dataclass, field
from pathlib import Path

PACKAGE_ROOT = Path(__file__).resolve().parent.parent  # ai/commander
REPO_ROOT = PACKAGE_ROOT.parent.parent


def _default_key_file() -> Path:
    base = os.environ.get("LOCALAPPDATA") or str(Path.home())
    return Path(base) / "AgeOfEmpires" / "commander.key"


@dataclass(frozen=True)
class Settings:
    host: str = "127.0.0.1"
    port: int = 8770
    key_file: Path = field(default_factory=_default_key_file)
    ollama_url: str = "http://127.0.0.1:11434"
    ollama_model: str = "qwen2.5:7b"
    ollama_num_ctx: int = 4096
    ollama_keep_alive: str = "30m"
    llm_timeout_s: float = 20.0
    request_deadline_s: float = 27.0  # Unity waits 30 s
    max_agent_steps: int = 5
    max_tool_rounds: int = 3
    session_ttl_s: float = 90.0
    stale_after_s: float = 20.0
    max_queue: int = 4
    catalog_path: Path = PACKAGE_ROOT / "data" / "game_catalog.json"
    knowledge_dir: Path = PACKAGE_ROOT / "knowledge"
    index_path: Path = PACKAGE_ROOT / "index" / "knowledge.sqlite"
    log_dir: Path = PACKAGE_ROOT / "logs"

    @staticmethod
    def from_env() -> "Settings":
        env = os.environ
        defaults = Settings()
        return Settings(
            host=env.get("COMMANDER_HOST", defaults.host),
            port=int(env.get("COMMANDER_PORT", defaults.port)),
            key_file=Path(env["COMMANDER_KEY_FILE"]) if "COMMANDER_KEY_FILE" in env else defaults.key_file,
            ollama_url=env.get("OLLAMA_URL", defaults.ollama_url),
            ollama_model=env.get("OLLAMA_MODEL", defaults.ollama_model),
            ollama_num_ctx=int(env.get("OLLAMA_NUM_CTX", defaults.ollama_num_ctx)),
            ollama_keep_alive=env.get("OLLAMA_KEEP_ALIVE", defaults.ollama_keep_alive),
            max_agent_steps=int(env.get("COMMANDER_MAX_AGENT_STEPS", defaults.max_agent_steps)),
            log_dir=Path(env["COMMANDER_LOG_DIR"]) if "COMMANDER_LOG_DIR" in env else defaults.log_dir,
        )
