namespace Emperizer.Web.Options
{
    /// <summary>
    /// Used in Program.cs to optionally disable background workers during tests.
    /// Bound from configuration section "Testing".
    /// </summary>
    public sealed class TestingOptions
    {
        /// <summary>
        /// When true, Program.cs will NOT register AlertLifecycleService / AutoExitWorker.
        /// Default: false.
        /// </summary>
        public bool DisableWorkers { get; set; } = false;
    }
}
