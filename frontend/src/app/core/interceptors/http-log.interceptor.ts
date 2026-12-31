import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { ClientDiagnosticsService } from '../services/client-diagnostics.service';

const diagnosticsPath = '/api/diagnostics/client-logs';

function formatResponseBody(body: unknown): string {
  if (typeof body === 'string') {
    return body;
  }

  try {
    return JSON.stringify(body);
  } catch {
    return String(body);
  }
}

export const httpLogInterceptor: HttpInterceptorFn = (request, next) => {
  const diagnostics = inject(ClientDiagnosticsService);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (
        error instanceof HttpErrorResponse &&
        error.status >= 400 &&
        !request.url.includes(diagnosticsPath)
      ) {
        const details = formatResponseBody(error.error);
        const entry = {
          level: error.status >= 500 ? 'error' : 'warning',
          source: 'angular-http',
          message: `${request.method} ${request.url} failed with HTTP ${error.status}`,
          url: request.urlWithParams,
          statusCode: error.status,
          details
        };
        if (error.status >= 500) {
          console.error(entry);
        } else {
          console.warn(entry);
        }
        diagnostics.report(entry);
      }

      return throwError(() => error);
    })
  );
};
