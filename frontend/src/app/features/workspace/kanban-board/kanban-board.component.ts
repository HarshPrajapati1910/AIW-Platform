import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { WorkspaceStore } from '../../../core/stores/workspace.store';
import { TaskStatus, WorkTask } from '../../../core/models/workspace.model';

@Component({
  selector: 'app-kanban-board',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './kanban-board.component.html',
  styleUrl: './kanban-board.component.scss'
})
export class KanbanBoardComponent {
  readonly store = inject(WorkspaceStore);
  readonly expandedTaskId = signal<string | null>(null);

  readonly columns: { label: string; status: TaskStatus }[] = [
    { label: 'Backlog', status: 'Backlog' },
    { label: 'In Progress', status: 'InProgress' },
    { label: 'In Review (PR)', status: 'InReview' },
    { label: 'Verified', status: 'Verified' }
  ];

  getTasksForColumn(status: TaskStatus): WorkTask[] {
    switch (status) {
      case 'Backlog': return this.store.backlogTasks();
      case 'InProgress': return this.store.inProgressTasks();
      case 'InReview': return this.store.inReviewTasks();
      case 'Verified': return this.store.verifiedTasks();
    }
  }

  toggleCriteria(taskId: string): void {
    this.expandedTaskId.update(curr => (curr === taskId ? null : taskId));
  }

  onStatusChange(taskId: string, event: Event): void {
    const newStatus = (event.target as HTMLSelectElement).value as TaskStatus;
    this.store.moveTask(taskId, newStatus);
  }
}