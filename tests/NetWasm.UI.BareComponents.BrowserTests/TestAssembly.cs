// One shared browser and one static server per run: run every browser test serially so tests do
// not fight over the server, the browser or the site publish step.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
