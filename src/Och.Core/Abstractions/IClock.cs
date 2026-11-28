namespace Och.Core.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
