import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { WorkspaceStore } from '../../../core/stores/workspace.store';
import { KanbanBoardComponent } from '../kanban-board/kanban-board.component';
import { TeamRosterComponent } from '../team-roster/team-roster.component';

@Component({
  selector: 'app-workspace-shell',
  standalone: true,
  imports: [CommonModule, FormsModule, KanbanBoardComponent, TeamRosterComponent],
  templateUrl:  './workspace-shell.component.html',
  styleUrl: './workspace-shell.component.scss'
})
export class WorkspaceShellComponent implements OnInit, OnDestroy {
  readonly store = inject(WorkspaceStore);

  readonly activeTab = signal<'board' | 'planner' | 'team' | 'audits'>('board');
  readonly showNewModal = signal(false);
  readonly selectedFile = signal<File | null>(null);
  readonly uploading = signal(false);
  readonly expandedAuditId = signal<string | null>(null);
  readonly copyStatus = signal<string | null>(null);

  newWsName = '';
  newWsRepo = '';
  newWsDesc = '';
  newWsDefaultBranch = 'main';
  prdTitle = '';

  ngOnInit(): void {
    this.store.loadWorkspaces();
  }

  ngOnDestroy(): void {
    this.store.ngOnDestroy();
  }

  onSelectWorkspace(event: Event): void {
    const id = (event.target as HTMLSelectElement).value;
    if (id) this.store.selectWorkspace(id);
  }

  async onCreateWorkspace(): Promise<void> {
    if (!this.newWsName.trim()) return;
    await this.store.createWorkspace({
      name: this.newWsName.trim(),
      gitRepoUrl: this.newWsRepo.trim() || undefined,
      description: this.newWsDesc.trim() || undefined,
      defaultBranch: this.newWsDefaultBranch.trim() || 'main'
    });
    this.newWsName = '';
    this.newWsRepo = '';
    this.newWsDesc = '';
    this.newWsDefaultBranch = 'main';
    this.showNewModal.set(false);
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile.set(input.files?.[0] ?? null);
  }

  async onUploadPrd(): Promise<void> {
    const file = this.selectedFile();
    if (!file) return;
    this.uploading.set(true);
    try {
      await this.store.uploadPrd(this.prdTitle.trim() || file.name, file);
      this.prdTitle = '';
      this.selectedFile.set(null);
    } finally {
      this.uploading.set(false);
    }
  }

  async copyText(value: string, label: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(value);
      this.copyStatus.set(`${label} copied`);
    } catch {
      this.copyStatus.set(`Could not copy ${label}`);
    }
  }

  toggleAudit(auditId: string): void {
    this.expandedAuditId.update(current => current === auditId ? null : auditId);
  }

  formatTraceability(json: string | undefined): string {
    if (!json) return '{}';
    try {
      return JSON.stringify(JSON.parse(json), null, 2);
    } catch {
      return json;
    }
  }
}