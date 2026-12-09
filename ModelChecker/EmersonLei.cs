
using System;
using System.Collections.Generic;
using System.Linq;


namespace ModelChecker
{
    public class EmersonLei : IModelChecker
    {
        private readonly Lts lts;

        // S
        private readonly HashSet<int> allStates;

        // A[X]
        private readonly Dictionary<string, HashSet<int>> A = new();

        private readonly Dictionary<string, List<string>> resetLists = new();

        private long fixedPointIterations;

        // Total number of fixpoint iterations of the last Check.
        public long Iterations => fixedPointIterations;

        private enum Sign
        {
            Mu,
            Nu
        }

        public EmersonLei(Lts lts)
        {
            this.lts = lts;
            allStates = new HashSet<int>(
                Enumerable.Range(0, lts.NumStates)
            );

        }

        public ModelCheckingResult Check(Formula formula)
        {
            A.Clear();
            resetLists.Clear();
            fixedPointIterations = 0;

            // can we have predefined open variables?
            if (FreeVariables(formula).Count != 0)
            {
                throw new ArgumentException("Formula must be closed.");
            }
                

            Initialize(formula, null);

            var result = Eval(formula);

            return new ModelCheckingResult(
                new HashSet<int>(result),
                fixedPointIterations
            );
        }

        private void Initialize(
            Formula formula,
            Sign? surroundingBinder)
        {
            switch (formula)
            {
                case Mu mu:
                    A.Add(mu.Var, new HashSet<int>());

                    if (surroundingBinder == Sign.Nu)
                    {
                        resetLists[mu.Var] =
                            FindOpenBinders(mu, Sign.Mu);
                    }

                    Initialize(mu.Sub, Sign.Mu);
                    break;

                case Nu nu:
                    A.Add(nu.Var, new HashSet<int>(allStates));

                    if (surroundingBinder == Sign.Mu)
                    {
                        resetLists[nu.Var] =
                            FindOpenBinders(nu, Sign.Nu);
                    }

                    Initialize(nu.Sub, Sign.Nu);
                    break;

                case And and:
                    Initialize(and.Left, surroundingBinder);
                    Initialize(and.Right, surroundingBinder);
                    break;

                case Or or:
                    Initialize(or.Left, surroundingBinder);
                    Initialize(or.Right, surroundingBinder);
                    break;

                case Diamond diamond:
                    Initialize(diamond.Sub, surroundingBinder);
                    break;

                case Box box:
                    Initialize(box.Sub, surroundingBinder);
                    break;
            }
        }

        private HashSet<int> Eval(Formula formula)
        {
            switch (formula)
            {
                case True:
                    return new HashSet<int>(allStates);

                case False:
                    return new HashSet<int>();

                case Var variable:
                    return A[variable.Name];

                case And and:
                    {
                        var result = new HashSet<int>(Eval(and.Left));
                        result.IntersectWith(Eval(and.Right));
                        return result;
                    }

                case Or or:
                    {
                        var result = new HashSet<int>(Eval(or.Left));
                        result.UnionWith(Eval(or.Right));
                        return result;
                    }

                case Diamond diamond:
                    return EvalDiamond(
                        diamond.Action,
                        Eval(diamond.Sub)
                    );

                case Box box:
                    return EvalBox(
                        box.Action,
                        Eval(box.Sub)
                    );

                case Mu mu:
                    return EvalFixedPoint(
                        mu.Var, mu.Sub, Sign.Mu
                    );

                case Nu nu:
                    return EvalFixedPoint(
                        nu.Var, nu.Sub, Sign.Nu
                    );

                default:
                    throw new ArgumentException(
                        "Unknown formula type."
                    );
            }
        }

        private HashSet<int> EvalFixedPoint(
            string variable,
            Formula body,
            Sign sign)
        {
            // reset the relevant open subformulae when crossing a fixedPoint alternation
            if (resetLists.TryGetValue(variable, out var variables))
            {
                foreach (string v in variables)
                {
                    A[v] = (sign == Sign.Mu)
                        ? new HashSet<int>()
                        : new HashSet<int>(allStates);
                }
            }

            // reuse the previously stored approximation
            HashSet<int> old;

            do
            {
                old = A[variable];

                A[variable] = Eval(body);

                fixedPointIterations++;

            } while (!A[variable].SetEquals(old));

            return A[variable];
        }

        private HashSet<int> EvalDiamond(
            string action,
            HashSet<int> satisfyingStates)
        {
            var result = new HashSet<int>();

            if (!lts.Predecessors.TryGetValue(action, out var pred))
                return result;

            foreach (int target in satisfyingStates)
            {
                if (pred.TryGetValue(target, out var sources))
                    result.UnionWith(sources);
            }

            return result;
        }

        private HashSet<int> EvalBox(
            string action,
            HashSet<int> satisfyingStates)
        {
            var result = new HashSet<int>(allStates);

            if (!lts.Successors.TryGetValue(action, out var succ))
                return result;

            foreach (var entry in succ)
            {
                int source = entry.Key;

                foreach (int target in entry.Value)
                {
                    if (!satisfyingStates.Contains(target))
                    {
                        result.Remove(source);
                        break;
                    }
                }
            }

            return result;
        }

        private List<string> FindOpenBinders(
            Formula formula,
            Sign sign)
        {
            var result = new List<string>();

            CollectOpenBinders(formula, sign, result);

            return result;
        }

        private void CollectOpenBinders(
            Formula formula,
            Sign sign,
            List<string> result)
        {
            switch (formula)
            {
                case Mu mu:
                    if (sign == Sign.Mu &&
                        FreeVariables(mu).Count > 0)
                    {
                        result.Add(mu.Var);
                    }

                    CollectOpenBinders(mu.Sub, sign, result);
                    break;

                case Nu nu:
                    if (sign == Sign.Nu &&
                        FreeVariables(nu).Count > 0)
                    {
                        result.Add(nu.Var);
                    }

                    CollectOpenBinders(nu.Sub, sign, result);
                    break;

                case And and:
                    CollectOpenBinders(and.Left, sign, result);
                    CollectOpenBinders(and.Right, sign, result);
                    break;

                case Or or:
                    CollectOpenBinders(or.Left, sign, result);
                    CollectOpenBinders(or.Right, sign, result);
                    break;

                case Diamond diamond:
                    CollectOpenBinders(diamond.Sub, sign, result);
                    break;

                case Box box:
                    CollectOpenBinders(box.Sub, sign, result);
                    break;
            }
        }

        private HashSet<string> FreeVariables(Formula formula)
        {
            switch (formula)
            {
                case True:
                case False:
                    return new HashSet<string>();

                case Var variable:
                    return new HashSet<string> { variable.Name };

                case And and:
                    {
                        var result = FreeVariables(and.Left);
                        result.UnionWith(FreeVariables(and.Right));
                        return result;
                    }

                case Or or:
                    {
                        var result = FreeVariables(or.Left);
                        result.UnionWith(FreeVariables(or.Right));
                        return result;
                    }

                case Diamond diamond:
                    return FreeVariables(diamond.Sub);

                case Box box:
                    return FreeVariables(box.Sub);

                case Mu mu:
                    {
                        var result = FreeVariables(mu.Sub);
                        result.Remove(mu.Var);
                        return result;
                    }

                case Nu nu:
                    {
                        var result = FreeVariables(nu.Sub);
                        result.Remove(nu.Var);
                        return result;
                    }

                default:
                    throw new ArgumentException(
                        "Unknown formula type."
                    );
            }
        }
    }
}
