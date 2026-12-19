namespace Drift.Tests;

public class TimeTextTests
{
    [Theory]
    [InlineData("1", 1)]
    [InlineData("45", 45)]
    [InlineData(" 90 ", 90)]
    [InlineData("1440", 1440)]
    public void Accepts_whole_minutes_from_1_to_1440(string text, int expected)
    {
        Assert.True(TimeText.TryParseMinutes(text, out var minutes));
        Assert.Equal(expected, minutes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("1441")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData("2.5")]
    [InlineData("1,000")]
    [InlineData("ten")]
    public void Rejects_anything_else(string? text)
    {
        Assert.False(TimeText.TryParseMinutes(text, out var minutes));
        Assert.Equal(0, minutes);
    }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(0.2, "0:01")] // rounds up: never shows 0:00 while still running
    [InlineData(59, "0:59")]
    [InlineData(245, "4:05")]
    [InlineData(3600, "1:00:00")]
    [InlineData(3723, "1:02:03")]
    public void Clock_formats_remaining_time(double seconds, string expected)
    {
        Assert.Equal(expected, TimeText.Clock(TimeSpan.FromSeconds(seconds)));
    }

    [Theory]
    [InlineData(PowerAction.Sleep, 23 * 60, "Sleep in 23 min")]
    [InlineData(PowerAction.Sleep, 22 * 60 + 1, "Sleep in 23 min")]
    [InlineData(PowerAction.Hibernate, 60, "Hibernate in 1 min")]
    [InlineData(PowerAction.Shutdown, 45, "Shut down in 45 s")]
    [InlineData(PowerAction.Shutdown, 90 * 60, "Shut down in 90 min")]
    public void Tooltip_is_short_and_rounds_up(PowerAction action, int seconds, string expected)
    {
        Assert.Equal(expected, TimeText.Tooltip(action, TimeSpan.FromSeconds(seconds)));
    }
}
