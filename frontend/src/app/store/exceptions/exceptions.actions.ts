import { createAction, props } from '@ngrx/store';
import {
  CreateExceptionRequest,
  ExceptionDetail,
  ExceptionItem,
  ExceptionQuery,
  ExceptionSeverity,
  ExceptionStatus,
  PagedResult
} from '../../core/models/models';

export const loadExceptions = createAction('[Exceptions] Load list');
export const loadExceptionsSuccess = createAction('[Exceptions] Load list success', props<{ result: PagedResult<ExceptionItem> }>());
export const loadExceptionsFailure = createAction('[Exceptions] Load list failure', props<{ error: string }>());

export const setExceptionQuery = createAction('[Exceptions] Set query', props<{ changes: Partial<ExceptionQuery> }>());

export const loadException = createAction('[Exceptions] Load detail', props<{ id: string }>());
export const loadExceptionSuccess = createAction('[Exceptions] Load detail success', props<{ detail: ExceptionDetail }>());
export const loadExceptionFailure = createAction('[Exceptions] Load detail failure', props<{ error: string }>());
export const clearExceptionDetail = createAction('[Exceptions] Clear detail');

export const createException = createAction('[Exceptions] Create', props<{ request: CreateExceptionRequest }>());
export const assignException = createAction('[Exceptions] Assign', props<{ id: string; analystId: string }>());
export const updateExceptionStatus = createAction(
  '[Exceptions] Update status',
  props<{ id: string; status: ExceptionStatus; note?: string }>()
);
export const updateExceptionSeverity = createAction('[Exceptions] Update severity', props<{ id: string; severity: ExceptionSeverity }>());
export const addExceptionNote = createAction('[Exceptions] Add note', props<{ id: string; note: string }>());
export const resolveException = createAction(
  '[Exceptions] Resolve',
  props<{ id: string; resolutionReason: string; resolutionNotes: string }>()
);

/** Dispatched by effects after any successful create or update. */
export const exceptionMutationSuccess = createAction(
  '[Exceptions] Mutation success',
  props<{ id: string; message: string; created?: boolean }>()
);
export const exceptionMutationFailure = createAction('[Exceptions] Mutation failure', props<{ error: string }>());
