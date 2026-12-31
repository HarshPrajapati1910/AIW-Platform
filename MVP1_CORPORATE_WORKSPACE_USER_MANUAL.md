# AIW-Platform MVP1 Corporate Workspace User Manual

**Audience:** Project managers, architects, developers, testers, and administrators using the MVP1 local deployment  
**Frontend:** Angular 19  
**Backend:** ASP.NET Core 9  
**AI service:** FastAPI, LangGraph, and Ollama  
**Default local URLs:**

| Component | URL |
|---|---|
| Angular application | `http://localhost:4200` |
| ASP.NET Core API | `http://localhost:5200` |
| FastAPI AI service | `http://localhost:8000` |
| Ollama | `http://localhost:11434` |
| Hangfire dashboard | `http://localhost:5200/hangfire` |

---

## 1. What MVP1 Provides

MVP1 has two separate operating modes.

### Personal Sandbox

The Personal Sandbox is the original prototype document workspace. It contains:

- Document creation and editing
- PDF and text document upload
- Document analysis
- Personal code/document review streaming
- The existing `/documents` and `/documents/:id` screens

Use Personal Sandbox for individual document work. Corporate Workspace uses separate workspace, PRD, team, task, and Git audit APIs and should not be used for legacy document-review data.

### Corporate Workspace

Corporate Workspace is the project and engineering lifecycle mode. Open it by selecting **Corporate Workspace** in the top navigation.

One workspace represents one project or tenant and contains:

- A unique workspace ID
- A project name and description
- An optional Git repository URL
- A default branch
- A generated webhook secret
- Team members
- Project documents and AI-generated tasks
- GitHub pull request audit reports

Corporate Workspace is available at:

```text
http://localhost:4200/workspaces
```

Authentication is required. Without a valid login, the route redirects to `/login`.

---

## 2. Start the MVP1 System

MVP1 is a multi-service application. Start each component in the order below.

### 2.1 Start SQL Server

Configure the `DefaultConnection` connection string for SQL Server and run the EF Core migrations. The API also uses SQL Server for Hangfire jobs.

### 2.2 Start Ollama

```powershell
ollama pull qwen2.5:3b
ollama serve
```

### 2.3 Start the AI service

```powershell
cd ai-service
python -m venv venv
.\venv\Scripts\Activate.ps1
pip install -r requirement.txt
uvicorn app.main:app --host 0.0.0.0 --port 8000 --reload
```

Confirm `http://localhost:8000/health` responds successfully.

### 2.4 Start the backend

```powershell
cd backend\src\AIW.Api
dotnet restore
dotnet run
```

Confirm:

- API: `http://localhost:5200`
- OpenAPI: `http://localhost:5200/openapi/v1.json`
- Scalar UI: `http://localhost:5200/scalar/v1`
- Hangfire: `http://localhost:5200/hangfire`

### 2.5 Start the frontend

```powershell
cd frontend
npm install
npm start
```

Open `http://localhost:4200`.

---

## 3. Login and Authentication

Use the login screen to authenticate.

After login:

- The JWT token is stored in the application auth session.
- The frontend sends it as `Authorization: Bearer <token>` on protected API requests.
- Personal Sandbox and Corporate Workspace both require authentication.
- Logout clears the session and returns the browser to `/login`.

Do not manually place the JWT into local storage when using the application. The configured `AuthService` session is the source of authentication state.

---

## 4. Dual-Mode Navigation

The top navigation contains two modes:

- **Personal Sandbox**
  - Opens legacy document routes such as `/documents`
  - Uses `/api/documents` APIs
- **Corporate Workspace**
  - Opens `/workspaces`
  - Uses `/api/workspaces` and workspace-related APIs

Corporate mode does not call the legacy `/api/documents` endpoints.

Use Personal Sandbox for general document editing. Use Corporate Workspace for:

- PRD-driven planning
- Team allocation
- Engineering task management
- GitHub pull request audits
- Traceability between generated tasks and source changes

---

## 5. Workspace Header

The workspace header is the control bar for the active project.

### 5.1 Workspace Selector

Use the **Workspace** dropdown to switch projects.

When a workspace is selected, the application loads:

- Team roster
- Project documents
- Kanban tasks
- Git PR audit reports

Changing workspaces clears polling for the previous workspace and starts data loading for the newly selected workspace.

### 5.2 Create a Workspace

Select **+ New Workspace**.

Available fields:

