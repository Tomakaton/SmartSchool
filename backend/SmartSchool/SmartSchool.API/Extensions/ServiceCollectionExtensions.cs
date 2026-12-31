using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SmartSchool.API.Authorization;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Data;
using SmartSchool.API.Middleware;
using SmartSchool.API.ModelBinding;
using SmartSchool.API.Models;
using SmartSchool.API.Options;
using SmartSchool.API.Services.AcademicCalendar;
using SmartSchool.API.Services.Admin;
using SmartSchool.API.Services.Auth;
using SmartSchool.API.Services.Courses;
using SmartSchool.API.Services.Facilities;
using SmartSchool.API.Services.Homerooms;
using SmartSchool.API.Services.Institutions;
using SmartSchool.API.Services.Offerings;
using SmartSchool.API.Services.People;
using SmartSchool.API.Services.Scheduling;
using SmartSchool.API.Services.Student;
using SmartSchool.API.Services.Teacher;
using SmartSchool.API.Services.Users;

namespace SmartSchool.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSmartSchoolApi(this IServiceCollection services)
    {
        services.AddControllers(options =>
            {
                options.ModelBinderProviders.Insert(0, new ScreamingSnakeEnumModelBinderProvider());
            })
            .AddJsonOptions(options => JsonSerializationDefaults.Configure(options.JsonSerializerOptions));
        services.ConfigureHttpJsonOptions(options => JsonSerializationDefaults.Configure(options.SerializerOptions));
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddOpenApi();

        return services;
    }

    public static IServiceCollection AddSmartSchoolServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<SeedSettings>(configuration.GetSection(SeedSettings.SectionName));

        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IVerificationTokenService, VerificationTokenService>();
        services.AddSingleton<IAuthEmailSender, LoggingAuthEmailSender>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserIdentityService, UserIdentityService>();
        services.AddScoped<IInstitutionRegistrationService, InstitutionRegistrationService>();
        services.AddScoped<IInstitutionProvisioningService, InstitutionProvisioningService>();
        services.AddScoped<IInstitutionProfileService, InstitutionProfileService>();
        services.AddScoped<IAcademicCalendarService, AcademicCalendarService>();
        services.AddScoped<IFacilitiesService, FacilitiesService>();
        services.AddScoped<ICourseCatalogService, CourseCatalogService>();
        services.AddScoped<IInstitutionUserService, InstitutionUserService>();
        services.AddScoped<IStudentParentService, StudentParentService>();
        services.AddScoped<IHomeroomService, HomeroomService>();
        services.AddScoped<ICourseOfferingService, CourseOfferingService>();
        services.AddScoped<IScheduleSnapshotLoader, ScheduleSnapshotLoader>();
        services.AddScoped<ILessonTemplateService, LessonTemplateService>();
        services.AddScoped<ITeacherOfferingService, TeacherOfferingService>();
        services.AddScoped<ITeacherAttendanceService, TeacherAttendanceService>();
        services.AddScoped<ITeacherJustificationService, TeacherJustificationService>();
        services.AddScoped<ITeacherGradebookService, TeacherGradebookService>();
        services.AddScoped<IParentPortalService, ParentPortalService>();
        services.AddScoped<IStudentPortalService, StudentPortalService>();
        services.AddScoped<IAdminInstitutionService, AdminInstitutionService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IRoleResolutionService, RoleResolutionService>();
        services.AddScoped<IAuthorizationHandler, InstitutionRoleHandler>();
        services.AddScoped<IAuthorizationHandler, PlatformAdminHandler>();
        services.AddScoped<IAuthorizationHandler, CourseInstructorHandler>();
        services.AddScoped<DbSeeder>();

        return services;
    }

    public static IServiceCollection AddSmartSchoolAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwtSettings = configuration
            .GetSection(JwtSettings.SectionName)
            .Get<JwtSettings>()
            ?? throw new InvalidOperationException(
                $"The '{JwtSettings.SectionName}' configuration section is missing.");

        // HMAC-SHA256 needs at least 256 bits of key material; fail fast instead of issuing weak tokens.
        if (Encoding.UTF8.GetByteCount(jwtSettings.SigningKey) < 32)
        {
            throw new InvalidOperationException(
                $"'{JwtSettings.SectionName}:SigningKey' must be at least 32 bytes long.");
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtSettings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    // Access tokens are short-lived and carry identity + security stamp only (never roles).
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtRegisteredClaimNames.Sub
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = JwtSecurityStampValidator.ValidateAsync
                };
            });

        services.AddAuthorizationBuilder()
            .AddSmartSchoolAuthorizationPolicies();

        return services;
    }
}
