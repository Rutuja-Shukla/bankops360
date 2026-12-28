import { FormControl } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { StatusBadgeComponent } from './components/status-badge.component';
import { SeverityBadgeComponent } from './components/severity-badge.component';
import { noWhitespaceValidator, strongPasswordValidator, trimmedMinLength } from './validators/form-validators';
import { enumLabel, extractErrorMessage, newIdempotencyKey } from '../core/utils/format';

describe('form validators', () => {
  it('noWhitespaceValidator rejects strings that contain only spaces', () => {
    const control = new FormControl('   ');
    expect(noWhitespaceValidator(control)).toEqual({ whitespace: true });

    control.setValue('Valid note');
    expect(noWhitespaceValidator(control)).toBeNull();

    control.setValue('');
    expect(noWhitespaceValidator(control)).toBeNull();
  });

  it('trimmedMinLength ignores surrounding spaces', () => {
    const validator = trimmedMinLength(5);
    expect(validator(new FormControl('   a   '))).toEqual({ trimmedMinLength: { requiredLength: 5, actualLength: 1 } });
    expect(validator(new FormControl('  abcde  '))).toBeNull();
  });

  it('strongPasswordValidator matches the API password policy', () => {
    expect(strongPasswordValidator(new FormControl('Weak123'))).toEqual({ strongPassword: true });
    expect(strongPasswordValidator(new FormControl('alllowercase#1'))).toEqual({ strongPassword: true });
    expect(strongPasswordValidator(new FormControl('StrongPass#2026'))).toBeNull();
    expect(strongPasswordValidator(new FormControl(''))).toBeNull();
  });
});

describe('format helpers', () => {
  it('enumLabel adds spaces between words', () => {
    expect(enumLabel('PendingApproval')).toBe('Pending approval');
    expect(enumLabel('MissingInternalTransaction')).toBe('Missing internal transaction');
    expect(enumLabel('')).toBe('—');
  });

  it('extractErrorMessage prefers the API problem detail', () => {
    expect(extractErrorMessage({ error: { detail: 'Payment not found' } })).toBe('Payment not found');
    expect(extractErrorMessage({ error: { title: 'Conflict' } })).toBe('Conflict');
    expect(extractErrorMessage({ status: 0 })).toContain('API is unavailable');
    expect(extractErrorMessage({})).toBe('An unexpected error occurred.');
  });

  it('newIdempotencyKey creates unique non-empty keys', () => {
    const first = newIdempotencyKey();
    const second = newIdempotencyKey();
    expect(first.length).toBeGreaterThan(8);
    expect(first).not.toBe(second);
  });
});

describe('StatusBadgeComponent', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [NoopAnimationsModule],
      declarations: [StatusBadgeComponent]
    }).compileComponents();
  });

  it('renders a payment status with the right colour class', () => {
    const fixture = TestBed.createComponent(StatusBadgeComponent);
    fixture.componentInstance.status = 'Completed';
    fixture.componentInstance.kind = 'payment';
    fixture.detectChanges();

    const badge = fixture.debugElement.query(By.css('.badge')).nativeElement as HTMLElement;
    expect(badge.textContent?.trim()).toBe('Completed');
    expect(badge.classList).toContain('badge--success');
  });

  it('renders failed, pending and under review payment statuses', () => {
    const fixture = TestBed.createComponent(StatusBadgeComponent);
    const cases: [string, string][] = [
      ['Failed', 'badge--danger'],
      ['Pending', 'badge--info'],
      ['UnderReview', 'badge--warning'],
      ['Reversed', 'badge--neutral']
    ];
    for (const [status, expectedClass] of cases) {
      fixture.componentInstance.status = status;
      fixture.detectChanges();
      const badge = fixture.debugElement.query(By.css('.badge')).nativeElement as HTMLElement;
      expect(badge.classList).toContain(expectedClass);
    }
  });

  it('shows "Resolved" for a resolved reconciliation discrepancy', () => {
    const fixture = TestBed.createComponent(StatusBadgeComponent);
    fixture.componentInstance.kind = 'reconciliation';
    fixture.componentInstance.status = 'AmountMismatch';
    fixture.componentInstance.resolved = true;
    fixture.detectChanges();

    const badge = fixture.debugElement.query(By.css('.badge')).nativeElement as HTMLElement;
    expect(badge.textContent?.trim()).toBe('Resolved');
    expect(badge.classList).toContain('badge--success');
  });

  it('keeps Matched as success and pending review as warning for reconciliation', () => {
    const fixture = TestBed.createComponent(StatusBadgeComponent);
    fixture.componentInstance.kind = 'reconciliation';
    fixture.componentInstance.status = 'PendingReview';
    fixture.detectChanges();
    expect((fixture.debugElement.query(By.css('.badge')).nativeElement as HTMLElement).classList).toContain('badge--warning');

    fixture.componentInstance.status = 'Matched';
    fixture.detectChanges();
    expect((fixture.debugElement.query(By.css('.badge')).nativeElement as HTMLElement).textContent?.trim()).toBe('Matched');
  });

  it('renders unknown statuses with the neutral style', () => {
    const fixture = TestBed.createComponent(StatusBadgeComponent);
    fixture.componentInstance.status = 'SomethingNew';
    fixture.detectChanges();
    expect((fixture.debugElement.query(By.css('.badge')).nativeElement as HTMLElement).classList).toContain('badge--neutral');
  });
});

describe('SeverityBadgeComponent', () => {
  it('applies a class per severity level', () => {
    TestBed.configureTestingModule({ imports: [MatIconModule], declarations: [SeverityBadgeComponent] });
    const fixture = TestBed.createComponent(SeverityBadgeComponent);
    fixture.componentInstance.severity = 'Critical';
    fixture.detectChanges();
    const element = fixture.debugElement.query(By.css('.severity')).nativeElement as HTMLElement;
    expect(element.textContent).toContain('Critical');
    expect(element.classList).toContain('severity--critical');

    fixture.componentInstance.severity = 'Low';
    fixture.detectChanges();
    expect(fixture.debugElement.query(By.css('.severity')).nativeElement.classList).toContain('severity--low');
  });
});
