using Microsoft.AspNetCore.Diagnostics;

using Todo.Exceptions;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
     HttpContext context,
     Exception exception,
     CancellationToken cancellationToken)
    {
        if (context.Response.HasStarted)
            return false;

        int statusCode;
        string message;

        if (exception is DuplicateEmailException)
        {
            statusCode = StatusCodes.Status409Conflict;
            message = exception.Message;

            _logger.LogWarning(
                "Registration failed: duplicate email.");
        }
        else if (exception is TodoValidationException)
        {
            statusCode = StatusCodes.Status400BadRequest;
            message = "Invalid Todo input.";
        }
        else
        {
            statusCode =
                StatusCodes.Status500InternalServerError;

            message = "An unexpected error occurred.";

            _logger.LogError(
                exception,
                "An unexpected error occurred.");
        }

        context.Response.StatusCode = statusCode;

        await context.Response.WriteAsJsonAsync(new
        {
            message = message
        }, cancellationToken);

        return true;
    }
}
