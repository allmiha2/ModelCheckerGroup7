public sealed record ModelCheckingResult(
    HashSet<int> SatisfyingStates,
    long FixpointIterations
);