using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using AptitudeTest.Domain.Entities;
using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Enums;

namespace AptitudeTest.Infrastructure.Data
{
    public static class QuestionBankSeeder
    {
        public static async Task SeedRealisticQuestionsAsync(AptitudeTestDbContext context, string tenantId = AppRoles.GlobalTenantId)
        {
            int existingCount = await context.Questions
                .IgnoreQueryFilters()
                .CountAsync(q => q.TenantId == tenantId);

            if (existingCount >= 75)
            {
                return;
            }

            var existingTexts = new HashSet<string>(
                await context.Questions
                    .IgnoreQueryFilters()
                    .Where(q => q.TenantId == tenantId)
                    .Select(q => q.QuestionText.Trim())
                    .ToListAsync(),
                StringComparer.OrdinalIgnoreCase);

            var questionDefinitions = GetQuestions();

            foreach (var def in questionDefinitions)
            {
                if (existingTexts.Contains(def.Text.Trim()))
                    continue;
                var qId = Guid.NewGuid();
                var optIds = new List<Guid> { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };

                var options = new List<QuestionOption>();
                for (int i = 0; i < def.Options.Length; i++)
                {
                    options.Add(new QuestionOption
                    {
                        Id = optIds[i],
                        QuestionId = qId,
                        OptionText = def.Options[i],
                        DisplayOrder = i + 1,
                        TenantId = tenantId
                    });
                }

                var question = new Question
                {
                    Id = qId,
                    TenantId = tenantId,
                    Category = def.Category,
                    SubTopic = def.SubTopic,
                    Difficulty = def.Difficulty,
                    QuestionText = def.Text,
                    CorrectAnswerId = optIds[def.CorrectOptionIndex],
                    Explanation = def.Explanation,
                    Status = true,
                    Options = options
                };

                context.Questions.Add(question);
            }

            await context.SaveChangesAsync();
        }

        private class QuestionDef
        {
            public string Category { get; set; } = "";
            public string SubTopic { get; set; } = "";
            public Difficulty Difficulty { get; set; }
            public string Text { get; set; } = "";
            public string[] Options { get; set; } = Array.Empty<string>();
            public int CorrectOptionIndex { get; set; }
            public string Explanation { get; set; } = "";
        }

        private static List<QuestionDef> GetQuestions()
        {
            var list = new List<QuestionDef>();

            // ==========================================
            // 1. PERCENTAGES
            // ==========================================
            // Easy
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Easy,
                Text = "If 40% of a number is 240, what is 150% of that number?",
                Options = new[] { "600", "900", "750", "800" },
                CorrectOptionIndex = 1,
                Explanation = "Let the number be x. 0.40 * x = 240 implies x = 600. Then 150% of 600 = 1.5 * 600 = 900."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Easy,
                Text = "A student scored 360 marks out of 500 in an examination. What is their percentage score?",
                Options = new[] { "70%", "72%", "74%", "75%" },
                CorrectOptionIndex = 1,
                Explanation = "Percentage = (360 / 500) * 100 = 72%."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Easy,
                Text = "In an election between two candidates, the winner obtained 60% of the total 15,000 votes polled. What was the winning margin in votes?",
                Options = new[] { "1,500", "3,000", "4,500", "6,000" },
                CorrectOptionIndex = 1,
                Explanation = "Winner = 60%, Loser = 40%. Margin = 20% of 15,000 = 3,000 votes."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Easy,
                Text = "If the price of an article increases from $250 to $300, what is the percentage increase?",
                Options = new[] { "16.67%", "20%", "25%", "15%" },
                CorrectOptionIndex = 1,
                Explanation = "Increase = $50. Percentage increase = (50 / 250) * 100 = 20%."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Easy,
                Text = "What is 25% of 40% of 1,200?",
                Options = new[] { "120", "150", "100", "180" },
                CorrectOptionIndex = 0,
                Explanation = "0.25 * 0.40 * 1,200 = 0.10 * 1,200 = 120."
            });

