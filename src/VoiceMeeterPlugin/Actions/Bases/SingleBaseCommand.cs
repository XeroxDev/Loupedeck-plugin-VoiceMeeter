namespace Loupedeck.VoiceMeeterPlugin.Actions.Bases
{
    using Helpers;

    public abstract class SingleBaseCommand(String actionName, String description, String groupName, Action action)
        : PluginDynamicCommand(actionName, description, groupName)
    {
        private Action Action { get; } = action;

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize)
            => DrawingHelper.DrawDefaultImage(this.DisplayName, "", ColorHelper.Inactive);

        protected override void RunCommand(String actionParameter) => this.Action();
    }
}