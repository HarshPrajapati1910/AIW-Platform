import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { WorkspaceStore } from '../../../core/stores/workspace.store';
import { TeamRole } from '../../../core/models/workspace.model';

@Component({
  selector: 'app-team-roster',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './team-roster.component.html',
  styleUrl: './team-roster.component.scss'
})
export class TeamRosterComponent {
  readonly store = inject(WorkspaceStore);
  readonly submitting = signal(false);

  fullName = '';
  email = '';
  role: TeamRole = 'Developer';
  skillsInput = '';

  async onAddMember(): Promise<void> {
    if (!this.fullName.trim() || !this.email.trim()) return;
    this.submitting.set(true);
    try {
      const skills = this.skillsInput
        .split(',')
        .map(s => s.trim())
        .filter(Boolean);

      await this.store.addMember({
        fullName: this.fullName.trim(),
        email: this.email.trim(),
        role: this.role,
        skills
      });

      this.fullName = '';
      this.email = '';
      this.skillsInput = '';
    } finally {
      this.submitting.set(false);
    }
  }
}