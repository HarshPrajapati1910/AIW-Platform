# Backend Architecture & API Guidelines

This document provides complete architectural standards, Clean Architecture layer responsibilities, Entity Framework Core configurations, and REST API endpoint specifications for the **AIW-Platform** .NET 9 backend.

---

## 1. Technical Overview

The backend is built on **.NET 9** (C# 13) using **Clean Architecture** (Onion Architecture) principles. The codebase strictly decouples enterprise business rules and application use cases from framework implementations, data access technologies, and external transport protocols.

### Key Architectural Pillars:
- **Clean Architecture Separation**: Four distinct projects (`AIW.Domain`, `AIW.Application`, `AIW.Infrastructure`, `AIW.Api`).
- **Entity Framework Core 9**: Code-First migrations with Microsoft SQL Server, Fluent API entity mapping, and query indexing.
- **Resilient AI Service Client**: Typed `HttpClient` with configurable timeouts and custom exception mapping.
- **High-Fidelity Document Extraction**: Pure in-memory parsing of `.txt` and `.pdf` files using `UglyToad.PdfPig`.
- **Modern .NET 9 Native OpenAPI & Scalar UI**: Clean interactive documentation replacing legacy Swashbuckle packages.

---

## 2. Solution & Layer Dependencies

The dependency graph strictly enforces one-way inward dependencies toward the Domain:

```mermaid
graph TD
    API["AIW.Api<br/>(Presentation / Web API)"]
    Infra["AIW.Infrastructure<br/>(EF Core 9, SQL Server, Persistence)"]
    App["AIW.Application<br/>(Services, DTOs, Business Use Cases)"]
    Domain["AIW.Domain<br/>(Entities & Enterprise Rules)"]

    API --> App
    API --> Infra
    Infra --> App
    Infra --> Domain
    App --> Domain
```

---

## 3. Layer Breakdown & Implementation

### 3.1 `AIW.Domain` (Core Enterprise Layer)
- **Namespace**: `AIW.Domain`
- **Dependencies**: None. Pure .NET standard class library.
- **Purpose**: Defines business entities, domain exceptions, and value objects independent of databases or third-party libraries.

#### Entity Definition: [`Document.cs`](file:///f:/AI%20Agent%20Projects/AIW-Platform/backend/src/AIW.Domain/Entities/Document.cs)
```csharp
namespace AIW.Domain.Entities;

public class Document
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
```

---

### 3.2 `AIW.Application` (Business Logic & Use Cases Layer)
- **Namespace**: `AIW.Application`
- **Dependencies**: References `AIW.Domain` and lightweight abstractions (`Microsoft.EntityFrameworkCore` for `DbSet`).
- **Purpose**: Defines contracts, DTOs, orchestration services, and domain extractors.

#### Abstractions ([`Common/Interfaces`](file:///f:/AI%20Agent%20Projects/AIW-Platform/backend/src/AIW.Application/Common/Interfaces)):
- **`IApplicationDbContext`**: Exposes `DbSet<Document> Documents` and `SaveChangesAsync`.
- **`IDocumentExtractor`**: Defines `Task<string> ExtractTextAsync(Stream fileStream, string fileName, CancellationToken cancellationToken)`.
- **`IDocumentService`**: Defines document CRUD operations.
- **`IAiServiceClient`**: Defines `Task<DocumentAnalysisResponse> AnalyzeDocumentAsync(Guid documentId, string content, CancellationToken cancellationToken)`.

#### Core Services:
1. **[`DocumentService.cs`](file:///f:/AI%20Agent%20Projects/AIW-Platform/backend/src/AIW.Application/Documents/Services/DocumentService.cs)**:
   - Uses `AsNoTracking()` on read queries to eliminate EF change tracker overhead.
   - Generates document previews truncated to 100 characters with ellipsis (`...`).
   - Automatically maintains `CreatedAt` and `UpdatedAt` in UTC (`DateTimeOffset.UtcNow`).
   - Orders document listings by `UpdatedAt` descending.

2. **[`DocumentExtractor.cs`](file:///f:/AI%20Agent%20Projects/AIW-Platform/backend/src/AIW.Application/Documents/Services/DocumentExtractor.cs)**:
   - Analyzes incoming file stream extensions (`.pdf`, `.txt`).
   - **Text Extraction**: Uses `StreamReader` with UTF-8 BOM detection and stream position rewind.
   - **PDF Extraction**: Instantiates `PdfPig.PdfDocument.Open(fileStream)`, iterating pages to concatenate extracted text blocks.
   - Rejects image-only/scanned PDFs without selectable text streams.

3. **[`AiServiceClient.cs`](file:///f:/AI%20Agent%20Projects/AIW-Platform/backend/src/AIW.Application/Analysis/Services/AiServiceClient.cs)**:
   - Configured with `JsonNamingPolicy.SnakeCaseLower` to map cleanly to Python FastAPI snake_case conventions.
   - Encapsulates error handling:
     - Catch `HttpRequestException` $\rightarrow$ throws `InvalidOperationException("The AI analysis service is currently unreachable.")`.
     - Catch `TaskCanceledException` $\rightarrow$ throws `TimeoutException("The AI model inference timed out.")`.

---

### 3.3 `AIW.Infrastructure` (Data Access & Persistence Layer)
- **Namespace**: `AIW.Infrastructure`
- **Dependencies**: References `AIW.Domain`, `AIW.Application`, and `Microsoft.EntityFrameworkCore.SqlServer`.
- **Purpose**: Implements persistence abstractions, database contexts, and migration definitions.

#### Database Context: [`ApplicationDbContext.cs`](file:///f:/AI%20Agent%20Projects/AIW-Platform/backend/src/AIW.Infrastructure/Persistence/ApplicationDbContext.cs)
```csharp
public class ApplicationDbContext : DbContext, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options) { }

    public DbSet<Document> Documents => Set<Document>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Scans the assembly to automatically apply all IEntityTypeConfiguration classes
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
```

#### Entity Mapping: [`DocumentConfiguration.cs`](file:///f:/AI%20Agent%20Projects/AIW-Platform/backend/src/AIW.Infrastructure/Persistence/Configurations/DocumentConfiguration.cs)
```csharp
public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("Documents");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(d => d.Content)
            .IsRequired();

        builder.Property(d => d.CreatedAt)
            .IsRequired();

        builder.Property(d => d.UpdatedAt)
            .IsRequired();

        // Optimized index for sorted listing operations
        builder.HasIndex(d => d.UpdatedAt);
    }
}
```

---

### 3.4 `AIW.Api` (Presentation & Web API Layer)
- **Namespace**: `AIW.Api`
- **Dependencies**: References `AIW.Application` and `AIW.Infrastructure`.
- **Host Startup**: [`Program.cs`](file:///f:/AI%20Agent%20Projects/AIW-Platform/backend/src/AIW.Api/Program.cs)

#### Registered Services & Pipeline:
1. **CORS Policy**: Configured under name `"AllowAngularDev"` permitting `http://localhost:4200` with any header and method.
2. **Typed HttpClient**:
   ```csharp
   builder.Services.AddHttpClient<IAiServiceClient, AiServiceClient>(client =>
   {
       client.BaseAddress = new Uri(aiServiceBaseUrl); // Default: http://localhost:8000
       client.Timeout = TimeSpan.FromSeconds(timeoutSeconds); // Default: 120s
   });
   ```
3. **OpenAPI & Scalar Documentation**:
   - `builder.Services.AddOpenApi()`
   - `app.MapOpenApi()` (serves JSON schema at `/openapi/v1.json`)
   - `app.MapScalarApiReference()` (serves modern interactive UI at `/scalar/v1`)

---

## 4. Complete REST API Reference

All routes are served under `/api/documents`.

### 4.1 List All Documents
- **Method**: `GET /api/documents`
- **Response**: `200 OK`
- **Body**:
  ```json
  [
    {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "title": "System Architecture Specification",
      "preview": "This specification outlines the technical design for the enterprise AI workspace...",
      "updatedAt": "2026-10-23T20:15:30.123Z"
    }
  ]
  ```

### 4.2 Get Document by ID
- **Method**: `GET /api/documents/{id}`
- **Parameters**: `id` (GUID in route)
- **Responses**:
  - `200 OK`: Returns full `DocumentResponse`
  - `404 Not Found`: Returns `{ "message": "Document with ID '...' was not found." }`

### 4.3 Create New Document
- **Method**: `POST /api/documents`
- **Headers**: `Content-Type: application/json`
- **Request Body**:
  ```json
  {
    "title": "Quarterly Objectives",
    "content": "Key goals include scaling model latency and reducing token consumption."
  }
  ```
- **Responses**:
  - `201 Created`: Returns created `DocumentResponse` with `Location` header pointing to `/api/documents/{id}`
  - `400 Bad Request`: Validation failure on missing title or content

### 4.4 Update Document
- **Method**: `PUT /api/documents/{id}`
- **Parameters**: `id` (GUID in route)
- **Request Body**:
  ```json
  {
    "title": "Updated Title",
    "content": "Updated document body content..."
  }
  ```
- **Responses**:
  - `200 OK`: Returns updated `DocumentResponse`
  - `400 Bad Request`: Validation failure
  - `404 Not Found`: Document does not exist

### 4.5 Delete Document
- **Method**: `DELETE /api/documents/{id}`
- **Responses**:
  - `204 NoContent`: Successfully removed
  - `404 Not Found`: Document does not exist

### 4.6 Upload Document (.pdf / .txt)
- **Method**: `POST /api/documents/upload`
- **Headers**: `Content-Type: multipart/form-data`
- **Body**: `file` (Binary file stream)
- **Validation Rules**:
  - Must not be empty.
  - Maximum size: $10\text{ MB}$ (`10 * 1024 * 1024` bytes).
  - Allowed extensions: `.pdf`, `.txt`.
  - Must contain extractable, selectable text.
- **Responses**:
  - `201 Created`: Returns parsed `DocumentResponse`
  - `400 Bad Request`: Scanned/empty file or unsupported format

### 4.7 Analyze Document with AI
- **Method**: `POST /api/documents/{id}/analysis`
- **Parameters**: `id` (GUID in route)
- **Responses**:
  - `200 OK`:
    ```json
    {
      "documentId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "modelUsed": "qwen2.5:3b",
      "summary": "This document outlines the migration to local LLM processing.",
      "keyPoints": [
        "Data stays on-premise without external API fees",
        "Ollama handles concurrent inferences efficiently"
      ],
      "candidateTasks": [
        {
          "title": "Configure GPU memory allocation for Ollama",
          "context": "Mentioned under Infrastructure sizing section"
        }
      ],
      "candidateDecisions": [
        {
          "decision": "Adopted qwen2.5:3b as standard model",
          "context": "Balancing speed and accuracy for document extraction"
        }
      ],
      "candidateIssues": [
        {
          "issue": "High concurrency could cause response latency degradation",
          "severity": "Medium"
        }
      ]
    }
    ```
  - `400 Bad Request`: Document has empty content
  - `404 Not Found`: Document does not exist
  - `503 Service Unavailable`: AI service or Ollama offline
  - `504 Gateway Timeout`: AI inference exceeded configured timeout (120s)

---

## 5. Database Configuration & EF Core Migrations

### 5.1 Connection String Setup
In `backend/src/AIW.Api/appsettings.Development.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost\\DEVSQL;Database=AIW_Db;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "AiService": {
    "BaseUrl": "http://localhost:8000",
    "TimeoutSeconds": 120
  }
}
```

### 5.2 Migration Commands
Execute all EF Core CLI commands from the workspace root:

```bash
# Add a new migration
dotnet ef migrations add <MigrationName> \
  --project backend/src/AIW.Infrastructure \
  --startup-project backend/src/AIW.Api \
  --output-dir Persistence/Migrations

# Apply migrations to database
dotnet ef database update \
  --project backend/src/AIW.Infrastructure \
  --startup-project backend/src/AIW.Api

# Generate SQL script without applying
dotnet ef migrations script \
  --project backend/src/AIW.Infrastructure \
  --startup-project backend/src/AIW.Api
```
