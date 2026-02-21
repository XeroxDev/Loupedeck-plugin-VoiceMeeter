namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    using Library.Voicemeeter;

    public class HardwareInputPostDelayCommand : BooleanBaseCommand
    {
        public HardwareInputPostDelayCommand() : base(true)
        {
            if (Remote.Version != RunVoicemeeterParam.VoicemeeterPotato)
            {
                this.IsEnabled = false;
                return;
            }

            this.CreateCommands(
                VoiceMeeterHelper.GetHardwareInputCount(),
                "PostDelay",
                0
            ).ConfigureAwait(false);
        }
    }
}