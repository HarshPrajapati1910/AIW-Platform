# AIW-Platform MVP1: Enterprise Architecture & Step-by-Step Execution Playbook

> **Context for AI Assistants (Gemini / GitHub Copilot):**
> This document is the single source of truth for upgrading **AIW-Platform** from its current local-first prototype into a two-workspace corporate engineering & lifecycle management platform (**MVP1**). All implementations must map directly to the existing repository structure (`frontend/`, `backend/src/`, `ai-service/`), resolve current security/auth gaps, enforce Clean Architecture & Dependency Inversion (so zero-cost local dependencies can be swapped for paid cloud/enterprise services later without altering domain/business logic), and follow a safe Git branching workflow.

---

## 1. Git Branching & Safe Migration Strategy

Before writing any code, establish a safe Git workflow so your current working prototype (`main`) remains intact and comparable against your MVP1 evolution.

### 1.1 Branching Structure
1. **Tag Current Stable Baseline (`main`):**
   ```powershell
   git checkout main
   git tag -a v0.1-prototype-stable -m "Stable single-tier document & SSE code review prototype"
   git push origin v0.1-prototype-stable
   ```
2. **Create MVP1 Integration Branch:**
   ```powershell
   git checkout -b feat/mvp1-corporate-workspaces
   ```
3. **Milestone Sub-Branches** (merge into `feat/mvp1-corporate-workspaces` via PRs so you can cleanly diff every phase):
   * `feat/mvp1-01-backend-security-foundation` (Fix auth middleware, role registration, and user-scoped filtering)
   * `feat/mvp1-02-ai-service-llm-and-git` (`llm_factory.py` upgrade + `ephemeral_repo_clone` in `ai-service/`)
   * `feat/mvp1-03-ai-service-prd-planner` (New LangGraph PRD-to-Task & Dev/QA allocation graph)
   * `feat/mvp1-04-dotnet-workspaces-and-hangfire` (Workspace/Task entities, `IBlobStorageService`, `IJobDispatcher` + Hangfire, GitHub Webhooks)
   * `feat/mvp1-05-angular-dual-workspaces` (Split `frontend/src/app/features/` into Docs & Task Planner vs. Code & QA Auditor)

---

## 2. Core Architectural Principles (Zero-Cost Today, Enterprise Cloud Tomorrow)

To guarantee that swapping free local tools (Local Disk, Hangfire, Ollama, GitHub PAT) for paid enterprise tools (AWS S3/Azure Blob, RabbitMQ/Azure Service Bus, OpenAI/Anthropic/Azure OpenAI, GitHub App OAuth) requires **zero changes to business logic**, enforce **Ports & Adapters (Clean Architecture)** across your existing layers.

### 2.1 Swappable Dependency Matrix

| Capability | Domain / Application Interface (Never Changes) | MVP1 Adapter ($0 Cost / Local) | Future Paid / Enterprise Adapter (Drop-in Replacement) |
| :--- | :--- | :--- | :--- |
| **Document Storage** | `IBlobStorageService` (`AIW.Application`) | `LocalDiskBlobStorageService` (`./storage/tenants/...`) | `AzureBlobStorageService` / `AwsS3StorageService` |
| **Background Queue** | `IJobDispatcher` (`AIW.Application`) | `HangfireSqlJobDispatcher` (existing SQL Server DB) | `MassTransitRabbitMqDispatcher` / `AzureServiceBusDispatcher` |
| **LLM Inference** | `get_chat_model()` (`ai-service/app/core/llm_factory.py`) | `ChatOllama` (`qwen2.5-coder:7b` / `gemma4` / `qwen2.5:3b`) | `ChatOpenAI` / `AzureChatOpenAI` / `ChatAnthropic` (BYOK) |
| **Source Code Access** | `ephemeral_repo_clone()` (`ai-service/app/services/git_fetcher.py`) | `GitPython` shallow clone (`--depth 1`) into `%TEMP%` + auto-delete | `GitHubAppInstallationFetcher` / `AzureDevOpsGitFetcher` |
| **Authentication & RBAC** | `ICurrentUserContext` (`AIW.Application`) | ASP.NET Core Identity + JWT + `TenantId` Claim | Microsoft Entra ID (Azure AD) / Auth0 / Okta OIDC |
| **Telemetry & Logging** | `ILogger<T>` / OpenTelemetry SDK | Serilog Console + Rolling File Sink | Datadog / Azure Application Insights / Grafana Cloud |

