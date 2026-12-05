using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Users;
using SmartSchool.API.ModelBinding;
using SmartSchool.API.Models.Enums;

namespace SmartSchool.Tests.Contracts;

[TestFixture]
public class JsonEnumSerializationTests
{
    private JsonSerializerOptions _options = null!;

    [SetUp]
    public void SetUp()
    {
        _options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonSerializationDefaults.Configure(_options);
    }

    [TestCase(Gender.Male, "MALE")]
    [TestCase(Gender.Female, "FEMALE")]
    [TestCase(Gender.Other, "OTHER")]
    public void UserInfoResponse_SerializesAndDeserializesGenderAsScreamingCase(
        Gender gender,
        string expectedToken)
    {
        var response = new UserInfoResponse("First", "Last", null, null, gender, null);

        var json = JsonSerializer.Serialize(response, _options);
        var roundTripped = JsonSerializer.Deserialize<UserInfoResponse>(json, _options);

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Contain($"\"gender\":\"{expectedToken}\""));
            Assert.That(roundTripped, Is.Not.Null);
            Assert.That(roundTripped!.Gender, Is.EqualTo(gender));
        });
    }

    [Test]
    public void UserInfoResponse_PreservesNullGender()
    {
        var response = new UserInfoResponse("First", "Last", null, null, null, null);

        var json = JsonSerializer.Serialize(response, _options);
        var roundTripped = JsonSerializer.Deserialize<UserInfoResponse>(json, _options);

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Contain("\"gender\":null"));
            Assert.That(roundTripped, Is.Not.Null);
            Assert.That(roundTripped!.Gender, Is.Null);
        });
    }

    [TestCase(VerificationTokenType.MagicLink, "\"MAGIC_LINK\"")]
    [TestCase(VerificationTokenType.PasswordReset, "\"PASSWORD_RESET\"")]
    public void MultiWordEnum_SerializesAndDeserializesAsScreamingSnakeCase(
        VerificationTokenType tokenType,
        string expectedJson)
    {
        var json = JsonSerializer.Serialize(tokenType, _options);
        var roundTripped = JsonSerializer.Deserialize<VerificationTokenType>(json, _options);

        Assert.Multiple(() =>
        {
            Assert.That(json, Is.EqualTo(expectedJson));
            Assert.That(roundTripped, Is.EqualTo(tokenType));
        });
    }

    [TestCase("0")]
    [TestCase("1")]
    [TestCase("\"INVALID\"")]
    public void EnumDeserialization_RejectsIntegersAndUnknownStrings(string rawJson)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Gender>(rawJson, _options));
    }

    [TestCase(typeof(InstitutionStatus?), "ACTIVE", InstitutionStatus.Active)]
    [TestCase(typeof(InstitutionStatus?), "suspended", InstitutionStatus.Suspended)]
    [TestCase(typeof(VerificationTokenType?), "MAGIC_LINK", VerificationTokenType.MagicLink)]
    public async Task ModelBinder_BindsScreamingSnakeCaseQueryEnums(
        Type targetType,
        string rawQueryValue,
        object expectedEnum)
    {
        var context = await BindQueryValueAsync(targetType, "status", rawQueryValue);

        Assert.Multiple(() =>
        {
            Assert.That(context.ModelState.ErrorCount, Is.Zero);
            Assert.That(context.Result.IsModelSet, Is.True);
            Assert.That(context.Result.Model, Is.EqualTo(expectedEnum));
        });
    }

    [Test]
    public async Task ModelBinder_EmptyQueryValueForNullableEnum_BindsNull()
    {
        var context = await BindQueryValueAsync(typeof(InstitutionStatus?), "status", "");

        Assert.Multiple(() =>
        {
            Assert.That(context.ModelState.ErrorCount, Is.Zero);
            Assert.That(context.Result.IsModelSet, Is.True);
            Assert.That(context.Result.Model, Is.Null);
        });
    }

    [TestCase("0")]
    [TestCase("99")]
    [TestCase("BOGUS")]
    public async Task ModelBinder_RejectsNumericAndUnknownQueryEnumValues(string rawQueryValue)
    {
        var context = await BindQueryValueAsync(typeof(InstitutionStatus?), "status", rawQueryValue);

        Assert.Multiple(() =>
        {
            Assert.That(context.ModelState.IsValid, Is.False);
            Assert.That(context.ModelState.ErrorCount, Is.GreaterThan(0));
            Assert.That(context.Result.IsModelSet, Is.False);
        });
    }

    private static async Task<DefaultModelBindingContext> BindQueryValueAsync(
        Type modelType,
        string key,
        string value)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers(options =>
            options.ModelBinderProviders.Insert(0, new ScreamingSnakeEnumModelBinderProvider()));
        using var provider = services.BuildServiceProvider();

        var binderFactory = provider.GetRequiredService<IModelBinderFactory>();
        var metadataProvider = provider.GetRequiredService<IModelMetadataProvider>();
        var metadata = metadataProvider.GetMetadataForType(modelType);
        var binder = binderFactory.CreateBinder(new ModelBinderFactoryContext
        {
            Metadata = metadata,
            BindingInfo = new BindingInfo { BindingSource = BindingSource.Query },
            CacheToken = metadata
        });

        var actionContext = new ActionContext { HttpContext = new DefaultHttpContext() };
        var valueProvider = new QueryStringValueProvider(
            BindingSource.Query,
            new QueryCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
            {
                [key] = value
            }),
            CultureInfo.InvariantCulture);

        var bindingContext = DefaultModelBindingContext.CreateBindingContext(
            actionContext,
            valueProvider,
            metadata,
            new BindingInfo { BindingSource = BindingSource.Query },
            key);

        await binder.BindModelAsync(bindingContext);
        return (DefaultModelBindingContext)bindingContext;
    }
}
