using ApniDukan.Application.ServiceResponse;
using Microsoft.AspNetCore.Diagnostics;

namespace ApniDukan.API.Middleware
{
    /// <summary>
    /// Catches unhandled exceptions across the HTTP request pipeline, logs them,
    /// and returns a consistent <see cref="ServiceResponse{T}"/> JSON payload.
    /// </summary>
    public sealed class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> _logger;
        private readonly IHostEnvironment _environment;

        public GlobalExceptionHandler(
            ILogger<GlobalExceptionHandler> logger,
            IHostEnvironment environment)
        {
            _logger = logger;
            _environment = environment;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
            {
                _logger.LogInformation(
                    "Request {Method} {Path} was cancelled by the client. TraceId: {TraceId}",
                    httpContext.Request.Method,
                    httpContext.Request.Path,
                    httpContext.TraceIdentifier);

                if (!httpContext.Response.HasStarted)
                {
                    httpContext.Response.StatusCode = 499;
                }

                return true;
            }

            var (statusCode, message) = MapException(exception);

            _logger.LogError(
                exception,
                "Unhandled exception ({StatusCode}) while processing {Method} {Path}. TraceId: {TraceId}",
                statusCode,
                httpContext.Request.Method,
                httpContext.Request.Path,
                httpContext.TraceIdentifier);

            if (httpContext.Response.HasStarted)
            {
                _logger.LogWarning(
                    "Response has already started for {Method} {Path}; unable to write error payload.",
                    httpContext.Request.Method,
                    httpContext.Request.Path);
                return false;
            }

            httpContext.Response.StatusCode = statusCode;
            httpContext.Response.ContentType = "application/json";

            var response = ServiceResponse<object>.FailureResponse(message, statusCode);
            await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);

            return true;
        }

        private (int StatusCode, string Message) MapException(Exception exception)
        {
            var isDev = _environment.IsDevelopment();

            return exception switch
            {
                BadHttpRequestException badRequestEx => (
                    badRequestEx.StatusCode,
                    isDev ? badRequestEx.Message : "Invalid HTTP request."),

                ArgumentException argEx => (
                    StatusCodes.Status400BadRequest,
                    isDev ? argEx.Message : "Invalid request parameters."),

                UnauthorizedAccessException => (
                    StatusCodes.Status401Unauthorized,
                    "You are not authorized to access this resource."),

                KeyNotFoundException notFoundEx => (
                    StatusCodes.Status404NotFound,
                    isDev ? notFoundEx.Message : "The requested resource was not found."),

                _ => (
                    StatusCodes.Status500InternalServerError,
                    isDev ? exception.Message : "An unexpected error occurred. Please try again later.")
            };
        }
    }
}