---

## 3. Closing Current Codebase Gaps (Foundation Step)

Analysis of the current `README.md` highlights critical security and isolation gaps in `backend/src/` that must be fixed first so MVP1 is safe for multi-user corporate workspaces:

1. **Enable Authentication Middleware (`AIW.Api/Program.cs`):**
   * Add `app.UseAuthentication();` explicitly before `app.UseAuthorization();` so JWT bearer validation actually executes.
2. **Lock Down Registration Role Escalation (`AIW.Infrastructure` Identity Service):**
   * Stop accepting raw elevated roles (`Admin`) directly from client registration payloads. Default self-registered users to `Member` (or `WorkspaceOwner` when creating a new workspace), and restrict role assignment (`ProjectManager`, `Developer`, `Tester`, `Architect`) to workspace admins.
3. **Enforce User & Tenant Scoping (`AIW.Application/DocumentService.cs`):**
   * Populate `UserId` (and `WorkspaceId`) on creation and filter all `GET` / `PUT` / `DELETE` queries by the authenticated user's claims via `ICurrentUserContext`.
4. **Protect Review Endpoints (`AIW.Api` Controllers):**
   * Add `[Authorize]` attributes to `DocumentReviewController` and all new workspace/task endpoints.

---

## 4. Target System Architecture (Two Decoupled Workspaces)

```mermaid
flowchart TB
    subgraph Frontend ["frontend/ (Angular 19 SPA - Signals + SSE)"]
        W1["Workspace 1: Docs & Task Planner<br/>(PRD Upload, Team Roster, Dev/QA Board)"]
        W2["Workspace 2: Code & QA Auditor<br/>(Git PR Audits, Traceability, Diff Patcher)"]
    end

    subgraph Backend ["backend/src/ (ASP.NET Core 9 Clean Architecture)"]
        API["AIW.Api<br/>(JWT Auth, GitHub Webhooks, SSE Relay)"]
        APP["AIW.Application<br/>(Use Cases, IBlobStorageService, IJobDispatcher)"]
        INF["AIW.Infrastructure<br/>(EF Core 9, Hangfire SQL Worker, LocalDiskBlobStorage)"]
        DB[("Microsoft SQL Server<br/>(Metadata, Tasks, Audit Reports, Hangfire Jobs)")]
        BLOB[("Local Disk Storage<br/>(./storage/tenants/{id}/docs/)")]
    end

    subgraph AIService ["ai-service/ (Python FastAPI + LangGraph)"]
        G1["Graph 1: prd_planner_graph.py<br/>(Parser -> Decomposer -> Dev/QA Allocator)"]
        G2["Graph 2: workflow.py (Existing)<br/>(Supervisor -> Security/Perf/Arch -> Synthesis)"]
        GIT["git_fetcher.py<br/>(Shallow Clone to %TEMP% & Auto-Wipe)"]
        OLLAMA["Ollama Local Runtime<br/>(qwen2.5-coder:7b / gemma4 / qwen2.5:3b)"]
    end

    W1 & W2 -->|"/api/*"| API
    API --> APP --> INF
    INF --> DB & BLOB
    INF -->|"Hangfire Async Jobs / SSE"| G1 & G2
    G2 --> GIT
    G1 & G2 --> OLLAMA
```

### 4.1 Workspace 1: Document & Task Orchestration (PMs, Tech Leads, Resource Allocation)
* **Goal:** Ingest PRDs, BRDs, or architecture specs $\rightarrow$ parse epics & stories $\rightarrow$ decompose into actionable engineering & QA tasks $\rightarrow$ assign to human resources (**Developers** & **Testers**) based on role and skill tags.
* **Storage Rule:** Raw PDFs/Markdown specs are saved via `IBlobStorageService` (`./storage/tenants/...`). Only structured metadata (`ProjectDocument`, `WorkTask`, `AcceptanceCriterion`, `TeamMember`) lives in SQL Server.

### 4.2 Workspace 2: Ephemeral Code & QA Auditor (Developers, Testers, Architects)
* **Goal:** Audit Pull Requests or repository branches against **both** engineering best practices (Security, Performance, Architecture) **and** the linked `WorkTask` acceptance criteria.
* **Zero-Retention Code Rule:** **Never store client source code in SQL Server.** Store only `RepoUrl`, `BranchName`, `CommitSha`, `PullRequestNumber`, `FilePath`, `LineNumber`, and `DocumentReviewFinding`. Source files are shallow-cloned into `%TEMP%` by `ai-service` and deleted (`shutil.rmtree`) immediately after synthesis.

