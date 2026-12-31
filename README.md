# AIW-Platform

AIW-Platform is a local-first AI workspace for document management and agentic code review. It combines an Angular 19 client, an ASP.NET Core 9 backend, a Microsoft SQL Server database, a FastAPI AI microservice, LangGraph agents, and a local Ollama model.

This repository currently contains two implemented product areas:

1. **Document workspace**: create, edit, upload, analyze, and delete PDF or text documents.
2. **Agentic review dashboard**: stream Security, Performance, and Architecture findings for an open document and persist the final review report.

The repository also includes architectural specifications for planned MVP1 workspaces, enterprise RBAC, PRD planning, repository auditing, background jobs, and blob storage. These plans are not all implemented in the current codebase.

## Architecture overview

```mermaid
flowchart LR
    A["Angular 19 SPA<br/>Port 4200"] -->|"/api/*"| B["Angular dev proxy"]
    B -->|"HTTP"| C["ASP.NET Core 9 API<br/>Port 5200"]
    C --> D["AIW.Application"]
    D --> E["AIW.Domain"]
    C --> F["AIW.Infrastructure"]
    F --> G[("Microsoft SQL Server")]
    C -->|"Typed HttpClient"| H["FastAPI AI service<br/>Port 8000"]
    H --> I["LangGraph review workflow"]
    I --> J["Ollama<br/>Port 11434"]
    H --> J
```

### Request flows

**Document CRUD and upload**

```text
Angular DocumentService
  -> Angular proxy (/api)
  -> DocumentsController
  -> DocumentService
  -> EF Core / ApplicationDbContext
  -> SQL Server
```

**Document analysis**

```text
Document editor
  -> POST /api/documents/{id}/analysis
  -> AiServiceClient
  -> POST /v1/analyze
  -> Ollama
  -> Structured analysis response
  -> Analysis drawer
```

**Streaming code review**

```text
Review dashboard
  -> GET /api/documents/{id}/review/stream
  -> AgentReviewClient
  -> POST /v1/review/stream
  -> LangGraph StateGraph
  -> Supervisor + specialist agents
  -> Synthesis agent
  -> SSE events back to Angular
  -> Persist final DocumentReviewReport
```

## Repository structure

```text
AIW-Platform/
|-- AIW.sln                         # Visual Studio solution for backend projects
|-- README.md                       # Repository and architecture guide
|-- AIW_PLATFORM_MASTER_SPECIFICATION.md
|                                   # Target architecture and enterprise feature roadmap
|-- aiw_platform_mvp1_execution_blueprint.md
|                                   # MVP1 implementation plan for dual workspaces
|-- migration-learning-EF.txt       # EF Core migration learning notes
|
|-- frontend/                       # Angular 19 single-page application
|   |-- src/app/
|   |   |-- app.config.ts           # HTTP, routing, and interceptor providers
|   |   |-- app.routes.ts           # Login and authenticated document routes
|   |   |-- core/
|   |   |   |-- guards/             # Route authentication guard
|   |   |   |-- interceptors/       # JWT bearer interceptor
|   |   |   `-- services/           # Authentication state and API session
|   |   `-- features/
|   |       |-- auth/               # Login and registration UI
|   |       |-- documents/          # List, editor, upload, analysis, and services
|   |       `-- review-dashboard/   # SSE progress, findings, scores, and patch UI
|   |-- proxy.conf.json             # /api proxy to ASP.NET Core
|   `-- package.json                # Angular and test scripts
|
|-- backend/                        # ASP.NET Core 9 Clean Architecture solution
|   `-- src/
|       |-- AIW.Api/                # HTTP host, controllers, middleware, JWT setup
|       |-- AIW.Application/        # Use cases, DTOs, service interfaces and adapters
|       |-- AIW.Domain/             # Core entities and domain behavior
|       `-- AIW.Infrastructure/     # EF Core, SQL Server, Identity, migrations
|
|-- ai-service/                     # Python FastAPI and LangGraph AI service
|   |-- requirement.txt
|   `-- app/
|       |-- main.py                 # FastAPI application entry point
|       |-- config.py               # Environment-based Ollama settings
|       |-- schemas.py              # Document analysis Pydantic schemas
|       |-- api/routes.py           # SSE review endpoint
|       |-- core/llm_factory.py     # Ollama JSON model factory
|       |-- domain/models.py        # Review, finding, score, and report models
|       |-- graph/
|       |   |-- state.py            # LangGraph shared state and reducers
|       |   |-- workflow.py         # StateGraph topology
|       |   `-- agents/             # Supervisor and specialist agents
|       `-- services/
|           `-- ollama_service.py   # Ollama document-analysis adapter
|
|-- test_agentic_workflow/          # LangGraph and end-to-end workflow tests
|   `-- sample_code/                # C# sample used for live review tests
|
|-- project-guidelines/             # Per-layer implementation conventions
|-- docs to test/                   # Sample files for manual validation
`-- other ref/                      # Setup and command reference material
```

