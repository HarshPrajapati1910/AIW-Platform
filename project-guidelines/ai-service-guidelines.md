# AI-Service Architecture & Microservice Guidelines

This document provides complete technical guidelines, schema specifications, prompt engineering patterns, and operational procedures for the **AIW-Platform** AI microservice.

---

## 1. Technical Overview

The AI service is an asynchronous, high-throughput microservice built with **Python 3.10+** and **FastAPI**. It interfaces with a local or self-hosted **Ollama** large language model instance running the `qwen2.5:3b` model to perform zero-shot structured information extraction on documents without data ever leaving the corporate boundary.

### Key Architectural Characteristics:
- **Local-First Privacy**: Document contents are sent exclusively to local or virtual private network (VPN) endpoints.
- **Strict Structured JSON Output**: Employs Ollama's native JSON schema enforcement (`"format": "json"`) alongside rigorous system prompts to eliminate hallucinated preambles or markdown wrappers.
- **Pydantic v2 Schema Enforcement**: Both ingress and egress payloads undergo strict validation.
- **Comprehensive Health Probing**: Health checks verify both physical network connectivity to the Ollama daemon and the presence of the configured model weights.
- **Resilient Error Categorization**: Differentiates between daemon downtime (503), model inference timeouts (504), LLM JSON parse errors (500), and upstream errors (502).

---

## 2. Directory Structure

```plaintext
ai-service/
├── requirement.txt                       # Dependencies (FastAPI, Uvicorn, Pydantic, HTTPX)
├── venv/                                 # Python virtual environment (ignored in git)
└── app/
    ├── __init__.py
    ├── config.py                         # Pydantic Settings & environment variables
    ├── schemas.py                        # Ingress/egress Pydantic models
    ├── main.py                           # FastAPI route handlers & OpenAPI setup
    └── services/
        ├── __init__.py
        └── ollama_service.py             # HTTP client & structured JSON inference runner
```

---

## 3. Configuration & Environment Variables

