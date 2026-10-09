namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    /// <summary>
    /// Dial ranges for the per-channel adjustments, in dial steps. A dial step is the VoiceMeeter value times the
    /// adjustment's scale factor, e.g. pan uses a scale of 10, so -5..5 steps is -0.5..0.5 in VoiceMeeter.
    /// </summary>
    public static class AdjustmentLimits
    {
        /// <summary>Strip and bus gain, in dB.</summary>
        public const Int32 GainMin = -60;
        public const Int32 GainMax = 12;

        /// <summary>Virtual input EQ gain bands, in dB.</summary>
        public const Int32 EqGainMin = -12;
        public const Int32 EqGainMax = 12;

        /// <summary>Comp, gate, delay, reverb and FX sends: VoiceMeeter's 0..10 knobs. Also the base-class default.</summary>
        public const Int32 KnobMin = 0;
        public const Int32 KnobMax = 10;

        /// <summary>Pan X on every strip and Pan Y on virtual inputs: -0.5..0.5 in VoiceMeeter.</summary>
        public const Int32 PanMin = -5;
        public const Int32 PanMax = 5;
        public const Int32 PanScale = 10;

        /// <summary>Pan Y on hardware inputs: 0..1 in VoiceMeeter.</summary>
        public const Int32 HardwarePanYMin = 0;
        public const Int32 HardwarePanYMax = 10;
    }
}
