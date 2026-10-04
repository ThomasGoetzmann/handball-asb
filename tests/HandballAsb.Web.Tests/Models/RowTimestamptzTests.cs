using HandballAsb.Web.Models;

namespace HandballAsb.Web.Tests.Models;

/// <summary>
/// Les rows normalisent leurs colonnes `timestamptz` en UTC à l'affectation,
/// donc à la désérialisation Postgrest (voir <c>PostgrestDateTimeExtensions</c>).
/// </summary>
public class RowTimestamptzTests
{
    [Fact]
    public void TrainingRow_StartsAtEnHeureLocale_EstRenduEnUtcSurLeMemeInstant()
    {
        // Arrange
        var instant = new DateTime(2026, 6, 30, 23, 30, 0, DateTimeKind.Utc);
        var row = new TrainingRow();

        // Act
        row.StartsAt = instant.ToLocalTime();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(DateTimeKind.Utc, row.StartsAt.Kind),
            () => Assert.Equal(instant, row.StartsAt));
    }

    [Fact]
    public void MatchRow_StartsAtNull_ResteNull()
    {
        // Arrange
        var row = new MatchRow();

        // Act
        row.StartsAt = null;

        // Assert
        Assert.Null(row.StartsAt);
    }

    [Fact]
    public void MatchRow_StartsAtEnHeureLocale_EstRenduEnUtcSurLeMemeInstant()
    {
        // Arrange
        var instant = new DateTime(2026, 6, 30, 23, 30, 0, DateTimeKind.Utc);
        var row = new MatchRow();

        // Act
        row.StartsAt = instant.ToLocalTime();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(DateTimeKind.Utc, row.StartsAt!.Value.Kind),
            () => Assert.Equal(instant, row.StartsAt));
    }
}