| Field | Purpose | Required |
|---|---|---|
| Workspace Name | Project display name | Yes |
| Git Repo URL | Repository cloned and audited for the project | Optional |
| Default Branch | Repository branch used by project automation | Yes; defaults to `main` |
| Description | Short project description | Optional |

Select **Create** to add the workspace.

The backend generates:

- A unique workspace ID
- A unique webhook secret
- A `main` default branch when no branch is supplied

After creation, the new workspace becomes the active workspace.

### 5.3 Webhook URL

The header displays the workspace webhook URL:

```text
/api/webhooks/github/{workspaceId}
```

Its purpose is to receive GitHub pull request events and enqueue a background code audit.

GitHub cannot call a private `localhost` address directly. For local MVP1 use, expose the backend through a public HTTPS tunnel or deploy the API to a reachable host. Examples of the resulting public URL are:

```text
https://your-tunnel.example/api/webhooks/github/{workspaceId}
https://mvp1-server.example/api/webhooks/github/{workspaceId}
```

Use **Copy** in the header to copy the relative workspace URL. Replace the backend origin with your reachable public origin before adding the URL to GitHub.

### 5.4 Webhook Secret

The workspace secret is used to verify that incoming webhook data was signed by GitHub and was not modified in transit.

GitHub sends the HMAC-SHA256 signature in:

```text
X-Hub-Signature-256: sha256=...
```

The backend computes the HMAC using:

- The exact raw webhook request body
- The workspace webhook secret

A valid signature is required. An invalid signature is rejected with HTTP `401`.

Use **Copy** beside the secret and paste the same value into the GitHub webhook **Secret** field. Do not expose or commit the secret. Copying the secret from the UI is intended for administrator setup only.

---

## 6. Configure the GitHub Webhook

GitHub webhook setup is the final step for connecting pull requests to Corporate Workspace audits.

### 6.1 Add the Webhook

In the target GitHub repository:

1. Open **Settings**.
2. Open **Webhooks**.
3. Select **Add webhook**.
4. Set **Payload URL** to the public HTTPS webhook URL.
5. Set **Content type** to `application/json`.
6. Paste the exact workspace secret into **Secret**.
7. Select **Let me select individual events**.
8. Enable **Pull requests**.
9. Ensure the webhook is active.
10. Save.

The backend ignores all events except `pull_request`.

### 6.2 Supported Pull Request Actions

The webhook enqueues audits only for:

- `opened`
- `synchronize`
- `reopened`

Ignored:

- Closed pull requests
- Commented pull requests
- Label-only changes
- Non-pull-request events

### 6.3 Pull Request and Task Linking

The webhook extracts a task code from the pull request title or branch name.

Supported task codes look like:

```text
AIW-101
AIW-217
```

Examples:

```text
feat/AIW-101-stripe-billing
Fix AIW-217 validation
```

If a matching task exists in the active workspace:

- The audit is linked to that task through `workTaskId`.
- The audit appears with a task badge.
- If the task is `InProgress`, receiving a valid audit moves it to `InReview`.

Duplicate audits are prevented when the same workspace, commit SHA, and pull request number are already recorded.

### 6.4 Public Reachability

For local development:

1. Start the backend on port `5200`.
2. Create an HTTPS tunnel for port `5200`.
3. Copy the generated public origin.
4. Set the GitHub Payload URL to:

```text
https://<public-host>/api/webhooks/github/<workspace-id>
```

5. Keep the tunnel and backend running while GitHub sends events.

GitHub delivery logs should show HTTP `202 Accepted` for a valid pull request event.

---

## 7. Four Workspace Tabs

Select a tab beneath the workspace header:

1. **Kanban Board**
2. **PRD AI Planner**
3. **Team Roster**
4. **Git PR Audits**

Each tab reads from the selected workspace only.

---

## 8. Kanban Board

The **Kanban Board** tab displays AI-generated or manually retained project tasks.

### 8.1 Board Columns

| Column | Status sent to the backend |
|---|---|
| Backlog | `Backlog` |
| In Progress | `InProgress` |
| In Review | `InReview` |
| Verified | `Verified` |

These statuses are exact API values. Do not use spacing or alternative capitalization in API requests.

### 8.2 Task Card Details

Each card shows:

- **Task Code:** for example `AIW-101`
- **Task Title**
- **Description**
- **Required Role:** typically `Developer` or `Tester`
- **Skill Tags:** technologies or competencies
- **Acceptance Criteria:** expanded with the card's show/hide control
- **Assigned Member:** the selected team member, if assigned
- **Status Dropdown:** changes the task status

### 8.3 Move a Task

Use the status dropdown on a card:

