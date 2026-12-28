import { HttpParams } from '@angular/common/http';

/** Builds HttpParams from a query object, skipping empty values. */
export function buildParams(query: Record<string, unknown>): HttpParams {
  let params = new HttpParams();
  Object.keys(query).forEach((key) => {
    const value = query[key];
    if (value === null || value === undefined || value === '') {
      return;
    }
    params = params.set(key, String(value));
  });
  return params;
}
