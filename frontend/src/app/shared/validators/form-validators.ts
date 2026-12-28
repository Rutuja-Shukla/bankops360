import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/** Rejects values that contain only whitespace. Shared by exception, note and resolution forms. */
export const noWhitespaceValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value;
  if (typeof value === 'string' && value.length > 0 && value.trim().length === 0) {
    return { whitespace: true };
  }
  return null;
};

/** Minimum length after trimming, so "   a   " does not pass a length check. */
export function trimmedMinLength(minLength: number): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = control.value;
    if (typeof value !== 'string') {
      return null;
    }
    return value.trim().length >= minLength ? null : { trimmedMinLength: { requiredLength: minLength, actualLength: value.trim().length } };
  };
}

/** Password rule that matches the API policy: 10+ characters with upper, lower, digit and symbol. */
export const strongPasswordValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value;
  if (typeof value !== 'string' || value.length === 0) {
    return null;
  }
  const strong = value.length >= 10 && /[A-Z]/.test(value) && /[a-z]/.test(value) && /\d/.test(value) && /[^A-Za-z0-9]/.test(value);
  return strong ? null : { strongPassword: true };
};
