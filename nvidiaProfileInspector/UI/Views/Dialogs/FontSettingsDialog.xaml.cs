namespace nvidiaProfileInspector.UI.Views.Dialogs
{
    using nvidiaProfileInspector.Services;
    using System;
    using System.Linq;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Media;

    public partial class FontSettingsDialog : Window
    {
        private const string DefaultFontLabel = "Default (Segoe UI)";

        public string SelectedFontFamily => FontFamilyCombo.SelectedItem is string fontFamily && fontFamily != DefaultFontLabel
            ? fontFamily : string.Empty;

        public int SelectedFontSize => FontSizeCombo.SelectedItem is int size ? size : ThemeManager.DefaultFontSize;

        public FontSettingsDialog(string fontFamily, int fontSize)
        {
            InitializeComponent();

            FontFamilyCombo.ItemsSource = new[] { DefaultFontLabel }.Concat(Fonts.SystemFontFamilies
                .Select(font => font.Source)
                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)).ToArray();
            FontSizeCombo.ItemsSource = Enumerable.Range(ThemeManager.MinFontSize, ThemeManager.MaxFontSize - ThemeManager.MinFontSize + 1);

            FontFamilyCombo.SelectedItem = string.IsNullOrEmpty(fontFamily) ? DefaultFontLabel : fontFamily;
            FontSizeCombo.SelectedItem = fontSize;

            if (FontFamilyCombo.SelectedIndex < 0)
                FontFamilyCombo.SelectedIndex = 0;
            if (FontSizeCombo.SelectedIndex < 0)
                FontSizeCombo.SelectedItem = ThemeManager.DefaultFontSize;

            UpdatePreview();
        }

        private void FontSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            if (FontPreview == null || FontFamilyCombo == null || FontSizeCombo == null)
                return;

            FontPreview.FontFamily = new FontFamily(string.IsNullOrEmpty(SelectedFontFamily)
                ? ThemeManager.DefaultFontFamily : SelectedFontFamily);
            FontPreview.FontSize = SelectedFontSize;
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            FontFamilyCombo.SelectedIndex = 0;
            FontSizeCombo.SelectedItem = ThemeManager.DefaultFontSize;
        }

        private void OK_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
