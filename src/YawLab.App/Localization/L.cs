using System;
using System.Globalization;
using System.Resources;
using System.Windows.Markup;

namespace YawLab.Localization
{
    /// <summary>Looks up interface text in Strings.resx (English) and Strings.zh-Hans.resx.</summary>
    public static class L
    {
        public const string System = "";
        public const string Chinese = "zh-Hans";
        public const string English = "en";

        private static readonly ResourceManager Manager =
            new ResourceManager("YawLab.Localization.Strings", typeof(L).Assembly);

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            return Manager.GetString(key, CultureInfo.CurrentUICulture) ?? key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(CultureInfo.CurrentCulture, Get(key), args);
        }

        public static bool IsChinese
        {
            get { return CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase); }
        }

        /// <summary>Applies the language chosen in settings; an empty value keeps the Windows display language.</summary>
        public static void Apply(string language)
        {
            if (string.IsNullOrWhiteSpace(language)) return;
            try
            {
                var culture = CultureInfo.GetCultureInfo(language);
                CultureInfo.DefaultThreadCurrentUICulture = culture;
                CultureInfo.CurrentUICulture = culture;
            }
            catch (CultureNotFoundException)
            {
            }
        }
    }

    /// <summary>XAML: Text="{l:Tr Nav_Calibrate}".</summary>
    [MarkupExtensionReturnType(typeof(string))]
    public sealed class TrExtension : MarkupExtension
    {
        public TrExtension()
        {
        }

        public TrExtension(string key)
        {
            Key = key;
        }

        [ConstructorArgument("key")]
        public string Key { get; set; }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return L.Get(Key);
        }
    }
}
