using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace SmartSchool.Tests.TestHelpers;

/// <summary>
/// Emulates ASP.NET Core MVC record validation by checking DataAnnotation attributes declared
/// on primary constructor parameters (which <see cref="Validator.TryValidateObject"/> ignores).
/// </summary>
internal static class RecordValidationHelper
{
    public static IReadOnlyList<ValidationResult> Validate(object request)
    {
        var results = new List<ValidationResult>();
        var requestType = request.GetType();

        foreach (var parameter in requestType.GetConstructors().Single().GetParameters())
        {
            var property = requestType.GetProperty(parameter.Name!);
            Assert.That(property, Is.Not.Null, $"Expected a property named '{parameter.Name}'.");

            var validationContext = new ValidationContext(request)
            {
                MemberName = parameter.Name
            };

            Validator.TryValidateValue(
                property!.GetValue(request),
                validationContext,
                results,
                parameter.GetCustomAttributes<ValidationAttribute>());
        }

        return results;
    }

    public static void AssertInvalid(object request, string expectedMemberName)
    {
        var invalidMembers = Validate(request)
            .SelectMany(result => result.MemberNames)
            .ToList();

        Assert.That(invalidMembers, Does.Contain(expectedMemberName));
    }
}
