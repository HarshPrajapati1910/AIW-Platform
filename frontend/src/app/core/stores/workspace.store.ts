import { Injectable, computed, inject, OnDestroy, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { WorkspaceApiService } from '../services/workspace-api.service';
import {
  AddTeamMemberRequest,
  CreateWorkspaceRequest,
  GitAuditReport,
  ProjectDocument,
  TaskStatus,
  TeamMember,
  WorkTask,
  Workspace
} from '../models/workspace.model';

@Injectable({ providedIn: 'root' })
export class WorkspaceStore implements OnDestroy {
  private readonly api = inject(WorkspaceApiService);
  private pollTimer: ReturnType<typeof setInterval> | null = null;

  // Writable Signals
  readonly workspaces = signal<Workspace[]>([]);
  readonly activeWorkspaceId = signal<string | null>(null);
  readonly members = signal<TeamMember[]>([]);
  readonly documents = signal<ProjectDocument[]>([]);
  readonly tasks = signal<WorkTask[]>([]);
  readonly audits = signal<GitAuditReport[]>([]);
  readonly loading = signal<boolean>(false);
  readonly error = signal<string | null>(null);

  ngOnDestroy(): void {
    this.stopPolling();
  }

  // Computed Selectors
  readonly activeWorkspace = computed(() =>
    this.workspaces().find(w => w.id === this.activeWorkspaceId()) ?? null
  );

  readonly isPlanningInProgress = computed(() =>
    this.documents().some(d => d.planningStatus === 'Pending' || d.planningStatus === 'Processing')
  );

  readonly backlogTasks = computed(() => this.tasks().filter(t => t.status === 'Backlog'));
  readonly inProgressTasks = computed(() => this.tasks().filter(t => t.status === 'InProgress'));
  readonly inReviewTasks = computed(() => this.tasks().filter(t => t.status === 'InReview'));
  readonly verifiedTasks = computed(() => this.tasks().filter(t => t.status === 'Verified'));

  async loadWorkspaces(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const list = await firstValueFrom(this.api.getWorkspaces());
      this.workspaces.set(list);
      if (list.length > 0 && !this.activeWorkspaceId()) {
        await this.selectWorkspace(list[0].id);
      }
    } catch (err: any) {
      this.error.set(err?.message ?? 'Failed to load workspaces.');
    } finally {
      this.loading.set(false);
    }
  }

  async selectWorkspace(workspaceId: string): Promise<void> {
    this.stopPolling();
    this.activeWorkspaceId.set(workspaceId);
    await this.refreshWorkspaceData();
  }

  async refreshWorkspaceData(): Promise<void> {
    const wsId = this.activeWorkspaceId();
    if (!wsId) return;

    try {
      const [members, docs, tasks, audits] = await Promise.all([
        firstValueFrom(this.api.getMembers(wsId)),
        firstValueFrom(this.api.getDocuments(wsId)),
        firstValueFrom(this.api.getTasks(wsId)),
        firstValueFrom(this.api.getAudits(wsId))
      ]);

      this.members.set(members);
      this.documents.set(docs);
      this.tasks.set(tasks);
      this.audits.set(audits);
      this.error.set(null);
    } catch (err: any) {
      this.error.set(err?.message ?? 'Failed to refresh workspace data.');
    } finally {
      this.managePolling();
    }
  }

  async createWorkspace(req: CreateWorkspaceRequest): Promise<void> {
    const created = await firstValueFrom(this.api.createWorkspace(req));
    this.workspaces.update(list => [created, ...list]);
    await this.selectWorkspace(created.id);
  }

  async addMember(req: AddTeamMemberRequest): Promise<void> {
    const wsId = this.activeWorkspaceId();
    if (!wsId) return;
    const member = await firstValueFrom(this.api.addMember(wsId, req));
    this.members.update(list => [...list, member]);
  }

  async uploadPrd(title: string, file: File): Promise<void> {
    const wsId = this.activeWorkspaceId();
    if (!wsId) return;
    const doc = await firstValueFrom(this.api.uploadPrdAndPlan(wsId, title, file));
    this.documents.update(list => [doc, ...list]);
    this.managePolling();
  }

  async moveTask(taskId: string, newStatus: TaskStatus): Promise<void> {
    const wsId = this.activeWorkspaceId();
    if (!wsId) return;

    // Optimistic UI update
    const previous = this.tasks();
    this.tasks.update(list =>
      list.map(t => (t.id === taskId ? { ...t, status: newStatus } : t))
    );

    try {
      await firstValueFrom(this.api.updateTaskStatus(wsId, taskId, newStatus));
    } catch {
      this.tasks.set(previous); // Rollback on failure
    }
  }

  private managePolling(): void {
    if (this.isPlanningInProgress() && !this.pollTimer) {
      this.pollTimer = setInterval(() => this.refreshWorkspaceData(), 5000);
    } else if (!this.isPlanningInProgress() && this.pollTimer) {
      clearInterval(this.pollTimer);
      this.pollTimer = null;
    }
  }

  private stopPolling(): void {
    if (this.pollTimer) {
      clearInterval(this.pollTimer);
      this.pollTimer = null;
    }
  }
}