Generated and local-only directories such as `bin/`, `obj/`, `node_modules/`, `dist/`, `.angular/`, `venv/`, and `__pycache__/` are excluded by `.gitignore` and are not source folders.

## Technology stack

| Area | Technology | Current purpose |
|---|---|---|
| Frontend | Angular 19, TypeScript, RxJS, SCSS | Standalone components, signals, routing, and HTTP/SSE UI |
| Frontend testing | Vitest through Angular scripts | Component tests |
| API | ASP.NET Core 9, C# | Authentication, document APIs, review proxy, and OpenAPI |
| Application | .NET 9 class library | Use-case services, DTOs, ports, and external AI clients |
| Domain | .NET 9 class library | `Document` and review report entities |
| Infrastructure | EF Core 9, SQL Server, ASP.NET Identity | Persistence, migrations, identity, roles, and JWT support |
| PDF/text | PdfPig and `StreamReader` | Text extraction before document persistence |
| AI API | FastAPI, Pydantic, SSE Starlette | Document analysis and streamed review endpoints |
| Agent workflow | LangGraph | Supervisor fan-out and specialist synthesis |
| LLM runtime | Ollama | Local JSON and review inference |

## Backend architecture

The backend follows a dependency-oriented Clean Architecture layout.

### `AIW.Domain`

Contains the core entities:

- `Document`: ID, title, content, user ID, creation time, and update time.
- `DocumentReviewReport`: aggregate review score, executive summary, domain scores, timestamps, and findings.
- `DocumentReviewFinding`: domain, severity, description, problematic code, and recommended patch.

This project should not depend on ASP.NET, EF Core, or HTTP concerns.

### `AIW.Application`

Contains application behavior and ports:

- `DocumentService` for document CRUD and projections.
- `DocumentExtractor` for PDF and text extraction.
- `AiServiceClient` for JSON document analysis.
- `AgentReviewClient` for streamed LangGraph review events.
- DTOs for document, authentication, analysis, and review payloads.
- Interfaces such as `IApplicationDbContext`, `IDocumentService`, `IIdentityService`, and AI client ports.

Application code coordinates work but should remain independent of concrete web frameworks and persistence engines where possible.

### `AIW.Infrastructure`

Contains replaceable infrastructure adapters:

- `ApplicationDbContext` and EF Core entity configurations.
- SQL Server migrations and Identity tables.
- `ApplicationUser` and JWT/Identity implementation.
- EF Core persistence adapters.

The infrastructure layer depends inward toward Application and Domain contracts.

### `AIW.Api`

Hosts the web application and exposes endpoints:

- `POST /api/auth/register`
- `POST /api/auth/login`
- `GET /api/documents`
- `POST /api/documents`
- `GET /api/documents/{id}`
- `PUT /api/documents/{id}`
- `DELETE /api/documents/{id}`
- `POST /api/documents/upload`
- `POST /api/documents/{id}/analysis`
- `GET /api/documents/{id}/review/stream`

Development documentation is available through:

- `/openapi/v1.json`
- `/scalar/v1`

