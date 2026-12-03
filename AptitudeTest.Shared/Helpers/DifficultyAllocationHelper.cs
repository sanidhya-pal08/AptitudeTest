using System;

namespace AptitudeTest.Shared.Helpers
{
    /// <summary>
    /// Converts percentage-based difficulty weights into exact integer counts using Hamilton's Largest Remainder method.
    /// </summary>
    public static class DifficultyAllocationHelper
    {
        public static (int Easy, int Medium, int Hard) AllocateCounts(
            int totalQuestions,
            int easyPercentage,
            int mediumPercentage,
            int hardPercentage)
        {
            if (totalQuestions <= 0)
                return (0, 0, 0);

            int[] weights = { Math.Max(0, easyPercentage), Math.Max(0, mediumPercentage), Math.Max(0, hardPercentage) };
            int weightSum = weights[0] + weights[1] + weights[2];
            if (weightSum <= 0)
                return (totalQuestions, 0, 0);

            int[] counts = new int[3];
            double[] remainders = new double[3];
            int assigned = 0;

            for (int i = 0; i < 3; i++)
            {
                double exact = (double)totalQuestions * weights[i] / weightSum;
                counts[i] = (int)Math.Floor(exact);
                remainders[i] = exact - counts[i];
                assigned += counts[i];
            }

            int left = totalQuestions - assigned;
            while (left > 0)
            {
                int bestIdx = 0;
                double bestRem = -1;
                for (int i = 0; i < 3; i++)
                {
                    if (weights[i] > 0 && remainders[i] > bestRem)
                    {
                        bestRem = remainders[i];
                        bestIdx = i;
                    }
                }

                counts[bestIdx]++;
                remainders[bestIdx] = -1;
                left--;
            }

            return (counts[0], counts[1], counts[2]);
        }
    }
}
