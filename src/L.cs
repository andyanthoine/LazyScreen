using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace LazyScreen;

/// <summary>
/// Traductions. Les textes anglais et francais sont ecrits dans le code (L.T("anglais", "francais")).
/// Les autres langues sont des fichiers lang\xx.json integres a l'exe : texte anglais -> traduction.
/// Un texte absent du fichier s'affiche en anglais.
/// </summary>
public static class L
{
    /// <summary>Langues proposees : code, nom dans sa propre langue.</summary>
    public static readonly (string Code, string Name)[] Languages =
    {
        ("en", "English"), ("fr", "Français"), ("es", "Español"), ("de", "Deutsch"),
        ("pt-BR", "Português (Brasil)"), ("zh-Hans", "简体中文"), ("ru", "Русский"), ("ja", "日本語"),
    };

    /// <summary>Code de la langue en cours ("en", "fr", "es", "de", "pt-BR", "zh-Hans", "ru", "ja").</summary>
    public static string Lang { get; private set; } = "en";
    public static bool Fr => Lang == "fr";
    public static CultureInfo Culture { get; private set; } = CultureInfo.InvariantCulture;
    public static string LangName => Languages.FirstOrDefault(l => l.Code == Lang).Name ?? "English";

    static Dictionary<string, string> table;

    /// <summary>Renvoie le texte dans la langue choisie.</summary>
    public static string T(string en, string fr)
    {
        if (Lang == "en") return en;
        if (Lang == "fr") return fr;
        return table != null && table.TryGetValue(en, out var t) && !string.IsNullOrEmpty(t) ? t : en;
    }

    /// <summary>Texte avec valeurs : {0}, {1}... remplaces dans la langue choisie (dates et nombres au format de la langue).</summary>
    public static string F(string en, string fr, params object[] args)
    {
        try { return string.Format(Culture, T(en, fr), args); }
        catch (FormatException) { return string.Format(CultureInfo.InvariantCulture, en, args); } // traduction mal formee : anglais
    }

    /// <summary>Choisit la langue ; sans choix enregistre, celle de Windows si elle est proposee, sinon l'anglais.</summary>
    public static void Init(string language)
    {
        Lang = Normalize(language) ?? FromWindows();
        try { Culture = Lang == "en" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(Lang); }
        catch { Culture = CultureInfo.InvariantCulture; }
        table = Lang is "en" or "fr" ? null : Load(Lang);
    }

    /// <summary>Langue de Windows ramenee a une langue proposee ("en" si aucune).</summary>
    public static string FromWindows()
    {
        var c = CultureInfo.CurrentUICulture;
        if (c.TwoLetterISOLanguageName == "pt") return "pt-BR";
        if (c.TwoLetterISOLanguageName == "zh") return "zh-Hans";
        return Normalize(c.TwoLetterISOLanguageName) ?? "en";
    }

    static string Normalize(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var hit = Languages.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
        if (hit.Code != null) return hit.Code;
        if (code.StartsWith("pt", StringComparison.OrdinalIgnoreCase)) return "pt-BR";
        if (code.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return "zh-Hans";
        return null;
    }

    static Dictionary<string, string> Load(string code)
    {
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"lang.{code}.json");
            if (s == null) return null;
            return JsonSerializer.Deserialize<Dictionary<string, string>>(s);
        }
        catch { return null; }
    }
}
