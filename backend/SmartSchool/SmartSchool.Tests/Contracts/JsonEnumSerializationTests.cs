using System.Text.Json;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Users;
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
}
