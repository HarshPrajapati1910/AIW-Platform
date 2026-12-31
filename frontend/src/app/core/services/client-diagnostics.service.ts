import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export interface ClientDiagnostic {
  level: string;
  source: string;
  message: string;
  url?: string;
  statusCode?: number;
  details?: string;
  timestamp: string;
}

@Injectable({ providedIn: 'root' })
export class ClientDiagnosticsService {
  private readonly http = inject(HttpClient);
  private readonly endpoint = 'http://localhost:5200/api/diagnostics/client-logs';

  report(entry: Omit<ClientDiagnostic, 'timestamp'>): void {
    this.http.post(this.endpoint, {
      ...entry,
      timestamp: new Date().toISOString()
    }).subscribe({
      error: (error: unknown) => console.warn('Unable to forward client diagnostics', error)
    });
  }
}
