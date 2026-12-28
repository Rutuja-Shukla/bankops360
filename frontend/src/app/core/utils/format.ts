/** Presentation helpers shared across the application. */

/** Converts an enum value such as "PendingApproval" into "Pending approval". */
export function enumLabel(value: string | null | undefined): string {
  if (!value) {
    return '—';
  }
  const spaced = value.replace(/([a-z0-9])([A-Z])/g, '$1 $2');
  return spaced.charAt(0).toUpperCase() + spaced.slice(1).toLowerCase();
}

/** Formats an HTTP error body into a readable message. */
export function extractErrorMessage(error: unknown): string {
  const err = error as { error?: { detail?: string; title?: string; message?: string }; message?: string; status?: number };
  if (err?.error?.detail) {
    return err.error.detail;
  }
  if (err?.error?.title) {
    return err.error.title;
  }
  if (err?.status === 0) {
    return 'The API is unavailable. It may be waking up. Please try again in a moment.';
  }
  return err?.error?.message || err?.message || 'An unexpected error occurred.';
}

/** Creates a unique idempotency key for a retry request. */
export function newIdempotencyKey(): string {
  const cryptoApi = (globalThis as { crypto?: { randomUUID?: () => string } }).crypto;
  if (cryptoApi?.randomUUID) {
    return cryptoApi.randomUUID();
  }
  return `retry-${Date.now()}-${Math.random().toString(36).slice(2, 12)}`;
}

export function toIsoOrUndefined(value: string | null | undefined): string | undefined {
  if (!value) {
    return undefined;
  }
  const date = new Date(value);
  return isNaN(date.getTime()) ? undefined : date.toISOString();
}
