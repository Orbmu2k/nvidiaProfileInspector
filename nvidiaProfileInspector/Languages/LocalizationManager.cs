namespace nvidiaProfileInspector.Languages
{
    using nvidiaProfileInspector.Common.Helper;
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Globalization;
    using System.Resources;
    using System.Threading;
    using System.Windows.Markup;
    using System.Windows.Data;

    public sealed class LocalizationManager : INotifyPropertyChanged
    {
        private static readonly IReadOnlyList<LanguageOption> SupportedLanguages = Array.AsReadOnly(new[]
        {
            new LanguageOption("en-US", "English", true),
            new LanguageOption("pt-BR", "Português (Brasil)")
        });

        private static readonly string DefaultLanguage = GetDefaultLanguage();
        private string _language = DefaultLanguage;

        private LocalizationManager()
        {
        }

        public static LocalizationManager Instance { get; } = new LocalizationManager();

        public event PropertyChangedEventHandler PropertyChanged;

        public IReadOnlyList<LanguageOption> AvailableLanguages => SupportedLanguages;

        public string Language
        {
            get => _language;
            set
            {
                var language = ResolveLanguage(value);
                if (_language == language)
                    return;

                ApplyLanguage(language);

                var settings = UserSettings.LoadSettings();
                settings.Language = language;
                settings.SaveSettings();
            }
        }

        public string this[string key]
        {
            get
            {
                var culture = CultureInfo.GetCultureInfo(_language);
                return Resources.ResourceManager.GetString(key, culture) ?? key;
            }
        }

        public static string GetString(string key) => Instance[key];

        public static void Initialize()
        {
            var savedLanguage = UserSettings.LoadSettings().Language;
            var requestedLanguage = string.IsNullOrWhiteSpace(savedLanguage)
                ? CultureInfo.CurrentUICulture.Name
                : savedLanguage;

            Instance.ApplyLanguage(ResolveLanguage(requestedLanguage));
        }

        private static string ResolveLanguage(string language)
        {
            if (string.IsNullOrWhiteSpace(language))
                return DefaultLanguage;

            CultureInfo requestedCulture;
            try
            {
                requestedCulture = CultureInfo.GetCultureInfo(language);
            }
            catch (CultureNotFoundException)
            {
                return DefaultLanguage;
            }

            while (!string.IsNullOrEmpty(requestedCulture.Name))
            {
                foreach (var supportedLanguage in SupportedLanguages)
                {
                    if (string.Equals(supportedLanguage.Culture.Name, requestedCulture.Name, StringComparison.OrdinalIgnoreCase))
                        return supportedLanguage.CultureName;
                }

                foreach (var supportedLanguage in SupportedLanguages)
                {
                    if (string.Equals(supportedLanguage.Culture.Parent.Name, requestedCulture.Name, StringComparison.OrdinalIgnoreCase))
                        return supportedLanguage.CultureName;
                }

                requestedCulture = requestedCulture.Parent;
            }

            return DefaultLanguage;
        }

        private static string GetDefaultLanguage()
        {
            foreach (var supportedLanguage in SupportedLanguages)
            {
                if (supportedLanguage.IsDefault)
                    return supportedLanguage.CultureName;
            }

            throw new InvalidOperationException("The language catalog must contain a default language.");
        }

        private void ApplyLanguage(string language)
        {
            _language = language;
            var culture = CultureInfo.GetCultureInfo(language);
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;
            Resources.Culture = culture;

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        }
    }

    public sealed class LanguageOption
    {
        internal LanguageOption(string cultureName, string displayName, bool isDefault = false)
        {
            Culture = CultureInfo.GetCultureInfo(cultureName);
            CultureName = Culture.Name;
            DisplayName = displayName;
            IsDefault = isDefault;
        }

        public string CultureName { get; }

        public string DisplayName { get; }

        internal CultureInfo Culture { get; }

        internal bool IsDefault { get; }
    }

    [MarkupExtensionReturnType(typeof(object))]
    public sealed class TranslateExtension : MarkupExtension
    {
        public TranslateExtension()
        {
        }

        public TranslateExtension(string key)
        {
            Key = key;
        }

        public string Key { get; set; }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            var binding = new Binding($"[{Key}]")
            {
                Source = LocalizationManager.Instance,
                Mode = BindingMode.OneWay
            };

            return binding.ProvideValue(serviceProvider);
        }
    }
}
