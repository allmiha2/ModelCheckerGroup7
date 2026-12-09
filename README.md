# ModelCheckerGroup7

All options: `--naive` (default) or `--el` picks the algorithm. `--no-states` and `--csv` apply to a single check.

## Check one LTS against one formula

```powershell
dotnet run --project ModelChecker -- path/to/model.aut path/to/formula.mcf --el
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

## Part II: running a problem set

A problem set such as the cache coherence one (`ccp.tar.bz2`) is a folder of models (`.aut`) and formulas (`.mcf`), where every formula is checked on every model. Unpack it anywhere, for example `tar -xjf ccp.tar.bz2 -C path/to/ccp`.

Build once in Release mode (faster for the large models):

```bash
dotnet build ModelChecker -c Release
```

Run one model against one formula:

```bash
dotnet ModelChecker/bin/Release/net10.0/ModelChecker.dll path/to/ccp/german_linear_2.1.aut path/to/ccp/infinite_run_no_access.mcf --el --no-states
```

Run every formula on every model with both algorithms and save a CSV that opens in Excel:

```bash
SET=path/to/ccp
echo "lts,formula,algorithm,initial_holds,iterations,num_satisfying,ms" > results.csv
for lts in "$SET"/*.aut; do
  for f in "$SET"/*.mcf; do
    for a in --naive --el; do
      dotnet ModelChecker/bin/Release/net10.0/ModelChecker.dll "$lts" "$f" $a --csv
    done
  done
done | tee -a results.csv
```
