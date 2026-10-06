namespace Loupedeck.VoiceMeeterPlugin.Actions.Bases
{
    using Helpers;

    public abstract class SingleBaseCommand : PluginDynamicCommand
    {
        private Action Action { get; }

        protected SingleBaseCommand(String actionName, String description, String groupName, Action action)
            : base(actionName, description, groupName)
        {
            base.IsWidget = true;
            this.Action = action;
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize)
            => DrawingHelper.DrawDefaultImage(this.DisplayName, "", ColorHelper.Inactive);

        protected override void RunCommand(String actionParameter) => this.Action();
    }
}
