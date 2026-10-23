using System.Globalization;
using EventScope.Core;

namespace EventScope.Tests;

public class EventIdFilterTests
{
    [Fact]
    public void Empty_matches_every_id()
    {
        var filter = EventIdFilter.Parse("  ");
        Assert.True(filter.IsUnrestricted);
        Assert.True(filter.Matches(4625));
        Assert.True(filter.Matches(0));
    }

    [Fact]
    public void Parses_commas_whitespace_and_a_single_id()
    {
        var filter = EventIdFilter.Parse(" 41 ,  6008 ");
        Assert.True(filter.Matches(41));
        Assert.True(filter.Matches(6008));
        Assert.False(filter.Matches(40));
        Assert.Equal("41, 6008", filter.ToDisplayString());
    }

    [Fact]
    public void Range_is_inclusive()
    {
        var filter = EventIdFilter.Parse("7000-7034");
        Assert.True(filter.Matches(7000));
        Assert.True(filter.Matches(7034));
        Assert.True(filter.Matches(7011));
        Assert.False(filter.Matches(6999));
        Assert.False(filter.Matches(7035));
    }

    [Fact]
    public void Equal_ends_collapse_to_one_id()
    {
        var filter = EventIdFilter.Parse("7000-7000");
        Assert.Equal("7000", filter.ToDisplayString());
        Assert.True(filter.Matches(7000));
        Assert.False(filter.Matches(7001));
    }

    [Fact]
    public void Exclusion_removes_an_id_and_leaves_the_rest()
    {
        var filter = EventIdFilter.Parse("-4624");
        Assert.False(filter.Matches(4624));
        Assert.True(filter.Matches(4625));
    }

    [Fact]
    public void Exclusion_range_and_include_list_can_mix()
    {
        var filter = EventIdFilter.Parse("1000-1010, -1005-1006, -1002");
        Assert.True(filter.Matches(1000));
        Assert.False(filter.Matches(1002));
        Assert.False(filter.Matches(1005));
        Assert.False(filter.Matches(1006));
        Assert.True(filter.Matches(1010));
        Assert.False(filter.Matches(1011));
    }

    [Fact]
    public void Include_and_exclude_of_the_same_id_excludes_it()
    {
        var filter = EventIdFilter.Parse("4625, -4625");
        Assert.False(filter.Matches(4625));
        Assert.False(filter.Matches(4624));
    }

    [Theory]
    [InlineData("-")]
    [InlineData("7000-")]
    [InlineData("-7000-")]
    [InlineData("abc")]
    [InlineData("7034-7000")]
    [InlineData("65536")]
    [InlineData("--1")]
    public void Rejects_malformed_tokens(string text)
    {
        var error = Assert.Throws<EventIdParseException>(() => EventIdFilter.Parse(text));
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public void Allows_zero_and_the_top_of_the_16_bit_range()
    {
        var filter = EventIdFilter.Parse("0, 65535");
        Assert.True(filter.Matches(0));
        Assert.True(filter.Matches(65535));
    }
}

public class XPathQueryBuilderTests
{
    private static EventQuery Query(params EventLevel[] levels) => new()
    {
        Channels = [new ChannelQuery { LogName = "System" }],
        Levels = levels
    };

    [Fact]
    public void No_filters_is_a_star()
    {
        var query = Query();
        Assert.Equal("*", XPathQueryBuilder.Build(query, query.Channels[0]));
    }

    [Fact]
    public void Single_level_has_no_extra_parentheses()
    {
        var query = Query(EventLevel.Error);
        Assert.Equal("*[System[Level=2]]", XPathQueryBuilder.Build(query, query.Channels[0]));
    }

    [Fact]
    public void Multiple_levels_are_or_combined_in_code_order()
    {
        var query = Query(EventLevel.Error, EventLevel.Critical);
        Assert.Equal("*[System[(Level=1 or Level=2)]]", XPathQueryBuilder.Build(query, query.Channels[0]));
    }

    [Fact]
    public void Information_includes_audit_level_zero()
    {
        var query = Query(EventLevel.Information);
        Assert.Equal("*[System[(Level=0 or Level=4)]]", XPathQueryBuilder.Build(query, query.Channels[0]));
    }

