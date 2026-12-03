using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LazyScreen;

/// <summary>
/// Codes "donateur" : un code est l'empreinte HMAC-SHA256 du nom ou de l'e-mail du donateur,
/// faite avec une cle secrete. Le meme calcul existe dans tools\make-code.ps1 (outil de l'auteur).
/// </summary>
public static class Supporter
{
    // Cle secrete partagee avec tools\make-code.ps1 (prive). Si vous la changez, les anciens codes ne marchent plus.
    static string SecretKey => SupporterSecret.Key; // vraie cle : SupporterSecret.cs (prive)
    const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"; // Base32 Crockford (sans I, L, O, U)

    /// <summary>Nom / e-mail normalise : minuscules, espaces superflus retires.</summary>
    public static string Normalize(string nameOrEmail)
        => Regex.Replace((nameOrEmail ?? "").Trim().ToLowerInvariant(), @"\s+", " ");

    /// <summary>Code a 16 caracteres, au format XXXX-XXXX-XXXX-XXXX.</summary>
    public static string MakeCode(string nameOrEmail)
    {
        using var h = new HMACSHA256(Convert.FromBase64String(SecretKey));
        byte[] mac = h.ComputeHash(Encoding.UTF8.GetBytes("ChangeScreen-supporter-v1:" + Normalize(nameOrEmail)));
        // 10 octets = 80 bits = 16 caracteres de 5 bits
        var sb = new StringBuilder();
        int buffer = 0, bits = 0;
        for (int i = 0; i < 10; i++)
        {
            buffer = (buffer << 8) | mac[i];
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        string c = sb.ToString();
        return $"{c[..4]}-{c[4..8]}-{c[8..12]}-{c[12..16]}";
    }

    /// <summary>Nettoie un code saisi : majuscules, sans tirets ni espaces, O->0, I/L->1.</summary>
    static string CleanCode(string code)
        => new string((code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray())
            .Replace('O', '0').Replace('I', '1').Replace('L', '1');

    public static bool IsValid(string nameOrEmail, string code)
    {
        if (string.IsNullOrWhiteSpace(nameOrEmail) || string.IsNullOrWhiteSpace(code)) return false;
        string expected = CleanCode(MakeCode(nameOrEmail));
        string given = CleanCode(code);
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(given));
    }
}
