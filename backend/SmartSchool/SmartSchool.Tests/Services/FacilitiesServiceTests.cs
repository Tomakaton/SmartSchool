using Microsoft.EntityFrameworkCore;
using SmartSchool.API.Contracts.Common;
using SmartSchool.API.Contracts.Facilities;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Models.Enums;
using SmartSchool.API.Services.Facilities;

namespace SmartSchool.Tests.Services;

[TestFixture]
public class FacilitiesServiceTests
{
    private ApplicationDbContext _dbContext = null!;
    private FacilitiesService _service = null!;
    private Institution _schoolA = null!;
    private Institution _schoolB = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"facilities-tests-{Guid.NewGuid()}")
                .Options);
        _service = new FacilitiesService(_dbContext);

        _schoolA = CreateInstitution("School A");
        _schoolB = CreateInstitution("School B");
        _dbContext.AddRange(_schoolA, _schoolB);
        await _dbContext.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task GetBuildingsAsync_ReturnsOnlyTenantBuildingsWithSortedRooms()
    {
        await _service.CreateBuildingAsync(_schoolA.Id, new CreateBuildingRequest(
            "Science Building",
            [
                new CreateRoomItemRequest("304", 25),
                new CreateRoomItemRequest("303", 30)
            ]));
        await _service.CreateBuildingAsync(_schoolA.Id, new CreateBuildingRequest("Arts Building"));
        await _service.CreateBuildingAsync(_schoolB.Id, new CreateBuildingRequest("Other School Building"));

        var buildings = await _service.GetBuildingsAsync(_schoolA.Id);

        Assert.Multiple(() =>
        {
            Assert.That(buildings.Select(b => b.Name), Is.EqualTo(new[] { "Arts Building", "Science Building" }));
            Assert.That(buildings[0].Rooms, Is.Empty);
            Assert.That(buildings[1].Rooms.Select(r => r.RoomNumber), Is.EqualTo(new[] { "303", "304" }));
            Assert.That(buildings[1].Rooms[0].Capacity, Is.EqualTo(30));
        });
    }

    [Test]
    public async Task CreateBuildingAsync_ValidatesDuplicateNameDuplicateRoomNumberAndCapacity()
    {
        await _service.CreateBuildingAsync(_schoolA.Id, new CreateBuildingRequest("Main Building"));

        var duplicateName = await _service.CreateBuildingAsync(
            _schoolA.Id,
            new CreateBuildingRequest("Main Building"));
        var duplicateRoom = await _service.CreateBuildingAsync(
            _schoolA.Id,
            new CreateBuildingRequest(
                "Annex",
                [
                    new CreateRoomItemRequest("101", 30),
                    new CreateRoomItemRequest("101", 25)
                ]));
        var invalidCapacity = await _service.CreateBuildingAsync(
            _schoolA.Id,
            new CreateBuildingRequest(
                "Lab",
                [new CreateRoomItemRequest("201", 0)]));

        Assert.Multiple(() =>
        {
            Assert.That(duplicateName.Succeeded, Is.False);
            Assert.That(duplicateName.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(duplicateRoom.Succeeded, Is.False);
            Assert.That(duplicateRoom.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
            Assert.That(invalidCapacity.Succeeded, Is.False);
            Assert.That(invalidCapacity.ErrorKind, Is.EqualTo(ResultErrorKind.Validation));
        });
    }

    [Test]
    public async Task UpdateBuildingAsync_RenamesBuildingAndUpsertsRooms()
    {
        var created = (await _service.CreateBuildingAsync(_schoolA.Id, new CreateBuildingRequest(
            "Main Building",
            [new CreateRoomItemRequest("101", 30)]))).Value!;
        var existingRoomId = created.Rooms[0].Id;

        var updateResult = await _service.UpdateBuildingAsync(
            _schoolA.Id,
            created.Id,
            new UpdateBuildingRequest(
                "Main Building (Renovated)",
                [
                    new UpsertRoomItemRequest(existingRoomId, "101A", 35),
                    new UpsertRoomItemRequest(null, "102", 28)
                ]));

        var buildings = await _service.GetBuildingsAsync(_schoolA.Id);

        Assert.Multiple(() =>
        {
            Assert.That(updateResult.Succeeded, Is.True, updateResult.Error);
            Assert.That(buildings.Single().Name, Is.EqualTo("Main Building (Renovated)"));
            Assert.That(buildings.Single().Rooms.Select(r => r.RoomNumber), Is.EqualTo(new[] { "101A", "102" }));
            Assert.That(buildings.Single().Rooms[0].Capacity, Is.EqualTo(35));
            Assert.That(buildings.Single().Rooms[1].Capacity, Is.EqualTo(28));
        });
    }

    [Test]
    public async Task UpdateBuildingAsync_RejectsCrossTenantBuildingUnknownRoomAndRoomNumberCollision()
    {
        var schoolABuilding = (await _service.CreateBuildingAsync(_schoolA.Id, new CreateBuildingRequest(
            "Building A",
            [new CreateRoomItemRequest("101", 30)]))).Value!;
        var schoolBBuilding = (await _service.CreateBuildingAsync(_schoolB.Id, new CreateBuildingRequest(
            "Building B",
            [new CreateRoomItemRequest("201", 20)]))).Value!;

        var crossTenant = await _service.UpdateBuildingAsync(
            _schoolA.Id,
            schoolBBuilding.Id,
            new UpdateBuildingRequest("Hacked"));
        var unknownRoom = await _service.UpdateBuildingAsync(
            _schoolA.Id,
            schoolABuilding.Id,
            new UpdateBuildingRequest("Building A", [new UpsertRoomItemRequest(schoolBBuilding.Rooms[0].Id, "999", 20)]));
        var collidingRoom = await _service.UpdateBuildingAsync(
            _schoolA.Id,
            schoolABuilding.Id,
            new UpdateBuildingRequest("Building A", [new UpsertRoomItemRequest(null, "101", 25)]));

        Assert.Multiple(() =>
        {
            Assert.That(crossTenant.Succeeded, Is.False);
            Assert.That(crossTenant.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(unknownRoom.Succeeded, Is.False);
            Assert.That(unknownRoom.ErrorKind, Is.EqualTo(ResultErrorKind.NotFound));
            Assert.That(collidingRoom.Succeeded, Is.False);
            Assert.That(collidingRoom.ErrorKind, Is.EqualTo(ResultErrorKind.Conflict));
        });
    }

    [Test]
    public async Task UpdateBuildingAsync_SupportsSwappingRoomNumbersAndReusingVacatedNumber()
    {
        var created = (await _service.CreateBuildingAsync(
            _schoolA.Id,
            new CreateBuildingRequest(
                "Science Wing",
                [new CreateRoomItemRequest("101", 20), new CreateRoomItemRequest("102", 30)]))).Value!;
        var room101 = created.Rooms.Single(r => r.RoomNumber == "101");
        var room102 = created.Rooms.Single(r => r.RoomNumber == "102");

        var swapResult = await _service.UpdateBuildingAsync(
            _schoolA.Id,
            created.Id,
            new UpdateBuildingRequest(
                "Science Wing",
                [
                    new UpsertRoomItemRequest(room101.Id, "102", 25),
                    new UpsertRoomItemRequest(room102.Id, "101", 35)
                ]));

        var reuseResult = await _service.UpdateBuildingAsync(
            _schoolA.Id,
            created.Id,
            new UpdateBuildingRequest(
                "Science Wing",
                [
                    new UpsertRoomItemRequest(room101.Id, "103", 25),
                    new UpsertRoomItemRequest(null, "102", 18)
                ]));

        var buildings = await _service.GetBuildingsAsync(_schoolA.Id);
        var rooms = buildings.Single().Rooms;

        Assert.Multiple(() =>
        {
            Assert.That(swapResult.Succeeded, Is.True, swapResult.Error);
            Assert.That(reuseResult.Succeeded, Is.True, reuseResult.Error);
            Assert.That(rooms.Select(r => r.RoomNumber), Is.EqualTo(new[] { "101", "102", "103" }));
            Assert.That(rooms.Single(r => r.Id == room102.Id).RoomNumber, Is.EqualTo("101"));
            Assert.That(rooms.Single(r => r.Id == room101.Id).RoomNumber, Is.EqualTo("103"));
            Assert.That(rooms.Single(r => r.RoomNumber == "102").Capacity, Is.EqualTo(18));
        });
    }

    private static Institution CreateInstitution(string name) => new()
    {
        Name = name,
        Type = "HIGH_SCHOOL",
        TimeZoneId = "Asia/Jerusalem",
        Status = InstitutionStatus.Active,
        DateCreated = DateTime.UtcNow
    };
}
