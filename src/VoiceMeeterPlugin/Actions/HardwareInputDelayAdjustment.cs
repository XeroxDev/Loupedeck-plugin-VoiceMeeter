namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    using Library.Voicemeeter;

    public class HardwareInputDelayAdjustment : SingleBaseAdjustment
    {
        public HardwareInputDelayAdjustment() : base(true, true)
        {
            if (Remote.Version != RunVoicemeeterParam.VoicemeeterPotato)
            {
                this.IsEnabled = false;
                return;
            }

            this.CreateCommands(
                VoiceMeeterHelper.GetHardwareInputCount(),
                "Delay",
                0
            ).ConfigureAwait(false);
        }
    }
}