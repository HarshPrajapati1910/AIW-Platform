# AIW-Platform: Comprehensive Project Guidelines & Architecture Manual

Welcome to the **AIW-Platform** (AI Workspace Platform) technical guidelines repository. This document serves as the master overview and central directory for all system standards, architecture designs, development workflows, and cross-cutting practices across the platform.

---

## 1. Executive Summary & Vision

**AIW-Platform** is an enterprise-grade document intelligence and workspace application designed to bridge the gap between unstructured document management and actionable knowledge extraction. Users can draft, organize, and upload rich documents (.pdf, .txt), while an integrated, locally hosted Artificial Intelligence engine processes the contents in real time to generate executive summaries, key takeaways, candidate tasks (action items), architectural or business decisions, and flagged operational risks.

### Core Value Propositions
- **Local-First Privacy & AI Inference**: Document contents are analyzed by a private, local LLM running on Ollama, ensuring proprietary business documents never leave the organization's perimeter.
- **Actionable Workflow Integration**: Extracted candidate tasks can be accepted with a single click, instantly appending checklist items directly into the working document.
- **Enterprise Clean Architecture**: The backend strictly follows Clean Architecture principles (.NET 9), ensuring domain logic remains completely decoupled from databases, UI frameworks, and external clients.
- **Modern Angular Reactive Frontend**: Powered by Angular 19 Standalone Components, reactive Angular Signals (`signal`, `computed`, `input`, `output`), and custom SCSS design tokens without heavy third-party CSS bloat.

---

## 2. High-Level System Architecture

The AIW-Platform consists of three distinct subsystems working in harmony:

```mermaid
graph TD
    subgraph Client Layer ["Client Tier (Port 4200)"]
        UI["Angular 19 SPA<br/>(Signals, Standalone, SCSS)"]
        Proxy["Angular Proxy<br/>(proxy.conf.json)"]
        UI -->|/api/*| Proxy
    end

    subgraph Backend Layer ["Application Tier (Port 5200)"]
        API["ASP.NET Core 9 Web API<br/>(Controllers, OpenAPI, Scalar UI)"]
        App["AIW.Application<br/>(Use Cases, DTOs, Extractor)"]
        Domain["AIW.Domain<br/>(Entities & Business Rules)"]
        Infra["AIW.Infrastructure<br/>(EF Core 9, SQL Server)"]

        Proxy -->|HTTP /api/documents| API
        API --> App
        App --> Domain
        Infra --> App
        Infra --> Domain
        App -->|Typed HttpClient| APIClient["IAiServiceClient<br/>(AiServiceClient)"]
    end

    subgraph Data Layer ["Persistence Tier (Port 1433)"]
        DB[("Microsoft SQL Server<br/>(AIW_Db Database)")]
        Infra -->|EF Core Migrations| DB
    end

    subgraph AI Layer ["AI Inference Tier (Port 8000 & 11434)"]
        FastAPI["FastAPI Microservice<br/>(Python 3.10+, Pydantic v2)"]
        Ollama["Ollama Local Daemon<br/>(qwen2.5:3b Model)"]

        APIClient -->|POST /v1/analyze| FastAPI
        FastAPI -->|HTTP /api/generate| Ollama
    end
```

---

## 3. Technology Stack Reference

