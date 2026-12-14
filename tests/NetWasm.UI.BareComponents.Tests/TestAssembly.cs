// The framework's reactive tracker/scheduler are process-global statics, and
// TestRenderer only serializes renders — parallel test classes still race on that
// shared state (a leaked renderer then stalls every later test on the 30s gate).
// Run the suite serially so results are deterministic.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
