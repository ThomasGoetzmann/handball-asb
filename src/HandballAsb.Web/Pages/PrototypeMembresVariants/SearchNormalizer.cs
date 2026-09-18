using System.Globalization;
using System.Text;

namespace HandballAsb.Web.Pages.PrototypeMembresVariants;

/// <summary>PROTOTYPE JETABLE (issue #176) — filtre du champ de recherche : insensible à la casse et aux accents.</summary>
public static class SearchNormalizer
{
    public static string Normalize(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }
        return builder.ToString().ToUpperInvariant();
    }

    /// <summary>Position/longueur du premier match (casse/accents ignorés) dans <paramref name="source"/> tel
    /// quel — contrairement à <see cref="Normalize"/>, préserve les index d'origine pour permettre un
    /// surlignage (variante C).</summary>
    public static (int Start, int Length)? TryFindMatch(string source, string needle)
    {
        if (needle.Length == 0)
        {
            return null;
        }

        var start = CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            source, needle, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace, out var matchLength);
        return start < 0 ? null : (start, matchLength);
    }
}
