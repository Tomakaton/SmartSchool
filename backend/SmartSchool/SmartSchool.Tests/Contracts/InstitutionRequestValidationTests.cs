using System.ComponentModel.DataAnnotations;
using System.Reflection;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.Tests.Contracts;

[TestFixture]
public class InstitutionRequestValidationTests
{
    [Test]
    public void SubmitInstitutionRegistrationRequest_WithValidInput_HasNoValidationErrors()
    {
        var request = CreateValidRequest();

        Assert.That(Validate(request), Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void SubmitInstitutionRegistrationRequest_WithBlankInstitutionName_FailsValidation(string name)
    {
        var request = CreateValidRequest() with { InstitutionName = name };

        AssertInvalid(request, nameof(SubmitInstitutionRegistrationRequest.InstitutionName));
    }

    [TestCase("")]
    [TestCase("not-an-email")]
    [TestCase("principal@")]
    public void SubmitInstitutionRegistrationRequest_WithInvalidContactEmail_FailsValidation(string email)
    {
        var request = CreateValidRequest() with { ContactEmail = email };

        AssertInvalid(request, nameof(SubmitInstitutionRegistrationRequest.ContactEmail));
    }

    [Test]
    public void SubmitInstitutionRegistrationRequest_WithExcessiveLengths_FailsValidation()
    {
        var request = CreateValidRequest() with
        {
            InstitutionName = new string('A', 201),
            InstitutionType = new string('B', 51),
            Address = new string('C', 501),
            TimeZoneId = new string('D', 101),
            GovernmentId = new string('E', 51),
            PhoneNumber = new string('1', 33)
        };

        var invalidMembers = Validate(request)
            .SelectMany(result => result.MemberNames)
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(invalidMembers, Does.Contain(nameof(SubmitInstitutionRegistrationRequest.InstitutionName)));
            Assert.That(invalidMembers, Does.Contain(nameof(SubmitInstitutionRegistrationRequest.InstitutionType)));
            Assert.That(invalidMembers, Does.Contain(nameof(SubmitInstitutionRegistrationRequest.Address)));
            Assert.That(invalidMembers, Does.Contain(nameof(SubmitInstitutionRegistrationRequest.TimeZoneId)));
            Assert.That(invalidMembers, Does.Contain(nameof(SubmitInstitutionRegistrationRequest.GovernmentId)));
            Assert.That(invalidMembers, Does.Contain(nameof(SubmitInstitutionRegistrationRequest.PhoneNumber)));
        });
    }

    private static SubmitInstitutionRegistrationRequest CreateValidRequest() => new(
        "Haifa Science School",
        "HIGH_SCHOOL",
        "10 Technion Way, Haifa",
        "Asia/Jerusalem",
        "principal@haifascience.edu",
        "David",
        "Levi",
        "123456789",
        new DateOnly(1980, 5, 14),
        Gender.Male,
        "+972501234567");

    private static IReadOnlyList<ValidationResult> Validate(object request)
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

    private static void AssertInvalid(object request, string expectedMemberName)
    {
        var invalidMembers = Validate(request)
            .SelectMany(result => result.MemberNames)
            .ToList();

        Assert.That(invalidMembers, Does.Contain(expectedMemberName));
    }
}
