namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    using Library.Voicemeeter;

    public class HardwareInputReverbAdjustment : SingleBaseAdjustment
    {
        public HardwareInputReverbAdjustment() : base(true, true)
        {
            if (Remote.Version != RunVoicemeeterParam.VoicemeeterPotato)
            {
                this.IsEnabled = false;
                return;
            }

            this.CreateCommands(
                VoiceMeeterHelper.GetHardwareInputCount(),
                "Reverb",
                0
            ).ConfigureAwait(false);
        }
    }
}