**File**: [`app/config.py`](file:///f:/AI%20Agent%20Projects/AIW-Platform/ai-service/app/config.py)

Settings are managed via `pydantic_settings.BaseSettings` with the `AIW_` environment variable prefix:

```python
from pydantic_settings import BaseSettings

class Settings(BaseSettings):
    app_name: str = "AIW AI Service"
    ollama_base_url: str = "http://localhost:11434"
    model_name: str = "qwen2.5:3b"
    request_timeout_seconds: float = 180.0

    class Config:
        env_prefix = "AIW_"

settings = Settings()
```

### Environment Variable Overrides:
| Variable | Default Value | Description |
| :--- | :--- | :--- |
| `AIW_APP_NAME` | `"AIW AI Service"` | Application title displayed in Swagger docs |
| `AIW_OLLAMA_BASE_URL` | `"http://localhost:11434"` | HTTP endpoint where the Ollama daemon listens |
| `AIW_MODEL_NAME` | `"qwen2.5:3b"` | Target model tag (e.g., `qwen2.5:3b`, `llama3.2:3b`, `mistral:7b`) |
| `AIW_REQUEST_TIMEOUT_SECONDS` | `180.0` | Maximum inference duration before raising HTTP 504 |

---

## 4. API Endpoints & Contracts

### 4.1 System Health Probing
- **Endpoint**: `GET /health`
- **Tags**: `["System"]`
- **Response Model**: `HealthResponse`

#### Response Body Example:
```json
{
  "status": "HEALTHY",
  "ollama_connected": true,
  "model_available": true
}
```
*If Ollama is unreachable or the model is not pulled, `status` returns `"DEGRADED"`.*

---

### 4.2 Document Analysis Engine
- **Endpoint**: `POST /v1/analyze`
- **Tags**: `["Analysis"]`
- **Status Code**: `200 OK`
- **Request Model**: `AnalysisRequest`
- **Response Model**: `AnalysisResponse`

#### Request Body (`AnalysisRequest`):
```json
{
  "document_id": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d",
  "content": "Project Plan: Implement dual-stage caching to reduce database load. Harsh will configure Redis by Friday. Blocker: production network access has not been granted yet.",
  "operation": "ANALYZE_DOCUMENT"
}
```

#### Response Body (`AnalysisResponse`):
```json
{
  "document_id": "9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d",
  "model_used": "qwen2.5:3b",
  "summary": "The project plan focuses on implementing dual-stage caching to optimize database queries. Operational blockers include delayed production network permissions.",
  "keyPoints": [
    "Redis caching is designated as the primary mitigation strategy.",
    "Harsh is assigned to the configuration deadline on Friday."
  ],
  "candidate_tasks": [
    {
      "title": "Configure Redis caching cluster",
      "context": "Assigned to Harsh with Friday deadline"
    }
  ],
  "candidate_decisions": [
    {
      "decision": "Adopt dual-stage caching architecture",
      "context": "Selected to minimize database query load"
    }
  ],
  "candidate_issues": [
    {
      "issue": "Production network access has not been granted",
      "severity": "High"
    }
  ]
}
```

---

## 5. Pydantic Domain Schemas

**File**: [`app/schemas.py`](file:///f:/AI%20Agent%20Projects/AIW-Platform/ai-service/app/schemas.py)

```python
from typing import List
from uuid import UUID
from pydantic import BaseModel, Field

class CandidateTask(BaseModel):
    title: str = Field(description="Short, actionable task title")
    context: str = Field(description="Brief explanation of why this task is needed from the text")

class CandidateDecision(BaseModel):
    decision: str = Field(description="Clear statement of the decision made")
    context: str = Field(description="Context or rationale mentioned in the document")

class CandidateIssue(BaseModel):
    issue: str = Field(description="Description of the issue, blocker, or risk")
    severity: str = Field(description="Low, Medium, or High based on document severity")

class AnalysisRequest(BaseModel):
    document_id: UUID
    content: str = Field(min_length=10, description="Raw extracted document text")
    operation: str = Field(default="ANALYZE_DOCUMENT")

class AnalysisResponse(BaseModel):
    document_id: UUID
    model_used: str
    summary: str
    key_points: List[str]
    candidate_tasks: List[CandidateTask]
    candidate_decisions: List[CandidateDecision]
    candidate_issues: List[CandidateIssue]

class HealthResponse(BaseModel):
    status: str
    ollama_connected: bool
    model_available: bool
```

---

## 6. Prompt Engineering & Inference Architecture

**File**: [`app/services/ollama_service.py`](file:///f:/AI%20Agent%20Projects/AIW-Platform/ai-service/app/services/ollama_service.py)

### 6.1 The Structured Extraction Prompt
To prevent non-deterministic preamble tokens (e.g., *"Sure! Here is the JSON..."*) and markdown backticks, the service employs a strictly framed zero-shot prompt:

```plaintext
You are an expert AI document analyst.
Analyze the following document content and extract structured insights.

CRITICAL INSTRUCTIONS:
- You must respond with valid JSON matching the exact schema below.
- Do NOT output preamble, markdown formatting, or triple backticks.
- Be grounded strictly in the provided text.

Required JSON format:
{
  "summary": "2-3 concise summary sentences",
  "key_points": ["point 1", "point 2"],
  "candidate_tasks": [{"title": "task title", "context": "source context"}],
  "candidate_decisions": [{"decision": "decision text", "context": "context"}],
  "candidate_issues": [{"issue": "risk or issue", "severity": "Low|Medium|High"}]
}

DOCUMENT CONTENT:
"""
{document_content}
"""
```

### 6.2 Inference Payload Options
- **Format Constraint**: `"format": "json"` forces the Ollama runtime to constrain token sampling to valid JSON characters.
- **Low Temperature**: `temperature: 0.2` ensures deterministic, grounded factual extraction rather than creative generation.
- **Stream Disabled**: `"stream": false` awaits the full response body for complete JSON deserialization.

### 6.3 Resilience & Exception Mapping Table

| Caught Exception | HTTP Code | Returned Detail Message |
| :--- | :--- | :--- |
| `httpx.ConnectError` | `503 Service Unavailable` | `"Cannot connect to Ollama at {url}. Make sure 'ollama serve' is running."` |
| `httpx.TimeoutException` | `504 Gateway Timeout` | `"AI model inference timed out after {seconds} seconds."` |
| `response.status_code != 200` | `502 Bad Gateway` | `"Ollama returned error status {code}: {text}"` |
| `json.JSONDecodeError` | `500 Internal Server Error`| `"LLM produced malformed non-JSON output: {error}"` |

---

## 7. Operational & Deployment Guide

### 7.1 Local Virtualenv Setup
```bash
# Navigate to the ai-service directory
cd ai-service

# Create and activate virtual environment
# Windows (PowerShell):
python -m venv venv
.\venv\Scripts\Activate.ps1

# Linux / macOS:
python3 -m venv venv
source venv/bin/activate

# Install required dependencies
pip install --upgrade pip
pip install -r requirement.txt
```

### 7.2 Pulling the Ollama Model
Ensure the Ollama daemon is running and pull `qwen2.5:3b` (approx. $1.9\text{ GB}$ download):
```bash
ollama serve
ollama pull qwen2.5:3b
```

Verify model presence:
```bash
ollama list
```

### 7.3 Starting the Development Server
```bash
uvicorn app.main:app --host 0.0.0.0 --port 8000 --reload
```
- Interactive Swagger UI: `http://localhost:8000/docs`
- ReDoc Documentation: `http://localhost:8000/redoc`

### 7.4 Production Deployment Recommendations
- **Multi-Worker Execution**: For production environments, run Uvicorn with multiple workers or through Gunicorn:
  ```bash
  uvicorn app.main:app --host 0.0.0.0 --port 8000 --workers 4
  ```
- **GPU Acceleration**: Ensure Ollama is configured with CUDA/ROCm to offload model layers into VRAM. With `qwen2.5:3b`, inference typically consumes $\sim 2.5\text{ GB}$ VRAM and executes in $1.5 - 3.5\text{ seconds}$ on modern GPUs.
- **Dockerization**: A lightweight Dockerfile based on `python:3.11-slim` can package the service, connecting to Ollama via `AIW_OLLAMA_BASE_URL=http://host.docker.internal:11434`.
