using LocDang_DepotManagement.Application.Interfaces;

namespace CleanArchitecture.Infrastructure.Services;

public sealed class DateTimeProvider : IDateTimeProvider
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