---

## 5. Tier-by-Tier Implementation Blueprint (Mapped to Your Repo)

### Phase 1: Python AI Service (`ai-service/`)
*Keep `POST /v1/analyze` and `POST /v1/review/stream` (`app/graph/workflow.py`) untouched while building the new modules alongside them.*

#### 1.1 Exact Target Folder Structure
```text
ai-service/
├── requirement.txt                # Add: gitpython
└── app/
    ├── main.py                    # Register new planner & git-audit routers
    ├── config.py                  # Add LLM_PROVIDER, CODE_MODEL, PLANNER_MODEL settings
    ├── schemas.py                 # Existing analysis schemas
    ├── api/
    │   ├── routes.py              # Existing /v1/analyze and /v1/review/stream
    │   └── planner_routes.py      # NEW: POST /v1/documents/plan & POST /v1/audit/git-pr
    ├── core/
    │   └── llm_factory.py         # UPGRADE: Multi-provider factory (Ollama today, BYOK cloud tomorrow)
    ├── domain/
    │   ├── models.py              # Existing review models
    │   └── planner_models.py      # NEW: Epic, WorkTask, AcceptanceCriterion, ResourceAssignment
    ├── graph/
    │   ├── state.py               # Existing ReviewGraphState (keep take_latest & operator.add)
    │   ├── workflow.py            # Existing Code Review StateGraph
    │   ├── agents/                # Existing Supervisor & Specialist agents
    │   └── planner/               # NEW: PRD-to-Task & Resource Allocation Graph
    │       ├── planner_state.py
    │       ├── planner_workflow.py
    │       └── agents/
    │           ├── requirement_parser.py
    │           ├── task_decomposer.py
    │           └── resource_allocator.py
    └── services/
        ├── ollama_service.py      # Existing document analysis service
        └── git_fetcher.py         # NEW: Ephemeral %TEMP% shallow clone & cleanup context manager
```

#### 1.2 Upgrade `ai-service/app/core/llm_factory.py`
```python
import os
from langchain_core.language_models.chat_models import BaseChatModel
from langchain_ollama import ChatOllama

def get_chat_model(task_type: str = "code", byok_config: dict | None = None) -> BaseChatModel:
    """
    Central LLM abstraction. Swap local Ollama for paid enterprise APIs
    via environment variables or tenant BYOK config without changing LangGraph nodes.
    """
    provider = (byok_config or {}).get("provider") or os.getenv("LLM_PROVIDER", "ollama")

    if provider == "ollama":
        model_name = (
            os.getenv("CODE_MODEL", "qwen2.5:3b")
            if task_type == "code"
            else os.getenv("PLANNER_MODEL", "qwen2.5:3b")
        )
        return ChatOllama(
            model=model_name,
            base_url=os.getenv("OLLAMA_BASE_URL", "http://localhost:11434"),
            temperature=0.1,
            format="json",
        )
    # Future Enterprise Drop-ins (Zero changes to LangGraph agents):
    # elif provider == "azure_openai": return AzureChatOpenAI(...)
    # elif provider == "openai": return ChatOpenAI(...)
    raise ValueError(f"Unsupported LLM provider: {provider}")
```

#### 1.3 Add Ephemeral Git Fetcher (`ai-service/app/services/git_fetcher.py`)
```python
import os
import shutil
import tempfile
import uuid
from contextlib import contextmanager
from git import Repo

@contextmanager
def ephemeral_repo_clone(repo_url: str, branch: str = "main", token: str | None = None):
    """
    Clones a Git repository shallowly (--depth 1) into the OS temp folder
    and guarantees immediate deletion after the audit completes or fails.
    """
    temp_dir = os.path.join(tempfile.gettempdir(), f"aiw-audit-{uuid.uuid4().hex}")
    auth_url = repo_url.replace("https://", f"https://{token}@") if token else repo_url
    try:
        Repo.clone_from(auth_url, temp_dir, branch=branch, depth=1, single_branch=True)
        yield temp_dir
    finally:
        if os.path.exists(temp_dir):
            shutil.rmtree(temp_dir, ignore_errors=True)
```

