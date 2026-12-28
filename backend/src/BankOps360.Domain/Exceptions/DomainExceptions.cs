using BankOps360.Domain.Enums;

namespace BankOps360.Domain.Exceptions;

/// <summary>Base class for expected business rule violations (mapped to HTTP 400/409).</summary>
public abstract class BusinessRuleException : Exception
{
    protected BusinessRuleException(string message, int statusCode) : base(message)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}

/// <summary>The requested record does not exist (mapped to HTTP 404).</summary>
public class NotFoundException : BusinessRuleException
{
    public NotFoundException(string message) : base(message, 404) { }
}

/// <summary>The request conflicts with the current state of the resource (mapped to HTTP 409).</summary>
public class ConflictException : BusinessRuleException
{
    public ConflictException(string message) : base(message, 409) { }
}

/// <summary>The request is valid HTTP but violates a business rule (mapped to HTTP 400).</summary>
public class ValidationException : BusinessRuleException
{
    public ValidationException(string message) : base(message, 400) { }
}

/// <summary>Thrown for an invalid payment state transition.</summary>
public class InvalidStateTransitionException : ConflictException
{
    public InvalidStateTransitionException(PaymentStatus from, PaymentStatus to)
        : base($"Payment status cannot change from '{from}' to '{to}'.") { }
}

/// <summary>Thrown for an invalid exception state transition.</summary>
public class InvalidExceptionTransitionException : ConflictException
{
    public InvalidExceptionTransitionException(ExceptionStatus from, ExceptionStatus to)
        : base($"Exception status cannot change from '{from}' to '{to}'.") { }
}

/// <summary>The caller is not allowed to perform the action (mapped to HTTP 403).</summary>
public class ForbiddenException : BusinessRuleException
{
    public ForbiddenException(string message) : base(message, 403) { }
}
