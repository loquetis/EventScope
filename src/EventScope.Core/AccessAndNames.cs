namespace EventScope.Core;

public readonly record struct CredentialParts(string? Domain, string User);

public static class CredentialUser
{
    public static CredentialParts Split(string? domain, string user)
    {
        if (string.IsNullOrWhiteSpace(user))
            throw new InvalidQueryException("Enter a user name for the alternate credentials.");

        var trimmed = user.Trim();
        var slash = trimmed.IndexOf('\\');
        if (slash >= 0)
        {
            var parsedDomain = trimmed[..slash].Trim();
            var parsedUser = trimmed[(slash + 1)..].Trim();
            if (parsedDomain.Length == 0 || parsedUser.Length == 0)
                throw new InvalidQueryException("Credential user name should look like DOMAIN\\user or user@domain.");
            return new CredentialParts(parsedDomain, parsedUser);
        }

        var explicitDomain = string.IsNullOrWhiteSpace(domain) ? null : domain.Trim();
        return new CredentialParts(explicitDomain, trimmed);
    }
}

public static class ComputerName
{
    public static bool IsLocal(string? computer, string localName)
    {
        if (string.IsNullOrWhiteSpace(computer))
            return true;

        var value = computer.Trim().TrimEnd('.');
        if (value.Length == 0)
            return true;
        if (value.Equals(".", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("(local)", StringComparison.OrdinalIgnoreCase))
            return true;

        if (string.IsNullOrWhiteSpace(localName))
            return false;

        var local = localName.Trim().TrimEnd('.');
        if (value.Equals(local, StringComparison.OrdinalIgnoreCase))
            return true;

        var valueHost = value.Split('.')[0];
        var localHost = local.Split('.')[0];
        return valueHost.Length > 0 && valueHost.Equals(localHost, StringComparison.OrdinalIgnoreCase);
    }
}

public static class ChannelCatalog
{
    public static readonly string[] ClassicLogs = ["System", "Application", "Security", "Setup"];

    public static IReadOnlyList<string> Sort(IEnumerable<string> names)
    {
        return names
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(ClassicIndex)
            .ThenBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<string> Filter(IEnumerable<string> names, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return names.ToList();

        var term = search.Trim();
        return names.Where(name => name.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public static string Summarize(IReadOnlyList<string> logs)
    {
        if (logs.Count == 0)
            return "No logs selected";
        if (logs.Count <= 4)
            return string.Join(", ", logs);
        return $"{logs.Count} logs: {string.Join(", ", logs.Take(3))}…";
    }

    private static int ClassicIndex(string name)
    {
        for (var i = 0; i < ClassicLogs.Length; i++)
        {
            if (name.Equals(ClassicLogs[i], StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return ClassicLogs.Length;
    }
}

public static class EventAccessClassifier
{
    public static AccessProblem Classify(string? message, bool remote)
    {
        if (string.IsNullOrWhiteSpace(message))
            return AccessProblem.Other;

        var text = message.ToLowerInvariant();
        var denied = text.Contains("access is denied") ||
                     text.Contains("access denied") ||
                     text.Contains("unauthorizedaccessexception") ||
                     text.Contains("unauthorized access");
        var remoteDown = text.Contains("rpc server is unavailable") ||
                         text.Contains("rpc server") ||
                         text.Contains("0x800706ba") ||
                         text.Contains("network path was not found") ||
                         text.Contains("the network path") ||
                         text.Contains("no such host") ||
                         text.Contains("could not be resolved");

        if (remote && (denied || remoteDown))
            return AccessProblem.RemoteBlocked;
        if (denied)
            return AccessProblem.NeedsAdministrator;
        if (remote && remoteDown)
            return AccessProblem.RemoteBlocked;
        return AccessProblem.Other;
    }
}

public static class EventAccessMessages
{
    public static string For(AccessProblem problem, bool securityLog, string? computer, string? detail)
    {
        switch (problem)
        {
            case AccessProblem.NeedsAdministrator when securityLog:
                return "Windows denied access to the Security log. Reading it requires an administrator. Choose Restart as administrator, approve the prompt, then run the search again.";
            case AccessProblem.NeedsAdministrator:
                return "Windows denied access to one or more event logs. Some channels, including Security, require an administrator. Choose Restart as administrator and try again.";
            case AccessProblem.RemoteBlocked:
                var target = string.IsNullOrWhiteSpace(computer) ? "the remote computer" : computer.Trim();
                var message =
                    $"Could not read event logs on {target}. Remote event log access was blocked or the credentials were refused. On the target, allow the firewall rule \"Remote Event Log Management\", confirm the computer is online, and use an account that can read its logs.";
                if (!string.IsNullOrWhiteSpace(detail))
                    message += Environment.NewLine + Environment.NewLine + detail.Trim();
                return message;
            default:
                return string.IsNullOrWhiteSpace(detail) ? "The event log query failed." : detail.Trim();
        }
    }
}
