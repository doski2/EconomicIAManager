namespace EconomicIAManager.Models
{
    /// <summary>
    /// Shared analysis thresholds — keep C#, Python and dashboard in sync.
    /// Serialized into hospital_state.json so consumers read a single source of truth.
    /// </summary>
    public static class AnalysisThresholds
    {
        public const float RatioHigh      = 2.8f;
        public const float RatioCritical  = 3.5f;
        public const float SatisfactionLow  = 0.4f;
        public const float SatisfactionHigh = 0.7f;
        public const float WageRatioHigh    = 0.8f;
        public const float LowBalance       = 50000f;
        public const float CriticalMaxWait  = 8.0f;
    }
}