    [Fact]
    public void Start_time_uses_seven_digit_utc()
    {
        var query = Query();
        query.StartUtc = new DateTimeOffset(2026, 10, 18, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(
            "*[System[TimeCreated[@SystemTime>='2026-10-18T00:00:00.0000000Z']]]",
            XPathQueryBuilder.Build(query, query.Channels[0]));
    }

    [Fact]
    public void Start_and_end_are_both_bounds()
    {
        var query = Query();
        query.StartUtc = new DateTimeOffset(2026, 10, 18, 1, 2, 3, TimeSpan.FromHours(-4));
        query.EndUtc = new DateTimeOffset(2026, 10, 18, 5, 0, 0, TimeSpan.Zero);
        var xpath = XPathQueryBuilder.Build(query, query.Channels[0]);
        Assert.Contains("@SystemTime>='2026-10-18T05:02:03.0000000Z'", xpath, StringComparison.Ordinal);
        Assert.Contains("@SystemTime<='2026-10-18T05:00:00.0000000Z'", xpath, StringComparison.Ordinal);
    }

    [Fact]
    public void Event_id_list_range_and_exclusion()
    {
        var list = new ChannelQuery { LogName = "Security", EventIds = EventIdFilter.Parse("4625, 4740") };
        var range = new ChannelQuery { LogName = "System", EventIds = EventIdFilter.Parse("7000-7034") };
        var exclude = new ChannelQuery { LogName = "Security", EventIds = EventIdFilter.Parse("-4624") };
        var mixed = new ChannelQuery { LogName = "Security", EventIds = EventIdFilter.Parse("4624, 4625, -4624") };
        var query = Query();
        Assert.Equal("*[System[(EventID=4625 or EventID=4740)]]", XPathQueryBuilder.Build(query, list));
        Assert.Equal("*[System[(EventID>=7000 and EventID<=7034)]]", XPathQueryBuilder.Build(query, range));
        Assert.Equal("*[System[not(EventID=4624)]]", XPathQueryBuilder.Build(query, exclude));
        Assert.Equal("*[System[(EventID=4624 or EventID=4625) and not(EventID=4624)]]", XPathQueryBuilder.Build(query, mixed));
    }

    [Fact]
    public void Provider_keyword_and_data_match()
    {
        var query = Query();
        query.ProviderContains = "Disk";
        query.Keyword = "failed";
        var channel = new ChannelQuery
        {
            LogName = "Security",
            EventIds = EventIdFilter.Parse("4624"),
            DataMatches = [new DataMatch("LogonType", "10")]
        };
        Assert.Equal(
            "*[System[contains(Provider/@Name, 'Disk') and EventID=4624] and EventData[Data[@Name='LogonType']='10'] and contains(., 'failed')]",
            XPathQueryBuilder.Build(query, channel));
    }

    [Fact]
    public void Keyword_apostrophe_uses_concat_and_raw_symbols_stay_inside_quotes()
    {
        var apostrophe = Query();
        apostrophe.Keyword = "it's";
        Assert.Equal("*[contains(., \"it's\")]", XPathQueryBuilder.Build(apostrophe, apostrophe.Channels[0]));

        var both = Query();
        both.Keyword = "a'b\"c";
        Assert.Equal("*[contains(., concat('a', \"'\", 'b\"c'))]", XPathQueryBuilder.Build(both, both.Channels[0]));

        var symbols = Query();
        symbols.Keyword = "a<b&c";
        Assert.Equal("*[contains(., 'a<b&c')]", XPathQueryBuilder.Build(symbols, symbols.Channels[0]));
    }

    [Fact]
    public void Quoted_provider_with_a_double_quote_uses_single_quotes()
    {
        var query = Query();
        query.ProviderContains = "O'Reilly";
        Assert.Contains("contains(Provider/@Name, \"O'Reilly\")", XPathQueryBuilder.Build(query, query.Channels[0]), StringComparison.Ordinal);
    }
}

public class TimeRangeAndRequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(TimeRangeKind.LastHour, -1)]
    [InlineData(TimeRangeKind.Last24Hours, -24)]
    public void Hour_presets_end_at_now(TimeRangeKind kind, int hours)
    {
        var (start, end) = TimeRangeResolver.Resolve(kind, Now, null, null);
        Assert.Equal(Now.AddHours(hours), start);
        Assert.Equal(Now, end);
    }

