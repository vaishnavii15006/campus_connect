using CampusConnect.Web.Entities;

namespace CampusConnect.Web.Services;

public static class AcademicGrading
{
    public static (string Grade, decimal GradePoints) ComputeGrade(decimal marksObtained, decimal maxMarks)
    {
        if (maxMarks <= 0)
            return ("F", 0m);

        var pct = (marksObtained / maxMarks) * 100m;
        return pct switch
        {
            >= 90m => ("O", 10.0m),
            >= 80m => ("A+", 9.0m),
            >= 70m => ("A", 8.0m),
            >= 60m => ("B+", 7.0m),
            >= 50m => ("B", 6.0m),
            >= 40m => ("C", 5.0m),
            _ => ("F", 0.0m)
        };
    }

    public static decimal ComputeWeightedGpa(IEnumerable<Result> results)
    {
        decimal totalWeighted = 0m;
        int totalCredits = 0;

        foreach (var r in results)
        {
            var credits = r.Exam?.Course?.Credits ?? 3;
            totalWeighted += r.GradePoints * credits;
            totalCredits += credits;
        }

        return totalCredits == 0 ? 0.00m : Math.Round(totalWeighted / totalCredits, 2);
    }
}
