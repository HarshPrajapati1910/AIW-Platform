# Frontend & Components Architecture Guidelines

This document provides complete technical guidelines, component architectural patterns, state management standards, and implementation references for the **AIW-Platform** Angular frontend.

---

## 1. Technical Overview

The AIW-Platform frontend is built with **Angular 19** using modern, standard-setting paradigms:
- **Standalone Components**: 100% NgModule-free architecture.
- **Angular Signal Reactivity**: State, inputs, outputs, and computed derivations utilize native Angular Signals (`signal()`, `computed()`, `input()`, `output()`).
- **Component Input Binding**: Route parameters (e.g., `:id`) are bound directly into component signal inputs using `withComponentInputBinding()`.
- **Pure Vanilla SCSS**: Fully bespoke styling and design tokens without third-party utility dependencies.
- **Modern Test Runner**: Configured with Vitest for fast, resilient testing.

---

## 2. Directory & Architecture Structure

```plaintext
frontend/src/app/
├── app.config.ts                         # Application providers & router configuration
├── app.routes.ts                         # Client-side route declarations
├── app.ts / app.html / app.scss          # Root shell component
└── features/
    └── documents/                        # Documents Feature Module
        ├── models/
        │   └── document.model.ts         # TypeScript contracts for documents & AI analysis
        ├── services/
        │   └── document.service.ts       # Central HTTP service communicating with /api
        ├── pages/
        │   ├── document-list/            # Document gallery, search & drag-and-drop ingestion
        │   │   ├── document-list.component.ts
        │   │   ├── document-list.component.html
        │   │   ├── document-list.component.scss
        │   │   └── document-list.component.spec.ts
        │   └── document-editor/          # Real-time editor, metrics, auto-save & AI triggers
        │       ├── document-editor.component.ts
        │       ├── document-editor.component.html
        │       ├── document-editor.component.scss
        │       └── document-editor.component.spec.ts
        └── components/
            └── analysis-drawer/          # Slide-out intelligence drawer with checklist actions
                ├── analysis-drawer.component.ts
                ├── analysis-drawer.component.html
                ├── analysis-drawer.component.scss
                └── analysis-drawer.component.spec.ts
```

---

## 3. Core Reactivity & Signals Pattern

The frontend deliberately avoids legacy Angular 2-16 patterns (such as `@Input()`, `@Output()`, `ngOnChanges`, and manual subscription tracking for UI states). Instead, it adopts **Angular Signals**:

### 3.1 State Declaration (`signal`)
Use `signal<T>()` for local mutable state:
```typescript
readonly title = signal<string>('Untitled Document');
readonly isLoading = signal<boolean>(false);
readonly acceptedTaskTitles = signal<Set<string>>(new Set<string>());
```

To update signals:
- **Direct overwrite**: `this.title.set('New Title');`
- **Functional update**: 
  ```typescript
  this.acceptedTaskTitles.update((prevSet) => {
    const nextSet = new Set(prevSet);
    nextSet.add(task.title);
    return nextSet;
  });
  ```

### 3.2 Derived State (`computed`)
Derive values reactively with automatic memoization:
```typescript
// Dynamically compute dirty state by comparing with original snapshot
readonly isDirty = computed(() => {
  return (
    this.title() !== this.initialTitle() ||
    this.content() !== this.initialContent()
  );
});

// Real-time word count calculation
readonly wordCount = computed(() => {
  const text = this.content().trim();
  if (!text) return 0;
  return text.split(/\s+/).length;
});
```

### 3.3 Signal Inputs & Outputs
Component communication is strictly typed via signal inputs and event outputs:
```typescript
// Child component contract
readonly analysis = input<DocumentAnalysis | null>(null);
readonly isAnalyzing = input<boolean>(false);
readonly taskAccepted = output<CandidateTask>();
```

---

## 4. Component Implementations & Guidelines

