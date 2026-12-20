using EVCharge.Core.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace EVCharge.Api.Infrastructure;

/// <summary>
/// Turns exceptions into problem responses. Business-rule failures (<see cref="AppException"/>)
/// keep their Turkish message and code; anything else is logged and hidden behind a 500.
/// </summary>
public sealed class ProblemExceptionHandler(
    IProblemDetailsService problems,
    ILogger<ProblemExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && http.RequestAborted.IsCancellationRequested)
        {
            // The client went away; there is nobody to answer.
            return true;
        }

        ProblemDetails problem;
        if (exception is AppException app)
        {
            var status = app switch
            {
                ValidationFailedException => StatusCodes.Status400BadRequest,
                UnauthorizedException => StatusCodes.Status401Unauthorized,
                ForbiddenException => StatusCodes.Status403Forbidden,
                NotFoundException => StatusCodes.Status404NotFound,
                ConflictException => StatusCodes.Status409Conflict,
                LockedException => StatusCodes.Status423Locked,
                PaymentFailedException => StatusCodes.Status402PaymentRequired,
                _ => StatusCodes.Status400BadRequest,
            };
            problem = app is ValidationFailedException { Errors.Count: > 0 } invalid
                ? new ValidationProblemDetails(invalid.Errors) { Title = app.Message, Status = status }
                : new ProblemDetails { Title = app.Message, Status = status };
            problem.Extensions["code"] = app.Code;
        }
        else
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", http.Request.Method, http.Request.Path);
            problem = new ProblemDetails
            {
                Title = "Beklenmeyen bir hata oluştu. Lütfen tekrar deneyin.",
                Status = StatusCodes.Status500InternalServerError,
            };
            problem.Extensions["code"] = "server_error";
        }

        http.Response.StatusCode = problem.Status!.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
