import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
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

@Injectable({
  providedIn: 'root'
})
export class WorkspaceApiService {

  constructor() { }
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/workspaces';

  getWorkspaces(): Observable<Workspace[]> {
    return this.http.get<Workspace[]>(this.baseUrl);
  }

  createWorkspace(req: CreateWorkspaceRequest): Observable<Workspace> {
    return this.http.post<Workspace>(this.baseUrl, req);
  }

  getMembers(workspaceId: string): Observable<TeamMember[]> {
    return this.http.get<TeamMember[]>(`${this.baseUrl}/${workspaceId}/members`);
  }

  addMember(workspaceId: string, req: AddTeamMemberRequest): Observable<TeamMember> {
    return this.http.post<TeamMember>(`${this.baseUrl}/${workspaceId}/members`, req);
  }

  uploadPrdAndPlan(workspaceId: string, title: string, file: File): Observable<ProjectDocument> {
    const formData = new FormData();
    formData.append('title', title);
    formData.append('file', file);
    return this.http.post<ProjectDocument>(`${this.baseUrl}/${workspaceId}/documents/upload-and-plan`, formData);
  }

  getDocuments(workspaceId: string): Observable<ProjectDocument[]> {
    return this.http.get<ProjectDocument[]>(`${this.baseUrl}/${workspaceId}/documents`);
  }

  getTasks(workspaceId: string): Observable<WorkTask[]> {
    return this.http.get<WorkTask[]>(`${this.baseUrl}/${workspaceId}/tasks`);
  }

  updateTaskStatus(workspaceId: string, taskId: string, status: TaskStatus): Observable<void> {
    return this.http.patch<void>(`${this.baseUrl}/${workspaceId}/tasks/${taskId}/status`, { status });
  }

  getAudits(workspaceId: string): Observable<GitAuditReport[]> {
    return this.http.get<GitAuditReport[]>(`${this.baseUrl}/${workspaceId}/audits`);
  }
}
