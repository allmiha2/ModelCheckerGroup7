using System.Collections.Generic;

namespace ModelChecker
{
    /// <summary>
    /// What every model checking algorithm offers, so the command line
    /// can run and measure the naive and the Emerson-Lei algorithm the same way.
    /// </summary>
    public interface IModelChecker
    {
        /// <summary>
        /// Returns [[formula]] (the set of states that satisfy the formula)
        /// together with the number of fixpoint iterations needed.
        /// </summary>
        ModelCheckingResult Check(Formula formula);

        /// <summary>Total number of fixpoint iterations of the last Check.</summary>
        long Iterations { get; }
    }
}
