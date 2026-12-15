namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    public class BusGainAdjustment : SingleBaseAdjustment
    {
        public BusGainAdjustment() : base(true, true, false, -60, 12) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetBusCount(),
                "Gain",
                0
            ).ConfigureAwait(false);
    }
}