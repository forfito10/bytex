using System.Globalization;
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
    public void An_extreme_leaving_the_window_stops_counting()
    {
        // period 3: the 20 high and 4 low of bar 1 must be evicted once bar 4 arrives.
        WilliamsPercentR willr = new(3);
        willr.Update(Make.Bar(high: 20m, low: 4m, close: 10m));
        willr.Update(Make.Bar(high: 12m, low: 9m, close: 10m));
        willr.Update(Make.Bar(high: 11m, low: 8m, close: 9m));
        Check.Close(-68.75m, willr.Value); // -100 * (20 - 9) / (20 - 4)

        willr.Update(Make.Bar(high: 11m, low: 8m, close: 9m));
        Check.Close(-75m, willr.Value); // window is now bars 2-4: -100 * (12 - 9) / (12 - 8)
    }

    [Fact]
    public void Before_the_window_fills_the_value_tracks_the_partial_window()
    {
        WilliamsPercentR willr = new(3);
        willr.Update(Make.Bar(high: 10m, low: 8m, close: 9m));
        Assert.False(willr.IsInitialized);
        Check.Close(-50m, willr.Value); // -100 * (10 - 9) / (10 - 8) over the single bar seen

        willr.Update(Make.Bar(high: 12m, low: 9m, close: 12m));
        Assert.False(willr.IsInitialized);
        Check.Close(0m, willr.Value); // close is the highest high of the two bars seen
    }

    [Fact]
    public void Raw_values_are_degenerate_bars()
    {
        WilliamsPercentR rising = new(3);
        rising.UpdateRaw(10m);
        rising.UpdateRaw(11m);
        rising.UpdateRaw(12m);
        Check.Close(0m, rising.Value); // latest value is the window's highest high

        WilliamsPercentR falling = new(3);
        falling.UpdateRaw(12m);
        falling.UpdateRaw(11m);
        falling.UpdateRaw(10m);
        Check.Close(-100m, falling.Value); // latest value is the window's lowest low
    }

    [Fact]
    public void Period_one_reads_the_single_bar()
    {
        WilliamsPercentR willr = new(1);
        willr.Update(Make.Bar(high: 10m, low: 8m, close: 9m));
        Assert.True(willr.IsInitialized);
        Check.Close(-50m, willr.Value);

        willr.Update(Make.Bar(high: 20m, low: 10m, close: 20m));
        Check.Close(0m, willr.Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_non_positive_period_is_rejected(int period)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new WilliamsPercentR(period));
    }

    [Fact]
    public void Bars_that_cannot_exist_are_rejected_without_touching_the_window()
    {
        WilliamsPercentR willr = new(3);
        Assert.Throws<ArgumentException>(() => willr.Update(high: 8m, low: 10m, close: 9m));
        Assert.Throws<ArgumentException>(() => willr.Update(high: 10m, low: 8m, close: 11m));
        Assert.Throws<ArgumentException>(() => willr.Update(high: 10m, low: 8m, close: 7m));
        Assert.False(willr.HasInputs);

        willr.Update(Make.Bar(high: 10m, low: 8m, close: 9m));
        Check.Close(-50m, willr.Value); // the rejected bars never entered the window
    }

    [Fact]
    public void Rejection_messages_use_invariant_number_formatting()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // decimal comma
            WilliamsPercentR willr = new(3);
            ArgumentException ex = Assert.Throws<ArgumentException>(
                () => willr.Update(high: 8.5m, low: 10.25m, close: 9m));
            Assert.Contains("8.5", ex.Message);
            Assert.Contains("10.25", ex.Message);
            Assert.DoesNotContain("8,5", ex.Message);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void After_reset_it_behaves_like_a_fresh_instance()
    {
        WilliamsPercentR willr = new(3);
        willr.Update(Make.Bar(high: 20m, low: 4m, close: 10m));
        willr.Update(Make.Bar(high: 12m, low: 9m, close: 10m));
        willr.Update(Make.Bar(high: 11m, low: 8m, close: 9m));
        willr.Reset();

        WilliamsPercentR fresh = new(3);
        foreach ((decimal high, decimal low, decimal close) in new[] { (10m, 8m, 9m), (12m, 9m, 10m), (11m, 8m, 9m), (13m, 10m, 13m) })
        {
            willr.Update(high, low, close);
            fresh.Update(high, low, close);
            Assert.Equal(fresh.IsInitialized, willr.IsInitialized);
            Check.Close(fresh.Value, willr.Value);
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
