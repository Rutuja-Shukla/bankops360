import { Pipe, PipeTransform } from '@angular/core';

/** Formats a monetary amount with thousand separators and a currency code: 1,250.50 USD. */
@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  transform(value: number | string | null | undefined, currency = 'USD'): string {
    if (value === null || value === undefined || value === '') {
      return '—';
    }
    const numeric = typeof value === 'number' ? value : Number(value);
    if (isNaN(numeric)) {
      return '—';
    }
    const formatted = numeric.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    return `${formatted} ${currency}`;
  }
}
