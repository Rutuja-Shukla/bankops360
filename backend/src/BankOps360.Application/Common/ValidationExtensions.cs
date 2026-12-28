using BankOps360.Domain.Exceptions;
using FluentValidation;

namespace BankOps360.Application.Common;

public static class ValidationExtensions
{
    /// <summary>Runs a FluentValidation validator and throws a domain validation exception on failure.</summary>
    public static async Task ValidateRequestAsync<T>(this IValidator<T> validator, T instance, CancellationToken ct = default)
    {
        var result = await validator.ValidateAsync(instance, ct);
        if (result.IsValid)
        {
            return;
        }

        var errors = result.Errors.Select(e => e.ErrorMessage).Distinct().ToList();
        throw new Domain.Exceptions.ValidationException(string.Join(" ", errors));
    }
}