            // Medium
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Medium,
                Text = "The price of sugar rises by 25%. By what percentage must a household reduce its consumption so as not to increase the expenditure on sugar?",
                Options = new[] { "20%", "25%", "16.67%", "12.5%" },
                CorrectOptionIndex = 0,
                Explanation = "Required reduction = [r / (100 + r)] * 100 = [25 / 125] * 100 = 20%."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Medium,
                Text = "Due to performance review, an employee's salary was first increased by 20% and later decreased by 10%. What is the net percentage change in salary?",
                Options = new[] { "10% increase", "8% increase", "12% increase", "6% increase" },
                CorrectOptionIndex = 1,
                Explanation = "Net change = 20 - 10 - (20 * 10 / 100) = +8% increase."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Medium,
                Text = "Fresh fruit contains 68% water and dry fruit contains 20% water. How much dry fruit can be obtained from 100 kg of fresh fruit?",
                Options = new[] { "32 kg", "40 kg", "50 kg", "45 kg" },
                CorrectOptionIndex = 1,
                Explanation = "Pulp in fresh fruit = 32% of 100 kg = 32 kg. In dry fruit, pulp is 80%. 0.80 * Weight = 32 kg, so Weight = 40 kg."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Medium,
                Text = "In a college exam, 35% of candidates failed in Mathematics, 45% failed in English, and 20% failed in both. What percentage of candidates passed in both subjects?",
                Options = new[] { "35%", "40%", "45%", "50%" },
                CorrectOptionIndex = 1,
                Explanation = "Failed in at least one = 35 + 45 - 20 = 60%. Passed in both = 100 - 60 = 40%."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Medium,
                Text = "If A's salary is 25% more than B's salary, by what percentage is B's salary less than A's salary?",
                Options = new[] { "20%", "25%", "16.67%", "33.33%" },
                CorrectOptionIndex = 0,
                Explanation = "[25 / (100 + 25)] * 100 = (25 / 125) * 100 = 20%."
            });

            // Hard
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Hard,
                Text = "A candidate who secures 20% marks in an examination fails by 30 marks, while another candidate who secures 32% marks gets 42 marks more than the pass marks. What is the passing percentage?",
                Options = new[] { "25%", "30%", "33%", "28%" },
                CorrectOptionIndex = 0,
                Explanation = "Difference in percentage = 32% - 20% = 12%. Difference in marks = 42 - (-30) = 72 marks. Total marks = 72 / 0.12 = 600. Pass marks = 20% of 600 + 30 = 150. Pass percentage = (150 / 600) * 100 = 25%."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Hard,
                Text = "In an election between two candidates, 10% of voters did not cast their vote, and 10% of votes cast were declared invalid. The winning candidate received 54% of valid votes and won by a majority of 1,620 votes. Find the total registered voters.",
                Options = new[] { "20,000", "22,500", "25,000", "18,000" },
                CorrectOptionIndex = 2,
                Explanation = "Let total voters = V. Valid votes = 0.90 * 0.90 * V = 0.81V. Winner majority = (54% - 46%) * 0.81V = 0.08 * 0.81V = 0.0648V = 1,620. V = 1,620 / 0.0648 = 25,000."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Hard,
                Text = "The population of a city decreases by 10% in the first year, increases by 15% in the second year, and increases by 20% in the third year. If the present population is 31,050, what was the population 3 years ago?",
                Options = new[] { "25,000", "24,000", "26,500", "27,000" },
                CorrectOptionIndex = 0,
                Explanation = "P * (0.90) * (1.15) * (1.20) = 31,050 => P * 1.242 = 31,050 => P = 25,000."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Hard,
                Text = "An alloy of copper and zinc contains 45% copper. How much pure copper must be melted into 200 kg of this alloy so that the resulting alloy contains 60% copper?",
                Options = new[] { "50 kg", "75 kg", "60 kg", "80 kg" },
                CorrectOptionIndex = 1,
                Explanation = "Initial copper = 90 kg, Zinc = 110 kg. In new alloy, zinc is 40%. 0.40 * (200 + x) = 110 => 80 + 0.4x = 110 => 0.4x = 30 => x = 75 kg."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Percentages",
                Difficulty = Difficulty.Hard,
                Text = "A sales executive receives a base salary of $1,200 plus a commission of 5% on all sales above $10,000. If his total earnings in a month were $2,350, what was his total sales volume?",
                Options = new[] { "$31,000", "$33,000", "$35,000", "$30,000" },
                CorrectOptionIndex = 1,
                Explanation = "Commission = $2,350 - $1,200 = $1,150. Sales above $10,000 = $1,150 / 0.05 = $23,000. Total sales = $23,000 + $10,000 = $33,000."
            });

            // ==========================================
            // 2. ALGEBRA
            // ==========================================
            // Easy
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Easy,
                Text = "If 3x - 7 = 14, what is the value of 5x + 2?",
                Options = new[] { "35", "37", "32", "40" },
                CorrectOptionIndex = 1,
                Explanation = "3x = 21 implies x = 7. Then 5(7) + 2 = 37."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Easy,
                Text = "Find the value of x if (x / 4) + (x / 6) = 10.",
                Options = new[] { "24", "20", "28", "32" },
                CorrectOptionIndex = 0,
                Explanation = "(3x + 2x) / 12 = 10 => 5x = 120 => x = 24."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Easy,
                Text = "Expand and simplify: (2a + 3b)^2 - (2a - 3b)^2.",
                Options = new[] { "12ab", "24ab", "8a^2 + 18b^2", "0" },
                CorrectOptionIndex = 1,
                Explanation = "(x + y)^2 - (x - y)^2 = 4xy. Here 4 * (2a) * (3b) = 24ab."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Easy,
                Text = "If x + y = 12 and xy = 32, what is the value of x^2 + y^2?",
                Options = new[] { "80", "64", "72", "88" },
                CorrectOptionIndex = 0,
                Explanation = "x^2 + y^2 = (x + y)^2 - 2xy = 144 - 64 = 80."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Easy,
                Text = "What are the roots of the quadratic equation x^2 - 7x + 12 = 0?",
                Options = new[] { "2 and 6", "3 and 4", "-3 and -4", "1 and 12" },
                CorrectOptionIndex = 1,
                Explanation = "(x - 3)(x - 4) = 0, so x = 3 or x = 4."
            });

            // Medium
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Medium,
                Text = "If x + (1 / x) = 5, find the value of x^3 + (1 / x^3).",
                Options = new[] { "110", "125", "115", "140" },
                CorrectOptionIndex = 0,
                Explanation = "x^3 + 1/x^3 = (x + 1/x)^3 - 3(x + 1/x) = 5^3 - 3(5) = 125 - 15 = 110."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Medium,
                Text = "Find the values of k for which the quadratic equation 2x^2 + kx + 8 = 0 has equal real roots.",
                Options = new[] { "±8", "±4", "±16", "±2" },
                CorrectOptionIndex = 0,
                Explanation = "Equal roots require Discriminant D = b^2 - 4ac = 0 => k^2 - 4(2)(8) = 0 => k^2 = 64 => k = ±8."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Medium,
                Text = "The sum of ages of a father and son is 45 years. Five years ago, the product of their ages was 124. What are their present ages?",
                Options = new[] { "36 and 9", "38 and 7", "35 and 10", "40 and 5" },
                CorrectOptionIndex = 0,
                Explanation = "F + S = 45. Five years ago: (F - 5)(40 - F) = 124 => F^2 - 45F + 324 = 0 => (F - 36)(F - 9) = 0. Father is 36, son is 9."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Medium,
                Text = "If 2^(x - 1) + 2^(x + 1) = 320, find the value of x.",
                Options = new[] { "6", "7", "8", "5" },
                CorrectOptionIndex = 1,
                Explanation = "2^x * (1/2 + 2) = 320 => 2^x * (5/2) = 320 => 2^x = 128 = 2^7, so x = 7."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Medium,
                Text = "If a + b + c = 0, what is the value of (a^2 / bc) + (b^2 / ca) + (c^2 / ab)?",
                Options = new[] { "0", "1", "3", "-3" },
                CorrectOptionIndex = 2,
                Explanation = "Common denominator is abc: (a^3 + b^3 + c^3) / abc. When a + b + c = 0, a^3 + b^3 + c^3 = 3abc. Thus 3abc / abc = 3."
            });

            // Hard
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Hard,
                Text = "If x = (sqrt(5) + 1)/(sqrt(5) - 1) and y = (sqrt(5) - 1)/(sqrt(5) + 1), find the value of (x^2 + xy + y^2) / (x^2 - xy + y^2).",
                Options = new[] { "4/3", "12/11", "16/15", "7/5" },
                CorrectOptionIndex = 0,
                Explanation = "Rationalizing gives x = (3 + sqrt(5))/2 and y = (3 - sqrt(5))/2. xy = 1, x + y = 3. x^2 + y^2 = 7. Ratio = (7 + 1) / (7 - 1) = 8/6 = 4/3."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Hard,
                Text = "For what value of m does the system (m - 1)x + 3y = 2 and 6x + (m - 2)y = 1 have infinitely many solutions?",
                Options = new[] { "No real value of m", "m = 4", "m = -2", "m = 5" },
                CorrectOptionIndex = 0,
                Explanation = "Infinitely many solutions require (m - 1)/6 = 3/(m - 2) = 2/1. From 3/(m - 2) = 2, m = 3.5. But (3.5 - 1)/6 = 2.5/6 != 2. Thus no such value exists."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Hard,
                Text = "If α and β are roots of the equation x^2 - 6x + 2 = 0, find the value of α^4 + β^4.",
                Options = new[] { "1016", "1024", "1008", "1032" },
                CorrectOptionIndex = 0,
                Explanation = "α + β = 6, αβ = 2. α^2 + β^2 = 6^2 - 2(2) = 32. α^4 + β^4 = (32)^2 - 2(αβ)^2 = 1024 - 8 = 1016."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Hard,
                Text = "Solve for x: log_2(x) + log_4(x) + log_16(x) = 21/4.",
                Options = new[] { "8", "16", "32", "64" },
                CorrectOptionIndex = 0,
                Explanation = "log_4(x) = (1/2)log_2(x) and log_16(x) = (1/4)log_2(x). Sum = log_2(x) * (1 + 1/2 + 1/4) = (7/4)log_2(x) = 21/4 => log_2(x) = 3 => x = 2^3 = 8."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Algebra",
                Difficulty = Difficulty.Hard,
                Text = "If 2^(x - y) = 4 and 2^(x + y) = 64, find the value of the product xy.",
                Options = new[] { "4", "6", "8", "10" },
                CorrectOptionIndex = 2,
                Explanation = "x - y = 2 and x + y = 6. Adding gives 2x = 8 => x = 4, y = 2. Product xy = 4 * 2 = 8."
            });

            // ==========================================
            // 3. DATA INTERPRETATION
            // ==========================================
            // Easy
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Easy,
                Text = "In a retail store, sales over four quarters were: Q1: $120,000, Q2: $150,000, Q3: $180,000, Q4: $150,000. What was the average quarterly sales figure?",
                Options = new[] { "$140,000", "$150,000", "$155,000", "$160,000" },
                CorrectOptionIndex = 1,
                Explanation = "Total sales = 120 + 150 + 180 + 150 = $600,000. Average = $600,000 / 4 = $150,000."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Easy,
                Text = "A pie chart represents the annual expenditure of a family ($60,000). If the central angle for Housing is 90 degrees, how much money is spent on Housing?",
                Options = new[] { "$12,000", "$15,000", "$18,000", "$20,000" },
                CorrectOptionIndex = 1,
                Explanation = "Fraction = 90 / 360 = 1/4. Expenditure = 1/4 * $60,000 = $15,000."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Easy,
                Text = "A bar graph indicates student passes across 3 sections: Section A = 45, Section B = 55, Section C = 50. If total enrollment in each section was 60 students, which section achieved the highest passing percentage?",
                Options = new[] { "Section A", "Section B", "Section C", "Both B and C" },
                CorrectOptionIndex = 1,
                Explanation = "Section B has the highest pass count (55/60 = 91.67%)."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Easy,
                Text = "Company X sold 400 units in 2021 and 520 units in 2022. What was the percentage increase in unit sales from 2021 to 2022?",
                Options = new[] { "25%", "30%", "35%", "28%" },
                CorrectOptionIndex = 1,
                Explanation = "Increase = 120 units. Percentage increase = (120 / 400) * 100 = 30%."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Easy,
                Text = "The ratio of expenditure on Raw Materials to Labor in a manufacturing plant is 7:3. If the total cost of these two items is $1,000,000, what is the expenditure on Labor?",
                Options = new[] { "$250,000", "$300,000", "$350,000", "$400,000" },
                CorrectOptionIndex = 1,
                Explanation = "Labor share = 3 / (7 + 3) = 3/10. 3/10 of $1,000,000 = $300,000."
            });

            // Medium
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Medium,
                Text = "In a line graph representing quarterly profits, Q1 profit is $80M and Q3 profit is $120M. What is the ratio of Q1 profit to Q3 profit in lowest terms?",
                Options = new[] { "3:4", "2:3", "4:5", "5:6" },
                CorrectOptionIndex = 1,
                Explanation = "80 / 120 = 2 / 3, so the ratio is 2:3."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Medium,
                Text = "A table displays branch performance: Branch A (Rev $500k, Exp $400k), Branch B (Rev $600k, Exp $450k), Branch C (Rev $800k, Exp $600k). Which branch achieved the highest profit margin percentage (Profit / Revenue)?",
                Options = new[] { "Branch A (20%)", "Branch B (25%)", "Branch C (25%)", "Both B and C (25%)" },
                CorrectOptionIndex = 3,
                Explanation = "Branch B: 150/600 = 25%. Branch C: 200/800 = 25%. Both tied at 25%."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Medium,
                Text = "In Year 1, export sales were 40% of total $50M revenue. In Year 2, total revenue was $80M and export sales comprised 50%. What was the absolute growth in export sales?",
                Options = new[] { "$15M", "$20M", "$25M", "$10M" },
                CorrectOptionIndex = 1,
                Explanation = "Year 1 export = $20M. Year 2 export = $40M. Growth = $40M - $20M = $20M."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Medium,
                Text = "In a frequency table with classes (0-10: 5), (10-20: 15), (20-30: 20), (30-40: 10), which class interval contains the median of the distribution?",
                Options = new[] { "0-10", "10-20", "20-30", "30-40" },
                CorrectOptionIndex = 2,
                Explanation = "Total N = 50. N/2 = 25. Cumulative frequency exceeds 25 in the 20-30 interval (cumulative 40)."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Medium,
                Text = "In a pie chart showing energy generation: Coal = 144°, Natural Gas = 108°, Renewables = 72°, Nuclear = 36°. What fraction of total energy is generated by Renewables?",
                Options = new[] { "1/4", "1/5", "1/6", "2/9" },
                CorrectOptionIndex = 1,
                Explanation = "72° / 360° = 1/5."
            });

            // Hard
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Hard,
                Text = "Over 3 years, Company A sales grew from $200M to $260M to $338M (30% per year). Company B sales grew from $150M to $315M over the same period. What is the approximate difference between Company B's CAGR and Company A's CAGR?",
                Options = new[] { "Approximately 15%", "Approximately 11.5%", "Approximately 8%", "Approximately 5%" },
                CorrectOptionIndex = 0,
                Explanation = "CAGR_A = 30%. Company B: Y3/Y1 = 315/150 = 2.1. sqrt(2.1) ≈ 1.449, so CAGR_B ≈ 44.9%. Difference = 44.9% - 30% ≈ 15%."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Hard,
                Text = "Factory X produced 20,000 units with 2.5% defect rate. Factory Y produced 35,000 units with 1.8% defect rate. Factory Z produced 45,000 units with 3.0% defect rate. What is the weighted average defect rate across all 100,000 units?",
                Options = new[] { "2.35%", "2.48%", "2.54%", "2.62%" },
                CorrectOptionIndex = 1,
                Explanation = "Total defects = 500 + 630 + 1,350 = 2,480 units. Weighted average = (2,480 / 100,000) * 100 = 2.48%."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Hard,
                Text = "Five candidate evaluation scores out of 10: Problem Solving (8), Coding (9), System Design (7), Communication (6), Domain Knowledge (8). If Communication and Problem Solving carry double weight (weight 2) and others carry weight 1, what is the composite score?",
                Options = new[] { "7.28", "7.43", "7.65", "7.80" },
                CorrectOptionIndex = 1,
                Explanation = "Total weights = 7. Weighted sum = (8*2) + (9*1) + (7*1) + (6*2) + (8*1) = 16 + 9 + 7 + 12 + 8 = 52. Composite score = 52 / 7 ≈ 7.43."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Hard,
                Text = "An insurance provider groups claims into 4 categories: Low (45%, avg $600), Medium (35%, avg $2,800), High (15%, avg $11,000), Critical (5%, avg $40,000). What is the expected payout per claim?",
                Options = new[] { "$4,850", "$4,900", "$5,100", "$4,750" },
                CorrectOptionIndex = 1,
                Explanation = "Expected payout = (0.45 * 600) + (0.35 * 2,800) + (0.15 * 11,000) + (0.05 * 40,000) = 270 + 980 + 1,650 + 2,000 = $4,900."
            });
            list.Add(new QuestionDef
            {
                Category = "Quantitative Aptitude",
                SubTopic = "Data Interpretation",
                Difficulty = Difficulty.Hard,
                Text = "In 2020, Imports were $42B and Exports were $35B. In 2021, Imports increased by 15% and Exports increased by 20%. What was the net trade deficit in 2021?",
                Options = new[] { "$6.3B", "$5.8B", "$7.1B", "$6.9B" },
                CorrectOptionIndex = 0,
                Explanation = "2021 Imports = $42B * 1.15 = $48.3B. 2021 Exports = $35B * 1.20 = $42.0B. Trade Deficit = $48.3B - $42.0B = $6.3B."
            });

            // ==========================================
            // 4. LOGICAL REASONING
            // ==========================================
            // Easy
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Easy,
                Text = "Which number continues the sequence: 4, 9, 16, 25, 36, ...?",
                Options = new[] { "47", "49", "50", "52" },
                CorrectOptionIndex = 1,
                Explanation = "Sequence of squares: 2^2, 3^2, 4^2, 5^2, 6^2, 7^2 = 49."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Easy,
                Text = "In a certain code language, if 'CAT' is coded as '3120', how is 'DOG' coded (using A=1, B=2, ..., Z=26)?",
                Options = new[] { "4157", "4147", "4158", "4167" },
                CorrectOptionIndex = 0,
                Explanation = "D = 4, O = 15, G = 7. Thus, 4157."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Easy,
                Text = "Pointing to a photograph of a boy, Suresh said, 'He is the son of the only son of my mother.' How is Suresh related to that boy?",
                Options = new[] { "Brother", "Uncle", "Father", "Grandfather" },
                CorrectOptionIndex = 2,
                Explanation = "The 'only son of my mother' is Suresh himself. The boy is his son, so Suresh is his Father."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Easy,
                Text = "A person walks 10 meters North, turns right and walks 5 meters, then turns right again and walks 10 meters. In which direction is the person facing now?",
                Options = new[] { "North", "East", "South", "West" },
                CorrectOptionIndex = 2,
                Explanation = "Facing North -> Right turns to East -> Right turns to South. The person is facing South."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Easy,
                Text = "Complete the analogy: Ocean is to Water as Glacier is to ...?",
                Options = new[] { "Mountain", "Ice", "Cold", "Snow" },
                CorrectOptionIndex = 1,
                Explanation = "An ocean is predominantly composed of water; a glacier is predominantly composed of ice."
            });

            // Medium
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Medium,
                Text = "In a code language, if 'SYSTEM' is coded as 'SYSMET' and 'NEARER' is coded as 'AENRER', how is 'FRACTION' coded?",
                Options = new[] { "CARFNOIT", "CRAFNOIT", "ARFCNOIT", "CARFTION" },
                CorrectOptionIndex = 0,
                Explanation = "Divide into two halves: FRAC is reversed to CARF; TION is reversed to NOIT. Result: CARFNOIT."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Medium,
                Text = "Statements: (1) All fruits are sweet. (2) All apples are fruits. Conclusion I: All apples are sweet. Conclusion II: Some sweet things are fruits. Which conclusions follow?",
                Options = new[] { "Only I follows", "Only II follows", "Neither follows", "Both I and II follow" },
                CorrectOptionIndex = 3,
                Explanation = "All apples are fruits and all fruits are sweet implies all apples are sweet (I). Since all fruits are sweet, some sweet things are fruits (II)."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Medium,
                Text = "Five friends (P, Q, R, S, T) stand in a row facing north. Q is to the immediate right of P. S is between R and T. P is to the immediate right of T. Who is standing in the middle?",
                Options = new[] { "P", "Q", "T", "S" },
                CorrectOptionIndex = 2,
                Explanation = "Arrangement from left to right: R - S - T - P - Q. Middle person is T."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Medium,
                Text = "Introducing a man, a woman says, 'His wife is the only daughter of my father.' How is the man related to the woman?",
                Options = new[] { "Brother", "Husband", "Father-in-law", "Maternal Uncle" },
                CorrectOptionIndex = 1,
                Explanation = "The only daughter of the woman's father is the woman herself. His wife is that woman, so the man is her Husband."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Medium,
                Text = "An accurate clock shows 8 o'clock in the morning. Through how many degrees will the hour hand rotate when the clock shows 2 o'clock in the afternoon?",
                Options = new[] { "150 degrees", "180 degrees", "210 degrees", "160 degrees" },
                CorrectOptionIndex = 1,
                Explanation = "From 8 AM to 2 PM is 6 hours. Hour hand moves 30° per hour: 6 * 30° = 180°."
            });

            // Hard
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Hard,
                Text = "Six persons P, Q, R, S, T, U sit around a circular table facing the center. P faces Q. R is between P and T. S is between Q and U. Who sits directly opposite R?",
                Options = new[] { "S", "T", "U", "Q" },
                CorrectOptionIndex = 0,
                Explanation = "By symmetry around the circular table with P opposite Q, R sits directly opposite S."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Hard,
                Text = "If 'P $ Q' means P is father of Q, and 'P @ Q' means P is mother of Q, which expression indicates that 'M is the maternal grandmother of T'?",
                Options = new[] { "M @ K # R $ T", "M @ K @ T", "M $ K @ T", "M # K @ T" },
                CorrectOptionIndex = 1,
                Explanation = "M @ K (M is mother of K) and K @ T (K is mother of T). Mother's mother is maternal grandmother."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Hard,
                Text = "In a row of 40 students facing North, Amit is 18th from the left end and Rohit is 17th from the right end. If Vikas sits exactly midway between Amit and Rohit, what is Vikas's position from the left end?",
                Options = new[] { "20th", "21st", "22nd", "23rd" },
                CorrectOptionIndex = 1,
                Explanation = "Rohit from left = 40 - 17 + 1 = 24th. Midway between 18 and 24 = (18 + 24) / 2 = 21st."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Hard,
                Text = "What is the acute angle between the hour hand and the minute hand of a clock at 3:40?",
                Options = new[] { "120 degrees", "130 degrees", "140 degrees", "125 degrees" },
                CorrectOptionIndex = 1,
                Explanation = "Angle = |30 * H - (11/2) * M| = |30 * 3 - (11/2) * 40| = |90 - 220| = 130 degrees."
            });
            list.Add(new QuestionDef
            {
                Category = "Logical Reasoning",
                SubTopic = "Logical Reasoning",
                Difficulty = Difficulty.Hard,
                Text = "Statements: (1) Some doctors are surgeons. (2) All surgeons are specialists. (3) No specialist is an intern. Conclusions: I. No intern is a surgeon. II. Some doctors are specialists. Which conclusions are logically valid?",
                Options = new[] { "Only I follows", "Only II follows", "Both I and II follow", "Neither follows" },
                CorrectOptionIndex = 2,
                Explanation = "Since all surgeons are specialists and no specialist is an intern, no intern is a surgeon (I). Since some doctors are surgeons and all surgeons are specialists, some doctors are specialists (II). Both follow."
            });

            // ==========================================
            // 5. GRAMMAR
            // ==========================================
            // Easy
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Easy,
                Text = "Choose the correct form of the verb: 'Each of the participants ______ given a certificate upon completion.'",
                Options = new[] { "were", "was", "are", "have been" },
                CorrectOptionIndex = 1,
                Explanation = "'Each' is an indefinite singular pronoun requiring the singular verb 'was'."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Easy,
                Text = "Identify the correct preposition: 'The executive congratulated her ______ her promotion.'",
                Options = new[] { "for", "about", "on", "with" },
                CorrectOptionIndex = 2,
                Explanation = "The verb 'congratulate' standardly pairs with the preposition 'on'."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Easy,
                Text = "Choose the correct word to complete the sentence: 'Neither the manager nor the employees ______ present at the conference.'",
                Options = new[] { "was", "were", "is", "has been" },
                CorrectOptionIndex = 1,
                Explanation = "With 'neither... nor', the verb agrees with the closer subject ('employees', plural), requiring 'were'."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Easy,
                Text = "Choose the antonym of the word 'Meticulous':",
                Options = new[] { "Diligent", "Careless", "Thorough", "Precise" },
                CorrectOptionIndex = 1,
                Explanation = "'Meticulous' means showing great attention to detail; its direct antonym is 'Careless'."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Easy,
                Text = "Which of the following sentences is grammatically correct?",
                Options = new[] { "She performs more better than her peer.", "She performs best than her peer.", "She performs better than her peer.", "She performs more good than her peer." },
                CorrectOptionIndex = 2,
                Explanation = "'Better' is the correct comparative form. 'More better' is a double comparative error."
            });

            // Medium
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Medium,
                Text = "Identify the part of the sentence containing an error: 'The quality of these products (A) / are not as good (B) / as expected (C) / No error (D)'",
                Options = new[] { "Part A", "Part B", "Part C", "Part D" },
                CorrectOptionIndex = 1,
                Explanation = "The subject is 'The quality' (singular), so the verb should be 'is not as good'. The error is in Part B."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Medium,
                Text = "Choose the sentence with the correct subjunctive mood:",
                Options = new[] { "If I was the CEO, I will double research funding.", "If I were the CEO, I would double research funding.", "If I am the CEO, I would double research funding.", "If I had been the CEO, I will double research funding." },
                CorrectOptionIndex = 1,
                Explanation = "Hypothetical condition contrary to fact requires 'were' in the if-clause and 'would' in the main clause."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Medium,
                Text = "Choose the correct option to fill in the blank: 'Hardly had we stepped outside ______ the downpour began.'",
                Options = new[] { "when", "than", "then", "that" },
                CorrectOptionIndex = 0,
                Explanation = "'Hardly... when' is the correct correlative conjunction pair."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Medium,
                Text = "Identify the sentence that maintains parallel grammatical structure:",
                Options = new[] { "She enjoys reading novels, playing tennis, and to bake pastries.", "She enjoys reading novels, playing tennis, and baking pastries.", "She enjoys to read novels, playing tennis, and baking pastries.", "She enjoys reading novels, to play tennis, and baking pastries." },
                CorrectOptionIndex = 1,
                Explanation = "All items in the series must be gerunds: 'reading', 'playing', and 'baking'."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Medium,
                Text = "Select the correct passive voice: 'The chef prepared a delectable feast for the dignitaries.'",
                Options = new[] { "A delectable feast was prepared by the chef for the dignitaries.", "A delectable feast is prepared by the chef for the dignitaries.", "A delectable feast had been prepared by the chef for the dignitaries.", "For the dignitaries, the chef was preparing a delectable feast." },
                CorrectOptionIndex = 0,
                Explanation = "Simple past 'prepared' converts to 'was prepared' in passive voice."
            });

            // Hard
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Hard,
                Text = "Choose the option that resolves the dangling modifier: 'Walking through the botanical gardens, the blossoming lilies captivated Julian.'",
                Options = new[] { "Walking through the botanical gardens, Julian was captivated by the blossoming lilies.", "While walking through the botanical gardens, the lilies were blossoming to Julian's captivation.", "The blossoming lilies captivated Julian walking through the botanical gardens.", "The botanical gardens being walked through, Julian captivated the lilies." },
                CorrectOptionIndex = 0,
                Explanation = "The modifier 'Walking through...' must immediately precede the subject doing the walking ('Julian')."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Hard,
                Text = "Which sentence demonstrates correct objective pronoun case?",
                Options = new[] { "The committee invited both she and I to deliver the address.", "The committee invited both her and me to deliver the address.", "The committee invited both her and I to deliver the address.", "The committee invited both she and me to deliver the address." },
                CorrectOptionIndex = 1,
                Explanation = "Both pronouns are objects of the transitive verb 'invited', requiring 'her and me'."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Hard,
                Text = "Identify the sentence that correctly punctuates a conjunctive adverb between independent clauses:",
                Options = new[] { "The security patch resolved several flaws, however; the server remained vulnerable.", "The security patch resolved several flaws; however, the server remained vulnerable.", "The security patch resolved several flaws, however, the server remained vulnerable.", "The security patch resolved several flaws; however; the server remained vulnerable." },
                CorrectOptionIndex = 1,
                Explanation = "Connecting two independent clauses with 'however' requires a preceding semicolon and a succeeding comma."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Hard,
                Text = "Identify the grammatical error in: 'Scarcely had the keynote speaker began his address when the power outage occurred.'",
                Options = new[] { "Scarcely had", "began his address", "when the power outage", "occurred" },
                CorrectOptionIndex = 1,
                Explanation = "Past perfect auxiliary 'had' requires past participle 'begun', not simple past 'began'."
            });
            list.Add(new QuestionDef
            {
                Category = "Verbal Ability",
                SubTopic = "Grammar",
                Difficulty = Difficulty.Hard,
                Text = "Choose the sentence with the most precise and idiomatic prepositional usage:",
                Options = new[] { "The company is compliant to federal standards and adheres with industry guidelines.", "The company complies with federal standards and adheres to industry guidelines.", "The company is compliant in federal standards and adheres in industry guidelines.", "The company complies to federal standards and adheres with industry guidelines." },
                CorrectOptionIndex = 1,
                Explanation = "Standard idiomatic pairings are 'complies with' and 'adheres to'."
            });

            return list;
        }
    }
}
