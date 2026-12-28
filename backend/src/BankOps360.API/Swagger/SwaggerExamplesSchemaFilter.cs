using BankOps360.Application.DTOs.Auth;
using BankOps360.Application.DTOs.Exceptions;
using BankOps360.Application.DTOs.Reconciliation;
using BankOps360.Application.DTOs.Users;
using BankOps360.Domain.Enums;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BankOps360.API.Swagger;

/// <summary>Adds realistic example payloads to request schemas in Swagger UI.</summary>
public class SwaggerExamplesSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        var type = context.Type;
        if (type == typeof(LoginRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["email"] = new OpenApiString("analyst@bankops360.demo"),
                ["password"] = new OpenApiString("Analyst#2026")
            };
        }
        else if (type == typeof(CreateExceptionRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["transactionId"] = new OpenApiString("6f1c2a8e-3b9d-4f5a-9c1e-2d7b8a0f4c11"),
                ["category"] = new OpenApiString(ExceptionCategory.ComplianceReview.ToString()),
                ["severity"] = new OpenApiString(ExceptionSeverity.Critical.ToString()),
                ["description"] = new OpenApiString("Payment flagged by sanctions screening for manual review."),
                ["rootCause"] = new OpenApiString("Automated screening alert")
            };
        }
        else if (type == typeof(AssignExceptionRequest))
        {
            schema.Example = new OpenApiObject { ["analystId"] = new OpenApiString("demo-analyst-user-id") };
        }
        else if (type == typeof(UpdateExceptionStatusRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["status"] = new OpenApiString(ExceptionStatus.Investigating.ToString()),
                ["note"] = new OpenApiString("Started investigation with the payment processor logs.")
            };
        }
        else if (type == typeof(AddExceptionNoteRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["note"] = new OpenApiString("Processor confirmed the timeout was caused by a temporary queue outage.")
            };
        }
        else if (type == typeof(ResolveExceptionRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["resolutionReason"] = new OpenApiString("Manual reprocessing completed"),
                ["resolutionNotes"] = new OpenApiString("Payment re-submitted through the manual channel and settled successfully.")
            };
        }
        else if (type == typeof(UpdateExceptionSeverityRequest))
        {
            schema.Example = new OpenApiObject { ["severity"] = new OpenApiString(ExceptionSeverity.High.ToString()) };
        }
        else if (type == typeof(ResolveReconciliationRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["resolutionNotes"] = new OpenApiString("Confirmed with the clearing desk that a settlement fee explains the difference.")
            };
        }
        else if (type == typeof(CreateUserRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["email"] = new OpenApiString("new.analyst@bankops360.demo"),
                ["fullName"] = new OpenApiString("New Operations Analyst"),
                ["password"] = new OpenApiString("DemoPass#2026"),
                ["role"] = new OpenApiString("OperationsAnalyst")
            };
        }
        else if (type == typeof(ChangeUserRoleRequest))
        {
            schema.Example = new OpenApiObject { ["role"] = new OpenApiString("Auditor") };
        }
    }
}
