import logging
import time
from typing import Any

logger = logging.getLogger("ai_service.model")


def invoke_model(model: Any, messages: list[Any], operation: str) -> Any:
    started = time.perf_counter()
    logger.info("LLM invocation started", extra={"operation": operation})
    try:
        result = model.invoke(messages)
    except Exception:
        logger.exception(
            "LLM invocation failed",
            extra={"operation": operation, "duration_ms": round((time.perf_counter() - started) * 1000, 2)},
        )
        raise
    logger.info(
        "LLM invocation completed",
        extra={"operation": operation, "duration_ms": round((time.perf_counter() - started) * 1000, 2)},
    )
    return result


async def ainvoke_model(model: Any, messages: list[Any], operation: str) -> Any:
    started = time.perf_counter()
    logger.info("LLM invocation started", extra={"operation": operation})
    try:
        result = await model.ainvoke(messages)
    except Exception:
        logger.exception(
            "LLM invocation failed",
            extra={"operation": operation, "duration_ms": round((time.perf_counter() - started) * 1000, 2)},
        )
        raise
    logger.info(
        "LLM invocation completed",
        extra={"operation": operation, "duration_ms": round((time.perf_counter() - started) * 1000, 2)},
    )
    return result
