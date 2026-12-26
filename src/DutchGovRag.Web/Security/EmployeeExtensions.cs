using System.Security.Claims;
using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Web.Security;

internal static class EmployeeExtensions
{
    /// <summary>Gets who is responsible for an action from the login, never from the request itself.</summary>
    public static Employee ToEmployee(this ClaimsPrincipal user)
    {
        var id = user.FindFirst("sub")?.Value ?? "";

        return new Employee(id, user.Identity?.Name is { Length: > 0 } name ? name : id);
    }
}