## Frontend architecture

The Angular application is organized around route features and reactive signals.

### Core layer

- `auth.guard.ts` redirects unauthenticated users to login.
- `jwt.interceptor.ts` adds stored bearer tokens to HTTP requests.
- `auth.service.ts` stores the current session in `localStorage`.

### Document feature

- `document-list` provides search, file upload, navigation, and deletion.
- `document-editor` manages title/content state, dirty tracking, saving, analysis, review, and task acceptance.
- `analysis-drawer` presents summary, task, decision, and issue information.
- `document.service.ts` is the frontend HTTP adapter.

### Review feature

- `review-dashboard.service.ts` opens and parses the SSE stream.
- `review-dashboard.component.ts` filters findings and emits patch operations.
- Review state includes running state, detected language, domain scores, findings, and final report.

The active routes are:

```text
/login
/documents
/documents/new
/documents/:id
```

## AI service architecture

### Document analysis

`POST /v1/analyze` sends document content to `OllamaService`, which prompts the configured model to return JSON containing:

- Summary
- Key points
- Candidate tasks
- Candidate decisions
- Candidate issues

The default model is configured as `qwen2.5:3b`.

### Review graph

The review graph is a LangGraph `StateGraph` with this topology:

```text
START
  -> supervisor
  -> security_node
  -> performance_node
  -> architecture_node
  -> synthesis_node
  -> END
```

The agents currently implemented are:

| Agent | Responsibility |
|---|---|
| `SupervisorAgent` | Detect language and prepare review routing |
| `SecuritySpecialistAgent` | Identify security issues and patches |
| `PerformanceSpecialistAgent` | Identify performance issues and patches |
| `ArchitectureSpecialistAgent` | Identify architectural and Clean Architecture issues |
| `SynthesisScoringAgent` | Consolidate findings and create domain/overall scores |

Review events are delivered using SSE. The backend also parses the terminal report and saves it to SQL Server.

## Database model

The EF Core database context currently exposes:

- ASP.NET Identity tables
- `Documents`
- `DocumentReviewReports`
- `DocumentReviewFinding` records via review report configuration

Document tables include timestamps and document content. Review reports store:

- Overall score
- Executive summary
- Security, Performance, and Architecture scores
- Creation timestamp
- Child findings with problematic code and recommended patch

## Implemented tasks and user journeys

### Register and sign in

The Identity service creates users and assigns a role. The API returns a JWT and user metadata. The Angular client stores this session and adds the token to API requests.

### Create or upload a document

A user can manually create a document or upload `.pdf`/`.txt` files up to 10 MB. PDF text is extracted with PdfPig; text files are read as UTF-8.

### Edit and save

The editor tracks original and current title/content state. Dirty state, word count, character count, save, cancel/back, and delete actions are calculated in Angular.

### Analyze a document

The editor saves dirty content, calls the backend analysis endpoint, waits for the FastAPI/Ollama result, and displays the result in a drawer. Candidate tasks can be appended to the document as markdown checkboxes.

### Review a document

The editor starts an SSE review stream. The dashboard shows node progress, specialist findings, severity/domain filters, patch suggestions, scores, and a final summary. The terminal report is persisted by the API.

## Current implementation gaps

The following items are important when modifying the repository:

- Document entities have a `UserId`, but the normal document service does not currently set or filter by the authenticated user.
- Only the document delete endpoint has a role authorization rule.
- Registration currently accepts a role value and can map it to `Admin` or `Member`; enrollment should not grant elevated roles by client input.
- `DocumentReviewController` has no route authorization attribute.
- `app.UseAuthentication()` is not currently present even though JWT bearer authentication is registered.
- The review graph is coupled rather than split into independent review and audit graphs.
- Review execution is synchronous and streamed directly; there is no background job queue or checkpointed audit workflow.
- SQL Server storage is still the current persistence target; MVP1 blob storage and workspace entities are planned, not implemented.
- The blueprinted corporate workspaces, PRD planner, team allocation, Hangfire, ephemeral Git clones, webhooks, and blob storage are not implemented in the current source.

