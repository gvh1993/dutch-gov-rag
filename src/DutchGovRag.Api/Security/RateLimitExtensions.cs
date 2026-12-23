using System.Globalization;
using System.Threading.RateLimiting;
using DutchGovRag.ServiceDefaults.Security;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace DutchGovRag.Api.Security;

internal static class RateLimitExtensions
{
    /// <summary>
    /// Limits every user separately, so one user cannot keep the API busy for everyone. The counts are kept in memory:
    /// with more than one instance of the API, each instance counts for itself. The limit on answers is in AnswerLimiter.
    /// </summary>
    public static void AddRateLimits(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptions<RateLimitOptions>().BindConfiguration("RateLimits").ValidateDataAnnotations().ValidateOnStart();

        builder.Services.AddRateLimiter(_ => { });
        builder.Services.AddOptions<RateLimiterOptions>().Configure<IOptions<RateLimitOptions>>((limiter, limits) =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = (context, _) =>
            {
                // Only known for the limit per minute: nobody knows when the model finishes an answer.
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };

            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.User.Identity?.IsAuthenticated is true
                    ? RateLimitPartition.GetFixedWindowLimiter(context.User.ToReader().Id, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.Value.RequestsPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                    })
                    // Only the health probes get here without a login.
                    : RateLimitPartition.GetNoLimiter(""));
        });
    }
}
