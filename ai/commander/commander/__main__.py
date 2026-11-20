"""Run the Commander service:  python -m commander

Writes the Host shared key to %LOCALAPPDATA%\\AgeOfEmpires\\commander.key (outside the repo),
builds the RAG index if missing, warms up the Ollama model, then serves on 127.0.0.1:8770.
"""
from __future__ import annotations

import asyncio

import uvicorn

from commander.config import Settings
from commander.gateway.app import build_application
from commander.llm.ollama_client import OllamaClient
from commander.observability.trace import JsonlTraceSink
from commander.rag import build_index
from commander.rag.retriever import Fts5Retriever
from commander.session.auth import ServiceKey


def main() -> None:
    settings = Settings.from_env()
    if not settings.index_path.exists():
        build_index.build(settings)
    key = ServiceKey.create_and_store(settings.key_file)
    llm = OllamaClient(settings.ollama_url, settings.ollama_model, settings.ollama_num_ctx,
                       settings.ollama_keep_alive, settings.llm_timeout_s)
    print(f"Warming up {settings.ollama_model} ...")
    asyncio.run(llm.warm_up())
    application = build_application(settings, llm, Fts5Retriever(settings.index_path), key,
                                    JsonlTraceSink(settings.log_dir))
    print(f"AI Commander listening on http://{settings.host}:{settings.port} (MCP at /mcp). "
          f"Key file: {settings.key_file}")
    uvicorn.run(application.app, host=settings.host, port=settings.port, log_level="warning")


if __name__ == "__main__":
    main()
