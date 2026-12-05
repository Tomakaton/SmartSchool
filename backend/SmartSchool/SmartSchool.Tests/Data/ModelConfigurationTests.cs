using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.Tests.Data;

/// <summary>
/// Checks EF model configuration that InMemory tests would otherwise not exercise: value
/// conversions and the relational check constraints that the migrations emit.
/// </summary>
[TestFixture]
public class ModelConfigurationTests
{
    private ApplicationDbContext _dbContext = null!;

    [SetUp]
    public void SetUp() =>
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"model-configuration-tests-{Guid.NewGuid()}")
                .Options);

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [TestCase(InstitutionStatus.Active, "ACTIVE")]
    [TestCase(InstitutionStatus.Suspended, "SUSPENDED")]
    [TestCase(InstitutionStatus.Archived, "ARCHIVED")]
    public void InstitutionStatus_IsStoredAsScreamingCaseWireName(InstitutionStatus status, string expected)
    {
        var converter = _dbContext.Model
            .FindEntityType(typeof(Institution))!
            .FindProperty(nameof(Institution.Status))!
            .GetValueConverter()!;

        Assert.Multiple(() =>
        {
            Assert.That(converter.ConvertToProvider(status), Is.EqualTo(expected));
            Assert.That(converter.ConvertFromProvider(expected), Is.EqualTo(status));
        });
    }

    [Test]
    public void InstitutionStatus_ReadsLegacyPascalCaseValues()
    {
        var converter = _dbContext.Model
            .FindEntityType(typeof(Institution))!
            .FindProperty(nameof(Institution.Status))!
            .GetValueConverter()!;

        Assert.That(converter.ConvertFromProvider("Suspended"), Is.EqualTo(InstitutionStatus.Suspended));
    }

    [TestCase(typeof(AcademicYear), "CK_AcademicYears_ValidDates")]
    [TestCase(typeof(Course), "CK_Courses_GradeLevel")]
    [TestCase(typeof(Course), "CK_Courses_DefaultUnits")]
    [TestCase(typeof(Institution), "CK_Institutions_Status")]
    [TestCase(typeof(InstitutionRegistrationRequest), "CK_InstitutionRegistrationRequests_Status")]
    [TestCase(typeof(InstitutionRegistrationRequest), "CK_InstitutionRegistrationRequests_Gender")]
    [TestCase(typeof(RoleAssignment), "CK_RoleAssignments_ValidDates")]
    [TestCase(typeof(Room), "CK_Rooms_Capacity")]
    [TestCase(typeof(Term), "CK_Terms_ValidDates")]
    [TestCase(typeof(UserInfo), "CK_UserInfos_Gender")]
    [TestCase(typeof(VerificationToken), "CK_VerificationTokens_TokenType")]
    [TestCase(typeof(VerificationToken), "CK_VerificationTokens_ExpiresAfterCreated")]
    public void CheckConstraint_IsConfigured(Type entityType, string constraintName)
    {
        // Check constraints are design-time metadata; the runtime model does not keep them.
        var constraints = _dbContext.GetService<IDesignTimeModel>().Model
            .FindEntityType(entityType)!
            .GetCheckConstraints()
            .Select(constraint => constraint.ModelName);

        Assert.That(constraints, Does.Contain(constraintName));
    }

    [Test]
    public async Task RoleAssignment_CanBeEndedInPlace()
    {
        var role = new Role { Id = 1, Name = "TEACHER", IsActive = true };
        var user = new User { Email = "teacher@example.com", PasswordHash = "hash" };
        var assignment = new RoleAssignment
        {
            UserId = user.Id,
            User = user,
            RoleId = role.Id,
            Role = role,
            ValidFrom = new DateOnly(2026, 9, 1)
        };

        _dbContext.AddRange(role, user, assignment);
        await _dbContext.SaveChangesAsync();

        assignment.ValidTo = new DateOnly(2026, 11, 18);
        await _dbContext.SaveChangesAsync();

        _dbContext.ChangeTracker.Clear();
        var stored = await _dbContext.RoleAssignments.SingleAsync();

        Assert.That(stored.ValidTo, Is.EqualTo(new DateOnly(2026, 11, 18)));
    }

    [Test]
    public void User_DefaultsToUnactivatedWithUniqueSecurityStamp()
    {
        var first = new User { Email = "a@example.com", PasswordHash = string.Empty };
        var second = new User { Email = "b@example.com", PasswordHash = string.Empty };
        var isActivatedDefault = _dbContext.Model
            .FindEntityType(typeof(User))!
            .FindProperty(nameof(User.IsActivated))!
            .GetDefaultValue();

        Assert.Multiple(() =>
        {
            Assert.That(first.IsActivated, Is.False);
            Assert.That(isActivatedDefault, Is.EqualTo(false));
            Assert.That(first.SecurityStamp, Has.Length.EqualTo(32));
            Assert.That(second.SecurityStamp, Is.Not.EqualTo(first.SecurityStamp));
        });
    }

    [Test]
    public void RefreshToken_ConfiguresXminConcurrencyTokenAndRevocationIndexes()
    {
        var entityType = _dbContext.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(RefreshToken))!;
        var versionProperty = entityType.FindProperty(nameof(RefreshToken.Version))!;
        var indexColumnSets = entityType.GetIndexes()
            .Select(index => index.Properties.Select(property => property.Name).ToArray())
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(versionProperty.IsConcurrencyToken, Is.True);
            Assert.That(versionProperty.ValueGenerated, Is.EqualTo(ValueGenerated.OnAddOrUpdate));
            Assert.That(
                indexColumnSets,
                Has.Some.EqualTo(new[] { nameof(RefreshToken.UserId), nameof(RefreshToken.RevokedAt) }));
            Assert.That(
                indexColumnSets,
                Has.Some.EqualTo(new[] { nameof(RefreshToken.FamilyId), nameof(RefreshToken.RevokedAt) }));
        });
    }

    [Test]
    public void UserEmail_IsConfiguredAsCitext()
    {
        var emailProperty = _dbContext.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(User))!
            .FindProperty(nameof(User.Email))!;

        Assert.That(emailProperty[RelationalAnnotationNames.ColumnType], Is.EqualTo("citext"));
    }

    [TestCase(VerificationTokenType.MagicLink, "MAGIC_LINK")]
    [TestCase(VerificationTokenType.PasswordReset, "PASSWORD_RESET")]
    public void VerificationTokenType_IsStoredAsScreamingSnakeCaseWireName(
        VerificationTokenType tokenType,
        string expected)
    {
        var converter = _dbContext.Model
            .FindEntityType(typeof(VerificationToken))!
            .FindProperty(nameof(VerificationToken.TokenType))!
            .GetValueConverter()!;

        Assert.Multiple(() =>
        {
            Assert.That(converter.ConvertToProvider(tokenType), Is.EqualTo(expected));
            Assert.That(converter.ConvertFromProvider(expected), Is.EqualTo(tokenType));
        });
    }

    [Test]
    public void VerificationToken_ConfiguresXminConcurrencyUniqueHashAndUserTypeIndex()
    {
        var entityType = _dbContext.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(VerificationToken))!;
        var versionProperty = entityType.FindProperty(nameof(VerificationToken.Version))!;
        var indexes = entityType.GetIndexes().ToList();

        var tokenHashIndex = indexes.SingleOrDefault(index =>
            index.Properties.Select(p => p.Name).SequenceEqual([nameof(VerificationToken.TokenHash)]));
        var userTypeIndex = indexes.SingleOrDefault(index =>
            index.Properties.Select(p => p.Name)
                .SequenceEqual([nameof(VerificationToken.UserId), nameof(VerificationToken.TokenType)]));

        Assert.Multiple(() =>
        {
            Assert.That(versionProperty.IsConcurrencyToken, Is.True);
            Assert.That(versionProperty.ValueGenerated, Is.EqualTo(ValueGenerated.OnAddOrUpdate));
            Assert.That(tokenHashIndex, Is.Not.Null);
            Assert.That(tokenHashIndex!.IsUnique, Is.True);
            Assert.That(userTypeIndex, Is.Not.Null);
        });
    }

    [Test]
    public async Task VerificationToken_CanBeMarkedUsedOrRevokedInPlace()
    {
        var user = new User { Email = "pending@example.com", PasswordHash = string.Empty };
        var createdAt = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
        var token = new VerificationToken
        {
            UserId = user.Id,
            User = user,
            TokenHash = "0123456789ABCDEF",
            TokenType = VerificationTokenType.MagicLink,
            CreatedAt = createdAt,
            ExpiresAt = createdAt.AddHours(24)
        };

        _dbContext.AddRange(user, token);
        await _dbContext.SaveChangesAsync();

        var usedAt = createdAt.AddMinutes(10);
        var revokedAt = createdAt.AddMinutes(20);
        token.UsedAt = usedAt;
        token.RevokedAt = revokedAt;
        await _dbContext.SaveChangesAsync();

        _dbContext.ChangeTracker.Clear();
        var stored = await _dbContext.VerificationTokens.SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(stored.UsedAt, Is.EqualTo(usedAt));
            Assert.That(stored.RevokedAt, Is.EqualTo(revokedAt));
        });
    }

    [Test]
    public void UserInfo_ConfiguresOneToOneUniqueForeignKeyAndOptionalProfileFields()
    {
        var entityType = _dbContext.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(UserInfo))!;
        var userForeignKey = entityType
            .FindForeignKeys(entityType.FindProperty(nameof(UserInfo.UserId))!)
            .Single();

        Assert.Multiple(() =>
        {
            Assert.That(userForeignKey.IsUnique, Is.True);
            Assert.That(userForeignKey.DeleteBehavior, Is.EqualTo(DeleteBehavior.Cascade));
            Assert.That(entityType.FindProperty(nameof(UserInfo.FirstName))!.IsNullable, Is.False);
            Assert.That(entityType.FindProperty(nameof(UserInfo.LastName))!.IsNullable, Is.False);
            Assert.That(entityType.FindProperty(nameof(UserInfo.GovernmentId))!.IsNullable, Is.True);
            Assert.That(entityType.FindProperty(nameof(UserInfo.DateOfBirth))!.IsNullable, Is.True);
            Assert.That(entityType.FindProperty(nameof(UserInfo.Gender))!.IsNullable, Is.True);
            Assert.That(entityType.FindProperty(nameof(UserInfo.PhoneNumber))!.IsNullable, Is.True);
        });
    }

    [Test]
    public async Task UserInfo_CanBeCreatedWithMinimalFieldsAndUpdatedInPlace()
    {
        var user = new User { Email = "student@example.com", PasswordHash = string.Empty };
        var info = new UserInfo
        {
            UserId = user.Id,
            User = user,
            FirstName = "John",
            LastName = "Doe"
        };

        _dbContext.AddRange(user, info);
        await _dbContext.SaveChangesAsync();

        info.FirstName = "Jonathan";
        info.GovernmentId = "1234567890";
        info.DateOfBirth = new DateOnly(2012, 4, 21);
        info.Gender = Gender.Male;
        info.PhoneNumber = "+9725123456789";
        await _dbContext.SaveChangesAsync();

        _dbContext.ChangeTracker.Clear();
        var reloaded = await _dbContext.Users
            .Include(u => u.UserInfo)
            .SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(reloaded.UserInfo, Is.Not.Null);
            Assert.That(reloaded.UserInfo!.FirstName, Is.EqualTo("Jonathan"));
            Assert.That(reloaded.UserInfo.LastName, Is.EqualTo("Doe"));
            Assert.That(reloaded.UserInfo.GovernmentId, Is.EqualTo("1234567890"));
            Assert.That(reloaded.UserInfo.DateOfBirth, Is.EqualTo(new DateOnly(2012, 4, 21)));
            Assert.That(reloaded.UserInfo.Gender, Is.EqualTo(Gender.Male));
            Assert.That(reloaded.UserInfo.PhoneNumber, Is.EqualTo("+9725123456789"));
        });
    }

    [TestCase(Gender.Male, "MALE")]
    [TestCase(Gender.Female, "FEMALE")]
    [TestCase(Gender.Other, "OTHER")]
    public void Gender_IsStoredAsScreamingCaseWireName(Gender gender, string expected)
    {
        var userInfoConverter = _dbContext.Model
            .FindEntityType(typeof(UserInfo))!
            .FindProperty(nameof(UserInfo.Gender))!
            .GetValueConverter()!;
        var requestConverter = _dbContext.Model
            .FindEntityType(typeof(InstitutionRegistrationRequest))!
            .FindProperty(nameof(InstitutionRegistrationRequest.Gender))!
            .GetValueConverter()!;

        Assert.Multiple(() =>
        {
            Assert.That(userInfoConverter.ConvertToProvider(gender), Is.EqualTo(expected));
            Assert.That(userInfoConverter.ConvertFromProvider(expected), Is.EqualTo(gender));
            Assert.That(requestConverter.ConvertToProvider(gender), Is.EqualTo(expected));
            Assert.That(requestConverter.ConvertFromProvider(expected), Is.EqualTo(gender));
        });
    }

    [TestCase(InstitutionRegistrationRequestStatus.Pending, "PENDING")]
    [TestCase(InstitutionRegistrationRequestStatus.Approved, "APPROVED")]
    [TestCase(InstitutionRegistrationRequestStatus.Rejected, "REJECTED")]
    public void InstitutionRegistrationRequestStatus_IsStoredAsScreamingCaseWireName(
        InstitutionRegistrationRequestStatus status,
        string expected)
    {
        var converter = _dbContext.Model
            .FindEntityType(typeof(InstitutionRegistrationRequest))!
            .FindProperty(nameof(InstitutionRegistrationRequest.Status))!
            .GetValueConverter()!;

        Assert.Multiple(() =>
        {
            Assert.That(converter.ConvertToProvider(status), Is.EqualTo(expected));
            Assert.That(converter.ConvertFromProvider(expected), Is.EqualTo(status));
        });
    }

    [Test]
    public void InstitutionRegistrationRequest_ConfiguresCitextEmailXminAndStatusIndex()
    {
        var entityType = _dbContext.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(InstitutionRegistrationRequest))!;
        var emailProperty = entityType.FindProperty(nameof(InstitutionRegistrationRequest.ContactEmail))!;
        var versionProperty = entityType.FindProperty(nameof(InstitutionRegistrationRequest.Version))!;
        var indexColumnSets = entityType.GetIndexes()
            .Select(index => index.Properties.Select(p => p.Name).ToArray())
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(emailProperty[RelationalAnnotationNames.ColumnType], Is.EqualTo("citext"));
            Assert.That(versionProperty.IsConcurrencyToken, Is.True);
            Assert.That(versionProperty.ValueGenerated, Is.EqualTo(ValueGenerated.OnAddOrUpdate));
            Assert.That(
                indexColumnSets,
                Has.Some.EqualTo(new[]
                {
                    nameof(InstitutionRegistrationRequest.Status),
                    nameof(InstitutionRegistrationRequest.SubmittedAt)
                }));
        });
    }

    [Test]
    public async Task InstitutionRegistrationRequest_CanBeReviewedInPlace()
    {
        var reviewer = new User { Email = "admin@smartschool.local", PasswordHash = "hash", IsActivated = true };
        var submittedAt = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);
        var request = new InstitutionRegistrationRequest
        {
            InstitutionName = "Haifa Science School",
            InstitutionType = "HIGH_SCHOOL",
            TimeZoneId = "Asia/Jerusalem",
            ContactEmail = "principal@haifascience.edu",
            ContactFirstName = "David",
            ContactLastName = "Levi",
            SubmittedAt = submittedAt
        };

        _dbContext.AddRange(reviewer, request);
        await _dbContext.SaveChangesAsync();

        var reviewedAt = submittedAt.AddHours(2);
        request.Status = InstitutionRegistrationRequestStatus.Rejected;
        request.ReviewedAt = reviewedAt;
        request.ReviewedByUserId = reviewer.Id;
        request.RejectionReason = "Incomplete details";
        await _dbContext.SaveChangesAsync();

        _dbContext.ChangeTracker.Clear();
        var stored = await _dbContext.InstitutionRegistrationRequests.SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(stored.Status, Is.EqualTo(InstitutionRegistrationRequestStatus.Rejected));
            Assert.That(stored.ReviewedAt, Is.EqualTo(reviewedAt));
            Assert.That(stored.ReviewedByUserId, Is.EqualTo(reviewer.Id));
            Assert.That(stored.RejectionReason, Is.EqualTo("Incomplete details"));
        });
    }

    [Test]
    public void AcademicYearAndTerm_ConfigureUniqueAndPartialUniqueIndexes()
    {
        var designTimeModel = _dbContext.GetService<IDesignTimeModel>().Model;
        var yearIndexes = designTimeModel.FindEntityType(typeof(AcademicYear))!.GetIndexes().ToList();
        var termIndexes = designTimeModel.FindEntityType(typeof(Term))!.GetIndexes().ToList();

        var yearNameIndex = yearIndexes.Single(index => index.GetDatabaseName() == "IX_AcademicYears_InstitutionId_Name");
        var yearCurrentIndex = yearIndexes.Single(index => index.GetDatabaseName() == "IX_AcademicYears_InstitutionId_IsCurrent");
        var termNameIndex = termIndexes.Single(index => index.GetDatabaseName() == "IX_Terms_AcademicYearId_Name");
        var termActiveIndex = termIndexes.Single(index => index.GetDatabaseName() == "IX_Terms_AcademicYearId_IsActive");

        Assert.Multiple(() =>
        {
            Assert.That(yearNameIndex.IsUnique, Is.True);
            Assert.That(yearCurrentIndex.IsUnique, Is.True);
            Assert.That(yearCurrentIndex.GetFilter(), Is.EqualTo("\"IsCurrent\" = TRUE"));
            Assert.That(termNameIndex.IsUnique, Is.True);
            Assert.That(termActiveIndex.IsUnique, Is.True);
            Assert.That(termActiveIndex.GetFilter(), Is.EqualTo("\"IsActive\" = TRUE"));
        });
    }

    [Test]
    public void BuildingAndRoom_ConfigureUniqueIndexes()
    {
        var designTimeModel = _dbContext.GetService<IDesignTimeModel>().Model;
        var buildingNameIndex = designTimeModel.FindEntityType(typeof(Building))!
            .GetIndexes()
            .Single(index => index.GetDatabaseName() == "IX_Buildings_InstitutionId_Name");
        var roomNumberIndex = designTimeModel.FindEntityType(typeof(Room))!
            .GetIndexes()
            .Single(index => index.GetDatabaseName() == "IX_Rooms_BuildingId_RoomNumber");

        Assert.Multiple(() =>
        {
            Assert.That(buildingNameIndex.IsUnique, Is.True);
            Assert.That(roomNumberIndex.IsUnique, Is.True);
        });
    }

    [Test]
    public void Course_ConfiguresUniqueIndexAndActiveDefault()
    {
        var designTimeModel = _dbContext.GetService<IDesignTimeModel>().Model;
        var courseEntity = designTimeModel.FindEntityType(typeof(Course))!;
        var uniqueIndex = courseEntity.GetIndexes()
            .Single(index => index.GetDatabaseName() == "IX_Courses_InstitutionId_Name_GradeLevel");
        var isActiveDefault = courseEntity.FindProperty(nameof(Course.IsActive))!.GetDefaultValue();

        Assert.Multiple(() =>
        {
            Assert.That(uniqueIndex.IsUnique, Is.True);
            Assert.That(isActiveDefault, Is.EqualTo(true));
        });
    }
}
