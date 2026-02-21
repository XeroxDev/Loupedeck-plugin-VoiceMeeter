namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    using Library.Voicemeeter;

    public class HardwareInputPostFx1Command : BooleanBaseCommand
    {
        public HardwareInputPostFx1Command() : base(true)
        {
            if (Remote.Version != RunVoicemeeterParam.VoicemeeterPotato)
            {
                this.IsEnabled = false;
                return;
            }

            this.CreateCommands(
                VoiceMeeterHelper.GetHardwareInputCount(),
                "PostFx1",
                0
            ).ConfigureAwait(false);
        }
    }

    public class HardwareInputPostFx2Command : BooleanBaseCommand
    {
        public HardwareInputPostFx2Command() : base(true)
        {
            if (Remote.Version != RunVoicemeeterParam.VoicemeeterPotato)
            {
                this.IsEnabled = false;
                return;
            }

            this.CreateCommands(
                VoiceMeeterHelper.GetHardwareInputCount(),
                "PostFx2",
                0
            ).ConfigureAwait(false);
        }
    }
}