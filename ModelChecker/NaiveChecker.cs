using System;
using System.Collections.Generic;
using System.Linq;

namespace ModelChecker
{
    /// <summary>
    /// The naive model checking algorithm (lecture 4, slide 11).
    /// A set of states is represented explicitly as a HashSet of state numbers.
    /// </summary>
    public sealed class NaiveChecker : IModelChecker
    {
        // The model (needed later for <a> and [a]).
        private readonly Lts _lts;

        // S = {0, 1, ..., NumStates-1}.
        private readonly HashSet<int> _allStates;

        // The array A from the slides: current approximation of every
        // recursion variable, looked up by the variable's name.
        private readonly Dictionary<string, HashSet<int>> _env = new();

        // Total number of fixpoint iterations (passes through any repeat loop) of the last Check.
        public long Iterations { get; private set; }

        public NaiveChecker(Lts lts)
        {
            _lts = lts;
            _allStates = new HashSet<int>(Enumerable.Range(0, lts.NumStates));
        }

        /// <summary>Returns [[formula]]: the set of states that satisfy the formula.</summary>
        public ModelCheckingResult Check(Formula formula)
        {
            _env.Clear();          // start with an empty A for every new formula
            Iterations = 0;
            var states = Eval(formula);
            return new ModelCheckingResult(states, Iterations);
        }

        // Rule: Eval always returns a NEW set that belongs to the caller.
        private HashSet<int> Eval(Formula f)
        {
            switch (f)
            {
                case True:
                    return new HashSet<int>(_allStates);   // [[true]] = S

                case False:
                    return new HashSet<int>();             // [[false]] = ∅

                case Var v:                                // [[X]] = A[X]
                    if (!_env.TryGetValue(v.Name, out var value))
                        throw new InvalidOperationException(
                            $"Variable {v.Name} is free: it is not bound by a mu or nu.");
                    return new HashSet<int>(value);        // a copy, so A cannot be changed by accident

                case And a:                                // [[f && g]] = [[f]] ∩ [[g]]
                {
                    var result = Eval(a.Left);
                    result.IntersectWith(Eval(a.Right));
                    return result;
                }

                case Or o:                                 // [[f || g]] = [[f]] ∪ [[g]]
                {
                    var result = Eval(o.Left);
                    result.UnionWith(Eval(o.Right));
                    return result;
                }

                case Diamond d:                            // [[<a>f]] = states with an a-step into [[f]]
                {
                    var target = Eval(d.Sub);
                    var result = new HashSet<int>();
                    if (_lts.Predecessors.TryGetValue(d.Action, out var predsOf))
                        foreach (int t in target)
                            if (predsOf.TryGetValue(t, out var sources))
                                result.UnionWith(sources);
                    return result;
                }

                case Box b:                                // [[[a]f]] = S minus states with an a-step outside [[f]]
                {
                    var good = Eval(b.Sub);
                    var result = new HashSet<int>(_allStates);
                    if (_lts.Predecessors.TryGetValue(b.Action, out var predsOf))
                        foreach (var (t, sources) in predsOf)
                            if (!good.Contains(t))
                                result.ExceptWith(sources);
                    return result;
                }

                case Mu m:                                 // least fixpoint: start at ∅
                    return FixedPoint(m.Var, m.Sub, new HashSet<int>());

                case Nu n:                                 // greatest fixpoint: start at S
                    return FixedPoint(n.Var, n.Sub, new HashSet<int>(_allStates));

                default:
                    throw new NotImplementedException($"Not implemented yet: {f.GetType().Name}");
            }
        }

        // The repeat loop of slide 11. Naive: A[x] is reset to `start` EVERY time
        // this fixpoint is evaluated, also when an outer fixpoint is still iterating.
        private HashSet<int> FixedPoint(string x, Formula body, HashSet<int> start)
        {
            _env[x] = start;                              // A[i] := ∅ or S
            while (true)
            {
                Iterations++;                             // one pass of the repeat loop
                var next = Eval(body);                    // A[i] := eval(g)
                if (next.SetEquals(_env[x]))              // until A[i] = X'
                    return next;
                _env[x] = next;
            }
        }
    }
}
