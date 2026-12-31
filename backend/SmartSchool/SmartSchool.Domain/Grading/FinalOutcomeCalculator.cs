namespace SmartSchool.Domain.Grading;

/// <summary>
/// A single published assessment score component for a student.
/// </summary>
public sealed record PublishedAssessmentScore(
    int Weight,
    int MaxScore,
    int? RawScore);

/// <summary>
/// Pure weighted final-outcome calculator. Only published assessments with a recorded score
/// contribute (missing scores are treated as absent rather than zero).
/// </summary>
public static class FinalOutcomeCalculator
{
    public static int? CalculateWeightedPercentage(IEnumerable<PublishedAssessmentScore> publishedScores)
    {
        double weightedFractionSum = 0;
        var totalWeight = 0;

        foreach (var item in publishedScores)
        {
            if (item.RawScore is not { } rawScore || item.Weight <= 0 || item.MaxScore <= 0)
            {
                continue;
            }

            weightedFractionSum += (rawScore / (double)item.MaxScore) * item.Weight;
            totalWeight += item.Weight;
        }

        if (totalWeight == 0)
        {
            return null;
        }

        var percentage = (weightedFractionSum / totalWeight) * 100.0;
        var rounded = (int)Math.Round(percentage, MidpointRounding.AwayFromZero);
        return Math.Clamp(rounded, 0, 100);
    }
}
