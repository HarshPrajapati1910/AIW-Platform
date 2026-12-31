export interface Workspace {
  id: string;
  name: string;
  description: string;
  gitRepoUrl: string;
  defaultBranch: string;
  webhookSecret: string;
  createdAt: string;
}

export interface CreateWorkspaceRequest {
  name: string;
  description?: string;
  gitRepoUrl?: string;
  defaultBranch?: string;
}

export type TeamRole = 'WorkspaceOwner' | 'ProjectManager' | 'Architect' | 'Developer' | 'Tester';

export interface TeamMember {
  id: string;
  fullName: string;
  email: string;
  role: TeamRole;
  skills: string[];
  joinedAt: string;
}

export interface AddTeamMemberRequest {
  fullName: string;
  email: string;
  role: TeamRole;
  skills: string[];
}

export type PlanningStatus = 'Pending' | 'Processing' | 'Completed' | 'Failed';

export interface ProjectDocument {
  id: string;
  title: string;
  originalFileName: string;
  planningStatus: PlanningStatus;
  planningError?: string;
  createdAt: string;
}

export type TaskStatus = 'Backlog' | 'InProgress' | 'InReview' | 'Verified';

export interface WorkTask {
  id: string;
  taskCode: string;
  storyId: string;
  title: string;
  description: string;
  requiredRole: string;
  skillTags: string[];
  acceptanceCriteria: string[];
  status: TaskStatus;
  assignedMemberId?: string;
  assignedMemberName?: string;
  createdAt: string;
}

export interface GitAuditReport {
  id: string;
  workspaceId: string;
  workTaskId?: string;
  gitRepoUrl?: string;
  branchName?: string;
  commitSha?: string;
  pullRequestNumber?: number;
  executiveSummary: string;
  traceabilitySummaryJson?: string;
  createdAtUtc: string;
}
