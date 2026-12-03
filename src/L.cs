namespace LazyScreen;

/// <summary>Traductions : anglais par defaut, francais si choisi dans les reglages.</summary>
public static class L
{
    public static bool Fr { get; set; }

    /// <summary>Renvoie le texte dans la langue choisie.</summary>
    public static string T(string en, string fr) => Fr ? fr : en;

    public static void Init(string language) => Fr = string.Equals(language, "fr", StringComparison.OrdinalIgnoreCase);
}
