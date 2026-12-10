namespace MemeUp.Core;

/// <summary>Entities whose CreatedAt/UpdatedAt are set by <see cref="Persistence.TimestampInterceptor"/>.</summary>
public interface ITimestamped
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}