### 4.1 `DocumentListComponent` (Pages Tier)
**File**: [`src/app/features/documents/pages/document-list/document-list.component.ts`](file:///f:/AI%20Agent%20Projects/AIW-Platform/frontend/src/app/features/documents/pages/document-list/document-list.component.ts)

#### Primary Responsibilities:
- Fetch and display all saved documents in an interactive responsive grid.
- Provide instant, client-side keyword filtering across both titles and preview snippets.
- Support native drag-and-drop file ingestion (.pdf, .txt) alongside standard file picker selection.
- Manage document deletion with user confirmation.

#### Key State Signals & Computeds:
```typescript
readonly documents = signal<DocumentListItem[]>([]);
readonly isLoading = signal<boolean>(true);
readonly errorMessage = signal<string | null>(null);
readonly searchQuery = signal<string>('');
readonly isUploading = signal<boolean>(false);
readonly uploadError = signal<string | null>(null);
readonly isDragOver = signal<boolean>(false);

// Filtered subset based on real-time search query
readonly filteredDocuments = computed(() => {
  const query = this.searchQuery().toLowerCase().trim();
  const list = this.documents();
  if (!query) return list;

  return list.filter(
    (doc) =>
      doc.title.toLowerCase().includes(query) ||
      doc.preview.toLowerCase().includes(query)
  );
});
```

#### Drag & Drop Ingestion Mechanics:
```typescript
onDrop(event: DragEvent): void {
  event.preventDefault();
  this.isDragOver.set(false);
  if (event.dataTransfer && event.dataTransfer.files.length > 0) {
    this.uploadFile(event.dataTransfer.files[0]);
  }
}

uploadFile(file: File): void {
  const allowedExtensions = ['.pdf', '.txt'];
  const ext = file.name.substring(file.name.lastIndexOf('.')).toLowerCase();
  if (!allowedExtensions.includes(ext)) {
    this.uploadError.set('Only .pdf and .txt files are supported.');
    return;
  }

  this.isUploading.set(true);
  this.documentService.uploadFile(file).subscribe({
    next: (createdDoc) => {
      this.isUploading.set(false);
      this.router.navigate(['/documents', createdDoc.id]);
    },
    error: (err) => {
      this.uploadError.set(err?.error?.message || 'Failed to upload document file.');
      this.isUploading.set(false);
    }
  });
}
```

---

### 4.2 `DocumentEditorComponent` (Pages Tier)
**File**: [`src/app/features/documents/pages/document-editor/document-editor.component.ts`](file:///f:/AI%20Agent%20Projects/AIW-Platform/frontend/src/app/features/documents/pages/document-editor/document-editor.component.ts)

#### Primary Responsibilities:
- Serve both new document creation (`/documents/new`) and editing (`/documents/:id`).
- Track dirty state comparing current `title`/`content` with `initialTitle`/`initialContent`.
- Provide live character and word count statistics.
- Pre-save uncommitted document updates prior to running AI inference.
- Accept AI-generated tasks and append markdown checklist items into the document body.

#### Route Param Binding:
Enabled via `withComponentInputBinding()` in `app.config.ts`:
```typescript
// Automatically populated from route :id
readonly id = input<string | undefined>();
readonly isEditMode = computed(() => !!this.id() && this.id() !== 'new');
```

#### Pre-Analysis Auto-Save Workflow:
```typescript
triggerAnalysis(): void {
  if (this.isDirty() || !this.isEditMode()) {
    // Force a save first so the AI analyzes the latest text revision
    const request = { title: this.title().trim(), content: this.content() };
    const saveObs = (this.isEditMode() && this.id())
      ? this.documentService.update(this.id()!, request)
      : this.documentService.create(request);

    saveObs.subscribe({
      next: (saved) => {
        this.initialTitle.set(saved.title);
        this.initialContent.set(saved.content);
        if (!this.isEditMode()) {
          this.router.navigate(['/documents', saved.id]);
        }
        this.runAiAnalysis(saved.id);
      }
    });
  } else {
    this.runAiAnalysis(this.id()!);
  }
}
```

#### Checklist Appending Logic:
```typescript
onTaskAccepted(task: CandidateTask): void {
  const currentContent = (this.content() || '').trimEnd();
  const taskLine = `- [ ] ${task.title}`;
  const header = '### Action Items';

  let updatedContent = '';
  if (currentContent.includes(header)) {
    updatedContent = `${currentContent}\n${taskLine}`;
  } else if (currentContent.length > 0) {
    updatedContent = `${currentContent}\n\n${header}\n${taskLine}`;
  } else {
    updatedContent = `${header}\n${taskLine}`;
  }

  this.content.set(updatedContent);
}
```

---

### 4.3 `AnalysisDrawerComponent` (Presentation Tier)
**File**: [`src/app/features/documents/components/analysis-drawer/analysis-drawer.component.ts`](file:///f:/AI%20Agent%20Projects/AIW-Platform/frontend/src/app/features/documents/components/analysis-drawer/analysis-drawer.component.ts)

#### Primary Responsibilities:
- Render structured intelligence extracted by the local LLM.
- Provide multi-tab filtering: `all`, `summary`, `tasks`, `decisions`, `issues`.
- Provide one-click clipboard copying of the executive summary and key takeaways.
- Prevent duplicate additions to the document checklist via local Set tracking.

#### Component Contract:
```typescript
export type InsightTab = 'all' | 'summary' | 'tasks' | 'decisions' | 'issues';

@Component({
  selector: 'app-analysis-drawer',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './analysis-drawer.component.html',
  styleUrls: ['./analysis-drawer.component.scss']
})
export class AnalysisDrawerComponent {
  readonly analysis = input<DocumentAnalysis | null>(null);
  readonly isAnalyzing = input<boolean>(false);
  readonly errorMessage = input<string | null>(null);

  readonly closeDrawer = output<void>();
  readonly reanalyze = output<void>();
  readonly taskAccepted = output<CandidateTask>();

  readonly activeTab = signal<InsightTab>('all');
  readonly copiedState = signal<boolean>(false);
  readonly acceptedTaskTitles = signal<Set<string>>(new Set<string>());
}
```

---

## 5. Domain Models & Contracts

**File**: [`src/app/features/documents/models/document.model.ts`](file:///f:/AI%20Agent%20Projects/AIW-Platform/frontend/src/app/features/documents/models/document.model.ts)

```typescript
export interface DocumentListItem {
  id: string;
  title: string;
  preview: string;
  updatedAt: string;
}

export interface Document {
  id: string;
  title: string;
  content: string;
  createdAt: string;
  updatedAt: string;
}

export interface CreateDocumentRequest {
  title: string;
  content: string;
}

export interface UpdateDocumentRequest {
  title: string;
  content: string;
}

export interface CandidateTask {
  title: string;
  context: string;
}

export interface CandidateDecision {
  decision: string;
  context: string;
}

export interface CandidateIssue {
  issue: string;
  severity: 'High' | 'Medium' | 'Low' | string;
}

export interface DocumentAnalysis {
  documentId: string;
  modelUsed: string;
  summary: string;
  keyPoints: string[];
  candidateTasks: CandidateTask[];
  candidateDecisions: CandidateDecision[];
  candidateIssues: CandidateIssue[];
}
```

---

## 6. HTTP Service Architecture & Proxy Configuration

### 6.1 `DocumentService`
**File**: [`src/app/features/documents/services/document.service.ts`](file:///f:/AI%20Agent%20Projects/AIW-Platform/frontend/src/app/features/documents/services/document.service.ts)

Uses modern dependency injection via `inject(HttpClient)`:
```typescript
@Injectable({ providedIn: 'root' })
export class DocumentService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/documents';

  getAll(): Observable<DocumentListItem[]> {
    return this.http.get<DocumentListItem[]>(this.baseUrl);
  }

  getById(id: string): Observable<Document> {
    return this.http.get<Document>(`${this.baseUrl}/${id}`);
  }

  create(request: CreateDocumentRequest): Observable<Document> {
    return this.http.post<Document>(this.baseUrl, request);
  }

  update(id: string, request: UpdateDocumentRequest): Observable<Document> {
    return this.http.put<Document>(`${this.baseUrl}/${id}`, request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }

  uploadFile(file: File): Observable<Document> {
    const formData = new FormData();
    formData.append('file', file);
    return this.http.post<Document>(`${this.baseUrl}/upload`, formData);
  }

  analyze(id: string): Observable<DocumentAnalysis> {
    return this.http.post<DocumentAnalysis>(`${this.baseUrl}/${id}/analysis`, {});
  }
}
```

### 6.2 Reverse Proxy Configuration (`proxy.conf.json`)
To bypass CORS issues in development, Angular CLI is configured to forward `/api` requests:
```json
{
  "/api": {
    "target": "http://localhost:5200",
    "secure": false,
    "changeOrigin": true,
    "logLevel": "debug"
  }
}
```

---

## 7. Testing Guidelines with Vitest

Unit tests use the Vitest test runner for sub-second test execution. Tests verify signal derivation and DOM bindings:

```typescript
describe('DocumentEditorComponent', () => {
  it('should compute isDirty accurately when content changes', () => {
    const fixture = TestBed.createComponent(DocumentEditorComponent);
    const component = fixture.componentInstance;

    component.initialContent.set('Initial Text');
    component.content.set('Initial Text');
    expect(component.isDirty()).toBe(false);

    component.content.set('Modified Text');
    expect(component.isDirty()).toBe(true);
  });
});
```

To run frontend tests:
```bash
npm run test
```
