using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using SmartSchool.API.Contracts.Admin;
using SmartSchool.API.Contracts.Common;

namespace SmartSchool.Tests.Contracts;

[TestFixture]
public class AdminRequestValidationTests
{
    [Test]
    public void CreateInstitutionRequest_WithValidInput_HasNoValidationErrors()
    {
        var request = CreateValidCreateInstitutionRequest();

        Assert.That(Validate(request), Is.Empty);
    }

    [TestCase("")]
    [TestCase("not-an-email")]
    [TestCase("principal@")]
    public void CreateInstitutionRequest_WithInvalidAdminEmail_FailsValidation(string email)
    {
        var request = CreateValidCreateInstitutionRequest() with { AdminEmail = email };

        AssertInvalid(request, nameof(CreateInstitutionRequest.AdminEmail));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void CreateInstitutionRequest_WithBlankName_FailsValidation(string name)
    {
        var request = CreateValidCreateInstitutionRequest() with { Name = name };

        AssertInvalid(request, nameof(CreateInstitutionRequest.Name));
    }

    [Test]
    public void CreateInstitutionRequest_WithExcessiveLengths_FailsValidation()
    {
        var request = CreateValidCreateInstitutionRequest() with
        {
            Name = new string('A', 201),
            InstitutionType = new string('B', 51),
            Address = new string('C', 501),
            TimeZoneId = new string('D', 101),
            AdminEmail = $"{new string('a', 245)}@example.com",
            AdminFirstName = new string('E', 101),
            AdminLastName = new string('F', 101)
        };

        var invalidMembers = Validate(request)
            .SelectMany(result => result.MemberNames)
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(invalidMembers, Does.Contain(nameof(CreateInstitutionRequest.Name)));
            Assert.That(invalidMembers, Does.Contain(nameof(CreateInstitutionRequest.InstitutionType)));
            Assert.That(invalidMembers, Does.Contain(nameof(CreateInstitutionRequest.Address)));
            Assert.That(invalidMembers, Does.Contain(nameof(CreateInstitutionRequest.TimeZoneId)));
            Assert.That(invalidMembers, Does.Contain(nameof(CreateInstitutionRequest.AdminEmail)));
            Assert.That(invalidMembers, Does.Contain(nameof(CreateInstitutionRequest.AdminFirstName)));
            Assert.That(invalidMembers, Does.Contain(nameof(CreateInstitutionRequest.AdminLastName)));
        });
    }

    [Test]
    public void ReviewInstitutionRegistrationRequest_WithOmittedOrNullDecision_FailsRequiredValidation()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonSerializationDefaults.Configure(options);

        var omitted = JsonSerializer.Deserialize<ReviewInstitutionRegistrationRequest>(
            "{\"rejectionReason\":\"Looks incomplete\"}",
            options)!;
        var explicitNull = JsonSerializer.Deserialize<ReviewInstitutionRegistrationRequest>(
            "{\"decision\":null}",
            options)!;

        Assert.Multiple(() =>
        {
            Assert.That(omitted.Decision, Is.Null);
            AssertInvalid(omitted, nameof(ReviewInstitutionRegistrationRequest.Decision));
            Assert.That(explicitNull.Decision, Is.Null);
            AssertInvalid(explicitNull, nameof(ReviewInstitutionRegistrationRequest.Decision));
        });
    }

    [Test]
    public void UpdateInstitutionStatusRequest_WithOmittedOrNullStatus_FailsRequiredValidation()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonSerializationDefaults.Configure(options);

        var omitted = JsonSerializer.Deserialize<UpdateInstitutionStatusRequest>("{}", options)!;
        var explicitNull = JsonSerializer.Deserialize<UpdateInstitutionStatusRequest>(
            "{\"status\":null}",
            options)!;

        Assert.Multiple(() =>
        {
            Assert.That(omitted.Status, Is.Null);
            AssertInvalid(omitted, nameof(UpdateInstitutionStatusRequest.Status));
            Assert.That(explicitNull.Status, Is.Null);
            AssertInvalid(explicitNull, nameof(UpdateInstitutionStatusRequest.Status));
        });
    }

    [Test]
    public void ReviewInstitutionRegistrationRequest_WithTooLongRejectionReason_FailsValidation()
    {
        var request = new ReviewInstitutionRegistrationRequest(
            RegistrationRequestDecision.Rejected,
            new string('X', 501));

        AssertInvalid(request, nameof(ReviewInstitutionRegistrationRequest.RejectionReason));
    }

    [TestCase("{\"decision\":\"APPROVED\",\"rejectionReason\":null}", RegistrationRequestDecision.Approved)]
    [TestCase("{\"decision\":\"REJECTED\",\"rejectionReason\":\"Incomplete\"}", RegistrationRequestDecision.Rejected)]
    public void ReviewInstitutionRegistrationRequest_DeserializesAllowedDecisions(
        string json,
        RegistrationRequestDecision expectedDecision)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonSerializationDefaults.Configure(options);

        var parsed = JsonSerializer.Deserialize<ReviewInstitutionRegistrationRequest>(json, options);

        Assert.That(parsed, Is.Not.Null);
        Assert.That(parsed!.Decision, Is.EqualTo(expectedDecision));
    }

    [TestCase("{\"decision\":\"PENDING\"}")]
    [TestCase("{\"decision\":0}")]
    public void ReviewInstitutionRegistrationRequest_RejectsPendingOrIntegerDecision(string json)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonSerializationDefaults.Configure(options);

        Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<ReviewInstitutionRegistrationRequest>(json, options));
    }

    private static CreateInstitutionRequest CreateValidCreateInstitutionRequest() => new(
        "Tel Aviv Academy",
        "HIGH_SCHOOL",
        "123 Rothschild Blvd, Tel Aviv",
        "Asia/Jerusalem",
        "principal@taacademy.edu",
        "Sarah",
        "Cohen");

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
