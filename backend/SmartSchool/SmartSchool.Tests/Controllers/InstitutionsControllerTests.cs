using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Institutions;
using SmartSchool.API.Controllers;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Institutions;
using SmartSchool.API.Services.Users;

namespace SmartSchool.Tests.Controllers;

[TestFixture]
public class InstitutionsControllerTests
{
    [Test]
    public void SubmitRegistrationRequest_AllowsAnonymousAccess_WhileControllerRequiresAuthorization()
    {
        var controllerType = typeof(InstitutionsController);
        var method = controllerType.GetMethod(nameof(InstitutionsController.SubmitRegistrationRequest))!;
        var meMethod = controllerType.GetMethod(nameof(InstitutionsController.Me))!;
        var profileMethod = controllerType.GetMethod(nameof(InstitutionsController.GetProfile))!;

        Assert.Multiple(() =>
        {
            Assert.That(controllerType.GetCustomAttribute<AuthorizeAttribute>(), Is.Not.Null);
            Assert.That(method.GetCustomAttribute<AllowAnonymousAttribute>(), Is.Not.Null);
            Assert.That(meMethod.GetCustomAttribute<AllowAnonymousAttribute>(), Is.Null);
            Assert.That(profileMethod.GetCustomAttribute<AllowAnonymousAttribute>(), Is.Null);
            Assert.That(
                profileMethod.GetCustomAttribute<AuthorizeAttribute>()?.Policy,
                Is.EqualTo(PolicyNames.InstitutionManager));
        });
    }

    [Test]
    public async Task SubmitRegistrationRequest_WhenServiceSucceeds_Returns201CreatedWithBody()
    {
        var expected = new InstitutionRegistrationRequestResponse(
            Guid.NewGuid(),
            "Haifa Science School",
            "HIGH_SCHOOL",
            "10 Technion Way",
            "Asia/Jerusalem",
            "principal@haifascience.edu",
            "David",
            "Levi",
            InstitutionRegistrationRequestStatus.Pending,
            new DateTime(2026, 12, 4, 15, 30, 0, DateTimeKind.Utc));

        var controller = new InstitutionsController(
            new StubUserIdentityService(),
            new StubInstitutionRegistrationService(Result<InstitutionRegistrationRequestResponse>.Success(expected)),
            new StubInstitutionProfileService());

        var actionResult = await controller.SubmitRegistrationRequest(
            new SubmitInstitutionRegistrationRequest(
                "Haifa Science School",
                "HIGH_SCHOOL",
                "10 Technion Way",
                "Asia/Jerusalem",
                "principal@haifascience.edu",
                "David",
                "Levi"),
            CancellationToken.None);

        var objectResult = actionResult.Result as ObjectResult;

        Assert.Multiple(() =>
        {
            Assert.That(objectResult, Is.Not.Null);
            Assert.That(objectResult!.StatusCode, Is.EqualTo(StatusCodes.Status201Created));
            Assert.That(objectResult.Value, Is.EqualTo(expected));
        });
    }

    [Test]
    public async Task SubmitRegistrationRequest_WhenValidationFails_Returns422ProblemDetails()
    {
        var controller = new InstitutionsController(
            new StubUserIdentityService(),
            new StubInstitutionRegistrationService(
                Result<InstitutionRegistrationRequestResponse>.Failure(
                    "Unknown time zone 'Mars/Olympus'.",
                    ResultErrorKind.Validation)),
            new StubInstitutionProfileService());

        var actionResult = await controller.SubmitRegistrationRequest(
            new SubmitInstitutionRegistrationRequest(
                "Haifa Science School",
                "HIGH_SCHOOL",
                null,
                "Mars/Olympus",
                "principal@haifascience.edu",
                "David",
                "Levi"),
            CancellationToken.None);

        var objectResult = actionResult.Result as ObjectResult;
        var problem = objectResult?.Value as ProblemDetails;

        Assert.Multiple(() =>
        {
            Assert.That(objectResult, Is.Not.Null);
            Assert.That(objectResult!.StatusCode, Is.EqualTo(StatusCodes.Status422UnprocessableEntity));
            Assert.That(problem, Is.Not.Null);
            Assert.That(problem!.Detail, Is.EqualTo("Unknown time zone 'Mars/Olympus'."));
        });
    }

    private sealed class StubInstitutionProfileService : IInstitutionProfileService
    {
        public Task<Result<InstitutionProfileResponse>> GetProfileAsync(
            Guid institutionId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubInstitutionRegistrationService(
        Result<InstitutionRegistrationRequestResponse> result) : IInstitutionRegistrationService
    {
        public Task<Result<InstitutionRegistrationRequestResponse>> SubmitRequestAsync(
            SubmitInstitutionRegistrationRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }

    private sealed class StubUserIdentityService : IUserIdentityService
    {
        public Task<Result<API.Contracts.Auth.CurrentUserResponse>> GetCurrentUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<MyInstitutionsResponse> GetMyInstitutionsAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<IReadOnlyList<API.Contracts.Users.UserInstitutionRoleResponse>>> GetUserInstitutionRolesAsync(
            Guid callerUserId,
            Guid targetUserId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<API.Contracts.Users.UserInfoResponse>> GetUserInfoAsync(
            Guid callerUserId,
            Guid targetUserId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
