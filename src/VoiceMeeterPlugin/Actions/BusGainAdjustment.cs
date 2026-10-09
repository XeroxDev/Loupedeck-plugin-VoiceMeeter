namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    public class BusGainAdjustment : SingleBaseAdjustment
    {
        public BusGainAdjustment() : base(true, false, AdjustmentLimits.GainMin, AdjustmentLimits.GainMax) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetBusCount(),
                "Gain",
                0
            ).ConfigureAwait(false);
    }
}