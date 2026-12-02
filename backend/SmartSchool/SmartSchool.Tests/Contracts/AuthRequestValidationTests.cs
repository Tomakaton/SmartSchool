using System.ComponentModel.DataAnnotations;
using System.Reflection;
using SmartSchool.API.Contracts.Auth;

namespace SmartSchool.Tests.Contracts;

[TestFixture]
public class AuthRequestValidationTests
{
    [Test]
    public void LoginRequest_WithValidCredentials_HasNoValidationErrors()
    {
        var request = new LoginRequest("student@example.com", "Password123!");

        Assert.That(Validate(request), Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("not-an-email")]
    [TestCase("missing-at-sign.example.com")]
    [TestCase("@example.com")]
    [TestCase("student@")]
    public void LoginRequest_WithInvalidIdentifier_FailsValidation(string identifier)
    {
        AssertInvalid(
            new LoginRequest(identifier, "Password123!"),
            nameof(LoginRequest.Identifier));
    }

    [Test]
    public void LoginRequest_WithNullIdentifier_FailsValidation()
    {
        AssertInvalid(
            new LoginRequest(null!, "Password123!"),
            nameof(LoginRequest.Identifier));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void LoginRequest_WithEmptyPassword_FailsValidation(string password)
    {
        AssertInvalid(
            new LoginRequest("student@example.com", password),
            nameof(LoginRequest.Password));
    }

    [Test]
    public void LoginRequest_WithNullPassword_FailsValidation()
    {
        AssertInvalid(
            new LoginRequest("student@example.com", null!),
            nameof(LoginRequest.Password));
    }

    [Test]
    public void ChangePasswordRequest_WithValidPasswords_HasNoValidationErrors()
    {
        var request = new ChangePasswordRequest("OldPassword123!", "NewPassword123!");

        Assert.That(Validate(request), Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void ChangePasswordRequest_WithEmptyCurrentPassword_FailsValidation(string currentPassword)
    {
        AssertInvalid(
            new ChangePasswordRequest(currentPassword, "NewPassword123!"),
            nameof(ChangePasswordRequest.CurrentPassword));
    }

    [Test]
    public void ChangePasswordRequest_WithNullCurrentPassword_FailsValidation()
    {
        AssertInvalid(
            new ChangePasswordRequest(null!, "NewPassword123!"),
            nameof(ChangePasswordRequest.CurrentPassword));
    }

    [TestCase("")]
    [TestCase("short")]
    [TestCase("12345678901")]
    [TestCase("   a   ")]
    public void ChangePasswordRequest_WithNewPasswordShorterThan12Characters_FailsValidation(string newPassword)
    {
        AssertInvalid(
            new ChangePasswordRequest("OldPassword123!", newPassword),
            nameof(ChangePasswordRequest.NewPassword));
    }

    [Test]
    public void ChangePasswordRequest_WithNullNewPassword_FailsValidation()
    {
        AssertInvalid(
            new ChangePasswordRequest("OldPassword123!", null!),
            nameof(ChangePasswordRequest.NewPassword));
    }

    [Test]
    public void ChangePasswordRequest_WithNewPasswordOfExactly12Characters_HasNoValidationErrors()
    {
        var request = new ChangePasswordRequest("OldPassword123!", "123456789012");

        Assert.That(Validate(request), Is.Empty);
    }

    [Test]
    public void RefreshTokenRequest_WithToken_HasNoValidationErrors()
    {
        var request = new RefreshTokenRequest("some-refresh-token");

        Assert.That(Validate(request), Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void RefreshTokenRequest_WithEmptyToken_FailsValidation(string refreshToken)
    {
        AssertInvalid(
            new RefreshTokenRequest(refreshToken),
            nameof(RefreshTokenRequest.RefreshToken));
    }

    [Test]
    public void RefreshTokenRequest_WithNullToken_FailsValidation()
    {
        AssertInvalid(
            new RefreshTokenRequest(null!),
            nameof(RefreshTokenRequest.RefreshToken));
    }

    [Test]
    public void LogoutRequest_WithToken_HasNoValidationErrors()
    {
        var request = new LogoutRequest("some-refresh-token");

        Assert.That(Validate(request), Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void LogoutRequest_WithEmptyToken_FailsValidation(string refreshToken)
    {
        AssertInvalid(
            new LogoutRequest(refreshToken),
            nameof(LogoutRequest.RefreshToken));
    }

    [Test]
    public void LogoutRequest_WithNullToken_FailsValidation()
    {
        AssertInvalid(
            new LogoutRequest(null!),
            nameof(LogoutRequest.RefreshToken));
    }

    [Test]
    public void ConsumeMagicLinkRequest_WithValidInput_HasNoValidationErrors()
    {
        var request = new ConsumeMagicLinkRequest("magic-token", "123456789012");

        Assert.That(Validate(request), Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void ConsumeMagicLinkRequest_WithEmptyToken_FailsValidation(string token)
    {
        AssertInvalid(
            new ConsumeMagicLinkRequest(token, "StrongPassphrase12"),
            nameof(ConsumeMagicLinkRequest.Token));
    }

    [TestCase("")]
    [TestCase("12345678901")]
    public void ConsumeMagicLinkRequest_WithTooShortPassword_FailsValidation(string password)
    {
        AssertInvalid(
            new ConsumeMagicLinkRequest("magic-token", password),
            nameof(ConsumeMagicLinkRequest.NewPassword));
    }

    [Test]
    public void ForgotPasswordRequest_WithValidEmail_HasNoValidationErrors()
    {
        var request = new ForgotPasswordRequest("student@example.com");

        Assert.That(Validate(request), Is.Empty);
    }

    [TestCase("")]
    [TestCase("not-an-email")]
    public void ForgotPasswordRequest_WithInvalidIdentifier_FailsValidation(string identifier)
    {
        AssertInvalid(
            new ForgotPasswordRequest(identifier),
            nameof(ForgotPasswordRequest.Identifier));
    }

    [Test]
    public void ResetPasswordRequest_WithValidInput_HasNoValidationErrors()
    {
        var request = new ResetPasswordRequest("reset-token", "123456789012");

        Assert.That(Validate(request), Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void ResetPasswordRequest_WithEmptyToken_FailsValidation(string token)
    {
        AssertInvalid(
            new ResetPasswordRequest(token, "StrongPassphrase12"),
            nameof(ResetPasswordRequest.Token));
    }

    [TestCase("")]
    [TestCase("12345678901")]
    public void ResetPasswordRequest_WithTooShortPassword_FailsValidation(string password)
    {
        AssertInvalid(
            new ResetPasswordRequest("reset-token", password),
            nameof(ResetPasswordRequest.NewPassword));
    }

    // For record types MVC reads validation metadata from the constructor parameters, not the
    // generated properties, so Validator.TryValidateObject (which only inspects properties) does
    // not apply here. Emulate MVC by validating each constructor parameter's value against the
    // attributes declared on that parameter.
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
