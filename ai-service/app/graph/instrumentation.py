import logging
import time
from collections.abc import Awaitable, Callable
from functools import wraps
from typing import Any

logger = logging.getLogger("ai_service.langgraph")


def _state_counts(state: dict[str, Any]) -> dict[str, int]:
    counts: dict[str, int] = {}
    for key in ("stories", "tasks", "findings", "domain_scores", "active_routes"):
        value = state.get(key)
        if isinstance(value, (list, tuple, set)):
            counts[key] = len(value)
    tasks = state.get("tasks")
    if isinstance(tasks, list):
        counts["assigned_members"] = sum(
            1 for task in tasks if getattr(task, "assigned_member_id", None)
            or (isinstance(task, dict) and task.get("assigned_member_id"))
        )
    return counts


def instrument_sync_node(name: str, node: Callable[..., dict[str, Any]]) -> Callable[..., dict[str, Any]]:
    @wraps(node)
    def wrapped(state: dict[str, Any], *args: Any, **kwargs: Any) -> dict[str, Any]:
        started = time.perf_counter()
        input_counts = _state_counts(state)
        logger.info("LangGraph node started", extra={"node": name, "input_counts": input_counts})
        try:
            result = node(state, *args, **kwargs)
            output_counts = _state_counts({**state, **result})
            logger.info(
                "LangGraph node completed",
                extra={
                    "node": name,
                    "duration_ms": round((time.perf_counter() - started) * 1000, 2),
                    "input_counts": input_counts,
                    "output_counts": output_counts,
                },
            )
            return result
        except Exception:
            logger.exception(
                "LangGraph node failed",
                extra={
                    "node": name,
                    "duration_ms": round((time.perf_counter() - started) * 1000, 2),
                    "input_counts": input_counts,
                },
            )
            raise

    return wrapped


def instrument_async_node(
    name: str,
    node: Callable[..., Awaitable[dict[str, Any]]],
) -> Callable[..., Awaitable[dict[str, Any]]]:
    @wraps(node)
    async def wrapped(state: dict[str, Any], *args: Any, **kwargs: Any) -> dict[str, Any]:
        started = time.perf_counter()
        input_counts = _state_counts(state)
        logger.info("LangGraph node started", extra={"node": name, "input_counts": input_counts})
        try:
            result = await node(state, *args, **kwargs)
            output_counts = _state_counts({**state, **result})
            logger.info(
                "LangGraph node completed",
                extra={
                    "node": name,
                    "duration_ms": round((time.perf_counter() - started) * 1000, 2),
                    "input_counts": input_counts,
                    "output_counts": output_counts,
                },
            )
            return result
        except Exception:
            logger.exception(
                "LangGraph node failed",
                extra={
                    "node": name,
                    "duration_ms": round((time.perf_counter() - started) * 1000, 2),
                    "input_counts": input_counts,
                },
            )
            raise

    return wrapped
