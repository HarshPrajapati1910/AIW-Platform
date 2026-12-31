import logging
import uuid

from fastapi import FastAPI, Request, status
from fastapi.encoders import jsonable_encoder
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from app.logging_config import configure_logging, request_id_var

configure_logging()
logger = logging.getLogger("ai_service.http")

from app.config import settings
from app.schemas import AnalysisRequest, AnalysisResponse, HealthResponse
from app.services.ollama_service import ollama_service
from app.core.llm_factory import LLMFactory
import uvicorn
from fastapi.middleware.cors import CORSMiddleware
from app.api.routes import router as review_router
from app.api.planner_routes import router as planner_router
from time import perf_counter

app = FastAPI(
    title=settings.app_name,
    version="1.0.0",
    docs_url="/docs",
    redoc_url="/redoc"
)

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

app.include_router(review_router)
app.include_router(planner_router)


@app.middleware("http")
async def log_http_requests(request: Request, call_next):
    request_id = request.headers.get("x-request-id") or str(uuid.uuid4())
    request.state.request_id = request_id
    context_token = request_id_var.set(request_id)
    started = perf_counter()
    status_code = status.HTTP_500_INTERNAL_SERVER_ERROR
    try:
        response = await call_next(request)
        status_code = response.status_code
        response.headers["X-Request-ID"] = request_id
        return response
    except Exception:
        logger.exception(
            "Unhandled FastAPI request exception",
            extra={
                "request_id": request_id,
                "method": request.method,
                "path": request.url.path,
                "status_code": status_code,
            },
        )
        raise
    finally:
        logger.info(
            "FastAPI request completed",
            extra={
                "request_id": request_id,
                "method": request.method,
                "path": request.url.path,
                "status_code": status_code,
                "duration_ms": round((perf_counter() - started) * 1000, 2),
            },
        )
        request_id_var.reset(context_token)


@app.exception_handler(RequestValidationError)
async def request_validation_exception_handler(request: Request, exc: RequestValidationError):
    request_body = (await request.body()).decode("utf-8", errors="replace")
    validation_errors = jsonable_encoder(exc.errors())
    logger.error(
        "Request validation failed with HTTP 422",
        extra={
            "request_id": getattr(request.state, "request_id", None),
            "method": request.method,
            "path": request.url.path,
            "status_code": status.HTTP_422_UNPROCESSABLE_ENTITY,
            "request_body": request_body,
            "validation_errors": validation_errors,
        },
    )
    return JSONResponse(
        status_code=status.HTTP_422_UNPROCESSABLE_ENTITY,
        content={"detail": validation_errors},
    )


@app.get("/health", response_model=HealthResponse, tags=["System"])
async def health_check():
    health = await ollama_service.check_health()
    is_healthy = health["ollama_connected"] and health["model_available"]

    return HealthResponse(
        status="HEALTHY" if is_healthy else "DEGRADED",
        ollama_connected=health["ollama_connected"],
        model_available=health["model_available"]
    )


@app.post(
    "/v1/analyze",
    response_model=AnalysisResponse,
    status_code=status.HTTP_200_OK,
    tags=["Analysis"]
)
async def analyze_document(request: AnalysisRequest):
    return await ollama_service.analyze_document(request)