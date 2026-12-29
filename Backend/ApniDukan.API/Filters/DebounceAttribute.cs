using System.Collections.Concurrent;
using System.Security.Claims;
using ApniDukan.Application.HttpResponse;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ApniDukan.API.Filters
{
    /// <summary>
    /// Trailing-edge per-user, per-endpoint debounce filter.
    /// When multiple requests arrive from the same user/IP to the same endpoint within the
    /// configured delay window, earlier pending requests are cancelled before hitting the service/DB
    /// and only the latest request proceeds.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
    public sealed class DebounceAttribute : Attribute, IAsyncActionFilter
    {
        private static readonly ConcurrentDictionary<string, CancellationTokenSource> PendingRequests = new();
        private readonly int _delayMs;

        public DebounceAttribute(int delayMs = 300)
        {
            _delayMs = delayMs;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (_delayMs <= 0)
            {
                await next();
                return;
            }

            var httpContext = context.HttpContext;
            var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var callerKey = !string.IsNullOrWhiteSpace(userId)
                ? $"user:{userId}"
                : $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

            var key = $"{callerKey}:{httpContext.Request.Path.Value?.ToLowerInvariant()}";

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(httpContext.RequestAborted);

            // Cancel any earlier pending request from the same caller on this endpoint.
            PendingRequests.AddOrUpdate(
                key,
                linkedCts,
                (_, existingCts) =>
                {
                    try
                    {
                        existingCts.Cancel();
                    }
                    catch (ObjectDisposedException)
                    {
                        // Earlier request already completed and disposed its CTS.
                    }
                    return linkedCts;
                });

            try
            {
                await Task.Delay(_delayMs, linkedCts.Token);
            }
            catch (OperationCanceledException)
            {
                if (httpContext.RequestAborted.IsCancellationRequested)
                {
                    context.Result = new StatusCodeResult(499);
                    return;
                }

                var response = HttpResponse<object>.FailureResponse(
                    "Request debounced. A newer request is being processed.",
                    StatusCodes.Status429TooManyRequests);

                context.Result = new ObjectResult(response)
                {
                    StatusCode = StatusCodes.Status429TooManyRequests
                };
                return;
            }
            finally
            {
                PendingRequests.TryRemove(new KeyValuePair<string, CancellationTokenSource>(key, linkedCts));
            }

            await next();
        }
    }
}