## Planned architecture versus current code

| Capability | Current state | Planned state |
|---|---|---|
| Document management | Implemented | Extend ownership and versioning |
| Document analysis | Implemented | Multimodal intake and richer extraction |
| Code review | Implemented as combined LangGraph review | Decouple fast code review and formal audits |
| Authentication | Identity plus JWT and basic roles | Tenant-aware, policy/claim-based RBAC |
| Persistence | EF Core and SQL Server | Add blob storage abstraction and enterprise adapters |
| Review execution | Direct HTTP/SSE | Background jobs and resumable operations |
| Repository auditing | Agent sample accepts document text | Ephemeral Git clone and PR/commit auditing |
| Work planning | No implementation | PRD to epics/tasks/acceptance criteria |
| Team management | No implementation | Workspaces, team members, skill and role allocation |

Use `AIW_PLATFORM_MASTER_SPECIFICATION.md` for enterprise feature details and `aiw_platform_mvp1_execution_blueprint.md` for MVP1 execution planning.

For end-user setup and feature usage, see [MVP1 Corporate Workspace User Manual](MVP1_CORPORATE_WORKSPACE_USER_MANUAL.md).

## Local startup

### Prerequisites

- .NET 9 SDK
- Node.js and npm
- Angular CLI
- Python 3.10 or newer
- Microsoft SQL Server
- Ollama

### 1. Start SQL Server

Configure `DefaultConnection` through ASP.NET configuration or user secrets. Run migrations before starting the API.

### 2. Start Ollama

```powershell
ollama pull qwen2.5:3b
ollama serve
```

### 3. Start the AI service

```powershell
cd ai-service
python -m venv venv
.\venv\Scripts\Activate.ps1
pip install -r requirement.txt
uvicorn app.main:app --host 0.0.0.0 --port 8000 --reload
```

Check: `http://localhost:8000/health`

API documentation: `http://localhost:8000/docs`

### 4. Start the backend

```powershell
cd backend\src\AIW.Api
dotnet restore
dotnet run
```

The API is expected at `http://localhost:5200`.

Check development docs at:

- `http://localhost:5200/openapi/v1.json`
- `http://localhost:5200/scalar/v1`

### 5. Start the frontend

```powershell
cd frontend
npm install
npm start
```

The frontend is expected at `http://localhost:4200`. `/api` requests are proxied to `http://localhost:5200`.

## Validation commands

### Backend build

```powershell
dotnet build AIW.sln
```

### Frontend build and tests

```powershell
cd frontend
npm run build
npm test
```

### AI workflow tests

```powershell
cd ai-service
python ..\test_agentic_workflow\test_workflow_runner.py
python ..\test_agentic_workflow\test_runner_e2e.py
```

The live workflow tests require Ollama and the configured model to be available.

## Contributor conventions

- Keep the Domain project framework-independent.
- Put interfaces and application coordination in `AIW.Application`.
- Put EF Core, Identity, SQL Server, and external integrations in `AIW.Infrastructure`.
- Keep controllers thin and delegate reusable behavior to application services.
- Use Angular signals for local reactive state.
- Use `DestroyRef` and stream cleanup for subscription and SSE lifecycles.
- Keep Pydantic models and LangGraph state schemas explicit.
- Separate document review, repository audit, and future PRD planning pipelines when implementing roadmap features.
- Never commit generated builds, virtual environments, local secrets, or `appsettings.Development.json`.

## Primary reference documents

- [Master specification](./AIW_PLATFORM_MASTER_SPECIFICATION.md)
- [MVP1 execution blueprint](./aiw_platform_mvp1_execution_blueprint.md)
- [Project guidelines](./project-guidelines/README.md)
- [Backend guidelines](./project-guidelines/backend-guidelines.md)
- [Frontend guidelines](./project-guidelines/frontend-guidelines.md)
- [AI service guidelines](./project-guidelines/ai-service-guidelines.md)
- [SCSS guidelines](./project-guidelines/scss-guidelines.md)
