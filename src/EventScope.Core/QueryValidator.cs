namespace EventScope.Core;

public sealed class InvalidQueryException : Exception
{
    public InvalidQueryException(string message) : base(message)
    {
    }
}

public sealed class EventLogAccessException : Exception
{
    public EventLogAccessException(string message, AccessProblem problem, Exception? inner = null)
        : base(message, inner) => Problem = problem;

    public AccessProblem Problem { get; }
}

public static class QueryValidator
{
    public const int MaxAllowedResults = 100_000;

    public static void Validate(EventQuery query)
    {
        if (query.Channels is null || query.Channels.Count == 0)
            throw new InvalidQueryException("Select at least one event log.");

        foreach (var channel in query.Channels)
        {
            if (string.IsNullOrWhiteSpace(channel.LogName))
                throw new InvalidQueryException("An event log name is blank.");
        }

        if (query.MaxResults is < 1 or > MaxAllowedResults)
            throw new InvalidQueryException($"Result limit must be between 1 and {MaxAllowedResults:N0}.");

        if (query.StartUtc is not null && query.EndUtc is not null &&
            query.EndUtc.Value.ToUniversalTime() < query.StartUtc.Value.ToUniversalTime())
            throw new InvalidQueryException("The end of the time range is earlier than the start.");
    }
}
