namespace nvidiaProfileInspector.UI.Views.Dialogs
{
    using nvidiaProfileInspector.Common;
    using nvidiaProfileInspector.Languages;
    using System.Collections.Generic;
    using System.Windows;
    using System.Windows.Media;

    /// <summary>
    /// Asks the user how an interactively triggered .nip import should be applied
    /// (drag &amp; drop or file-association double-click). Returns null when cancelled.
    /// </summary>
    public static class ProfileImportModePrompt
    {
        public static ProfileImportMode? Ask(Window owner, int fileCount)
        {
            var noun = LocalizationManager.GetString(fileCount == 1 ? "ProfileSingular" : "ProfilePlural");
            var items = new List<ActionCardsDialog.ActionCardItem>
            {
                new ActionCardsDialog.ActionCardItem
                {
                    Title = LocalizationManager.GetString("Replace"),
                    Description = string.Format(LocalizationManager.GetString("ReplaceImportDescriptionFormat"), noun),
                    IconPath = Application.Current.Resources["IconImport"] as Geometry,
                    IconFill = Application.Current.Resources["TextSecondaryBrush"] as Brush,
                },
                new ActionCardsDialog.ActionCardItem
                {
                    Title = LocalizationManager.GetString("Merge"),
                    Description = string.Format(LocalizationManager.GetString("MergeImportDescriptionFormat"), noun),
                    IconPath = Application.Current.Resources["IconUser"] as Geometry,
                    IconFill = Application.Current.Resources["TextSecondaryBrush"] as Brush,
                },
            };

            var subtitle = fileCount == 1
                ? LocalizationManager.GetString("ChooseImportSingle")
                : string.Format(LocalizationManager.GetString("ChooseImportMultipleFormat"), fileCount);

            var dialog = new ActionCardsDialog(LocalizationManager.GetString("ImportProfiles"), items, subtitle);
            if (owner != null && owner.IsLoaded)
                dialog.Owner = owner;
            else
                dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;

            if (dialog.ShowDialog() != true || dialog.SelectedItem == null)
                return null;

            return dialog.SelectedItem.Title == LocalizationManager.GetString("Merge")
                ? ProfileImportMode.Merge
                : ProfileImportMode.Replace;
        }
    }
}
