namespace SmartSchool.API.Contracts.Common;

public sealed record PagedResponse<T>(int Total, IReadOnlyList<T> Items);