    [Fact]
    public void Day_presets_and_any_time()
    {
        var week = TimeRangeResolver.Resolve(TimeRangeKind.Last7Days, Now, null, null);
        var month = TimeRangeResolver.Resolve(TimeRangeKind.Last30Days, Now, null, null);
        var any = TimeRangeResolver.Resolve(TimeRangeKind.AnyTime, Now, Now, Now);
        var customStart = Now.AddDays(-2);
        var customEnd = Now.AddDays(-1);
        var custom = TimeRangeResolver.Resolve(TimeRangeKind.Custom, Now, customStart, customEnd);
        Assert.Equal(Now.AddDays(-7), week.Start);
        Assert.Equal(Now.AddDays(-30), month.Start);
        Assert.Null(any.Start);
        Assert.Null(any.End);
        Assert.Equal(customStart, custom.Start);
        Assert.Equal(customEnd, custom.End);
    }

    [Fact]
    public void Shared_event_ids_apply_to_every_selected_log()
    {
        var query = SearchRequestCompiler.Compile(new SearchRequest
        {
            Logs = ["System", " system ", "Application"],
            SharedEventIdText = "41, 6008",
            TimeRange = TimeRangeKind.AnyTime,
            Now = Now,
            MaxResults = 50
        });
        Assert.Equal(2, query.Channels.Count);
        Assert.Equal(["System", "Application"], query.Channels.Select(channel => channel.LogName).ToArray());
        Assert.All(query.Channels, channel => Assert.True(channel.EventIds.Matches(41)));
        Assert.All(query.Channels, channel => Assert.False(channel.EventIds.Matches(1)));
    }

    [Fact]
    public void Channel_plan_overrides_the_shared_box()
    {
        var query = SearchRequestCompiler.Compile(new SearchRequest
        {
            Logs = ["System"],
            SharedEventIdText = "1",
            ChannelPlan =
            [
                new ChannelSpec
                {
                    LogName = "Security",
                    EventIdText = "4624",
                    DataMatches = [new DataMatch("LogonType", "10")]
                }
            ],
            TimeRange = TimeRangeKind.LastHour,
            Levels = [EventLevel.Information],
            Provider = "  ",
            Keyword = " chen ",
            MaxResults = 10,
            Now = Now
        });
        Assert.Single(query.Channels);
        Assert.Equal("Security", query.Channels[0].LogName);
        Assert.True(query.Channels[0].EventIds.Matches(4624));
        Assert.Equal("10", query.Channels[0].DataMatches[0].Value);
        Assert.Equal("chen", query.Keyword);
        Assert.Null(query.ProviderContains);
        Assert.Equal(Now.AddHours(-1), query.StartUtc);
        Assert.Contains(EventLevel.Information, query.Levels);
    }

    [Fact]
    public void Validator_rejects_empty_logs_bad_limits_and_reversed_times()
    {
        var empty = new EventQuery { Channels = [], MaxResults = 10 };
        var blank = new EventQuery { Channels = [new ChannelQuery { LogName = " " }], MaxResults = 10 };
        var low = new EventQuery { Channels = [new ChannelQuery { LogName = "System" }], MaxResults = 0 };
        var high = new EventQuery { Channels = [new ChannelQuery { LogName = "System" }], MaxResults = QueryValidator.MaxAllowedResults + 1 };
        var reversed = new EventQuery
        {
            Channels = [new ChannelQuery { LogName = "System" }],
            MaxResults = 10,
            StartUtc = Now,
            EndUtc = Now.AddMinutes(-1)
        };
        Assert.Contains("at least one", Assert.Throws<InvalidQueryException>(() => QueryValidator.Validate(empty)).Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("blank", Assert.Throws<InvalidQueryException>(() => QueryValidator.Validate(blank)).Message, StringComparison.OrdinalIgnoreCase);
        Assert.Throws<InvalidQueryException>(() => QueryValidator.Validate(low));
        Assert.Throws<InvalidQueryException>(() => QueryValidator.Validate(high));
        Assert.Contains("earlier", Assert.Throws<InvalidQueryException>(() => QueryValidator.Validate(reversed)).Message, StringComparison.OrdinalIgnoreCase);
    }
}
