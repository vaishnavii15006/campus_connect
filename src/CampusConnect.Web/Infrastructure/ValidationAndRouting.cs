using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;

namespace CampusConnect.Web.Infrastructure;

/// <summary>
/// Custom DataAnnotation attribute validating minimum student age (with unobtrusive client-side rule).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
public sealed class MinimumAgeAttribute(int minimumAge) : ValidationAttribute, IClientModelValidator
{
    public int MinimumAge { get; } = minimumAge;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
            return ValidationResult.Success;

        if (value is not DateTime dob)
            return new ValidationResult("Invalid date of birth.");

        var today = DateTime.UtcNow.Date;
        var age = today.Year - dob.Year;
        if (dob.Date > today.AddYears(-age))
            age--;

        return age >= MinimumAge
            ? ValidationResult.Success
            : new ValidationResult(ErrorMessage ?? $"Applicant must be at least {MinimumAge} years old.");
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd("data-val-minimumage", ErrorMessage ?? $"Applicant must be at least {MinimumAge} years old.");
        context.Attributes.TryAdd("data-val-minimumage-years", MinimumAge.ToString());
    }
}

/// <summary>
/// Custom route constraint enforcing roll number format (e.g., CS2024001) on routes like /students/roll/{rollNumber:rollno}.
/// </summary>
public sealed partial class RollNumberRouteConstraint : IRouteConstraint
{
    [GeneratedRegex(@"^[A-Za-z]{2,4}\d{4,}$", RegexOptions.Compiled)]
    private static partial Regex RollRegex();

    public bool Match(
        HttpContext? httpContext,
        IRouter? route,
        string routeKey,
        RouteValueDictionary values,
        RouteDirection routeDirection)
    {
        if (!values.TryGetValue(routeKey, out var value) || value is null)
            return false;

        var str = Convert.ToString(value);
        return !string.IsNullOrWhiteSpace(str) && RollRegex().IsMatch(str);
    }
}

public class DomainException(string message) : Exception(message);

public class NotFoundException(string entityName, object key)
    : Exception($"{entityName} with identifier '{key}' was not found.");
