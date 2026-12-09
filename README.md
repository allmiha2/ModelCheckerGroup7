# ModelCheckerGroup7

All options: `--naive` (default) or `--el` picks the algorithm. `--no-states` and `--csv` apply to a single check.

## Check one LTS against one formula

```powershell
dotnet run --project ModelChecker -- examples/lecture.aut examples/phi.mcf --el
```

## Run multiple testcases

Pass the path to a folder containing one subfolder per testcase. Each testcase folder must contain one `test.aut` and one or more formula files with the `.mcf` extension:

```text
Testcases/
  testcase1/
    test.aut
    formula1.mcf
    formula2.mcf
  testcase2/
    test.aut
    reachability.mcf
    safety.mcf
```

Run the checker and print results to the console:

```powershell
dotnet run --project ModelChecker -- "C:\path\to\Testcases" --el
```

Optionally provide a second path to save the same report to a file:

```powershell
dotnet run --project ModelChecker -- "C:\path\to\Testcases" "C:\path\to\results.txt"
```

Each formula is checked against its testcase's model and reported independently. A formula error is included in the report while the remaining formulas and folders are still processed. A missing model or formula file is reported as a testcase error. The program exits with code `1` if any formula fails, `2` for invalid command-line input, and `0` if all formulas pass.