---

### Phase 2: .NET 9 Backend (`backend/src/`)

#### 2.1 Exact Target Folder Structure
```text
backend/src/
├── AIW.Domain/
│   └── Entities/
│       ├── Document.cs                  # Existing (keep for backward compatibility)
│       ├── DocumentReviewReport.cs      # Upgrade: add nullable WorkTaskId, GitRepoUrl, CommitSha, PullRequestNumber
│       ├── DocumentReviewFinding.cs     # Existing
│       ├── Workspace.cs                 # NEW: Tenant/Project container + GitRepoUrl + WebhookSecret
│       ├── TeamMember.cs                # NEW: UserId, FullName, Role (Developer | Tester | PM), SkillsJson
│       ├── ProjectDocument.cs           # NEW: Metadata + BlobStoragePath (no raw file bytes in SQL)
│       └── WorkTask.cs                  # NEW: TaskCode (AIW-101), AcceptanceCriteriaJson, RequiredRole, AssignedMemberId
├── AIW.Application/
│   ├── Interfaces/
│   │   ├── IApplicationDbContext.cs     # Add DbSets for Workspaces, TeamMembers, ProjectDocuments, WorkTasks
│   │   ├── ICurrentUserContext.cs       # NEW: Extract UserId, TenantId, and Roles from JWT claims
│   │   ├── IBlobStorageService.cs       # NEW: Cloud-agnostic file storage port
│   │   └── IJobDispatcher.cs            # NEW: Queue-agnostic background job port
│   └── Services/
│       ├── DocumentService.cs           # Upgrade: enforce UserId filtering
│       ├── WorkspacePlannerService.cs   # NEW: Orchestrate PRD upload, AI task generation & assignment
│       └── GitAuditOrchestrator.cs      # NEW: Link PR commits to WorkTasks & trigger ephemeral audits
├── AIW.Infrastructure/
│   ├── Persistence/
│   │   └── ApplicationDbContext.cs      # Add EF Core 9 configurations & migration
│   ├── Storage/
│   │   └── LocalDiskBlobStorageService.cs # NEW: MVP1 $0 implementation of IBlobStorageService
│   └── BackgroundJobs/
│       └── HangfireSqlJobDispatcher.cs  # NEW: MVP1 $0 implementation of IJobDispatcher (uses SQL Server)
└── AIW.Api/
    └── Controllers/
        ├── DocumentsController.cs       # Existing
        ├── DocumentReviewController.cs  # Upgrade: add [Authorize]
        ├── WorkspacesController.cs      # NEW: Workspace & TeamMember CRUD
        ├── TasksController.cs           # NEW: PRD-to-Task generation & Kanban status updates
        └── WebhooksController.cs        # NEW: POST /api/webhooks/github/{workspaceId} (HMAC-SHA256 verified)
```

#### 2.2 Clean Architecture Ports (`AIW.Application/Interfaces/`)
```csharp
public interface IBlobStorageService
{
    Task<string> UploadAsync(Guid workspaceId, string fileName, Stream content, CancellationToken ct);
    Task<Stream> DownloadAsync(string storagePath, CancellationToken ct);
    Task DeleteAsync(string storagePath, CancellationToken ct);
}

public interface IJobDispatcher
{
    string EnqueuePrdPlanning(Guid workspaceId, Guid projectDocumentId);
    string EnqueueGitAudit(Guid workspaceId, Guid? workTaskId, string repoUrl, string branch, string commitSha, int? prNumber);
}
```
* **Why this protects future scaling:** In `Program.cs`, register `builder.Services.AddScoped<IBlobStorageService, LocalDiskBlobStorageService>()` and `builder.Services.AddScoped<IJobDispatcher, HangfireSqlJobDispatcher>()`. When you migrate to AWS S3 / Azure Blob or RabbitMQ later, you only add a new adapter class in `AIW.Infrastructure` and update those two DI lines.
* **Hangfire Configuration Tip:** Configure `WorkerCount = 1` in `AddHangfireServer(...)` during MVP1 so multiple background LLM audits never overload your local machine's RAM/GPU alongside Ollama.

---

### Phase 3: Angular 19 Frontend (`frontend/src/app/`)