| Layer | Technology | Version | Purpose |
| :--- | :--- | :--- | :--- |
| **Frontend UI** | [Angular](https://angular.dev/) | `19.0.0` | Reactive SPA frontend using Standalone Components |
| **Frontend Styling**| Vanilla SCSS | Modern | Custom design tokens, CSS variables, micro-animations |
| **Frontend Testing**| Vitest | Latest | Lightning-fast component and unit test suite |
| **Backend Framework**| [.NET / C#](https://learn.microsoft.com/en-us/dotnet/) | `9.0` (C# 13) | Enterprise Clean Architecture Web API |
| **ORM / Data** | [Entity Framework Core](https://learn.microsoft.com/en-us/ef/core/) | `9.0.2` | Database context, migrations, entity configurations |
| **Relational Database**| Microsoft SQL Server | 2019 / 2022 | Persistent document storage and metadata |
| **PDF Extraction** | [PdfPig (UglyToad.PdfPig)](https://github.com/UglyToad/PdfPig) | `0.1.9` | High-fidelity text extraction from PDF files |
| **API Docs & UI** | [.NET OpenAPI + Scalar](https://scalar.com/) | `2.0.18` | Modern interactive API documentation at `/scalar/v1` |
| **AI Microservice** | [FastAPI](https://fastapi.tiangolo.com/) | `>=0.115.0`| High-throughput async REST service |
| **Schema Validation**| [Pydantic](https://docs.pydantic.dev/) | `>=2.8.0` | Strict data validation and structured JSON extraction |
| **LLM Runtime** | [Ollama](https://ollama.com/) | Latest | Local LLM host for `qwen2.5:3b` model |

---

## 4. End-to-End Operational Workflows

### 4.1 Document Ingestion & Parsing Workflow
1. **User Action**: The user drops a `.pdf` or `.txt` document onto the drop zone in `DocumentListComponent` or clicks "Upload PDF / Text".
2. **Client Dispatch**: Angular `DocumentService.uploadFile()` sends a `multipart/form-data` payload via the reverse proxy to `POST /api/documents/upload`.
3. **Backend Validation**: `DocumentsController.Upload` validates file presence, extension (`.pdf`, `.txt`), and file size ($\le 10\text{ MB}$).
4. **Text Extraction**: `DocumentExtractor.ExtractTextAsync` streams the byte stream into `PdfPig` (for PDFs) or an asynchronous UTF-8 reader (for text files).
5. **Database Persistence**: A new `Document` entity is created with UTC timestamps, saved via EF Core, and the client is redirected to the editor at `/documents/{id}`.

### 4.2 Real-Time Document Editing & Dirty Tracking
1. **State Isolation**: When opening a document in `DocumentEditorComponent`, original contents are stored in `initialTitle` and `initialContent` signals.
2. **Dynamic Computation**: The `isDirty` computed signal tracks changes. An indicator badge displays `• Unsaved changes` or `✓ All changes saved`.
3. **Live Metrics**: Computed signals dynamically calculate word count and character count without additional change detection cycles.

### 4.3 AI Intelligence Analysis Workflow
1. **Pre-Analysis Persistence**: Clicking "Analyze with AI" triggers an automatic save if there are unsaved edits, ensuring the latest revision is analyzed.
2. **Backend Orchestration**: `DocumentsController.Analyze` checks document existence and dispatches the raw content to `IAiServiceClient.AnalyzeDocumentAsync`.
3. **FastAPI Prompting**: The FastAPI service injects the content into a strict, zero-shot structured extraction prompt with temperature `0.2` and JSON mode enabled.
4. **Ollama Execution**: Ollama executes `qwen2.5:3b`, outputting a structured JSON document containing:
   - Executive Summary
   - Key Takeaways (Bullet points)
   - Candidate Tasks (`title`, `context`)
   - Candidate Decisions (`decision`, `context`)
   - Candidate Issues/Risks (`issue`, `severity: High | Medium | Low`)
5. **Drawer Presentation**: The Angular sliding drawer opens with tabbed navigation (`All`, `Summary`, `Tasks`, `Decisions`, `Risks`), copy-to-clipboard functionality, and interactive task acceptance.

### 4.4 Task Acceptance into Document Checklist
1. The user clicks "Add to Checklist" on any extracted candidate task.
2. The component adds the task title to an `acceptedTaskTitles` set to prevent duplicate additions.
3. The parent `DocumentEditorComponent` appends the item under an `### Action Items` section using markdown checklist syntax: `- [ ] <Task Title>`.
4. The document is flagged as dirty, allowing the user to review and save the updated checklist.

---

## 5. Repository Directory Structure

```plaintext
AIW-Platform/
│
├── AIW.sln                               # .NET 9 Visual Studio Solution
├── other ref/
│   └── command-line-arguments.txt        # Initial architecture and CLI setup commands
├── docs to test/
│   └── testdoc1.txt                      # Sample document for verification & testing
│
├── project-guidelines/                   # Centralized Architecture & Coding Guidelines
│   ├── README.md                         # Master overview & directory (this document)
│   ├── scss-guidelines.md                # Design tokens, variables & styling architecture
│   ├── frontend-guidelines.md            # Angular 19 components, signals, and routing
│   ├── backend-guidelines.md             # .NET 9 Clean Architecture, EF Core & REST API
│   └── ai-service-guidelines.md          # FastAPI microservice, Ollama, and JSON schemas
│
├── backend/                              # .NET 9 Clean Architecture Source
│   └── src/
│       ├── AIW.Domain/                   # Domain Entities & Enterprise Business Rules
│       │   └── Entities/Document.cs
│       │
│       ├── AIW.Application/              # Application Business Logic & Abstractions
│       │   ├── Common/Interfaces/        # IApplicationDbContext, IDocumentExtractor
│       │   ├── Documents/                # DocumentService, IDocumentService, DTOs
│       │   └── Analysis/                 # AiServiceClient, IAiServiceClient, DTOs
│       │
│       ├── AIW.Infrastructure/           # EF Core 9 Persistence & External Concerns
│       │   └── Persistence/              # ApplicationDbContext, Configurations, Migrations
│       │
│       └── AIW.Api/                      # ASP.NET Core Web API Host
│           ├── Controllers/              # DocumentsController
│           ├── Program.cs                # Dependency injection, CORS, OpenAPI, Scalar
│           └── appsettings.json          # Database connection strings & AI service URL
│
├── frontend/                             # Angular 19 Standalone Single Page App
│   ├── proxy.conf.json                   # Reverse proxy routing /api -> http://localhost:5200
│   ├── angular.json                      # Angular workspace configuration
│   ├── package.json                      # NPM dependencies & scripts
│   └── src/
│       ├── styles.scss                   # Global design tokens, CSS variables & animations
│       └── app/
│           ├── app.config.ts             # App providers (routes, HTTP, component input binding)
│           ├── app.routes.ts             # Route definitions & lazy-loading
│           └── features/
│               └── documents/            # Documents Feature Module
│                   ├── models/           # TypeScript interfaces (Document, Analysis, Tasks)
│                   ├── services/         # DocumentService (HttpClient)
│                   ├── pages/
│                   │   ├── document-list/   # Document grid, search, drag & drop upload
│                   │   └── document-editor/ # Document editing, metrics, save, AI trigger
│                   └── components/
│                       └── analysis-drawer/ # Slide-out drawer with tabs & checklist actions
│
└── ai-service/                           # Python 3.10+ FastAPI AI Service
    ├── requirement.txt                   # FastAPI, Uvicorn, Pydantic, HTTPX
    └── app/
        ├── config.py                     # Pydantic Settings with AIW_ prefix
        ├── schemas.py                    # AnalysisRequest, AnalysisResponse, Candidate models
        ├── main.py                       # FastAPI application & endpoints (/health, /v1/analyze)
        └── services/
            └── ollama_service.py         # Ollama HTTP client & structured JSON prompt runner
```

---

## 6. Quickstart & Local Development Setup

To run the complete AIW-Platform locally, follow this recommended startup sequence:

### Step 1: Start Ollama Local Daemon
Ensure [Ollama](https://ollama.com/) is installed and the target model is downloaded:
```bash
ollama pull qwen2.5:3b
ollama serve
```

### Step 2: Launch the FastAPI AI Service
```bash
cd ai-service
# On Windows:
python -m venv venv
.\venv\Scripts\activate
pip install -r requirement.txt
uvicorn app.main:app --host 0.0.0.0 --port 8000 --reload
```
*Health check URL: `http://localhost:8000/health`*  
*Interactive Swagger docs: `http://localhost:8000/docs`*

### Step 3: Run SQL Server Database Migrations & Start Backend
Verify your connection string in `backend/src/AIW.Api/appsettings.Development.json` points to your SQL Server instance (e.g., `Server=localhost\\DEVSQL;Database=AIW_Db;Trusted_Connection=True;TrustServerCertificate=True;`).

Apply migrations and run:
```bash
# From workspace root
dotnet ef database update --project backend/src/AIW.Infrastructure --startup-project backend/src/AIW.Api
dotnet run --project backend/src/AIW.Api
```
*Backend API URL: `http://localhost:5200`*  
*Scalar Interactive Docs: `http://localhost:5200/scalar/v1`*  
*OpenAPI Schema: `http://localhost:5200/openapi/v1.json`*

### Step 4: Start the Angular 19 Frontend
```bash
cd frontend
npm install
npm start
```
*Frontend Application URL: `http://localhost:4200`*  
*The development server uses `proxy.conf.json` to transparently route all `/api` requests to `http://localhost:5200`.*

---

## 7. Documentation Index

Explore the respective in-depth guideline documents for detailed implementation blueprints:

1. [**SCSS & Styling Guidelines**](./scss-guidelines.md): Comprehensive design tokens, CSS variables, typography rules, animation keyframes, drawer styling, and responsive layout guidelines.
2. [**Frontend Components Guidelines**](./frontend-guidelines.md): Complete guide to Angular 19 Standalone architecture, signal primitives, component breakdown, routing, dirty state management, and tests.
3. [**Backend Architecture & API Guidelines**](./backend-guidelines.md): Clean Architecture layer breakdown (Domain, Application, Infrastructure, Api), EF Core schemas, PDF extraction, Scalar documentation, and API reference.
4. [**AI-Service & Microservice Guidelines**](./ai-service-guidelines.md): FastAPI architecture, Pydantic schemas, local Ollama integration, zero-shot structured prompts, and robust error handling.
