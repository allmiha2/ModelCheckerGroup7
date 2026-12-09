using System.Diagnostics;
using System.Text;

namespace ModelChecker
{
    public static class Program
    {
        private const string Usage =
            "usage: ModelChecker <lts.aut> <formula.mcf> [--naive | --el] [--no-states] [--csv]\n" +
            "       ModelChecker <testcases-folder> [results-file] [--naive | --el]\n" +
            "  --naive      naive algorithm (default)\n" +
            "  --el         Emerson-Lei algorithm\n" +
            "  --no-states  do not print the satisfying states\n" +
            "  --csv        one line: lts,formula,algorithm,initial_holds,iterations,num_satisfying,ms";

        public static int Main(string[] args)
        {
            bool naive = !args.Contains("--el");
            bool printStates = !args.Contains("--no-states");
            bool csv = args.Contains("--csv");
            string[] files = args.Where(a => !a.StartsWith("-")).ToArray();

            if (files.Length == 0 || files.Length > 2)
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }

            try
            {
                if (Directory.Exists(files[0]))
                    return RunFolder(files[0], files.Length == 2 ? files[1] : null, naive);
                if (files.Length != 2)
                    throw new ArgumentException("an LTS file and a formula file are required");
                RunSingle(files[0], files[1], naive, printStates, csv);
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"error: {e.Message}");
                return 2;
            }
        }

        private static IModelChecker CreateChecker(Lts lts, bool naive) =>
            naive ? new NaiveChecker(lts) : new EmersonLei(lts);

        // One LTS and one formula.
        private static void RunSingle(string ltsPath, string formulaPath, bool naive, bool printStates, bool csv)
        {
            Lts lts = AutParser.ParseFile(ltsPath);
            Formula formula = FormulaParser.ParseFile(formulaPath);
            IModelChecker checker = CreateChecker(lts, naive);

            var timer = Stopwatch.StartNew();
            HashSet<int> result = checker.Check(formula).SatisfyingStates;
            timer.Stop();
            bool initialHolds = result.Contains(lts.InitialState);
            string algorithm = naive ? "naive" : "el";

            if (csv)
            {
                Console.WriteLine(string.Join(",", Path.GetFileName(ltsPath), Path.GetFileName(formulaPath),
                    algorithm, initialHolds, checker.Iterations, result.Count, timer.ElapsedMilliseconds));
                return;
            }
            Console.WriteLine($"LTS:        {ltsPath} ({lts.NumStates} states, initial state {lts.InitialState})");
            Console.WriteLine($"Formula:    {formulaPath} (nesting depth {formula.NestingDepth})");
            Console.WriteLine($"Algorithm:  {algorithm}");
            Console.WriteLine($"Iterations: {checker.Iterations}");
            Console.WriteLine($"Initial state satisfies formula: {initialHolds}");
            Console.WriteLine(printStates
                ? $"States satisfying formula ({result.Count}): {{{string.Join(", ", result.Order())}}}"
                : $"States satisfying formula: {result.Count}");
            Console.WriteLine($"Time:       {timer.ElapsedMilliseconds} ms");
        }

        // A folder with one subfolder per testcase, each holding test.aut and *.mcf files.
        private static int RunFolder(string folder, string? resultsFile, bool naive)
        {
            var report = new StringBuilder();
            int passed = 0, failed = 0;

            foreach (string dir in Directory.GetDirectories(folder).Order())
            {
                report.AppendLine($"Testcase: {Path.GetFileName(dir)}");
                try
                {
                    Lts lts = AutParser.ParseFile(Path.Combine(dir, "test.aut"));
                    foreach (string formulaPath in Directory.GetFiles(dir, "*.mcf").Order())
                    {
                        report.AppendLine($"Formula: {Path.GetFileName(formulaPath)}");
                        try
                        {
                            var result = CreateChecker(lts, naive).Check(FormulaParser.ParseFile(formulaPath));
                            report.AppendLine($"-> Satisfying states: {string.Join(", ", result.SatisfyingStates.Order())}");
                            report.AppendLine($"-> Fixpoint iterations: {result.FixpointIterations}");
                            report.AppendLine($"-> Initial state satisfies formula: {result.SatisfyingStates.Contains(lts.InitialState)}");
                            passed++;
                        }
                        catch (Exception e) { report.AppendLine($"    Error: {e.Message}"); failed++; }
                    }
                }
                catch (Exception e) { report.AppendLine($"Error: {e.Message}"); failed++; }
                report.AppendLine();
            }

            report.Append($"Summary: {passed} formulas passed, {failed} failed.");
            Console.WriteLine(report);
            if (resultsFile != null)
                File.WriteAllText(resultsFile, report + Environment.NewLine);
            return failed == 0 ? 0 : 1;
        }
    }
}