#### 3.1 Exact Target Folder Structure
```text
frontend/src/app/
├── app.routes.ts                        # Upgrade: add /workspaces/:workspaceId/planner & /auditor
├── core/
│   ├── guards/auth.guard.ts             # Existing
│   ├── interceptors/jwt.interceptor.ts  # Existing
│   └── services/auth.service.ts         # Existing
└── features/
    ├── auth/                            # Existing Login & Register
    ├── workspaces/                      # NEW: Dual-Workspace Shell & Navigation
    │   ├── workspace-shell.component.ts # Top switcher: [Docs & Task Planner] | [Code & QA Auditor]
    │   └── team-roster.component.ts     # Manage Developers & Testers + Skill tags
    ├── planner/                         # NEW: Workspace 1 (PRD Upload & AI Dev/QA Task Board)
    │   ├── prd-upload.component.ts
    │   ├── task-board.component.ts      # Signal-based Kanban/List (Backlog -> InProgress -> InReview -> Verified)
    │   └── planner.service.ts           # Signals + HTTP adapter for /api/workspaces/{id}/tasks
    ├── documents/                       # Existing Document List, Editor & Analysis Drawer
    └── review-dashboard/                # Existing SSE Code Review & Diff Patcher (Workspace 2)
        └── review-dashboard.component.ts # Upgrade: show linked WorkTask (AIW-101) & Acceptance Criteria status
```

---

## 6. Step-by-Step Build Checklist for VS Code (Copilot & Gemini Prompts)

Execute these milestones sequentially on `feat/mvp1-corporate-workspaces`:

- [ ] **Step 1 (Git Safety):** Tag `v0.1-prototype-stable` on `main` and checkout `feat/mvp1-corporate-workspaces`.
- [ ] **Step 2 (Fix Current Auth Gaps):** Add `app.UseAuthentication()` in `AIW.Api/Program.cs`, lock down self-assigned `Admin` roles in registration, add `[Authorize]` to `DocumentReviewController`, and enforce `UserId` filtering in `DocumentService.cs`.
- [ ] **Step 3 (Python Abstractions):** Update `ai-service/app/core/llm_factory.py` with `get_chat_model()` and create `ai-service/app/services/git_fetcher.py` with `ephemeral_repo_clone()`. Test cloning a public repo into `%TEMP%` and verifying auto-cleanup.
- [ ] **Step 4 (Python PRD-to-Task Graph):** Build `ai-service/app/graph/planner/planner_workflow.py` and expose `POST /v1/documents/plan` to turn a PRD + team roster JSON into structured **Developer** and **Tester** tasks with acceptance criteria.
- [ ] **Step 5 (.NET Domain & Migrations):** Add `Workspace`, `TeamMember`, `ProjectDocument`, and `WorkTask` in `AIW.Domain`, update `DocumentReviewReport`, and run `dotnet ef migrations add AddCorporateWorkspaces` from `backend/src/AIW.Infrastructure`.
- [ ] **Step 6 (.NET Hangfire, Local Blob & Webhooks):** Implement `LocalDiskBlobStorageService`, `HangfireSqlJobDispatcher` (`WorkerCount = 1`), and `POST /api/webhooks/github/{workspaceId}`.
- [ ] **Step 7 (Angular 19 Dual Workspaces):** Add `WorkspaceShellComponent` with two tabs (`Docs & Task Planner` and `Code & QA Auditor`), build the Signal-driven `TaskBoardComponent`, and display linked `WorkTask` acceptance criteria inside `ReviewDashboardComponent`.
- [ ] **Step 8 (E2E Verification & Merge):** Verify the complete loop (`Upload PRD` $\rightarrow$ `Generate & Assign Dev/QA Tasks` $\rightarrow$ `Git PR Webhook` $\rightarrow$ `Ephemeral Audit` $\rightarrow$ `Requirement Traceability Report`), tag `v1.0-mvp1`, and merge into `main`.

---

## 7. Quick Prompt Directive for GitHub Copilot & Gemini in VS Code

Whenever you start coding a file in VS Code, reference this file (`#file:aiw_platform_mvp1_blueprint.md`) and use this prompt:

> *"Follow `aiw_platform_mvp1_blueprint.md` and our `project-guidelines/`: Keep `AIW.Domain` framework-free, put swappable ports (`IBlobStorageService`, `IJobDispatcher`, `get_chat_model`) in Application/Core layers so zero-cost local adapters can be replaced by cloud services later without touching business logic, and never store raw source code in SQL Server."*