1. Select a task status.
2. The board updates immediately as an optimistic UI change.
3. The frontend sends:

```text
PATCH /api/workspaces/{workspaceId}/tasks/{taskId}/status
```

4. Request body:

```json
{
  "status": "InProgress"
}
```

If the backend request succeeds, the new status remains. If it fails, the frontend restores the previous status.

### 8.4 Recommended Workflow

1. Start with generated tasks in **Backlog**.
2. Move work to **In Progress** when development begins.
3. Open a GitHub pull request with the task code in the title or branch name.
4. When the audit webhook is accepted, a linked task can move to **In Review**.
5. Move the task to **Verified** after review criteria are satisfied.

---

## 9. PRD AI Planner

The **PRD AI Planner** separates project requirement planning from Personal Sandbox document review.

Use this tab to:

- Upload a Markdown or text PRD
- Enqueue asynchronous AI planning
- Monitor planning status
- See generated user stories and work tasks on the Kanban board

### 9.1 Supported Files

Supported formats:

- `.md`
- `.txt`

The backend limits uploads to 10 MB.

Not required:

- PDF PRDs are not supported in this MVP upload endpoint.
- Convert PDF content to `.md` or `.txt` before upload.

### 9.2 Upload a PRD

1. Open **PRD AI Planner**.
2. Enter a descriptive feature title.
3. Select a `.md` or `.txt` file.
4. Select **Enqueue AI Task Breakdown**.

The frontend sends multipart form data containing:

```text
title=<feature title>
file=<selected file>
```

The backend stores the PRD in workspace-scoped local blob storage and creates a project document with `Pending` status.

### 9.3 Planning Statuses

| Status | Meaning |
|---|---|
| `Pending` | Document uploaded and waiting for a Hangfire worker |
| `Processing` | The planner is reading the PRD and generating tasks |
| `Completed` | Planning finished and tasks were persisted |
| `Failed` | Planning could not complete; details are shown in `Planning Error` |

MVP1 refreshes workspace data every 5 seconds while at least one document is `Pending` or `Processing`.

Polling automatically stops when all documents are `Completed` or `Failed`.

After a successful plan, open **Kanban Board** to review generated tasks.

### 9.4 What the AI Planner Uses

The planning job sends:

- The workspace ID
- Project document ID
- Document title
- PRD text
- Existing workspace team members
- Member roles
- Member skills

The AI returns:

- Task codes such as `AIW-101`
- Story IDs such as `US-01`
- Task title and description
- Required role
- Skill tags
- Acceptance criteria
- Best-effort assigned member ID

The implementation serializes the AI result into persisted work tasks.

### 9.5 Planning Failures

The UI shows the backend planning error for a failed document.

Common causes:

- Ollama is not running
- The configured model is not installed
- The AI service is unavailable
- Internal AI API authentication failed
- The PRD text could not be read or planned

Check:

1. `http://localhost:8000/health`
2. Ollama model availability
3. AI service logs
4. API and Hangfire logs
5. SQL Server availability

---

## 10. Team Roster

The **Team Roster** tab defines who can receive AI-allocated work.

### 10.1 Add a Member

Enter:

- Full Name
- Work Email
- Role
- Comma-separated skills

Supported MVP1 roles:

| Role | Typical use |
|---|---|
| `Developer` | Implementation tasks |
| `Tester` | Testing and QA tasks |
| `Architect` | Architecture and design tasks |
| `ProjectManager` | Planning and coordination tasks |
| `WorkspaceOwner` | Owner role returned by some backend operations |

Examples of skills:

```text
C#, .NET, Angular, SQL Server
Playwright, Selenium, API Testing
System Design, Security, Azure
```

Select **Add to Workspace Roster**.

Adding a member is restricted to the workspace owner in the backend.

### 10.2 Roster and AI Planning

Before uploading a PRD:

- Add developers and testers
- Use accurate role values
- Include useful skill tags
- Confirm names and emails are correct

The planner receives the roster and can assign a generated task to a matching team member. Assignment is not guaranteed; it depends on the AI result and valid member IDs.

### 10.3 Roster and PR Audits

The roster is useful for future assignment and task ownership. Git PR auditing primarily uses:

- The linked task code
- Linked task acceptance criteria
- Repository, branch, and commit information

---

## 11. Git PR Audits

The **Git PR Audits** tab is separate from the Personal Sandbox code-review dashboard.

Use it to review formal pull request audit reports generated from GitHub webhook events.

### 11.1 Audit Card Data

Each audit card shows:

