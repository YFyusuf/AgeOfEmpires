"""Request scheduling for a single local GPU: one question at a time, bounded queue.

The ordering rule is a replaceable strategy (`QueuePolicy`); the default is first-come-first-served.
A player may have only one question in flight.
"""
from __future__ import annotations

import asyncio
from typing import Awaitable, Callable, Protocol, TypeVar

T = TypeVar("T")


class SchedulerBusy(Exception):
    def __init__(self, code: str):
        super().__init__(code)
        self.code = code


class QueuePolicy(Protocol):
    def select(self, waiting: list[tuple[str, asyncio.Future]]) -> int: ...


class FifoPolicy:
    def select(self, waiting: list[tuple[str, asyncio.Future]]) -> int:
        return 0


class RequestScheduler:
    def __init__(self, max_waiting: int, policy: QueuePolicy | None = None):
        self._max_waiting = max_waiting
        self._policy = policy or FifoPolicy()
        self._waiting: list[tuple[str, asyncio.Future]] = []
        self._players: set[str] = set()
        self._running = False

    async def run(self, player_key: str, job: Callable[[], Awaitable[T]]) -> T:
        if player_key in self._players:
            raise SchedulerBusy("PLAYER_BUSY")
        if len(self._waiting) >= self._max_waiting:
            raise SchedulerBusy("QUEUE_FULL")
        ticket = asyncio.get_running_loop().create_future()
        self._waiting.append((player_key, ticket))
        self._players.add(player_key)
        try:
            self._dispatch()
            await ticket
            return await job()
        finally:
            self._players.discard(player_key)
            if ticket.done() and not ticket.cancelled():  # this request held the running slot
                self._running = False
            else:
                self._waiting = [(k, t) for k, t in self._waiting if t is not ticket]
            self._dispatch()

    def _dispatch(self) -> None:
        if self._running or not self._waiting:
            return
        _, ticket = self._waiting.pop(self._policy.select(self._waiting))
        self._running = True
        ticket.set_result(None)
