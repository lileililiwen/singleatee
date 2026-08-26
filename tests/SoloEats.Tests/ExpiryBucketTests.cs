using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Tests;

public class ExpiryBucketTests
{
    private static readonly DateOnly Today = new(2026, 8, 26);

    [Theory]
    [InlineData(null, ExpiryBucket.None)]
    [InlineData("2026-08-25", ExpiryBucket.Expired)]  // yesterday
    [InlineData("2026-08-26", ExpiryBucket.Critical)] // today
    [InlineData("2026-08-28", ExpiryBucket.Critical)] // exactly +2 days
    [InlineData("2026-08-29", ExpiryBucket.Soon)]     // +3 days
    [InlineData("2026-09-02", ExpiryBucket.Soon)]     // exactly +7 days
    [InlineData("2026-09-03", ExpiryBucket.Ok)]       // +8 days
    public void Classifies_boundaries_consistently(string? date, ExpiryBucket expected)
    {
        DateOnly? expiresOn = date is null ? null : DateOnly.Parse(date);
        Assert.Equal(expected, ExpiryBuckets.Classify(expiresOn, Today));
    }
}