- **Pull Request Number:** for example `PR #42`
- **Branch Name**
- **Short Commit SHA:** first 7 characters
- **Executive Summary**
- **Creation Time**
- **Linked Task Badge:** displayed when `workTaskId` is present

Selecting **View traceability JSON** expands the structured audit result.

### 11.2 What the Audit Contains

The backend sends repository context to the AI service:

- Workspace ID
- Optional work task ID
- Linked task title
- Acceptance criteria
- Repository URL
- Branch name
- Commit SHA
- Pull request number

The AI service:

1. Shallowly clones or fetches the repository snapshot for the branch.
2. Collects supported source files.
3. Creates review input containing the PR and linked acceptance criteria.
4. Runs the LangGraph review workflow.
5. Returns structured audit JSON.
6. Persists the JSON in the corporate workspace audit report.

Supported source extensions include:

- `.cs`
- `.py`
- `.ts`
- `.html`
- `.sql`
- `.js`

The repository is ephemeral. It is used for the audit and removed after the audit process, rather than being stored by the MVP1 audit database.

### 11.3 Traceability Viewer

The expandable traceability viewer shows the AI audit result JSON.

Use it to inspect:

- Audit metadata
- Findings
- Requirement or acceptance-criteria relationships
- Security, performance, architecture, or synthesis information included by the review graph

If the stored value is valid JSON, the UI formats it for readability. If it is plain text or malformed JSON, the UI displays the original value.

### 11.4 Refresh Behavior

Workspace data is loaded when:

- The workspace shell first opens
- A workspace is selected
- A PRD planning poll refresh runs

After a webhook creates an audit, switch workspaces or refresh PRD planning if needed. Reopen or refresh **Git PR Audits** to load the latest reports.

---

## 12. Hangfire Background Processing

MVP1 uses Hangfire and SQL Server to run two asynchronous jobs:

1. PRD planning
2. Git PR auditing

Open `http://localhost:5200/hangfire` in development to inspect:

- Enqueued jobs
- Processing jobs
- Succeeded jobs
- Failed jobs
- Retry history

The local Hangfire server is configured with one worker. This prevents simultaneous heavy local LLM operations from exhausting RAM or VRAM.

Do not run PRD and PR audit jobs concurrently with high model loads.

---

## 13. Complete MVP1 Walkthrough

Use this sequence for an end-to-end MVP1 demonstration.

### Step 1: Authenticate

Register or log in and confirm the top navigation is visible.

### Step 2: Open Corporate Workspace

Select **Corporate Workspace**.

### Step 3: Create a Workspace

Enter:

- Name
- Description
- Git repository URL
- Default branch

Copy the generated webhook URL and webhook secret.

### Step 4: Add the Team

Open **Team Roster**.

Add at least:

- One Developer
- One Tester
- An Architect or Project Manager if required

Add accurate skills.

### Step 5: Upload a PRD

Open **PRD AI Planner**.

Upload a Markdown or text PRD and assign a feature title.

Watch status change:

```text
Pending -> Processing -> Completed
```

If it reaches `Failed`, inspect the planning error.

### Step 6: Review Tasks

Open **Kanban Board**.

Confirm:

- Tasks appear in `Backlog`
- Task codes exist
- Required roles are visible
- Skill tags exist
- Acceptance criteria expand correctly
- Member assignments are visible

Move selected tasks to `In Progress`.

### Step 7: Configure GitHub

Create or update the repository webhook:

- Use the public webhook URL
- Use the workspace secret
- Enable pull request events

Create a pull request using the task code in the branch or title.

Example:

```text
Branch: feat/AIW-101-stripe-checkout
Title: Implement AIW-101 Stripe checkout
```

The webhook should link the PR to task `AIW-101` and move a linked `InProgress` task to `InReview`.

### Step 8: Inspect the Audit

Open **Git PR Audits**.

Confirm:

- The PR number is displayed
- The branch is displayed
- The commit is shown in short SHA format
- The executive summary is present
- The linked task badge is present
- Expandable traceability JSON is available

Move the task to `Verified` after the audit and team review are complete.

---

## 14. API Reference

All corporate workspace APIs require a bearer JWT unless marked otherwise.

### Workspaces

| Method | Endpoint | Purpose |
|---|---|---|
| `GET` | `/api/workspaces` | List accessible workspaces |
| `POST` | `/api/workspaces` | Create a workspace |
| `GET` | `/api/workspaces/{workspaceId}/members` | List team members |
| `POST` | `/api/workspaces/{workspaceId}/members` | Add a team member |

### PRD Planning

