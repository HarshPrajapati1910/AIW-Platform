import { ErrorHandler, Injectable, inject } from '@angular/core';
import { ClientDiagnosticsService } from './client-diagnostics.service';

@Injectable()
export class ClientErrorHandler implements ErrorHandler {
  private readonly diagnostics = inject(ClientDiagnosticsService);

  handleError(error: unknown): void {
    console.error(error);
    const rootError = error instanceof Error
      ? error
      : typeof error === 'object' && error !== null && 'rejection' in error
        ? error.rejection
        : error;
    const message = rootError instanceof Error ? rootError.message : String(rootError);
    const details = rootError instanceof Error
      ? rootError.stack ?? rootError.message
      : String(rootError);

    this.diagnostics.report({
      level: 'error',
      source: 'angular-runtime',
      message,
      details
    });
  }
}
