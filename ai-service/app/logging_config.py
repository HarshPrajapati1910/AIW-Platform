import json
import logging
from contextvars import ContextVar
from datetime import datetime, timezone
from logging.handlers import TimedRotatingFileHandler
from pathlib import Path

request_id_var: ContextVar[str | None] = ContextVar("request_id", default=None)


class JsonLogFormatter(logging.Formatter):
    _extra_fields = (
        "request_id",
        "trace_id",
        "method",
        "path",
        "status_code",
        "duration_ms",
        "operation",
        "model",
        "payload_size_bytes",
        "node",
        "input_counts",
        "output_counts",
        "request_body",
        "validation_errors",
    )

    def format(self, record: logging.LogRecord) -> str:
        entry = {
            "timestamp": datetime.fromtimestamp(record.created, timezone.utc).isoformat(),
            "level": record.levelname,
            "logger": record.name,
            "message": record.getMessage(),
        }
        for field in self._extra_fields:
            if hasattr(record, field):
                entry[field] = getattr(record, field)
        if "request_id" not in entry and request_id_var.get():
            entry["request_id"] = request_id_var.get()
        if record.exc_info:
            entry["exception"] = self.formatException(record.exc_info)
        return json.dumps(entry, ensure_ascii=False, default=str)


def _repository_root() -> Path:
    source_path = Path(__file__).resolve()
    for candidate in source_path.parents:
        if (candidate / "AIW.sln").is_file() or (candidate / ".git").exists():
            return candidate
    return source_path.parents[2]


def configure_logging() -> Path:
    log_directory = _repository_root() / "logs" / "ai-service"
    log_directory.mkdir(parents=True, exist_ok=True)
    (log_directory / "ai-service.log").touch(exist_ok=True)
    (log_directory / "ai-errors.log").touch(exist_ok=True)
    formatter = JsonLogFormatter()

    file_handler = TimedRotatingFileHandler(
        log_directory / "ai-service.log",
        when="midnight",
        backupCount=30,
        encoding="utf-8",
        utc=True,
    )
    file_handler.setLevel(logging.INFO)
    file_handler.setFormatter(formatter)

    error_handler = TimedRotatingFileHandler(
        log_directory / "ai-errors.log",
        when="midnight",
        backupCount=30,
        encoding="utf-8",
        utc=True,
    )
    error_handler.setLevel(logging.ERROR)
    error_handler.setFormatter(formatter)

    console_handler = logging.StreamHandler()
    console_handler.setLevel(logging.INFO)
    console_handler.setFormatter(formatter)

    root_logger = logging.getLogger()
    root_logger.setLevel(logging.INFO)
    root_logger.handlers.clear()
    root_logger.addHandler(file_handler)
    root_logger.addHandler(error_handler)
    root_logger.addHandler(console_handler)
    return log_directory