| Method | Endpoint | Purpose |
|---|---|---|
| `POST` | `/api/workspaces/{workspaceId}/documents/upload-and-plan` | Upload PRD and enqueue planning |
| `GET` | `/api/workspaces/{workspaceId}/documents` | List project documents |
| `GET` | `/api/workspaces/{workspaceId}/tasks` | List tasks |
| `PATCH` | `/api/workspaces/{workspaceId}/tasks/{taskId}/status` | Change task status |

### Audits and Webhooks

| Method | Endpoint | Purpose |
|---|---|---|
| `GET` | `/api/workspaces/{workspaceId}/audits` | List Git PR audit reports |
| `POST` | `/api/webhooks/github/{workspaceId}` | Receive GitHub pull request webhook |

The webhook endpoint is anonymous so GitHub can call it, but it validates the workspace and HMAC signature.

---

## 15. Troubleshooting

### Corporate Workspace Redirects to Login

- Confirm login succeeded.
- Confirm the JWT session exists.
- Confirm `/api/auth/login` is reachable.
- Confirm the backend JWT issuer and audience configuration match.

### Workspace List Is Empty

- Confirm the current user owns or belongs to a workspace.
- Create a new workspace.
- Confirm SQL Server migrations were applied.
- Confirm the API can reach SQL Server.

### PRD Upload Returns an Error

- Confirm the file extension is `.md` or `.txt`.
- Confirm the file is under 10 MB.
- Confirm a title is supplied or use the file name.
- Confirm the API and AI service are running.

### PRD Remains `Pending`

- Open `/hangfire`.
- Confirm the Hangfire SQL Server connection works.
- Confirm a Hangfire server worker is active.
- Check backend logs for dispatcher or database errors.

### PRD Changes to `Failed`

Review the error shown under the project document.

Most commonly:

- Ollama is unreachable
- The model is missing
- The AI API key/internal key mismatch exists
- AI response parsing failed

### GitHub Webhook Receives `401`

- Confirm the GitHub secret exactly matches the workspace webhook secret.
- Confirm GitHub sends `X-Hub-Signature-256`.
- Confirm GitHub sends `application/json`.
- Copy the secret again after recreating or changing the workspace.

### GitHub Webhook Receives `404`

- Confirm the workspace ID exists.
- Confirm the Payload URL contains the exact ID.
- Confirm `/api/webhooks/github/{workspaceId}` is reachable externally.

### Pull Request Is Ignored

Check GitHub delivery headers and request JSON:

- Header `X-GitHub-Event` must be `pull_request`.
- Action must be `opened`, `synchronize`, or `reopened`.
- The PR must belong to the repository configured for the workspace.

### Audit Is Missing

- Confirm Hangfire processed the Git audit job successfully.
- Confirm the repository URL is accessible.
- Confirm the branch can be cloned.
- Confirm supported source files exist.
- Confirm the commit SHA and PR number are unique.
- Refresh workspace data or reselect the workspace.

### Task Was Not Linked

Ensure the pull request title or branch contains an exact task code, for example `AIW-101`.

The task code must belong to the active workspace.

### Text or Button Has Poor Contrast

Workspace components use the dark-slate theme:

- Slate background: `#020617`, `#0f172a`
- Indigo active controls: `#4f46e5`
- Main text: `#e2e8f0`
- Muted text: `#94a3b8`

If text appears low-contrast after a frontend style update:

1. Inspect for a browser-default `button` or `input` background.
2. Add a component-scoped explicit `background` and `color`.
3. Keep active controls white-on-indigo.
4. Keep inactive controls light text-on-slate.

---

## 16. Security Guidance

- Keep webhook secrets private.
- Use HTTPS for public webhook endpoints.
- Do not commit JWTs or webhook secrets.
- Restrict GitHub repository access appropriately.
- Use private repository credentials only in secured infrastructure.
- In production, replace local blob storage and local Ollama with approved enterprise storage and model infrastructure.
- Treat the webhook endpoint as public but signature-verified.
- Review audit reports for AI output and verify findings before engineering approval.

---

## 17. MVP1 Boundaries

MVP1 is asynchronous and local-first. It does not yet provide:

- Enterprise identity federation
- Signed audit certificates
- PDF audit export
- Full approval workflows
- Real-time WebSocket audit updates
- Multi-tenant workspace policy enforcement beyond the implemented MVP
- Automatic task reassignment after roster changes
- Production-secret management
- Cloud blob storage

AI-generated plans and audit findings are decision-support artifacts. A project owner or engineer should review the output before production use.
