using System.Diagnostics;
using CampusConnect.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace CampusConnect.Web.Infrastructure;

public static class UserSessionHelper
{
    public static string GetCurrentRole(HttpContext context) =>
        context.Session.GetString("UserRole")
        ?? context.Request.Cookies["cc_last_role"]
        ?? AppRoles.Admin;

    public static string GetCurrentUserName(HttpContext context) =>
        context.Session.GetString("UserName")
        ?? context.Request.Cookies["cc_user_name"]
        ?? "Dr. Admin Registrar";

    public static string? GetCurrentStudentRoll(HttpContext context) =>
        context.Session.GetString("StudentRollNumber")
        ?? context.Request.Cookies["cc_roll_number"];
}

/// <summary>
/// Enforces role-based authorization (Admin, Faculty, Student) across MVC controllers and actions.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireRoleAttribute(params string[] allowedRoles) : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var currentRole = UserSessionHelper.GetCurrentRole(context.HttpContext);
        if (!allowedRoles.Contains(currentRole, StringComparer.OrdinalIgnoreCase))
        {
            throw new DomainException(
                $"Access denied for role '{currentRole}'. This feature requires: {string.Join(" or ", allowedRoles)}. Switch roles from the top-right button.");
        }
        base.OnActionExecuting(context);
    }
}

/// <summary>
/// Custom Action Filter logging every MVC action execution with user role and latency.
/// </summary>
public sealed class AuditLogActionFilter(ILogger<AuditLogActionFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var sw = Stopwatch.StartNew();
        var role = context.HttpContext.Session.GetString("UserRole") ?? "Guest";
        var user = context.HttpContext.Session.GetString("UserName") ?? "Anonymous";
        var action = $"{context.ActionDescriptor.DisplayName}";

        var executedContext = await next();
        sw.Stop();

        logger.LogInformation(
            "[AuditAction] User={User} Role={Role} Action={Action} ElapsedMs={ElapsedMs} StatusCode={StatusCode}",
            user, role, action, sw.ElapsedMilliseconds, context.HttpContext.Response.StatusCode);
    }
}

/// <summary>
/// Custom Exception Filter translating DomainException and NotFoundException into clean UI responses.
/// </summary>
public sealed class CampusExceptionFilter(
    ILogger<CampusExceptionFilter> logger,
    IModelMetadataProvider metadataProvider) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        logger.LogError(context.Exception, "Unhandled exception in MVC pipeline.");

        if (context.Exception is DomainException or NotFoundException)
        {
            var viewData = new ViewDataDictionary(metadataProvider, context.ModelState)
            {
                ["ErrorTitle"] = context.Exception is NotFoundException ? "Record Not Found" : "Validation / Business Rule Error",
                ["ErrorMessage"] = context.Exception.Message
            };

            context.Result = new ViewResult
            {
                ViewName = "DomainError",
                ViewData = viewData
            };
            context.ExceptionHandled = true;
        }
    }
}

/// <summary>
/// Custom Tag Helper rendering color-coded GPA badges: &lt;gpa-badge value="9.2" /&gt;.
/// </summary>
[HtmlTargetElement("gpa-badge")]
public sealed class GpaBadgeTagHelper : TagHelper
{
    public decimal Value { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        var css = Value switch
        {
            >= 8.5m => "badge rounded-pill bg-success-subtle text-success border border-success-subtle px-2 py-1",
            >= 6.5m => "badge rounded-pill bg-primary-subtle text-primary border border-primary-subtle px-2 py-1",
            >= 5.0m => "badge rounded-pill bg-warning-subtle text-warning-emphasis border border-warning-subtle px-2 py-1",
            _ => "badge rounded-pill bg-danger-subtle text-danger border border-danger-subtle px-2 py-1"
        };
        output.Attributes.SetAttribute("class", css);
        output.Content.SetContent($"{Value:F2} GPA");
    }
}

/// <summary>
/// Custom Tag Helper rendering attendance threshold status: &lt;attendance-badge percentage="72.5" /&gt;.
/// </summary>
[HtmlTargetElement("attendance-badge")]
public sealed class AttendanceBadgeTagHelper : TagHelper
{
    public double Percentage { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        var (css, label) = Percentage switch
        {
            >= 75.0 => ("badge bg-success-subtle text-success border border-success-subtle", $"{Percentage:F1}% · Eligible"),
            >= 65.0 => ("badge bg-warning-subtle text-warning-emphasis border border-warning-subtle", $"{Percentage:F1}% · Condonation"),
            _ => ("badge bg-danger-subtle text-danger border border-danger-subtle", $"{Percentage:F1}% · Shortage")
        };
        output.Attributes.SetAttribute("class", css);
        output.Content.SetContent(label);
    }
}
