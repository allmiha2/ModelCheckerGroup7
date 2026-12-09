using System.Collections.Generic;

namespace ModelChecker
{
    public sealed record ModelCheckingResult(
        HashSet<int> SatisfyingStates,
        long FixpointIterations
    );
}
