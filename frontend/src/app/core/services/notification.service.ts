import { Injectable } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';

/** Small wrapper around MatSnackBar so success and error messages look consistent. */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  constructor(private readonly snackBar: MatSnackBar) {}

  success(message: string): void {
    this.snackBar.open(message, 'Close', { duration: 4000, panelClass: ['snack-success'], horizontalPosition: 'right', verticalPosition: 'top' });
  }

  error(message: string): void {
    this.snackBar.open(message, 'Close', { duration: 7000, panelClass: ['snack-error'], horizontalPosition: 'right', verticalPosition: 'top' });
  }

  info(message: string): void {
    this.snackBar.open(message, 'Close', { duration: 4000, panelClass: ['snack-info'], horizontalPosition: 'right', verticalPosition: 'top' });
  }
}
