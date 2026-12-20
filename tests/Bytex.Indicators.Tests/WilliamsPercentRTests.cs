using Bytex.Indicators.Tests.Support;

namespace Bytex.Indicators.Tests;

// Williams %R = -100 * (HH - close) / (HH - LL) over the last `period` bars, current bar included.
// A zero range (HH == LL) is reported as the -50 midpoint.
public class WilliamsPercentRTests
{
    [Fact]
    public void First_complete_result_matches_the_hand_computed_value()
    {
        // period 3: (H, L, C) = (10, 8, 9), (12, 9, 10), (11, 8, 9)
        // Window range is 8..12, close is 9: -100 * (12 - 9) / (12 - 8) = -75.
        WilliamsPercentR willr = new(3);
        willr.Update(Make.Bar(high: 10m, low: 8m, close: 9m));
        willr.Update(Make.Bar(high: 12m, low: 9m, close: 10m));
        Assert.False(willr.IsInitialized);

        willr.Update(Make.Bar(high: 11m, low: 8m, close: 9m));
        Assert.True(willr.IsInitialized);
        Check.Close(-75m, willr.Value);
    }

    [Fact]
    public void A_close_at_the_highest_high_reads_zero_and_at_the_lowest_low_reads_minus_100()
    {
        WilliamsPercentR willr = new(3);
        willr.Update(Make.Bar(high: 10m, low: 8m, close: 9m));
        willr.Update(Make.Bar(high: 12m, low: 9m, close: 10m));
        willr.Update(Make.Bar(high: 12m, low: 9m, close: 12m));
        Check.Close(0m, willr.Value);

        willr.Update(Make.Bar(high: 11m, low: 7m, close: 7m));
        Check.Close(-100m, willr.Value);
    }

    [Fact]
    public void A_flat_window_reads_the_minus_50_midpoint()
    {
        WilliamsPercentR willr = new(3);
        for (int i = 0; i < 3; i++)
        {
            willr.Update(Make.Bar(high: 10m, low: 10m, close: 10m));
        }

        Assert.True(willr.IsInitialized);
        Check.Close(-50m, willr.Value);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(14)]
    public void From_the_first_full_window_on_it_matches_the_naive_reference(int period)
    {
        WilliamsPercentR willr = new(period);

        for (int i = 0; i < Series.Bars.Length; i++)
        {
            willr.Update(Make.Bar(Series.Bars[i]));
            if (i >= period - 1)
            {
                decimal highest = decimal.MinValue;
                decimal lowest = decimal.MaxValue;
                for (int j = i - period + 1; j <= i; j++)
                {
                    highest = Math.Max(highest, Series.Bars[j].High);
                    lowest = Math.Min(lowest, Series.Bars[j].Low);
                }

                decimal range = highest - lowest;
                decimal expected = range == 0m ? -50m : -(highest - Series.Bars[i].Close) / range * 100m;
                Check.Close(expected, willr.Value, because: $"index {i}");
            }
        }
    }

    [Fact]
    public void Reset_clears_the_window()
    {
        WilliamsPercentR willr = new(2);
        willr.Update(Make.Bar(high: 10m, low: 8m, close: 9m));
        willr.Update(Make.Bar(high: 12m, low: 9m, close: 10m));
        Assert.True(willr.IsInitialized);

        willr.Reset();
        Assert.False(willr.HasInputs);
        Assert.False(willr.IsInitialized);
        Check.Close(0m, willr.Value);
    }
}
