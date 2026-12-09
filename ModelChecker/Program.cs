using System.Text;

namespace ModelChecker
{
    internal class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length < 1 || args.Length > 2)
            {
                Console.Error.WriteLine("Usage: ModelChecker <testcases-folder> [results-file]");
                return 2;
            }

            string testCasesPath = Path.GetFullPath(args[0]);
            if (!Directory.Exists(testCasesPath))
            {
                Console.Error.WriteLine($"Testcases folder does not exist: {testCasesPath}");
                return 2;
            }

            string[] testCaseDirectories;
            try
            {
                testCaseDirectories = Directory
                    .EnumerateDirectories(testCasesPath)
                    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Could not read testcases folder: {ex.Message}");
                return 2;
            }

            if (testCaseDirectories.Length == 0)
            {
                Console.Error.WriteLine($"No testcase folders found in: {testCasesPath}");
                return 2;
            }

            var reports = new List<string>();
            int passed = 0;
            int failed = 0;

            foreach (string testCaseDirectory in testCaseDirectories)
            {
                (string report, int casePassed, int caseFailed) = RunTestCase(testCaseDirectory);
                reports.Add(report);
                passed += casePassed;
                failed += caseFailed;
            }

            reports.Add($"Summary: {passed} formulas passed, {failed} failed.");
            string output = string.Join(Environment.NewLine + Environment.NewLine, reports);

            Console.WriteLine(output);

            if (args.Length == 2)
            {
                try
                {
                    File.WriteAllText(Path.GetFullPath(args[1]), output + Environment.NewLine, Encoding.UTF8);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    Console.Error.WriteLine($"Could not write results file: {ex.Message}");
                    return 1;
                }
            }

            return failed == 0 ? 0 : 1;
        }

        private static (string Report, int Passed, int Failed) RunTestCase(string testCaseDirectory)
        {
            string testCaseName = Path.GetFileName(testCaseDirectory);
            string modelPath = Path.Combine(testCaseDirectory, "test.aut");
            var report = new StringBuilder().AppendLine($"Testcase: {testCaseName}");

            try
            {
                if (!File.Exists(modelPath))
                    throw new FileNotFoundException("Required file 'test.aut' was not found.", modelPath);

                string[] formulaPaths = Directory
                    .EnumerateFiles(testCaseDirectory, "*.mcf")
                    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                Lts lts = AutParser.ParseFile(modelPath);
                int passed = 0;
                int failed = 0;

                foreach (string formulaPath in formulaPaths)
                {
                    report.AppendLine($"Formula: {Path.GetFileName(formulaPath)}");
                    try
                    {
                        Formula formula = FormulaParser.ParseFile(formulaPath);
                        ModelCheckingResult result = new EmersonLei(lts).Check(formula);

                        report.AppendLine($"-> Satisfying states: {string.Join(", ", result.SatisfyingStates.OrderBy(state => state))}");
                        report.AppendLine($"-> Fixpoint iterations: {result.FixpointIterations}");
                        report.AppendLine($"-> Initial state satisfies formula: {result.SatisfyingStates.Contains(lts.InitialState)}");
                        passed++;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException or OverflowException or InvalidOperationException)
                    {
                        report.AppendLine($"    Error: {ex.Message}");
                        failed++;
                    }
                }

                return (report.ToString().TrimEnd(), passed, failed);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException or OverflowException or InvalidOperationException)
            {
                report.Append($"Error: {ex.Message}");
                return (report.ToString(), 0, 1);
            }
        }
    }
}
