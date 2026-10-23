using System.Diagnostics.Eventing.Reader;
using System.Security;
using EventScope.Core;
using WinEventRecord = System.Diagnostics.Eventing.Reader.EventRecord;

namespace EventScope;

public sealed class WindowsEventLogSource : IEventLogSource
{
    public IReadOnlyList<string> GetChannelNames(SessionRequest session, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using var logSession = Open(session);
            return ChannelCatalog.Sort(logSession.GetLogNames());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw Wrap(ex, session, null);
        }
    }

    public EventReadResult Query(
        EventQuery query,
        SessionRequest session,
        IProgress<ReadProgress>? progress,
        CancellationToken cancellationToken)
    {
        QueryValidator.Validate(query);
        cancellationToken.ThrowIfCancellationRequested();

        EventLogSession logSession;
        try
        {
            logSession = Open(session);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw Wrap(ex, session, null);
        }

        using (logSession)
        {
            var found = new List<EventScope.Core.EventRecord>();
            var errors = new List<ChannelError>();
            var remote = !ComputerName.IsLocal(session.Computer, Environment.MachineName);

            foreach (var channel in query.Channels)
            {
                if (cancellationToken.IsCancellationRequested)
                    return Finish(found, errors, query.MaxResults, cancelled: true);

                var xpath = XPathQueryBuilder.Build(query, channel);
                progress?.Report(new ReadProgress(found.Count, channel.LogName, $"Reading {channel.LogName}…"));
                try
                {
                    var eventQuery = new EventLogQuery(channel.LogName, PathType.LogName, xpath)
                    {
                        Session = logSession,
                        ReverseDirection = true,
                        TolerateQueryErrors = true
                    };
                    using var reader = new EventLogReader(eventQuery);
                    var fromChannel = 0;
                    while (fromChannel < query.MaxResults)
                    {
                        if (cancellationToken.IsCancellationRequested)
                            return Finish(found, errors, query.MaxResults, cancelled: true);

                        WinEventRecord? raw;
                        try
                        {
                            raw = reader.ReadEvent();
                        }
                        catch (EventLogException ex)
                        {
                            errors.Add(ErrorFor(channel.LogName, ex, remote, session.Computer));
                            break;
                        }

                        if (raw is null)
                            break;

                        using (raw)
                        {
                            found.Add(Map(raw, channel.LogName));
                        }

                        fromChannel++;
                        if (fromChannel % 40 == 0)
                        {
                            progress?.Report(new ReadProgress(
                                found.Count,
                                channel.LogName,
                                $"Reading {channel.LogName}… {found.Count:N0} events"));
                        }
                    }
                }
                catch (Exception ex) when (ex is EventLogException or UnauthorizedAccessException or SecurityException)
                {
                    errors.Add(ErrorFor(channel.LogName, ex, remote, session.Computer));
                }
            }

            progress?.Report(new ReadProgress(found.Count, null, $"Read {found.Count:N0} events"));
            return Finish(found, errors, query.MaxResults, cancelled: false);
        }
    }

    private static EventReadResult Finish(List<EventScope.Core.EventRecord> found, List<ChannelError> errors, int max, bool cancelled)
    {
        var events = found
            .OrderByDescending(record => record.TimeCreated)
            .ThenByDescending(record => record.RecordId ?? 0)
            .Take(max)
            .ToList();
        return new EventReadResult { Events = events, Errors = errors, Cancelled = cancelled };
    }

    private static EventLogSession Open(SessionRequest session)
    {
        var computer = session.Computer?.Trim();
        var local = ComputerName.IsLocal(computer, Environment.MachineName);
        if (!session.HasAlternateCredentials)
            return local || string.IsNullOrWhiteSpace(computer) ? new EventLogSession() : new EventLogSession(computer);

        var parts = CredentialUser.Split(session.Domain, session.User ?? "");
        var server = local || string.IsNullOrWhiteSpace(computer) ? Environment.MachineName : computer;
        using var password = new SecureString();
        foreach (var character in session.Password ?? string.Empty)
            password.AppendChar(character);
        password.MakeReadOnly();
        return new EventLogSession(server, parts.Domain ?? string.Empty, parts.User, password, SessionAuthentication.Default);
    }

    private static EventScope.Core.EventRecord Map(WinEventRecord ev, string fallbackLog)
    {
        var xml = "";
        try
        {
            xml = ev.ToXml() ?? "";
        }
        catch (EventLogException)
        {
            xml = "";
        }

        EventScope.Core.EventRecord? parsed = null;
        if (xml.Length > 0)
        {
            try
            {
                parsed = EventXml.Parse(xml);
            }
            catch (EventXmlException)
            {
                parsed = null;
            }
        }

        if (ev is not EventLogRecord rec)
        {
            return parsed ?? new EventScope.Core.EventRecord
            {
                TimeCreated = DateTimeOffset.UtcNow,
                EventId = ev.Id,
                LogName = fallbackLog,
                Xml = xml
            };
        }

        var message = parsed?.Message ?? "";
        try
        {
            var formatted = rec.FormatDescription();
            if (!string.IsNullOrWhiteSpace(formatted))
                message = formatted;
        }
        catch (EventLogException)
        {
            // The provider message DLL is not available. Keep the XML rendering if we have one.
        }

        string task = parsed?.TaskCategory ?? "";
        try
        {
            if (!string.IsNullOrWhiteSpace(rec.TaskDisplayName))
                task = rec.TaskDisplayName;
        }
        catch (EventLogException)
        {
            // Task metadata is optional.
        }

        var level = rec.Level.HasValue ? (EventScope.Core.EventLevel)rec.Level.Value : parsed?.Level ?? EventScope.Core.EventLevel.Information;
        return new EventScope.Core.EventRecord
        {
            TimeCreated = rec.TimeCreated.HasValue ? ToOffset(rec.TimeCreated.Value) : parsed?.TimeCreated ?? DateTimeOffset.UtcNow,
            Level = level,
            EventId = rec.Id,
            Source = rec.ProviderName ?? parsed?.Source ?? "",
            LogName = string.IsNullOrWhiteSpace(rec.LogName) ? parsed?.LogName ?? fallbackLog : rec.LogName,
            Computer = rec.MachineName ?? parsed?.Computer ?? "",
            TaskCategory = task,
            Message = message,
            Xml = xml,
            RecordId = rec.RecordId ?? parsed?.RecordId,
            Data = parsed?.Data ?? EventScope.Core.EventRecord.EmptyData
        };
    }

    private static DateTimeOffset ToOffset(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => new DateTimeOffset(value),
        DateTimeKind.Utc => new DateTimeOffset(value, TimeSpan.Zero),
        _ => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc), TimeSpan.Zero)
    };

    private static ChannelError ErrorFor(string log, Exception ex, bool remote, string? computer)
    {
        var problem = EventAccessClassifier.Classify(ex.ToString(), remote);
        var security = log.Equals("Security", StringComparison.OrdinalIgnoreCase);
        return new ChannelError(log, EventAccessMessages.For(problem, security, computer, ex.Message), problem);
    }

    private static EventLogAccessException Wrap(Exception ex, SessionRequest session, string? log)
    {
        var remote = !ComputerName.IsLocal(session.Computer, Environment.MachineName);
        var problem = EventAccessClassifier.Classify(ex.ToString(), remote);
        var security = string.Equals(log, "Security", StringComparison.OrdinalIgnoreCase);
        return new EventLogAccessException(EventAccessMessages.For(problem, security, session.Computer, ex.Message), problem, ex);
    }
}
