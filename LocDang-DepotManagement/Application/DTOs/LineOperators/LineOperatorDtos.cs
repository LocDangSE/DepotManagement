namespace LocDang_DepotManagement.Application.DTOs.LineOperators;

public sealed record LineOperatorDto(
    Guid Id,
    string Code,
    string Name,
    bool IsActive);

public sealed record LineOperatorCreateRequest(
    string Code,
    string Name);

