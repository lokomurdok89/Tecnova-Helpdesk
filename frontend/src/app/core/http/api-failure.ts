import { apiMessages } from './api-messages';

export class ApiFailure extends Error {
  constructor(
    readonly status: number,
    message = apiMessages[status] ?? apiMessages[500],
    readonly traceId: string | null = null,
    readonly fields: Readonly<Record<string, readonly string[]>> = {},
  ) {
    super(message);
  }

  static from(error: unknown): ApiFailure {
    return error instanceof ApiFailure ? error : new ApiFailure(500);
  }
}
