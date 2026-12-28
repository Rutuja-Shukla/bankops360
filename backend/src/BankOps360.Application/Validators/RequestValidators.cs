using BankOps360.Application.DTOs.Auth;
using BankOps360.Application.DTOs.Exceptions;
using BankOps360.Application.DTOs.Reconciliation;
using BankOps360.Application.DTOs.Users;
using BankOps360.Application.Interfaces;
using FluentValidation;

namespace BankOps360.Application.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").EmailAddress().WithMessage("Email must be a valid email address.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required.");
    }
}

public class CreateExceptionRequestValidator : AbstractValidator<CreateExceptionRequest>
{
    public CreateExceptionRequestValidator()
    {
        RuleFor(x => x.TransactionId).NotEmpty().WithMessage("A related transaction is required.");
        RuleFor(x => x.Category).IsInEnum().WithMessage("Exception category is not valid.");
        RuleFor(x => x.Severity).IsInEnum().WithMessage("Exception severity is not valid.");
        RuleFor(x => x.Description).NotEmpty().WithMessage("Description is required.")
            .MinimumLength(5).WithMessage("Description must contain at least 5 characters.")
            .MaximumLength(1000).WithMessage("Description cannot exceed 1000 characters.");
        RuleFor(x => x.RootCause).MaximumLength(1000).WithMessage("Root cause cannot exceed 1000 characters.");
    }
}

public class AssignExceptionRequestValidator : AbstractValidator<AssignExceptionRequest>
{
    public AssignExceptionRequestValidator()
    {
        RuleFor(x => x.AnalystId).NotEmpty().WithMessage("An analyst must be selected.");
    }
}

public class UpdateExceptionStatusRequestValidator : AbstractValidator<UpdateExceptionStatusRequest>
{
    public UpdateExceptionStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage("Exception status is not valid.");
        RuleFor(x => x.Note).MaximumLength(1000).WithMessage("Note cannot exceed 1000 characters.");
    }
}

public class AddExceptionNoteRequestValidator : AbstractValidator<AddExceptionNoteRequest>
{
    public AddExceptionNoteRequestValidator()
    {
        RuleFor(x => x.Note).NotEmpty().WithMessage("Note text is required.")
            .MinimumLength(2).WithMessage("Note must contain at least 2 characters.")
            .MaximumLength(2000).WithMessage("Note cannot exceed 2000 characters.");
    }
}

public class ResolveExceptionRequestValidator : AbstractValidator<ResolveExceptionRequest>
{
    public ResolveExceptionRequestValidator()
    {
        RuleFor(x => x.ResolutionReason).NotEmpty().WithMessage("Resolution reason is required.")
            .MinimumLength(3).WithMessage("Resolution reason must contain at least 3 characters.")
            .MaximumLength(200).WithMessage("Resolution reason cannot exceed 200 characters.");
        RuleFor(x => x.ResolutionNotes).NotEmpty().WithMessage("Resolution notes are required.")
            .MinimumLength(5).WithMessage("Resolution notes must contain at least 5 characters.")
            .MaximumLength(2000).WithMessage("Resolution notes cannot exceed 2000 characters.");
    }
}

public class UpdateExceptionSeverityRequestValidator : AbstractValidator<UpdateExceptionSeverityRequest>
{
    public UpdateExceptionSeverityRequestValidator()
    {
        RuleFor(x => x.Severity).IsInEnum().WithMessage("Exception severity is not valid.");
    }
}

public class ResolveReconciliationRequestValidator : AbstractValidator<ResolveReconciliationRequest>
{
    public ResolveReconciliationRequestValidator()
    {
        RuleFor(x => x.ResolutionNotes).NotEmpty().WithMessage("Resolution notes are required.")
            .MinimumLength(5).WithMessage("Resolution notes must contain at least 5 characters.")
            .MaximumLength(2000).WithMessage("Resolution notes cannot exceed 2000 characters.");
    }
}

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").EmailAddress().WithMessage("Email must be a valid email address.");
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Full name is required.")
            .MinimumLength(2).WithMessage("Full name must contain at least 2 characters.")
            .MaximumLength(120).WithMessage("Full name cannot exceed 120 characters.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required.")
            .MinimumLength(10).WithMessage("Password must contain at least 10 characters.")
            .MaximumLength(100).WithMessage("Password cannot exceed 100 characters.");
        RuleFor(x => x.Role).NotEmpty().WithMessage("Role is required.")
            .Must(Roles.All.Contains).WithMessage("Role must be Administrator, OperationsAnalyst or Auditor.");
    }
}

public class ChangeUserRoleRequestValidator : AbstractValidator<ChangeUserRoleRequest>
{
    public ChangeUserRoleRequestValidator()
    {
        RuleFor(x => x.Role).NotEmpty().WithMessage("Role is required.")
            .Must(Roles.All.Contains).WithMessage("Role must be Administrator, OperationsAnalyst or Auditor.");
    }
}
