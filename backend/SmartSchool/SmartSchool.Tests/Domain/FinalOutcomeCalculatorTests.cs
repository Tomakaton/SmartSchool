using SmartSchool.Domain.Grading;

namespace SmartSchool.Tests.Domain;

[TestFixture]
public class FinalOutcomeCalculatorTests
{
    [Test]
    public void CalculateWeightedPercentage_HandlesFullPartialNon100MaxScoreAndEmptyData()
    {
        var full = FinalOutcomeCalculator.CalculateWeightedPercentage(
        [
            new PublishedAssessmentScore(30, 100, 90),
            new PublishedAssessmentScore(70, 50, 40) // 80%
        ]); // 0.3*90 + 0.7*80 = 27 + 56 = 83

        var partial = FinalOutcomeCalculator.CalculateWeightedPercentage(
        [
            new PublishedAssessmentScore(40, 100, 95),
            new PublishedAssessmentScore(60, 100, null) // absent, not zero
        ]); // 95

        var rounding = FinalOutcomeCalculator.CalculateWeightedPercentage(
        [
            new PublishedAssessmentScore(50, 100, 85),
            new PublishedAssessmentScore(50, 100, 86)
        ]); // 85.5 -> 86

        var noneGraded = FinalOutcomeCalculator.CalculateWeightedPercentage(
        [
            new PublishedAssessmentScore(50, 100, null)
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(full, Is.EqualTo(83));
            Assert.That(partial, Is.EqualTo(95));
            Assert.That(rounding, Is.EqualTo(86));
            Assert.That(noneGraded, Is.Null);
        });
    }
}
